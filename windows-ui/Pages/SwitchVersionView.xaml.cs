using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Msl.Desktop.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Services;

namespace Msl.Desktop.Pages;

public partial class SwitchVersionView : UserControl
{
    private enum VersionCategory { Release, Snapshot, Old, AprilFools }
    private sealed record CatalogEntry(string Id, VersionCategory Category, string DateText);

    private readonly IRpcClient _rpc;
    private readonly Action<string, bool> _notify;
    private readonly Action _onTaskSubmitted;
    private readonly Grid? _overlayHost;

    private InstanceItem? _current;
    private long _catalogSeq;
    private bool _catalogReady;
    private List<CatalogEntry> _releases = [];
    private List<CatalogEntry> _snapshots = [];
    private List<CatalogEntry> _olds = [];
    private List<CatalogEntry> _aprilFools = [];
    private bool _snapshotPopulated;
    private bool _oldPopulated;
    private bool _aprilPopulated;

    private CatalogEntry? _targetMc;
    private string _targetProvider = "vanilla";
    private string? _targetSpec;
    private bool _targetReady;
    private long _coreCheckSeq;
    private UiMotion.TransitionHandle? _stepTransition;

    private readonly Dictionary<string, List<string>> _providerCache = new();
    private readonly Dictionary<string, (Border Card, TextBlock StatusText, TextBlock ArrowText, string? Spec, bool Supported)> _coreCards = new();
    private static readonly string[] CoreOrder = ["vanilla", "paper", "fabric", "forge", "neoforge"];
    private static readonly HashSet<string> KnownAprilFoolsIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "24w14potato", "23w13a_or_b", "22w13oneblockatatime", "20w14infinite",
        "3D Shareware v1.34", "1.RV-Pre1", "15w14a", "25w14craftmine"
    };

    public SwitchVersionView(IRpcClient rpc, Action<string, bool> notify, Action onTaskSubmitted, Grid? overlayHost)
    {
        InitializeComponent();
        _rpc = rpc;
        _notify = notify;
        _onTaskSubmitted = onTaskSubmitted;
        _overlayHost = overlayHost;
        BuildCoreCards();
    }

    public IReadOnlyList<FrameworkElement> GetAnimationModules() => [CurrentCard, BodyGroup];

    public void BindInstance(InstanceItem? item, bool forceSwitch)
    {
        bool switched = forceSwitch || _current?.Id != item?.Id;
        _current = item;

        if (item == null)
        {
            CurrentCoreIconHost.Content = null;
            CurrentTitleText.Text = "未绑定服务器实例";
            CurrentHintText.Text = "请先从左侧选择要更换版本的服务器。";
            _targetMc = null;
            _targetReady = false;
            UpdateApplyButton();
            return;
        }

        CurrentCoreIconHost.Content = StatusBadgeHelper.CreateCoreIcon(item.Provider, 34, 17);
        CurrentTitleText.Text = $"{item.Name} · 当前：{item.ProviderLabel} {item.Version}";
        CurrentHintText.Text = item.IsActive
            ? "服务器正在运行中。请先点击右上角「停止」安全停服后再更换版本。"
            : "选择目标版本与服务端核心后点击更换；世界存档、server.properties 与模组/插件目录将保留。";

        if (switched)
        {
            _coreCheckSeq++;
            _targetMc = null;
            _targetReady = false;
            Step2CoreView.Visibility = Visibility.Collapsed;
            Step1VersionsView.Visibility = Visibility.Visible;
            UiMotion.ResetModules([Step1VersionsView, Step2CoreView]);
            if (!_catalogReady) _ = LoadCatalogAsync();
        }
        UpdateApplyButton();
    }

    private void Reload_Click(object sender, RoutedEventArgs e)
    {
        _providerCache.Clear();
        _ = LoadCatalogAsync();
    }

    private async Task LoadCatalogAsync()
    {
        long seq = ++_catalogSeq;
        _catalogReady = false;
        _releases = [];
        _snapshots = [];
        _olds = [];
        _aprilFools = [];
        _snapshotPopulated = false;
        _oldPopulated = false;
        _aprilPopulated = false;
        CatalogStatusText.Text = "正在读取版本目录…";

        try
        {
            JsonNode? res;
            try { res = await _rpc.CallAsync(["vanilla-catalog"]); }
            catch { res = await _rpc.CallAsync(["versions", "vanilla"]); }
            if (seq != _catalogSeq) return;

            if (res is JsonArray arr)
            {
                foreach (var n in arr)
                {
                    if (n == null) continue;
                    string id = n is JsonObject o ? o["id"]?.GetValue<string>() ?? "" : n.GetValue<string>();
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    string type = n is JsonObject o2 ? o2["type"]?.GetValue<string>() ?? "release" : "release";
                    string rawTime = n is JsonObject o3 ? o3["releaseTime"]?.GetValue<string>() ?? "" : "";
                    var cat = ClassifyVersion(id, type, rawTime);
                    var entry = new CatalogEntry(id, cat, FormatTime(rawTime));
                    switch (cat)
                    {
                        case VersionCategory.Release: _releases.Add(entry); break;
                        case VersionCategory.AprilFools: _aprilFools.Add(entry); break;
                        case VersionCategory.Snapshot: _snapshots.Add(entry); break;
                        case VersionCategory.Old: _olds.Add(entry); break;
                    }
                }
            }
            _catalogReady = true;
            ApplyFilter();
            CatalogStatusText.Text = $"共 {_releases.Count + _snapshots.Count + _olds.Count + _aprilFools.Count} 个可用版本";
        }
        catch (Exception ex)
        {
            if (seq != _catalogSeq) return;
            CatalogStatusText.Text = "拉取失败：" + ex.Message;
        }
    }

    private static VersionCategory ClassifyVersion(string id, string type, string rawTime)
    {
        if (type is "old_beta" or "old_alpha") return VersionCategory.Old;
        if (type == "release") return VersionCategory.Release;
        if (KnownAprilFoolsIds.Contains(id)) return VersionCategory.AprilFools;
        if (DateTimeOffset.TryParse(rawTime, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt)
            && dt.UtcDateTime.Month == 4 && dt.UtcDateTime.Day == 1)
            return VersionCategory.AprilFools;
        return VersionCategory.Snapshot;
    }

    private static string FormatTime(string rawTime)
    {
        if (string.IsNullOrWhiteSpace(rawTime)) return "官方原版";
        return DateTimeOffset.TryParse(rawTime, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt)
            ? dt.ToLocalTime().ToString("yyyy/MM/dd HH:mm")
            : rawTime;
    }

    private void Filter_Changed(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void ApplyFilter()
    {
        if (!_catalogReady) return;
        string q = VersionFilterBox.Text.Trim();
        bool filtering = !string.IsNullOrEmpty(q);
        List<CatalogEntry> FilterList(List<CatalogEntry> src) =>
            filtering ? src.Where(v => v.Id.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList() : src;

        var rel = FilterList(_releases);
        var snap = FilterList(_snapshots);
        var old = FilterList(_olds);
        var april = FilterList(_aprilFools);

        PopulateHost(ReleaseListHost, rel);
        if (filtering)
        {
            _snapshotPopulated = _oldPopulated = _aprilPopulated = true;
            PopulateHost(SnapshotListHost, snap);
            PopulateHost(OldListHost, old);
            PopulateHost(AprilFoolsListHost, april);
            ExpRelease.IsExpanded = rel.Count > 0;
            ExpSnapshot.IsExpanded = snap.Count > 0;
            ExpOld.IsExpanded = old.Count > 0;
            ExpAprilFools.IsExpanded = april.Count > 0;
        }
        else
        {
            if (_snapshotPopulated) PopulateHost(SnapshotListHost, snap); else SnapshotListHost.Children.Clear();
            if (_oldPopulated) PopulateHost(OldListHost, old); else OldListHost.Children.Clear();
            if (_aprilPopulated) PopulateHost(AprilFoolsListHost, april); else AprilFoolsListHost.Children.Clear();
        }
    }

    private void CategoryExpander_Expanded(object sender, RoutedEventArgs e)
    {
        if (!_catalogReady) return;
        string q = VersionFilterBox.Text.Trim();
        List<CatalogEntry> FilterList(List<CatalogEntry> src) =>
            string.IsNullOrEmpty(q) ? src : src.Where(v => v.Id.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        if (sender == ExpSnapshot && !_snapshotPopulated) { _snapshotPopulated = true; PopulateHost(SnapshotListHost, FilterList(_snapshots)); }
        else if (sender == ExpOld && !_oldPopulated) { _oldPopulated = true; PopulateHost(OldListHost, FilterList(_olds)); }
        else if (sender == ExpAprilFools && !_aprilPopulated) { _aprilPopulated = true; PopulateHost(AprilFoolsListHost, FilterList(_aprilFools)); }
    }

    private void PopulateHost(StackPanel host, IReadOnlyList<CatalogEntry> entries)
    {
        host.Children.Clear();
        if (entries.Count == 0)
        {
            host.Children.Add(new TextBlock { Text = "暂无匹配版本", Style = (Style)FindResource("MutedText"), Margin = new Thickness(8, 6, 8, 6) });
            return;
        }
        foreach (var entry in entries) host.Children.Add(BuildVersionRow(entry));
    }

    private Border BuildVersionRow(CatalogEntry entry)
    {
        var row = new Border
        {
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 0, 2),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand
        };
        row.MouseEnter += (_, _) => row.SetResourceReference(Border.BackgroundProperty, "Msl.SecondaryBtnHoverBg");
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        row.MouseLeftButtonUp += (_, _) => EnterCoreStep(entry);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var (bgHex, innerHex) = entry.Category switch
        {
            VersionCategory.Release => ("#22C55E", "#16A34A"),
            VersionCategory.AprilFools => ("#8B5CF6", "#7C3AED"),
            VersionCategory.Old => ("#64748B", "#475569"),
            _ => ("#F59E0B", "#D97706")
        };
        var icon = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 12, 0),
            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bgHex)),
            Child = new Path
            {
                Width = 13, Height = 13,
                Data = Geometry.Parse("M2,5 L7,2 L12,5 L12,11 L7,14 L2,11 Z"),
                Stroke = Brushes.White, StrokeThickness = 1.3,
                Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(innerHex)),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
        Grid.SetColumn(icon, 0);
        grid.Children.Add(icon);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock { Text = entry.Id, FontSize = 13.5, FontWeight = FontWeights.SemiBold });
        textStack.Children.Add(new TextBlock { Text = entry.DateText, FontSize = 11.5, Style = (Style)FindResource("MutedText"), Margin = new Thickness(0, 1, 0, 0) });
        Grid.SetColumn(textStack, 1);
        grid.Children.Add(textStack);

        row.Child = grid;
        return row;
    }

    private void EnterCoreStep(CatalogEntry entry)
    {
        _targetMc = entry;
        TargetVersionText.Text = $"目标版本：{entry.Id}";
        _targetProvider = "vanilla";
        _targetSpec = entry.Id;
        _targetReady = true;
        TargetIconHost.Content = StatusBadgeHelper.CreateCoreIcon("vanilla", 28, 14);
        UpdateCoreCardSelectionVisuals();
        UpdateApplyButton();

        _stepTransition?.Cancel();
        _stepTransition = UiMotion.PlayHorizontalSlideTransition(Step1VersionsView, Step2CoreView, forward: true);
        _ = CheckCoresAsync(entry.Id);
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        _coreCheckSeq++;
        _stepTransition?.Cancel();
        _stepTransition = UiMotion.PlayHorizontalSlideTransition(Step2CoreView, Step1VersionsView, forward: false);
    }

    private void BuildCoreCards()
    {
        CoreCardsPanel.Children.Clear();
        _coreCards.Clear();
        foreach (var core in CoreOrder)
        {
            string title = core switch
            {
                "paper" => "Paper 插件服",
                "fabric" => "Fabric 模组服",
                "forge" => "Forge 模组服",
                "neoforge" => "NeoForge 模组服",
                _ => "Vanilla 原版"
            };
            var card = new Border
            {
                Style = (Style)FindResource("MslCard"),
                Padding = new Thickness(16, 11, 16, 11),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var nameBlock = new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(nameBlock, 0);
            grid.Children.Add(nameBlock);

            var statusBlock = new TextBlock { Text = core == "vanilla" ? "默认原版 · 已选择" : "正在查询…", Style = (Style)FindResource("MutedText"), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(statusBlock, 1);
            grid.Children.Add(statusBlock);

            var arrowBlock = new TextBlock { Text = core == "vanilla" ? "✓" : ">", Style = (Style)FindResource("MutedText"), FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(arrowBlock, 2);
            grid.Children.Add(arrowBlock);

            card.Child = grid;
            card.MouseLeftButtonUp += (_, _) => SelectCore(core);
            _coreCards[core] = (card, statusBlock, arrowBlock, core == "vanilla" ? "" : null, core == "vanilla");
            CoreCardsPanel.Children.Add(card);
        }
    }

    private async Task CheckCoresAsync(string mcVersion)
    {
        long seq = ++_coreCheckSeq;
        foreach (var core in CoreOrder.Skip(1))
        {
            var cur = _coreCards[core];
            _coreCards[core] = (cur.Card, cur.StatusText, cur.ArrowText, null, false);
            cur.StatusText.Text = "正在查询…";
            cur.ArrowText.Text = "";
            cur.Card.Opacity = 0.75;
        }
        UpdateCoreCardSelectionVisuals();

        await Task.WhenAll(CoreOrder.Skip(1).Select(async core =>
        {
            try
            {
                if (!_providerCache.TryGetValue(core, out var versions))
                {
                    var res = await _rpc.CallAsync(["versions", core]);
                    versions = [];
                    if (res is JsonArray arr)
                    {
                        foreach (var n in arr) if (n != null) versions.Add(n.GetValue<string>());
                    }
                    _providerCache[core] = versions;
                }
                if (seq != _coreCheckSeq || _targetMc?.Id != mcVersion) return;

                string? spec = core switch
                {
                    "paper" or "fabric" => versions.FirstOrDefault(v => string.Equals(v, mcVersion, StringComparison.OrdinalIgnoreCase)),
                    "forge" => versions.FirstOrDefault(v => v.StartsWith(mcVersion + "-", StringComparison.OrdinalIgnoreCase)),
                    "neoforge" => MatchNeoForge(mcVersion, versions),
                    _ => mcVersion
                };
                bool supported = spec != null;
                var cur = _coreCards[core];
                _coreCards[core] = (cur.Card, cur.StatusText, cur.ArrowText, spec, supported);
                cur.Card.Opacity = supported ? 1.0 : 0.55;
                cur.Card.Cursor = supported ? Cursors.Hand : Cursors.Arrow;
                cur.StatusText.Text = supported ? (_targetProvider == core ? $"已选择 ({spec})" : $"可以添加 ({spec})") : "无";
                cur.ArrowText.Text = supported ? (_targetProvider == core ? "✓" : ">") : "";
            }
            catch
            {
                if (seq != _coreCheckSeq || _targetMc?.Id != mcVersion) return;
                var cur = _coreCards[core];
                _coreCards[core] = (cur.Card, cur.StatusText, cur.ArrowText, null, false);
                cur.Card.Opacity = 0.55;
                cur.StatusText.Text = "查询失败";
                cur.ArrowText.Text = "";
            }
        }));
    }

    private static string? MatchNeoForge(string mcVersion, IReadOnlyList<string> versions)
    {
        var parts = mcVersion.Split('.');
        if (parts.Length < 2 || parts[0] != "1") return null;
        string prefix = $"{parts[1]}.{(parts.Length >= 3 ? parts[2] : "0")}.";
        return versions.FirstOrDefault(v => v.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private void SelectCore(string core)
    {
        if (_targetMc == null) return;
        if (core == "vanilla")
        {
            _targetProvider = "vanilla";
            _targetSpec = _targetMc.Id;
            _targetReady = true;
        }
        else if (_coreCards.TryGetValue(core, out var info) && info.Supported && !string.IsNullOrWhiteSpace(info.Spec))
        {
            if (_targetProvider == core) { _targetProvider = "vanilla"; _targetSpec = _targetMc.Id; }
            else { _targetProvider = core; _targetSpec = info.Spec; }
            _targetReady = true;
        }
        else return;

        TargetIconHost.Content = StatusBadgeHelper.CreateCoreIcon(_targetProvider, 28, 14);
        UpdateCoreCardSelectionVisuals();
        UpdateApplyButton();
    }

    private void UpdateCoreCardSelectionVisuals()
    {
        foreach (var core in CoreOrder)
        {
            if (!_coreCards.TryGetValue(core, out var info)) continue;
            bool selected = _targetProvider == core;
            info.Card.SetResourceReference(Border.BackgroundProperty, selected ? "Msl.SelectedBg" : "Msl.CardBg");
            info.Card.SetResourceReference(Border.BorderBrushProperty, selected ? "Msl.BrandMain" : "Msl.BorderSubtle");
            if (core == "vanilla")
            {
                info.StatusText.Text = selected ? "默认原版 · 已选择" : "点击切回原版";
                info.ArrowText.Text = selected ? "✓" : "";
            }
            else if (info.Supported && info.Spec != null)
            {
                info.StatusText.Text = selected ? $"已选择 ({info.Spec})" : $"可以添加 ({info.Spec})";
                info.ArrowText.Text = selected ? "✓" : ">";
            }
        }
    }

    private void UpdateApplyButton()
    {
        if (ApplyVersionBtn == null) return;
        ApplyVersionBtn.IsEnabled = _current != null && !_current.IsActive && _targetMc != null && _targetReady && !string.IsNullOrWhiteSpace(_targetSpec);
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || _current.IsActive || _targetMc == null || !_targetReady || string.IsNullOrWhiteSpace(_targetSpec))
        {
            _notify("请先停止服务器并选择有效的目标版本与核心", true);
            return;
        }

        string targetId = _current.Id;
        string instName = _current.Name;
        string provider = _targetProvider;
        string spec = _targetSpec;
        string java = string.IsNullOrWhiteSpace(JavaBox.Text) ? "auto" : JavaBox.Text.Trim();

        async Task SubmitSwitchAsync()
        {
            if (_current?.Id != targetId || _current.IsActive)
            {
                _notify("当前实例状态或目标已变化，已取消更换版本", true);
                return;
            }
            try
            {
                var res = await _rpc.CallAsync(["switch-version-async", targetId, provider, spec, java]);
                _notify("已加入版本更换队列：" + (res?["title"]?.GetValue<string>() ?? spec), false);
                _onTaskSubmitted();
            }
            catch (Exception ex)
            {
                _notify("提交更换版本失败：" + ex.Message, true);
            }
        }

        if (_overlayHost != null)
        {
            OverlayHelper.ShowConfirm(
                _overlayHost,
                "确认更换版本？",
                $"将为实例「{instName}」更换服务端核心为：\n{provider} {spec}\n\n世界存档、配置文件、模组和插件目录将保留（核心 JAR 与加载器库文件将替换）。",
                "开始更换版本",
                isDanger: false,
                onConfirm: () => _ = SubmitSwitchAsync());
        }
        else
        {
            _ = SubmitSwitchAsync();
        }
    }
}
