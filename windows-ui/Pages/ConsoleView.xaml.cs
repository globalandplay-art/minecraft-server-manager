using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Msl.Desktop.Services;
using Msl.Desktop.Models;
using System.Windows.Media.Animation;

namespace Msl.Desktop.Pages;

public partial class ConsoleView : UserControl
{
    private const int MaxRetainedLines = 2000;

    public sealed record LogEntry(string Raw, string Timestamp, string Body, int Level)
    {
        public static LogEntry Parse(string line)
        {
            bool isError = ContainsIgnoreCase(line, "ERROR")
                || ContainsIgnoreCase(line, "EXCEPTION")
                || ContainsIgnoreCase(line, "FATAL");
            bool isWarn = !isError && (ContainsIgnoreCase(line, "WARN") || line.Contains("[MSL]", StringComparison.Ordinal));
            int level = isError ? 2 : isWarn ? 1 : 0;

            if (line.StartsWith('[') && line.IndexOf(']') is int close && close is > 1 and <= 20)
            {
                return new LogEntry(line, line[..(close + 1)], line[(close + 1)..], level);
            }
            return new LogEntry(line, "", line, level);
        }
    }

    private sealed class ConsoleState
    {
        public string Draft { get; set; } = "";
        public List<string> History { get; } = [];
        public int HistoryIndex { get; set; }
        public bool Sending;
        public string SavedDraft = "";
        public string Context = "";
        public CommandCompletion? Registry;
        public string LastRaw { get; set; } = "";
        public List<LogEntry> Entries { get; } = [];
    }

    private readonly Func<string, string, Task<bool>> _sendCommand;
    private readonly Dictionary<string, ConsoleState> _states = new();
    private readonly ObservableCollection<LogEntry> _visibleLogs = [];
    private readonly DispatcherTimer _filterDebounce;
    private string? _instanceId;
    private bool _suppressDraft;

    public ConsoleView(Func<string, string, Task<bool>> sendCommand)
    {
        InitializeComponent();
        _sendCommand = sendCommand;
        LogListBox.ItemsSource = _visibleLogs;

        _filterDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
        _filterDebounce.Tick += (_, _) =>
        {
            _filterDebounce.Stop();
            RebuildFilter();
        };

        CommandBox.TextChanged += (_, _) =>
        {
            if (_suppressDraft || _instanceId == null) return;
            var state = GetState(_instanceId);
            state.Draft = CommandBox.Text;
            state.HistoryIndex = state.History.Count;
            RefreshChoices();
        };
        CommandBox.SelectionChanged += (_, _) => { if (!_suppressDraft) RefreshChoices(); };
        CommandBox.SizeChanged += (_, _) => Suggestions.Width = Math.Min(400, CommandBox.ActualWidth);
        CommandBox.LostKeyboardFocus += (_, _) => { _composing = false; Dismiss(); };
        TextCompositionManager.AddPreviewTextInputStartHandler(CommandBox, (_, _) => { _composing = true; Dismiss(); });
        TextCompositionManager.AddPreviewTextInputHandler(CommandBox, (_, _) => _composing = false);
        IsVisibleChanged += (_, _) => { if (!IsVisible) Dismiss(); };
        Loaded += (_, _) =>
        {
            _window = Window.GetWindow(this);
            if (_window != null) _window.PreviewMouseDown += OutsideClick;
        };
        Unloaded += (_, _) =>
        {
            if (_window != null) _window.PreviewMouseDown -= OutsideClick;
            _window = null;
        };
    }
    private ConsoleState GetState(string id)
    {
        if (!_states.TryGetValue(id, out var st))
        {
            st = new ConsoleState();
            _states[id] = st;
        }
        return st;
    }

    public string DumpText() => _instanceId == null ? "" : string.Join("\n", GetState(_instanceId).Entries.Select(e => e.Raw));

    public IReadOnlyList<FrameworkElement> GetAnimationModules() => [ToolbarGroup, BodyGroup, CommandRow];

    private bool _running;
    public void DisableSending() => SendButton.IsEnabled = _running = false;

