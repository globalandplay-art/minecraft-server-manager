using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Msl.Desktop.Services;
using Msl.Desktop.Models;
using System.Windows.Media.Animation;

namespace Msl.Desktop.Pages;

public partial class ConsoleView : UserControl
{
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
        public List<string> Lines { get; } = [];
    }

    private readonly Func<string, string, Task<bool>> _sendCommand;
    private readonly Dictionary<string, ConsoleState> _states = new();
    private string? _instanceId;
    private bool _suppressDraft;

    public ConsoleView(Func<string, string, Task<bool>> sendCommand)
    {
        InitializeComponent();
        _sendCommand = sendCommand;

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

    public string DumpText() => _instanceId == null ? "" : string.Join("\n", GetState(_instanceId).Lines);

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
        _composing = false;
        _instanceId = instanceId;
        LogListBox.Items.Clear();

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
            foreach (var line in added)
            {
                st.Lines.Add(line);
                if (isCurrent && MatchesFilter(line)) LogListBox.Items.Add(BuildLineItem(line));
            }
        }
        else
        {
            st.Lines.Clear();
            if (!string.IsNullOrEmpty(raw))
            {
                st.Lines.AddRange(raw.Split(["\r\n", "\n"], StringSplitOptions.None));
            }
            if (isCurrent) RebuildFilter();
        }

        if (isCurrent && AutoScrollCheck.IsChecked == true && LogListBox.Items.Count > 0)
        {
            LogListBox.ScrollIntoView(LogListBox.Items[^1]);
        }
    }

    private void Filter_Changed(object sender, EventArgs e)
    {
        if (LogListBox == null) return;
        RebuildFilter();
    }

    private void RebuildFilter()
    {
        LogListBox.Items.Clear();
        if (_instanceId == null) return;
        var lines = GetState(_instanceId).Lines;
        foreach (var line in lines)
        {
            if (MatchesFilter(line)) LogListBox.Items.Add(BuildLineItem(line));
        }
        if (AutoScrollCheck.IsChecked == true && LogListBox.Items.Count > 0)
        {
            LogListBox.ScrollIntoView(LogListBox.Items[^1]);
        }
    }

    private bool MatchesFilter(string line)
    {
        int mode = LevelBox.SelectedIndex;
        if (mode == 1 && !(ContainsIgnoreCase(line, "WARN") || ContainsIgnoreCase(line, "ERROR")
                || ContainsIgnoreCase(line, "FATAL") || ContainsIgnoreCase(line, "EXCEPTION")))
            return false;
        if (mode == 2 && !(ContainsIgnoreCase(line, "ERROR")
                || ContainsIgnoreCase(line, "FATAL") || ContainsIgnoreCase(line, "EXCEPTION")))
            return false;
        string q = SearchBox.Text.Trim();
        return string.IsNullOrEmpty(q) || line.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private static TextBlock BuildLineItem(string line)
    {
        var tb = new TextBlock
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 13,
            TextWrapping = TextWrapping.NoWrap
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "Msl.ConsoleText");

        bool isError = ContainsIgnoreCase(line, "ERROR") || ContainsIgnoreCase(line, "EXCEPTION") || ContainsIgnoreCase(line, "FATAL");
        bool isWarn = ContainsIgnoreCase(line, "WARN") || line.Contains("[MSL]");

        // Highlight leading timestamp token like "[12:34:56]" in lighter ice timestamp color
        int idx = 0;
        if (line.StartsWith('[') && line.IndexOf(']') is int close && close is > 1 and <= 20)
        {
            var tsRun = new System.Windows.Documents.Run(line[..(close + 1)]);
            tsRun.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Msl.ConsoleTimestamp");
            tb.Inlines.Add(tsRun);
            idx = close + 1;
        }

        string rest = line[idx..];
        var bodyRun = new System.Windows.Documents.Run(rest);
        if (isError)
        {
            bodyRun.FontWeight = FontWeights.Bold;
            bodyRun.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Msl.ConsoleAccent");
        }
        else if (isWarn)
        {
            bodyRun.FontWeight = FontWeights.SemiBold;
            bodyRun.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Msl.ConsoleAccent");
        }
        else
        {
            bodyRun.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Msl.ConsoleText");
        }
        tb.Inlines.Add(bodyRun);
        return tb;
    }

    private static bool ContainsIgnoreCase(string source, string value) =>
        source.Contains(value, StringComparison.OrdinalIgnoreCase);

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (_instanceId != null) GetState(_instanceId).Lines.Clear();
        LogListBox.Items.Clear();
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