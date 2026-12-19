using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Msl.Desktop.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Services;

namespace Msl.Desktop.Pages;

public partial class InstancesPage : UserControl
{
    public enum LoadState
    {
        Loading,
        Error,
        Empty,
        Loaded
    }

    private readonly Action<InstanceItem> _openWorkspace;
    private readonly Action<int> _openWizard;
    private readonly Action<string, string> _runInstanceAction;
    private readonly Action<InstanceItem> _acceptEula;
    private readonly Func<Task> _refresh;

    private LoadState _state = LoadState.Loading;
    private string? _lastError;
    private IReadOnlyList<InstanceItem> _lastItems = [];
    private double _savedScrollOffset;
    private string? _lastFocusedInstanceId;
    private readonly Dictionary<string, Button> _cardButtons = new();

    public LoadState CurrentState => _state;

    public InstancesPage(
        Action<InstanceItem> openWorkspace,
        Action<int> openWizard,
        Action<string, string> runInstanceAction,
        Action<InstanceItem> acceptEula,
        Func<Task> refresh)
    {
        InitializeComponent();
        _openWorkspace = openWorkspace;
        _openWizard = openWizard;
        _runInstanceAction = runInstanceAction;
        _acceptEula = acceptEula;
        _refresh = refresh;

        ShowLoadingState();
    }

    public IReadOnlyList<FrameworkElement> GetAnimationModules()
    {
        var list = new List<FrameworkElement> { HeroGroup };
        foreach (var child in BodyGroup.Children.OfType<FrameworkElement>())
        {
            list.Add(child);
        }
        return list;
    }

    public FrameworkElement AnimationViewport => Scroller;

    public void SaveScrollAndFocus()
    {
        _savedScrollOffset = Scroller.VerticalOffset;
    }

    public void RestoreScrollImmediate()
    {
        Scroller.ScrollToVerticalOffset(_savedScrollOffset);
    }