    public void BindInstance(InstanceItem? item)
    {
        string? instanceId = item?.Id;
        _running = item?.State == "RUNNING";
        SendButton.IsEnabled = _running && !GetState(item!.Id).Sending;
        SendButton.ToolTip = SendButton.IsEnabled ? "发送指令" : "服务器运行后可发送";
        if (item != null)
        {
            var state = GetState(item.Id);
            string key = $"{item.Provider}/{item.Version}/{item.OnlineSample}";
            if (key != state.Context)
            {
                state.Context = key;
                state.Registry = new CommandCompletion(item.Version, item.Provider, item.OnlineSample.Split(',',StringSplitOptions.RemoveEmptyEntries));
                if (instanceId == _instanceId && _match != null) RefreshChoices();
            }
        }
        if (_instanceId == instanceId) return;
        if (_instanceId != null)
        {
            GetState(_instanceId).Draft = CommandBox.Text;
        }

        Dismiss();
        _filterDebounce.Stop();
        _composing = false;
        _instanceId = instanceId;
        _visibleLogs.Clear();

        _suppressDraft = true;
        if (instanceId == null)
        {
            CommandBox.Text = "";
            CommandBox.IsEnabled = false;
        }
        else
        {
            CommandBox.IsEnabled = true;
            var st = GetState(instanceId);
            CommandBox.Text = st.Draft;
            CommandBox.CaretIndex = CommandBox.Text.Length;
            RebuildFilter();
        }
        _suppressDraft = false;
    }

    public void UpdateLogs(string instanceId, string raw)
    {
        var st = GetState(instanceId);
        if (raw == st.LastRaw) return;
        string prev = st.LastRaw;
        st.LastRaw = raw;

        bool isCurrent = _instanceId == instanceId;
        if (!string.IsNullOrEmpty(prev) && raw.StartsWith(prev, StringComparison.Ordinal))
        {
            string delta = raw[prev.Length..];
            var added = delta.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
            AppendEntries(st, added, isCurrent);
        }
        else
        {
            var incomingLines = string.IsNullOrEmpty(raw)
                ? Array.Empty<string>()
                : SplitCleanLines(raw);
            int overlapIdx = st.Entries.Count > 0 && incomingLines.Length > 0
                ? TryFindTailOverlap(st.Entries, incomingLines)
                : -1;

            if (overlapIdx >= 0)
            {
                if (overlapIdx < incomingLines.Length)
                {
                    AppendEntries(st, incomingLines.AsSpan(overlapIdx), isCurrent);
                }
            }
            else
            {
                st.Entries.Clear();
                foreach (var line in incomingLines)
                {
                    st.Entries.Add(LogEntry.Parse(line));
                }
                TrimExcessEntries(st, removeFromVisible: false);
                if (isCurrent) RebuildFilter();
                return;
            }
        }

        if (isCurrent && AutoScrollCheck.IsChecked == true && _visibleLogs.Count > 0)
        {
            LogListBox.ScrollIntoView(_visibleLogs[^1]);
        }
    }

    private static string[] SplitCleanLines(string raw)
    {
        var lines = raw.Split(["\r\n", "\n"], StringSplitOptions.None);
        if (lines.Length > 1 && lines[^1].Length == 0)
        {
            return lines[..^1];
        }
        return lines;
    }

    /// <summary>
    /// Finds where the tail of existing entries aligns inside a shifted 64 KiB daemon log window,
    /// returning the first index in <paramref name="incoming"/> that contains brand-new lines.
    /// </summary>
    private static int TryFindTailOverlap(List<LogEntry> existing, string[] incoming)
    {
        int anchorLen = Math.Min(3, Math.Min(existing.Count, incoming.Length));
        if (anchorLen == 0) return -1;

        string last0 = existing[^1].Raw;
        for (int i = incoming.Length - 1; i >= anchorLen - 1; i--)
        {
            if (!string.Equals(incoming[i], last0, StringComparison.Ordinal)) continue;
            bool allMatch = true;
            for (int k = 1; k < anchorLen; k++)
            {
                if (!string.Equals(incoming[i - k], existing[^(1 + k)].Raw, StringComparison.Ordinal))
                {
                    allMatch = false;
                    break;
                }
            }
            if (allMatch) return i + 1;
        }
        return -1;
    }

    private void AppendEntries(ConsoleState st, ReadOnlySpan<string> lines, bool isCurrent)
    {
        if (lines.Length == 0) return;
        int mode = LevelBox.SelectedIndex;
        string q = SearchBox.Text.Trim();

        foreach (var line in lines)
        {
            var entry = LogEntry.Parse(line);
            st.Entries.Add(entry);
            if (isCurrent && MatchesFilter(entry, mode, q))
            {
                _visibleLogs.Add(entry);
            }
        }
        TrimExcessEntries(st, removeFromVisible: isCurrent);
    }

