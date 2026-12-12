using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Msl.Desktop.Services;

namespace Msl.Desktop.Pages;

public partial class ConsoleView : UserControl
{
    private sealed class ConsoleState
    {
        public string Draft { get; set; } = "";
        public List<string> History { get; } = [];
        public int HistoryIndex { get; set; }
        public string LastRaw { get; set; } = "";
        public List<string> Lines { get; } = [];
    }

    private readonly Action<string, string> _sendCommand;
    private readonly Dictionary<string, ConsoleState> _states = new();
    private string? _instanceId;
    private bool _suppressDraft;

    public ConsoleView(Action<string, string> sendCommand)
    {
        InitializeComponent();
        _sendCommand = sendCommand;

        CommandBox.TextChanged += (_, _) =>
        {
            if (!_suppressDraft && _instanceId != null)
            {
                GetState(_instanceId).Draft = CommandBox.Text;
            }
        };

        foreach (var cmd in new[] { "list", "save-all", "whitelist list", "time set day", "weather clear" })
        {
            var btn = new Button
            {
                Content = cmd,
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 6, 0),
                FontSize = 12
            };
            btn.Click += (_, _) =>
            {
                if (_instanceId != null) _sendCommand(_instanceId, cmd);
            };
            ChipsPanel.Children.Add(btn);
        }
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

    public IReadOnlyList<FrameworkElement> GetAnimationModules() => [ToolbarGroup, BodyGroup, ChipsPanel, CommandRow];

    public void BindInstance(string? instanceId)
    {
        if (_instanceId == instanceId) return;
        if (_instanceId != null)
        {
            GetState(_instanceId).Draft = CommandBox.Text;
        }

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
            FontSize = 12.5,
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

    private void CommandBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (_instanceId == null) return;
        var st = GetState(_instanceId);
        if (e.Key == Key.Enter)
        {
            SubmitCommand();
            e.Handled = true;
        }
        else if (e.Key == Key.Up && st.History.Count > 0)
        {
            st.HistoryIndex = Math.Max(0, st.HistoryIndex - 1);
            _suppressDraft = true;
            CommandBox.Text = st.History[st.HistoryIndex];
            st.Draft = CommandBox.Text;
            _suppressDraft = false;
            CommandBox.CaretIndex = CommandBox.Text.Length;
            e.Handled = true;
        }
        else if (e.Key == Key.Down && st.History.Count > 0)
        {
            st.HistoryIndex = Math.Min(st.History.Count, st.HistoryIndex + 1);
            _suppressDraft = true;
            CommandBox.Text = st.HistoryIndex < st.History.Count ? st.History[st.HistoryIndex] : "";
            st.Draft = CommandBox.Text;
            _suppressDraft = false;
            CommandBox.CaretIndex = CommandBox.Text.Length;
            e.Handled = true;
        }
    }

    private void Send_Click(object sender, RoutedEventArgs e) => SubmitCommand();

    private void SubmitCommand()
    {
        string cmd = CommandBox.Text.Trim();
        if (string.IsNullOrEmpty(cmd) || _instanceId == null) return;
        var st = GetState(_instanceId);
        st.History.Add(cmd);
        st.HistoryIndex = st.History.Count;
        st.Draft = "";
        _suppressDraft = true;
        CommandBox.Clear();
        _suppressDraft = false;
        _sendCommand(_instanceId, cmd);
    }
}