    public void RestoreScrollAndFocus()
    {
        Scroller.ScrollToVerticalOffset(_savedScrollOffset);
        Dispatcher.BeginInvoke(() =>
        {
            Scroller.ScrollToVerticalOffset(_savedScrollOffset);
            if (_lastFocusedInstanceId != null && _cardButtons.TryGetValue(_lastFocusedInstanceId, out var btn))
            {
                btn.Focus();
            }
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    public void ShowLoadingState()
    {
        _state = LoadState.Loading;
        HeroGroup.Visibility = Visibility.Visible;
        SummaryText.Text = "正在读取本地服务器实例…";
        BodyGroup.Children.Clear();
        _cardButtons.Clear();
        var card = new Border { Style = (Style)FindResource("MslCard") };
        card.Child = new TextBlock
        {
            Text = "正在连接本地后台守护进程并加载实例列表…",
            Style = (Style)FindResource("MutedText")
        };
        BodyGroup.Children.Add(card);
    }

    public void ShowConnectionError(string errorMessage)
    {
        if (_state == LoadState.Error && _lastError == errorMessage) return;
        _state = LoadState.Error;
        _lastError = errorMessage;
        HeroGroup.Visibility = Visibility.Visible;
        SummaryText.Text = "连接本地后台失败 · 请重试连接";
        BodyGroup.Children.Clear();
        _cardButtons.Clear();

        var card = new Border { Style = (Style)FindResource("MslCard") };
        var sp = new StackPanel();
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        header.Children.Add(StatusBadgeHelper.CreateBadge("连接失败", "\uEA39", "Msl.ErrorBg", "Msl.ErrorFg"));
        sp.Children.Add(header);

        var msg = new TextBlock
        {
            Text = errorMessage,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12)
        };
        msg.SetResourceReference(TextBlock.ForegroundProperty, "Msl.ErrorFg");
        sp.Children.Add(msg);

        var retryBtn = new Button
        {
            Content = "重试连接",
            Style = (Style)FindResource("PrimaryButton"),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        retryBtn.Click += async (_, _) =>
        {
            ShowLoadingState();
            await _refresh();
        };
        sp.Children.Add(retryBtn);
        card.Child = sp;
        BodyGroup.Children.Add(card);
    }

    public void UpdateInstances(IReadOnlyList<InstanceItem> items)
    {
        var nextState = items.Count == 0 ? LoadState.Empty : LoadState.Loaded;
        if (_state == nextState && items.SequenceEqual(_lastItems)) return;

        _state = nextState;
        _lastError = null;
        _lastItems = items.ToList();

        int running = items.Count(i => i.State == "RUNNING");
        SummaryText.Text = items.Count == 0
            ? "还没有创建服务器实例"
            : $"共 {items.Count} 个实例 · {running} 个运行中";

        BodyGroup.Children.Clear();
        _cardButtons.Clear();

        if (items.Count == 0)
        {
            HeroGroup.Visibility = Visibility.Visible;
            BodyGroup.Children.Add(BuildEmptyCard());
            return;
        }

        // Instance cards are hosted in the expanded left sidebar; keep the right canvas clean whitespace.
        HeroGroup.Visibility = Visibility.Collapsed;
    }

    private Border BuildEmptyCard()
    {
        var card = new Border { Style = (Style)FindResource("MslCard") };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = "准备好开服了吗？", Style = (Style)FindResource("SectionTitle"), Margin = new Thickness(0, 0, 0, 8) });
        var desc = new TextBlock
        {
            Text = "MSL 会自动从官方源下载匹配的 Java（8 / 17 / 21）与服务端核心（Vanilla、Fabric、Paper、Forge、NeoForge），并由独立 Supervisor 保护世界存档安全。",
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)FindResource("MutedText"),
            Margin = new Thickness(0, 0, 0, 14)
        };
        var btn = new Button { Content = "立即新建服务器", Style = (Style)FindResource("PrimaryButton"), HorizontalAlignment = HorizontalAlignment.Left };
        btn.Click += (_, _) => _openWizard(0);
        sp.Children.Add(desc);
        sp.Children.Add(btn);
        card.Child = sp;
        return card;
    }

    private sealed class InstanceRowHandle
    {
        public InstanceItem Item = null!;
        public ContentControl IconHost = null!;
        public string IconSignature = "";
        public System.Windows.Shapes.Ellipse StatusDot = null!;
        public TextBlock NameBlock = null!;
        public TextBlock MetaBlock = null!;
        public StackPanel ActionPanel = null!;
        public string ActionKind = "";
        public Button OpenBtn = null!;
    }

    public static string ResolveStatusDotKey(string? state) => state switch
    {
        "RUNNING" => "Msl.StatusRunningDot",
        "STARTING" or "STOPPING" or "RESTARTING" => "Msl.StatusBusyDot",
        _ => "Msl.StatusStoppedDot"
    };

    private static string BuildInstanceTooltip(InstanceItem item)
    {
        var st = StatusBadgeHelper.DescribeState(item.State);
        string playersPart = string.IsNullOrWhiteSpace(item.PlayersText) ? "" : $" · 在线 {item.PlayersText}";
        string eulaPart = item.EulaAccepted ? "" : " · 待接受 EULA";
        return $"{item.Name} · {item.ProviderLabel} {item.Version} · {st.Text}{eulaPart} · Java {item.JavaMajor} · {item.MemoryMiB} MiB · 地址 {item.DisplayAddress}{playersPart}";
    }

    public string? GetRowInstanceId(UIElement el) => (el as FrameworkElement)?.Tag is InstanceRowHandle h ? h.Item.Id : null;

    public bool TryUpdateInstanceRow(UIElement el, InstanceItem item)
    {
        if (el is not Border row || row.Tag is not InstanceRowHandle h || h.Item.Id != item.Id) return false;
        h.Item = item;
        h.NameBlock.Text = item.Name;
        h.MetaBlock.Text = $"{item.ProviderLabel} {item.Version}";
        h.StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, ResolveStatusDotKey(item.State));
        string tip = BuildInstanceTooltip(item);
        h.OpenBtn.ToolTip = tip;
        System.Windows.Automation.AutomationProperties.SetName(h.OpenBtn, tip);