    private void TrimExcessEntries(ConsoleState st, bool removeFromVisible)
    {
        int overflow = st.Entries.Count - MaxRetainedLines;
        if (overflow <= 0) return;

        if (removeFromVisible && _visibleLogs.Count > 0)
        {
            for (int i = 0; i < overflow && _visibleLogs.Count > 0; i++)
            {
                if (ReferenceEquals(_visibleLogs[0], st.Entries[i]))
                {
                    _visibleLogs.RemoveAt(0);
                }
            }
        }
        st.Entries.RemoveRange(0, overflow);
    }

    private void Filter_Changed(object sender, EventArgs e)
    {
        if (LogListBox == null) return;
        if (ReferenceEquals(sender, SearchBox))
        {
            _filterDebounce.Stop();
            _filterDebounce.Start();
            return;
        }
        _filterDebounce.Stop();
        RebuildFilter();
    }

    private void RebuildFilter()
    {
        _visibleLogs.Clear();
        if (_instanceId == null) return;
        var entries = GetState(_instanceId).Entries;
        int mode = LevelBox.SelectedIndex;
        string q = SearchBox.Text.Trim();
        foreach (var entry in entries)
        {
            if (MatchesFilter(entry, mode, q)) _visibleLogs.Add(entry);
        }
        if (AutoScrollCheck.IsChecked == true && _visibleLogs.Count > 0)
        {
            LogListBox.ScrollIntoView(_visibleLogs[^1]);
        }
    }

    private static bool MatchesFilter(LogEntry entry, int mode, string q)
    {
        if (mode == 1 && entry.Level < 1) return false;
        if (mode == 2 && entry.Level < 2) return false;
        return string.IsNullOrEmpty(q) || entry.Raw.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsIgnoreCase(string source, string value) =>
        source.Contains(value, StringComparison.OrdinalIgnoreCase);

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        _filterDebounce.Stop();
        if (_instanceId != null) GetState(_instanceId).Entries.Clear();
        _visibleLogs.Clear();
    }

    private Window? _window;
    private bool _composing, _open;
    private int _animation;
    private CommandCompletion.Match? _match;
    private (CommandCompletion.Match Match, string Original, int Index)? _cycle;

    private void OutsideClick(object sender, MouseButtonEventArgs e)
    {
        if (!Suggestions.IsMouseOver && !CommandBox.IsMouseOver) Dismiss();
    }

