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
            ? "还没有创建服务器实例 · 点击右侧按钮创建你的第一个世界"
            : $"共 {items.Count} 个实例 · {running} 个运行中 · 单击实例行进入工作台，行尾按钮可直接启停";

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
        public StackPanel TopLine = null!;
        public TextBlock NameBlock = null!;
        public Border StateBadge = null!;
        public Border CoreBadge = null!;
        public Border? EulaBadge;
        public TextBlock MetaBlock = null!;
        public StackPanel ActionPanel = null!;
        public string ActionKind = "";
    }

    public string? GetRowInstanceId(UIElement el) => (el as FrameworkElement)?.Tag is InstanceRowHandle h ? h.Item.Id : null;

    public bool TryUpdateInstanceRow(UIElement el, InstanceItem item)
    {
        if (el is not Border row || row.Tag is not InstanceRowHandle h || h.Item.Id != item.Id) return false;
        h.Item = item;
        h.NameBlock.Text = item.Name;

        string nextIconSig = $"{item.Provider}|{item.Version}";
        if (h.IconSignature != nextIconSig)
        {
            h.IconSignature = nextIconSig;
            h.IconHost.Content = StatusBadgeHelper.CreateVersionBlockIconForInstance(item.Version, item.Provider, 36);
        }

        bool isSelected = _lastFocusedInstanceId == item.Id;
        row.SetResourceReference(Border.BackgroundProperty, isSelected ? "Msl.SelectedBg" : "Msl.CardBg");
        row.SetResourceReference(Border.BorderBrushProperty, isSelected ? "Msl.TintBorder" : "Msl.BorderSubtle");

        var st = StatusBadgeHelper.DescribeState(item.State);
        var newStateBadge = StatusBadgeHelper.CreateBadge(st.Text, st.Glyph, st.BgKey, st.FgKey);
        int stateIdx = h.TopLine.Children.IndexOf(h.StateBadge);
        if (stateIdx >= 0)
        {
            h.TopLine.Children.RemoveAt(stateIdx);
            h.TopLine.Children.Insert(stateIdx, newStateBadge);
        }
        h.StateBadge = newStateBadge;

        var newCoreBadge = StatusBadgeHelper.CreateBadge(
            $"{item.ProviderLabel} {item.Version}", null, "Msl.NeutralBadgeBg", "Msl.NeutralBadgeFg");
        newCoreBadge.Margin = new Thickness(6, 0, 0, 0);
        int coreIdx = h.TopLine.Children.IndexOf(h.CoreBadge);
        if (coreIdx >= 0)
        {
            h.TopLine.Children.RemoveAt(coreIdx);
            h.TopLine.Children.Insert(coreIdx, newCoreBadge);
        }
        h.CoreBadge = newCoreBadge;

        if (!item.EulaAccepted)
        {
            if (h.EulaBadge == null)
            {
                h.EulaBadge = StatusBadgeHelper.CreateBadge("待接受 EULA", "\uE7BA", "Msl.WarningBg", "Msl.WarningFg");
                h.EulaBadge.Margin = new Thickness(6, 0, 0, 0);
                h.TopLine.Children.Add(h.EulaBadge);
            }
        }
        else if (h.EulaBadge != null)
        {
            h.TopLine.Children.Remove(h.EulaBadge);
            h.EulaBadge = null;
        }

        string playersPart = string.IsNullOrWhiteSpace(item.PlayersText) ? "" : $" · 在线 {item.PlayersText}";
        h.MetaBlock.Text = $"Java {item.JavaMajor} · {item.MemoryMiB} MiB · 地址 {item.DisplayAddress}{playersPart}";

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
        if (item.IsActive) return "stop";
        if (item.State == "DEGRADED") return "recover";
        return "start";
    }

    private void PopulateRowActions(StackPanel actionPanel, InstanceItem item)
    {
        actionPanel.Children.Clear();
        if (!item.EulaAccepted)
        {
            var eulaBtn = new Button { Content = "确认 EULA", Style = (Style)FindResource("PrimaryButton") };
            eulaBtn.Click += (_, e) => { e.Handled = true; _acceptEula(item); };
            actionPanel.Children.Add(eulaBtn);
        }
        else if (item.IsActive)
        {
            var stopBtn = new Button { Content = "停止" };
            stopBtn.Click += (_, e) => { e.Handled = true; _runInstanceAction(item.Id, "stop"); };
            actionPanel.Children.Add(stopBtn);
        }
        else if (item.State == "DEGRADED")
        {
            var recBtn = new Button { Content = "恢复中断" };
            recBtn.Click += (_, e) => { e.Handled = true; _runInstanceAction(item.Id, "recover"); };
            actionPanel.Children.Add(recBtn);
        }
        else
        {
            // Section III table: row-end Start button uses deep-blue text/outline rather than heavy solid primary fill
            var startBtn = new Button { Content = "启动" };
            startBtn.SetResourceReference(Control.ForegroundProperty, "Msl.LinkFg");
            startBtn.SetResourceReference(Control.BorderBrushProperty, "Msl.TintBorder");
            startBtn.Click += (_, e) => { e.Handled = true; _runInstanceAction(item.Id, "start"); };
            actionPanel.Children.Add(startBtn);
        }
    }

    public UIElement BuildInstanceRow(InstanceItem item)
    {
        bool isSelected = _lastFocusedInstanceId == item.Id;
        var row = new Border
        {
            Style = (Style)FindResource("MslCard"),
            Margin = new Thickness(0, 0, 0, 10),
            Padding = new Thickness(14, 12, 14, 12),
            Cursor = Cursors.Hand
        };
        if (isSelected)
        {
            row.SetResourceReference(Border.BackgroundProperty, "Msl.SelectedBg");
            row.SetResourceReference(Border.BorderBrushProperty, "Msl.TintBorder");
        }
        row.MouseEnter += (_, _) =>
        {
            string id = (row.Tag as InstanceRowHandle)?.Item.Id ?? item.Id;
            bool sel = _lastFocusedInstanceId == id;
            if (!sel) row.SetResourceReference(Border.BackgroundProperty, "Msl.InputHoverBg");
            row.SetResourceReference(Border.BorderBrushProperty, sel ? "Msl.FocusBorder" : "Msl.TintBorder");
        };
        row.MouseLeave += (_, _) =>
        {
            string id = (row.Tag as InstanceRowHandle)?.Item.Id ?? item.Id;
            bool sel = _lastFocusedInstanceId == id;
            row.SetResourceReference(Border.BackgroundProperty, sel ? "Msl.SelectedBg" : "Msl.CardBg");
            row.SetResourceReference(Border.BorderBrushProperty, sel ? "Msl.TintBorder" : "Msl.BorderSubtle");
        };
        row.MouseLeftButtonUp += (_, _) =>
        {
            var current = (row.Tag as InstanceRowHandle)?.Item ?? item;
            _lastFocusedInstanceId = current.Id;
            _openWorkspace(current);
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var openBtn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4, 2, 12, 2),
            Cursor = Cursors.Hand
        };
        openBtn.SetResourceReference(Control.FocusVisualStyleProperty, "MslFocusVisual");
        var cleanTpl = new ControlTemplate(typeof(Button));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
        cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        cleanTpl.VisualTree = cp;
        openBtn.Template = cleanTpl;

        openBtn.Click += (_, _) =>
        {
            var current = (row.Tag as InstanceRowHandle)?.Item ?? item;
            _lastFocusedInstanceId = current.Id;
            _openWorkspace(current);
        };
        _cardButtons[item.Id] = openBtn;

        var infoGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var iconHost = new ContentControl
        {
            Width = 40,
            Height = 40,
            Margin = new Thickness(0, 0, 14, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = StatusBadgeHelper.CreateVersionBlockIconForInstance(item.Version, item.Provider, 36)
        };
        Grid.SetColumn(iconHost, 0);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var topLine = new StackPanel { Orientation = Orientation.Horizontal };
        var nameBlock = new TextBlock
        {
            Text = item.Name,
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        topLine.Children.Add(nameBlock);

        var st = StatusBadgeHelper.DescribeState(item.State);
        var stateBadge = StatusBadgeHelper.CreateBadge(st.Text, st.Glyph, st.BgKey, st.FgKey);
        topLine.Children.Add(stateBadge);

        var coreBadge = StatusBadgeHelper.CreateBadge(
            $"{item.ProviderLabel} {item.Version}", null, "Msl.NeutralBadgeBg", "Msl.NeutralBadgeFg");
        coreBadge.Margin = new Thickness(6, 0, 0, 0);
        topLine.Children.Add(coreBadge);

        Border? eulaBadge = null;
        if (!item.EulaAccepted)
        {
            eulaBadge = StatusBadgeHelper.CreateBadge("待接受 EULA", "\uE7BA", "Msl.WarningBg", "Msl.WarningFg");
            eulaBadge.Margin = new Thickness(6, 0, 0, 0);
            topLine.Children.Add(eulaBadge);
        }

        string playersPart = string.IsNullOrWhiteSpace(item.PlayersText) ? "" : $" · 在线 {item.PlayersText}";
        var meta = new TextBlock
        {
            Text = $"Java {item.JavaMajor} · {item.MemoryMiB} MiB · 地址 {item.DisplayAddress}{playersPart}",
            Style = (Style)FindResource("MutedText"),
            Margin = new Thickness(0, 4, 0, 0)
        };
        textStack.Children.Add(topLine);
        textStack.Children.Add(meta);
        Grid.SetColumn(textStack, 1);

        infoGrid.Children.Add(iconHost);
        infoGrid.Children.Add(textStack);
        openBtn.Content = infoGrid;
        Grid.SetColumn(openBtn, 0);

        var actionPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        actionPanel.MouseLeftButtonUp += (_, e) => e.Handled = true;
        actionPanel.PreviewMouseLeftButtonUp += (_, e) =>
        {
            // Prevent bubbling to card row click while still allowing the inner button Click event
            if (e.OriginalSource == actionPanel) e.Handled = true;
        };
        PopulateRowActions(actionPanel, item);

        Grid.SetColumn(actionPanel, 1);
        grid.Children.Add(openBtn);
        grid.Children.Add(actionPanel);
        row.Child = grid;
        row.Tag = new InstanceRowHandle
        {
            Item = item,
            IconHost = iconHost,
            IconSignature = $"{item.Provider}|{item.Version}",
            TopLine = topLine,
            NameBlock = nameBlock,
            StateBadge = stateBadge,
            CoreBadge = coreBadge,
            EulaBadge = eulaBadge,
            MetaBlock = meta,
            ActionPanel = actionPanel,
            ActionKind = ResolveActionKind(item)
        };
        return row;
    }

    private void NewOfficial_Click(object sender, RoutedEventArgs e) => _openWizard(0);
    private void ImportMrpack_Click(object sender, RoutedEventArgs e) => _openWizard(1);
    private void ImportCopy_Click(object sender, RoutedEventArgs e) => _openWizard(2);
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await _refresh();
}