        string nextIconSig = $"{item.Provider}|{item.Version}";
        if (h.IconSignature != nextIconSig)
        {
            h.IconSignature = nextIconSig;
            h.IconHost.Content = StatusBadgeHelper.CreateVersionBlockIconForInstance(item.Version, item.Provider, 36);
        }

        bool isSelected = _lastFocusedInstanceId == item.Id;
        SurfaceMotion.Card(row, isSelected);

        string nextKind = ResolveActionKind(item);
        if (h.ActionKind != nextKind)
        {
            h.ActionKind = nextKind;
            PopulateRowActions(h.ActionPanel, item);
        }
        return true;
    }

    private static string ResolveActionKind(InstanceItem item)
    {
        if (!item.EulaAccepted) return "eula";
        if (item.State == "STARTING") return "starting";
        if (item.State == "STOPPING") return "stopping";
        if (item.IsActive) return "stop";
        if (item.State == "DEGRADED") return "recover";
        return "start";
    }

    private Border RowBadge(string text, string? glyph, string bg, string fg, int column)
    {
        var badge = StatusBadgeHelper.CreateBadge(text, glyph, bg, fg);
        Grid.SetColumn(badge, column);
        badge.Padding = new Thickness(3, 1, 3, 1);
        badge.ToolTip = text;
        if (badge.Child is StackPanel content)
            foreach (UIElement element in content.Children)
                if (element is TextBlock label)
                {
                    label.FontSize = (double)FindResource("ListStatusSize");
                    if (column == 2)
                    {
                        label.MaxWidth = 94;
                        label.TextTrimming = TextTrimming.CharacterEllipsis;
                    }
                }
        return badge;
    }

    private void PopulateRowActions(StackPanel actionPanel, InstanceItem item)
    {
        actionPanel.Children.Clear();
        if (!item.EulaAccepted)
        {
            var eulaBtn = new Button { Content = "EULA" };
            eulaBtn.Click += (_, e) => { e.Handled = true; _acceptEula(item); };
            actionPanel.Children.Add(eulaBtn);
        }
        else if (item.State == "STARTING")
        {
            actionPanel.Children.Add(new Button { Content = "启动中", IsEnabled = false });
        }
        else if (item.State == "STOPPING")
        {
            actionPanel.Children.Add(new Button { Content = "停止中", IsEnabled = false });
        }
        else if (item.IsActive)
        {
            var stopBtn = new Button { Content = "停止" };
            stopBtn.Click += (_, e) => { e.Handled = true; _runInstanceAction(item.Id, "stop"); };
            actionPanel.Children.Add(stopBtn);
        }
        else if (item.State == "DEGRADED")
        {
            var recBtn = new Button { Content = "恢复" };
            recBtn.Click += (_, e) => { e.Handled = true; _runInstanceAction(item.Id, "recover"); };
            actionPanel.Children.Add(recBtn);
        }
        else
        {
            var startBtn = new Button { Content = "启动" };
            startBtn.Click += (_, e) => { e.Handled = true; _runInstanceAction(item.Id, "start"); };
            actionPanel.Children.Add(startBtn);
        }
        foreach (Button action in actionPanel.Children)
        {
            action.Style = (Style)FindResource("ListAction");
            action.MinWidth = 56;
            action.Height = 28;
            action.FontSize = 13;
            action.Padding = new Thickness(9, 0, 9, 0);
            action.Resources["Msl.ControlCornerRadius"] = new CornerRadius(3);
        }
    }

    public UIElement BuildInstanceRow(InstanceItem item)
    {
        bool isSelected = _lastFocusedInstanceId == item.Id;
        var row = new Border
        {
            Style = (Style)FindResource("ListDetailed"),
            Height = 52,
            MinHeight = 52,
            Margin = new Thickness(0, 0, 0, 3),
            Padding = new Thickness(12, 0, 12, 0),
            CornerRadius = new CornerRadius(3),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
        void OpenRow()
        {
            var current = (row.Tag as InstanceRowHandle)?.Item ?? item;
            if (_lastFocusedInstanceId is { } id && id != current.Id &&
                _cardButtons.TryGetValue(id, out var previous) && previous.Parent is Grid { Parent: Border oldRow })
                SurfaceMotion.Card(oldRow, false);
            _lastFocusedInstanceId = current.Id;
            SurfaceMotion.Card(row, true);
            _openWorkspace(current);
        }
        row.MouseLeftButtonUp += (_, _) => OpenRow();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var openBtn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Cursor = Cursors.Hand
        };
        openBtn.SetResourceReference(Control.FocusVisualStyleProperty, "MslFocusVisual");
        var cleanTpl = new ControlTemplate(typeof(Button));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        cleanTpl.VisualTree = cp;
        openBtn.Template = cleanTpl;

        openBtn.Click += (_, _) => OpenRow();
        _cardButtons[item.Id] = openBtn;

        var infoGrid = new Grid { ClipToBounds = true, Margin = new Thickness(0,0,8,0) };
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var iconHost = new ContentControl
        {
            Width = 36,
            Height = 36,
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = StatusBadgeHelper.CreateVersionBlockIconForInstance(item.Version, item.Provider, 36)
        };
        Grid.SetColumn(iconHost, 0);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var topLine = new DockPanel { LastChildFill = true };
        var statusDot = new System.Windows.Shapes.Ellipse
        {
            Width = 8,
            Height = 8,
            StrokeThickness = 0,
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        statusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, ResolveStatusDotKey(item.State));
        DockPanel.SetDock(statusDot, Dock.Left);
        topLine.Children.Add(statusDot);

        var nameBlock = new TextBlock
        {
            Text = item.Name,
            Style = (Style)FindResource("ListTitle"),
            FontSize = 14,
            FontWeight = FontWeights.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        topLine.Children.Add(nameBlock);

        var meta = new TextBlock
        {
            Text = $"{item.ProviderLabel} {item.Version}",
            Style = (Style)FindResource("ListSubtitle"),
            FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(14, 1, 0, 0)
        };
        textStack.Children.Add(topLine);
        textStack.Children.Add(meta);
        Grid.SetColumn(textStack, 1);

        infoGrid.Children.Add(iconHost);
        infoGrid.Children.Add(textStack);
        openBtn.Content = infoGrid;
        openBtn.ToolTip = BuildInstanceTooltip(item);
        System.Windows.Automation.AutomationProperties.SetName(openBtn, (string)openBtn.ToolTip);
        Grid.SetColumn(openBtn, 0);

        var actionPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        actionPanel.MouseLeftButtonUp += (_, e) => e.Handled = true;
        actionPanel.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource == actionPanel) e.Handled = true;
        };
        PopulateRowActions(actionPanel, item);

        Grid.SetColumn(actionPanel, 1);
        grid.Children.Add(openBtn);
        grid.Children.Add(actionPanel);
        row.Child = grid;
        SurfaceMotion.Card(row, isSelected, plain: true, actions: actionPanel);
        row.Tag = new InstanceRowHandle
        {
            Item = item,
            IconHost = iconHost,
            IconSignature = $"{item.Provider}|{item.Version}",
            StatusDot = statusDot,
            NameBlock = nameBlock,
            MetaBlock = meta,
            ActionPanel = actionPanel,
            ActionKind = ResolveActionKind(item),
            OpenBtn = openBtn
        };
        return row;
    }

    private void NewOfficial_Click(object sender, RoutedEventArgs e) => _openWizard(0);
    private void ImportMrpack_Click(object sender, RoutedEventArgs e) => _openWizard(1);
    private void ImportCopy_Click(object sender, RoutedEventArgs e) => _openWizard(2);
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await _refresh();
}