    private void Reveal(bool visible)
    {
        if (_open == visible) return;
        _open = visible;
        int generation = ++_animation;
        double alpha = Suggestions.Visibility == Visibility.Visible ? Suggestions.Opacity : 0;
        double offset = Suggestions.Visibility == Visibility.Visible ? DropOffset.Y : 4;
        Suggestions.Visibility = Visibility.Visible;
        Suggestions.IsHitTestVisible = visible;
        Suggestions.BeginAnimation(OpacityProperty,null);
        DropOffset.BeginAnimation(TranslateTransform.YProperty,null);
        Suggestions.Opacity = visible ? 1 : 0;
        DropOffset.Y = visible ? 0 : 4;
        if (!UiMotion.AnimationsEnabled || !IsVisible)
        {
            if (!visible) Suggestions.Visibility = Visibility.Collapsed;
            return;
        }
        DoubleAnimation Tween(double from,double to) => new(from,to,TimeSpan.FromMilliseconds(visible ? 120 : 100))
        {
            FillBehavior = FillBehavior.Stop,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var fade = Tween(alpha,Suggestions.Opacity);
        if (!visible) fade.Completed += (_,_) =>
        {
            if (generation == _animation) Suggestions.Visibility = Visibility.Collapsed;
        };
        Suggestions.BeginAnimation(OpacityProperty,fade);
        DropOffset.BeginAnimation(TranslateTransform.YProperty,Tween(offset,DropOffset.Y));
    }

    private void Dismiss()
    {
        _cycle = null;
        _match = null;
        Reveal(false);
    }

    private void RefreshChoices((CommandCompletion.Match Match, string Original, int Index)? fallback = null)
    {
        _cycle = null;
        _match = _instanceId != null && !_composing && CommandBox.IsKeyboardFocused && IsVisible && CommandBox.SelectionLength == 0
            ? GetState(_instanceId).Registry?.Suggest(CommandBox.Text,CommandBox.CaretIndex) : null;
        if (_match == null && fallback is {} cycle) { _cycle = cycle; _match = cycle.Match; }
        if (_match == null) { Reveal(false); return; }
        Choices.ItemsSource = _match.Values;
        SelectChoice(_cycle?.Index ?? 0);
        Reveal(true);
    }

    private void SelectChoice(int index)
    {
        int count = Choices.Items.Count;
        if (count == 0) return;
        Choices.SelectedIndex = (index+count)%count;
        Choices.ScrollIntoView(Choices.SelectedItem);
    }

    private void Edit(string text,int caret)
    {
        _suppressDraft = true;
        CommandBox.Text = text;
        CommandBox.CaretIndex = caret;
        GetState(_instanceId!).Draft = text;
        _suppressDraft = false;
    }

    private void Complete(int direction)
    {
        if (_match == null && _cycle == null) return;
        var match = _cycle?.Match ?? _match!;
        var original = _cycle?.Original ?? CommandBox.Text;
        int index = Choices.SelectedIndex + (_cycle != null ? direction : 0);
        index = (index+match.Values.Length)%match.Values.Length;
        var value = match.Values[index];
        var suffix = original[match.End..];
        string insert = original[..match.Start] + value;
        if (suffix.Length == 0) insert += " ";
        Edit(insert+suffix,insert.Length);
        CommandBox.Focus();
        RefreshChoices(direction != 0 && match.Values.Length > 1 ? (match,original,index) : null);
    }

    private void Choose(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Choices,e.OriginalSource as DependencyObject) is not ListBoxItem row) return;
        e.Handled = true;
        SelectChoice(Choices.ItemContainerGenerator.IndexFromContainer(row));
        Complete(0);
    }

    private void CommandBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (_instanceId == null || _composing || e.Key == Key.ImeProcessed) return;
        if (e.Key == Key.Enter) { e.Handled = true; SubmitCommand(); return; }
        if (_match != null)
        {
            if (e.Key == Key.Escape) { e.Handled = true; Dismiss(); return; }
            if (e.Key == Key.Tab)
            {
                e.Handled = true;
                Complete(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1);
                return;
            }
            if (e.Key is Key.Up or Key.Down)
            {
                e.Handled = true;
                SelectChoice(Choices.SelectedIndex + (e.Key == Key.Up ? -1 : 1));
                return;
            }
        }
        var st = GetState(_instanceId);
        if (e.Key is not (Key.Up or Key.Down) || st.History.Count == 0) return;
        e.Handled = true;
        if (st.HistoryIndex == st.History.Count) st.SavedDraft = CommandBox.Text;
        st.HistoryIndex = Math.Clamp(st.HistoryIndex + (e.Key == Key.Up ? -1 : 1),0,st.History.Count);
        string text = st.HistoryIndex == st.History.Count ? st.SavedDraft : st.History[st.HistoryIndex];
        Edit(text,text.Length);
    }

    private void Announcement_Click(object sender,RoutedEventArgs e)
    {
        if (_instanceId==null || _composing) return;
        if (CommandBox.Text.Length==0) Edit("/say ",5);
        CommandBox.Focus();
    }

    private void Send_Click(object sender, RoutedEventArgs e) => SubmitCommand();

    private async void SubmitCommand()
    {
        if (_composing || _instanceId == null || !SendButton.IsEnabled) return;
        var cmd = CommandCompletion.Normalize(CommandBox.Text);
        if (cmd == null) return;
        Dismiss();
        var st = GetState(_instanceId);
        if (st.Sending) return;
        var id = _instanceId;
        var original = CommandBox.Text;
        st.Sending = true;
        SendButton.IsEnabled = false;
        try
        {
            if (!await _sendCommand(id, cmd)) return;
            st.History.Add(original);
            st.HistoryIndex = st.History.Count;
            if (st.Draft != original) return;
            st.SavedDraft = st.Draft = "";
            if (_instanceId == id) Edit("",0);
        }
        finally
        {
            st.Sending = false;
            if (_instanceId == id) SendButton.IsEnabled = _running;
        }
    }
}