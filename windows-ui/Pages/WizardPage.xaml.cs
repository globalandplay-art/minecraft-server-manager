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
using WinForms = System.Windows.Forms;

namespace Msl.Desktop.Pages;

public partial class WizardPage : UserControl
{
    private enum VersionCategory { Release, Snapshot, Old, AprilFools }

    private sealed record CatalogEntry(string Id, VersionCategory Category, string DateText);

    private readonly IRpcClient _rpc;
    private readonly Action<string, bool> _notify;
    private readonly Action _onSubmitted;

    private string _activeSection = "official";
    private string _requestedSection = "official";
    private bool _isExitingSection;
    private UiMotion.TransitionHandle? _sectionTransition;
    private UiMotion.TransitionHandle? _stepTransition;

    private long _catalogLoadSeq;
    private bool _catalogReady;
    private List<CatalogEntry> _releases = [];
    private List<CatalogEntry> _snapshots = [];
    private List<CatalogEntry> _olds = [];
    private List<CatalogEntry> _aprilFools = [];

    private bool _snapshotPopulated;
    private bool _oldPopulated;
    private bool _aprilPopulated;

    private CatalogEntry? _selectedMcVersion;
    private string _provider = "vanilla";
    private string? _selectedVersionSpec;
    private bool _selectedCoreReady;
    private long _coreCheckSeq;
    private bool _configuring;
    private bool _suppressNameTrack;
    private string _lastAutoName = "";
    private bool _customNameEdited;

    private long _mrpackInspectSeq;
    private string? _mrpackInspectedPath;
    private bool _mrpackReady;
    private bool _suppressMrpackNameTrack;
    private bool _suppressMrpackPathTrack;
    private string _lastMrpackAutoName = "";
    private bool _mrpackCustomNameEdited;

    private readonly Dictionary<string, List<string>> _providerCache = new();
    private readonly Dictionary<string, (Border Card, ContentControl IconHost, TextBlock StatusText, TextBlock ArrowText, string? Spec, bool Supported)> _coreCards = new();

    private static readonly Geometry CheckMarkGeometry = CreateFrozenCheckGeometry();
    private readonly Style _listStandardStyle;
    private readonly Style _listTitleStyle;
    private readonly Style _listSubtitleStyle;
    private readonly double _listStandardIconSize;
    private readonly Thickness _listIconGap;

    private static Geometry CreateFrozenCheckGeometry()
    {
        var g = Geometry.Parse("M1.5,5.5 L4.5,8.5 L10.5,2");
        g.Freeze();
        return g;
    }

    private static readonly string[] CoreOrder = ["vanilla", "paper", "fabric", "forge", "neoforge"];

    private static readonly HashSet<string> KnownAprilFoolsIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "24w14potato", "23w13a_or_b", "22w13oneblockatatime", "20w14infinite",
        "3D Shareware v1.34", "1.RV-Pre1", "15w14a", "25w14craftmine"
    };

    public WizardPage(IRpcClient rpc, Action<string, bool> notify, Action onSubmitted)
    {
        InitializeComponent();
        _listStandardStyle = (Style)FindResource("ListStandard");
        _listTitleStyle = (Style)FindResource("ListTitle");
        _listSubtitleStyle = (Style)FindResource("ListSubtitle");
        _listStandardIconSize = (double)FindResource("ListStandardIcon");
        _listIconGap = (Thickness)FindResource("ListIconGap");

        SurfaceMotion.Card(LatestReleaseBtn, false);
        _rpc = rpc;
        _notify = notify;
        _onSubmitted = onSubmitted;
        LatestBlockIconHost.Content = StatusBadgeHelper.CreateVersionBlockIcon("release", _listStandardIconSize);
        BuildCoreCards();
        UpdateMrpackSubmitState();
        _ = RefreshCatalogAsync();
    }

    private ResourcesView? _market;
    private InstanceItem[] _targets = [];
    private bool _updatingTargets;
    internal void InitializeMarket(Action submitted)
    {
        _market = new ResourcesView(_rpc, _notify, submitted);
        _market.UseMarketplace();
        MarketHost.Content = _market;
        BindTarget();
        DownloadTarget.SelectionChanged += (_, _) => { if (!_updatingTargets) BindTarget(); };
    }

    internal void UpdateTargets(IEnumerable<InstanceItem> items)
    {
        var next = items.Where(ResourcesView.SupportsDownloads).ToArray();
        if (next.Select(i => (i.Id,i.Name,i.Provider,i.Version))
            .SequenceEqual(_targets.Select(i => (i.Id,i.Name,i.Provider,i.Version)))) return;
        var id = DownloadTarget.SelectedValue as string;
        bool first = _targets.Length == 0;
        _targets = next;
        _updatingTargets = true;
        try
        {
            DownloadTarget.ItemsSource = next.Select(i => new { i.Id, Label = $"{i.Name} · {i.ProviderLabel} {i.Version}" }).ToList();
            if (first && next.Length == 1) DownloadTarget.SelectedIndex = 0;
            else DownloadTarget.SelectedValue = id;
        }
        finally { _updatingTargets = false; }
        BindTarget();
    }

    private void BindTarget()
    {
        var item = _targets.FirstOrDefault(i => i.Id == DownloadTarget.SelectedValue as string);
        _market?.BindInstance(item, true);
        DownloadTarget.IsEnabled = _targets.Length > 0;
        MarketHost.IsEnabled = item != null;
    }

    internal Task RefreshMarketAsync() => _market != null && DownloadTarget.SelectedIndex >= 0
        ? _market.SearchMarketplaceAsync() : Task.CompletedTask;

    public FrameworkElement AnimationViewport => _activeSection == "downloads" ? Downloads : Scroller;

    public IReadOnlyList<FrameworkElement> GetAnimationModules()
    {
        // Relinquish step clocks before the outer navigation takes over the same modules.
        _stepTransition?.ResetAfterSwap();
        if (_activeSection == "downloads") return [Downloads];
        var list = new List<FrameworkElement> { HeaderGroup };
        if (OfficialPanel.Visibility == Visibility.Visible)
        {
            if (Step2ConfigView.Visibility == Visibility.Visible)
            {
                list.Add(Step2TopCard);
                list.Add(CoreCardsPanel);
                list.Add(SubmitOfficialBtn);
            }
            else
            {

                if (LatestReleaseCard.Visibility == Visibility.Visible) list.Add(LatestReleaseCard);
                list.Add(ExpRelease);
                list.Add(ExpSnapshot);
                list.Add(ExpOld);
                list.Add(ExpAprilFools);
            }
        }
        else if (MrpackPanel.Visibility == Visibility.Visible)
        {
            list.Add(MrpackPanel);
        }
        else if (CopyPanel.Visibility == Visibility.Visible)
        {
            list.Add(CopyPanel);
        }
        return list;
    }

    public string DisplayedSection => _activeSection;
    public string RequestedSection => _requestedSection;

    public void SwitchSection(string key, bool animateTransition = true)
    {
        void ApplySection(string targetKey)
        {
            _activeSection = targetKey;
            Scroller.Visibility = targetKey == "downloads" ? Visibility.Collapsed : Visibility.Visible;
            Downloads.Visibility = targetKey == "downloads" ? Visibility.Visible : Visibility.Collapsed;
            OfficialPanel.Visibility = targetKey == "official" ? Visibility.Visible : Visibility.Collapsed;
            MrpackPanel.Visibility = targetKey == "mrpack" ? Visibility.Visible : Visibility.Collapsed;
            CopyPanel.Visibility = targetKey == "copy" ? Visibility.Visible : Visibility.Collapsed;

            SectionHeading.Text = targetKey switch
            {
                "mrpack" => "导入整合包",
                "copy" => "导入已有服务器",
                "downloads" => "下载资源",
                _ => "新建服务器"
            };
        }

        if (!animateTransition)
        {
            _requestedSection = key;
            _isExitingSection = false;
            _sectionTransition?.Cancel();
            _sectionTransition = null;
            ApplySection(key);
            UiMotion.ResetModules(GetAnimationModules());
            return;
        }

        if (!_isExitingSection && _activeSection == key && _requestedSection == key) return;
        if (_isExitingSection && _requestedSection == key) return;

        _requestedSection = key;

        if (_isExitingSection && _activeSection == key)
        {
            _isExitingSection = false;
            _sectionTransition?.FreezeForContinuation();
            _sectionTransition = UiMotion.PlayResumeModules(PageRoot, GetAnimationModules());
            return;
        }

        if (_isExitingSection) return;

        _sectionTransition?.FreezeForContinuation();
        _sectionTransition = null;
        _isExitingSection = true;

        var outgoing = GetAnimationModules();
        UiMotion.TransitionHandle? exitHandle = null;
        exitHandle = UiMotion.PlayExitModules(PageRoot, outgoing, AnimationViewport, () =>
        {
            _isExitingSection = false;
            ApplySection(_requestedSection);
            exitHandle?.ResetAfterSwap();
            Scroller.ScrollToVerticalOffset(0);
            PageRoot.UpdateLayout();
            _sectionTransition = UiMotion.PlayEnterModules(GetAnimationModules(), AnimationViewport, rowStaggerMs: 16.0);
        }, restoreOnComplete: false);
        _sectionTransition = exitHandle;
    }

    public enum RefreshState { Idle, Refreshing, Succeeded, Failed }
    public RefreshState CatalogState { get; private set; }
    public event Action<RefreshState>? CatalogStateChanged;
    private Task? _catalogRequest;
    private long _providerGeneration;

    public Task RefreshCatalogAsync()
    {
        Dispatcher.VerifyAccess();
        if (_catalogRequest is { IsCompleted: false }) return _catalogRequest;
        if (CatalogState == RefreshState.Refreshing) return Task.CompletedTask;
        return _catalogRequest = LoadCatalogAsync(++_catalogLoadSeq);
    }

    private void SetCatalogState(RefreshState state, string message)
    {
        CatalogState = state;
        VersionStatusText.Text = message;
        CatalogStateChanged?.Invoke(state);
    }

    private async Task LoadCatalogAsync(long seq)
    {
        SetCatalogState(RefreshState.Refreshing, "正在获取版本列表…");
        try
        {
            JsonNode? response;
            bool legacy = false;
            try
            {
                response = await _rpc.CallAsync(["vanilla-catalog"], 25_000);
            }
            catch (Exception ex) when (ex.Message.Contains("Unknown", StringComparison.OrdinalIgnoreCase))
            {
                legacy = true;
                response = await _rpc.CallAsync(["versions", "vanilla"], 25_000);
            }
            if (seq != _catalogLoadSeq) return;
            var next = ParseCatalog(response, legacy);
            RenderVersionCatalog(next);
            _providerGeneration++;
            _providerCache.Clear();
            if (_configuring && _selectedMcVersion is {} active)
            {
                if (_provider != "vanilla") { _selectedCoreReady = false; UpdateSubmitState(); }
                _ = CheckCoresForVersionAsync(active.Id);
            }
            SetCatalogState(RefreshState.Succeeded,
                $"共 {next.Count} 个版本（正式版 {_releases.Count} · 预览版 {_snapshots.Count}）");
        }
        catch (Exception ex)
        {
            if (seq != _catalogLoadSeq) return;
            System.Diagnostics.Trace.TraceWarning("Catalog refresh: {0}", ex.Message);
            SetCatalogState(RefreshState.Failed, "刷新失败，点击刷新图标重试");
        }
    }

    private static List<CatalogEntry> ParseCatalog(JsonNode? response, bool legacy)
    {
        if (response is not JsonArray { Count: > 0 } items) throw new FormatException();
        var result = new List<CatalogEntry>(items.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in items)
        {
            var obj = node as JsonObject;
            string? id = obj == null ? node?.GetValue<string>() : obj["id"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(id) || !ids.Add(id)) throw new FormatException();
            if (legacy != (obj == null)) throw new FormatException();
            string type = legacy ? "release" : obj!["type"]?.GetValue<string>() ?? throw new FormatException();
            if (type is not ("release" or "snapshot" or "old_alpha" or "old_beta")) throw new FormatException();
            string time = obj?["releaseTime"]?.GetValue<string>() ?? "";
            if (obj?.ContainsKey("releaseTime") == true &&
                !DateTimeOffset.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _))
                throw new FormatException();
            result.Add(new CatalogEntry(id, ClassifyVersion(id, type, time), FormatReleaseTime(time)));
        }
        if (!items.Any(x => legacy || x?["type"]?.ToString() == "release")) throw new FormatException();
        return result;
    }

    private static VersionCategory ClassifyVersion(string id, string type, string rawTime)
    {
        if (type is "old_beta" or "old_alpha") return VersionCategory.Old;
        if (type == "release") return VersionCategory.Release;

        if (KnownAprilFoolsIds.Contains(id)) return VersionCategory.AprilFools;
        if (DateTimeOffset.TryParse(rawTime, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt))
        {
            var utc = dt.UtcDateTime;
            if (utc.Month == 4 && utc.Day == 1) return VersionCategory.AprilFools;
        }
        return VersionCategory.Snapshot;
    }

    private static string FormatReleaseTime(string rawTime)
    {
        if (string.IsNullOrWhiteSpace(rawTime)) return "官方原版";
        if (DateTimeOffset.TryParse(rawTime, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt))
        {
            return dt.ToLocalTime().ToString("yyyy/MM/dd HH:mm");
        }
        return rawTime;
    }

    private void RenderVersionCatalog(List<CatalogEntry> next)
    {
        var groups = next.ToLookup(v => v.Category);
        void Update(VersionCategory category, ref List<CatalogEntry> current, StackPanel host, bool render)
        {
            if (_catalogReady && current.SequenceEqual(groups[category]) && (render || host.Children.Count == 0)) return;
            current = groups[category].ToList();
            foreach (Border row in host.Children.OfType<Border>())
                if (row.Tag is CatalogEntry old && _versionRows.TryGetValue(old.Id, out var item) && item.Row == row)
                    _versionRows.Remove(old.Id);
            if (render) PopulateCategoryHost(host, current);
            else host.Children.Clear();
        }

        var previous = _releases.FirstOrDefault();
        Update(VersionCategory.Release, ref _releases, ReleaseListHost, true);
        Update(VersionCategory.Snapshot, ref _snapshots, SnapshotListHost, _snapshotPopulated = ExpSnapshot.IsExpanded);
        Update(VersionCategory.Old, ref _olds, OldListHost, _oldPopulated = ExpOld.IsExpanded);
        Update(VersionCategory.AprilFools, ref _aprilFools, AprilFoolsListHost, _aprilPopulated = ExpAprilFools.IsExpanded);
        if (!_catalogReady || previous != _releases.FirstOrDefault())
        {
            LatestReleaseCard.Visibility = _releases.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (_releases.FirstOrDefault() is { } latest)
            {
                LatestVersionText.Text = latest.Id;
                LatestVersionSubText.Text = $"最新正式版，发布于 {latest.DateText}";
            }
        }
        _catalogReady = true;
        UpdateVersionRowSelectionVisuals();
    }

    private void CategoryExpander_Expanded(object sender, RoutedEventArgs e)
    {
        if (!_catalogReady) return;
        if (sender == ExpSnapshot && !_snapshotPopulated)
        {
            _snapshotPopulated = true;
            PopulateCategoryHost(SnapshotListHost, _snapshots);
        }
        else if (sender == ExpOld && !_oldPopulated)
        {
            _oldPopulated = true;
            PopulateCategoryHost(OldListHost, _olds);
        }
        else if (sender == ExpAprilFools && !_aprilPopulated)
        {
            _aprilPopulated = true;
            PopulateCategoryHost(AprilFoolsListHost, _aprilFools);
        }
    }

    private readonly Dictionary<string, (Border Row, Path CheckIcon, CatalogEntry Entry)> _versionRows = new();

    private void PopulateCategoryHost(StackPanel host, IReadOnlyList<CatalogEntry> entries)
    {
        host.Children.Clear();
        if (entries.Count == 0)
        {
            host.Children.Add(new TextBlock
            {
                Text = "暂无版本",
                Style = (Style)FindResource("MutedText"),
                Margin = new Thickness(8, 6, 8, 6)
            });
            return;
        }

        int index = 0;
        Expander? ownerExpander = host == ReleaseListHost ? ExpRelease
            : host == SnapshotListHost ? ExpSnapshot
            : host == OldListHost ? ExpOld
            : host == AprilFoolsListHost ? ExpAprilFools
            : null;

        void Append()
        {
            if (entries != _releases && entries != _snapshots && entries != _olds && entries != _aprilFools) return;
            // If user collapsed a non-default large category mid-population, defer remaining rows until re-expanded
            if (index > 0 && ownerExpander is { IsExpanded: false })
            {
                if (ownerExpander == ExpSnapshot) _snapshotPopulated = false;
                else if (ownerExpander == ExpOld) _oldPopulated = false;
                else if (ownerExpander == ExpAprilFools) _aprilPopulated = false;
                return;
            }

            int batchSize = index == 0 ? 28 : 24;
            int end = Math.Min(index + batchSize, entries.Count);
            for (; index < end; index++)
            {
                var entry = entries[index];
                var row = BuildVersionRow(entry);
                if (entry.Id == _selectedMcVersion?.Id)
                {
                    SurfaceMotion.Card(row, true, plain: true);
                    _versionRows[entry.Id].CheckIcon.Visibility = Visibility.Visible;
                }
                host.Children.Add(row);
            }
            if (index < entries.Count)
                host.Dispatcher.InvokeAsync(Append, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        Append();
    }

    private Border BuildVersionRow(CatalogEntry entry)
    {
        var row = new Border
        {
            Style = _listStandardStyle,
            Cursor = Cursors.Hand,
            Tag = entry
        };

        row.MouseLeftButtonUp += (_, _) => OpenVersionStep2(entry);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // PCL2 category Minecraft block icon (Release=Grass, Snapshot=Command, Old=Cobblestone, AprilFools=Gold)
        string catKey = entry.Category switch
        {
            VersionCategory.Release => "release",
            VersionCategory.Snapshot => "snapshot",
            VersionCategory.AprilFools => "april_fools",
            _ => "old"
        };
        var icon = StatusBadgeHelper.CreateVersionBlockIcon(catKey, _listStandardIconSize);
        icon.Margin = _listIconGap;
        grid.Children.Add(icon);
        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock { Text = entry.Id, Style = _listTitleStyle });
        textStack.Children.Add(new TextBlock { Text = entry.DateText, Style = _listSubtitleStyle });
        Grid.SetColumn(textStack, 1);
        grid.Children.Add(textStack);

        var checkIcon = new Path
        {
            Width = 12,
            Height = 10,
            Stretch = Stretch.Uniform,
            Data = CheckMarkGeometry,
            StrokeThickness = 1.8,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        checkIcon.SetResourceReference(Shape.StrokeProperty, "Msl.BrandMain");
        Grid.SetColumn(checkIcon, 2);
        grid.Children.Add(checkIcon);

        row.Child = grid;
        SurfaceMotion.Card(row, false, plain: true);

        _versionRows[entry.Id] = (row, checkIcon, entry);
        return row;
    }

    private void UpdateVersionRowSelectionVisuals()
    {
        foreach (var (id, tuple) in _versionRows)
        {
            bool selected = _selectedMcVersion?.Id == id;
            SurfaceMotion.Card(tuple.Row, selected, plain: true);
            tuple.CheckIcon.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        }

        if (LatestReleaseBtn != null)
        {
            bool latestSelected = _releases.Count > 0 && _selectedMcVersion?.Id == _releases[0].Id;
            SurfaceMotion.Card(LatestReleaseBtn, latestSelected);
            LatestCheckIcon.Visibility = latestSelected ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void LatestRelease_Click(object sender, MouseButtonEventArgs e)
    {
        if (_releases.Count > 0) OpenVersionStep2(_releases[0]);
    }

    public void OpenVersionStep2ById(string versionId)
    {
        var match = _releases.Concat(_snapshots).Concat(_olds).Concat(_aprilFools)
            .FirstOrDefault(v => v.Id == versionId)
            ?? new CatalogEntry(versionId, VersionCategory.Release, "");
        OpenVersionStep2(match);
    }

    private static string FormatAutoServerName(string mcVersion, string provider)
    {
        string coreName = provider switch
        {
            "paper" => "Paper",
            "fabric" => "Fabric",
            "forge" => "Forge",
            "neoforge" => "NeoForge",
            _ => "原版"
        };
        return $"{mcVersion} {coreName}";
    }

    private void ApplyAutoServerName()
    {
        if (_selectedMcVersion == null || _customNameEdited) return;
        string autoName = FormatAutoServerName(_selectedMcVersion.Id, _provider);
        _lastAutoName = autoName;
        _suppressNameTrack = true;
        NameBox.Text = autoName;
        _suppressNameTrack = false;
    }

    private void OpenVersionStep2(CatalogEntry entry)
    {
        _configuring = true;
        _selectedMcVersion = entry;
        UpdateVersionRowSelectionVisuals();
        SelectedMcVersionText.Text = entry.Id;
        string catKey = entry.Category switch
        {
            VersionCategory.Release => "release",
            VersionCategory.Snapshot => "snapshot",
            VersionCategory.AprilFools => "april_fools",
            _ => "old"
        };
        Step2VersionIcon.Content = StatusBadgeHelper.CreateVersionBlockIcon(catKey, 28);
        foreach (var kv in _coreCards)
        {
            kv.Value.IconHost.Content = StatusBadgeHelper.CreateVersionBlockIcon(catKey, (double)FindResource("ListStandardIcon"));
        }

        // Default to Vanilla selected and immediately ready
        _provider = "vanilla";
        _selectedVersionSpec = entry.Id;
        _selectedCoreReady = true;
        if (string.IsNullOrWhiteSpace(NameBox.Text) || NameBox.Text == _lastAutoName)
        {
            _customNameEdited = false;
        }
        ApplyAutoServerName();
        UpdateCoreCardSelectionVisuals();
        UpdateSubmitState();

        _stepTransition?.Cancel();
        _stepTransition = UiMotion.PlayHorizontalSlideTransition(Step1VersionsView, Step2ConfigView, forward: true, swapped: () => Scroller.ScrollToVerticalOffset(0));

        _ = CheckCoresForVersionAsync(entry.Id);
    }

    private void BackToVersions_Click(object sender, RoutedEventArgs e)
    {
        _configuring = false;
        _coreCheckSeq++;
        _stepTransition?.Cancel();
        _stepTransition = UiMotion.PlayHorizontalSlideTransition(Step2ConfigView, Step1VersionsView, forward: false);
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
                Style = (Style)FindResource("ListStandard"),
                Cursor = Cursors.Hand
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(172) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titlePanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            var iconHost = new ContentControl
            {
                Width = (double)FindResource("ListStandardIcon"),
                Height = (double)FindResource("ListStandardIcon"),
                Margin = (Thickness)FindResource("ListIconGap"),
                VerticalAlignment = VerticalAlignment.Center,
                Content = StatusBadgeHelper.CreateVersionBlockIcon("release", (double)FindResource("ListStandardIcon"))
            };
            var nameBlock = new TextBlock
            {
                Text = title,
                FontSize = (double)FindResource("ListTitleSize"),
                FontWeight = FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center
            };
            titlePanel.Children.Add(iconHost);
            titlePanel.Children.Add(nameBlock);
            Grid.SetColumn(titlePanel, 0);
            grid.Children.Add(titlePanel);

            var statusBlock = new TextBlock
            {
                Text = core == "vanilla" ? "默认原版 · 已选择" : "正在查询…",
                Style = (Style)FindResource("MutedText"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(statusBlock, 1);
            grid.Children.Add(statusBlock);

            var arrowBlock = new TextBlock
            {
                Text = core == "vanilla" ? "✓" : ">",
                Style = (Style)FindResource("MutedText"),
                FontSize = (double)FindResource("ListTitleSize"),
                FontWeight = FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(arrowBlock, 2);
            grid.Children.Add(arrowBlock);

            card.Child = grid;
            card.MouseLeftButtonUp += (_, _) => SelectCore(core);

            _coreCards[core] = (card, iconHost, statusBlock, arrowBlock, core == "vanilla" ? "" : null, core == "vanilla");
            CoreCardsPanel.Children.Add(card);
        }
    }

    private async Task CheckCoresForVersionAsync(string mcVersion)
    {
        long seq = ++_coreCheckSeq;
        long generation = _providerGeneration;

        foreach (var core in CoreOrder.Skip(1))
        {
            var entry = _coreCards[core];
            _coreCards[core] = (entry.Card, entry.IconHost, entry.StatusText, entry.ArrowText, null, false);
            entry.StatusText.Text = "正在查询…";
            entry.ArrowText.Text = "";
            entry.Card.Opacity = 0.75;
        }
        UpdateCoreCardSelectionVisuals();

        var tasks = CoreOrder.Skip(1).Select(async core =>
        {
            try
            {
                if (!_providerCache.TryGetValue(core, out var versions))
                {
                    var res = await _rpc.CallAsync(["versions", core]);
                    versions = [];
                    if (res is JsonArray arr)
                    {
                        foreach (var n in arr)
                        {
                            if (n != null) versions.Add(n.GetValue<string>());
                        }
                    }
                    if (generation == _providerGeneration && seq == _coreCheckSeq) _providerCache[core] = versions;
                }

                if (generation != _providerGeneration || seq != _coreCheckSeq || _selectedMcVersion?.Id != mcVersion) return;

                string? matchedSpec = MatchCoreVersionSpec(core, mcVersion, versions);
                bool supported = matchedSpec != null;
                var cur = _coreCards[core];
                _coreCards[core] = (cur.Card, cur.IconHost, cur.StatusText, cur.ArrowText, matchedSpec, supported);
                cur.Card.Opacity = supported ? 1.0 : 0.55;
                cur.Card.Cursor = supported ? Cursors.Hand : Cursors.Arrow;
                cur.StatusText.Text = supported
                    ? (_provider == core ? $"已选择 ({matchedSpec})" : $"可以添加 ({matchedSpec})")
                    : "无";
                cur.ArrowText.Text = supported ? (_provider == core ? "✓" : ">") : "";

                if (_provider == core)
                {
                    _selectedVersionSpec = matchedSpec;
                    _selectedCoreReady = supported;
                    UpdateSubmitState();
                }
            }
            catch
            {
                if (generation != _providerGeneration || seq != _coreCheckSeq || _selectedMcVersion?.Id != mcVersion) return;
                var cur = _coreCards[core];
                _coreCards[core] = (cur.Card, cur.IconHost, cur.StatusText, cur.ArrowText, null, false);
                cur.Card.Opacity = 0.55;
                cur.StatusText.Text = "查询失败";
                cur.ArrowText.Text = "";
            }
        });

        await Task.WhenAll(tasks);
    }

    private static string? MatchCoreVersionSpec(string core, string mcVersion, IReadOnlyList<string> versions)
    {
        return core switch
        {
            "paper" or "fabric" => versions.FirstOrDefault(v => string.Equals(v, mcVersion, StringComparison.OrdinalIgnoreCase)),
            "forge" => versions.FirstOrDefault(v => v.StartsWith(mcVersion + "-", StringComparison.OrdinalIgnoreCase)),
            "neoforge" => MatchNeoForgeVersion(mcVersion, versions),
            _ => mcVersion
        };
    }

    private static string? MatchNeoForgeVersion(string mcVersion, IReadOnlyList<string> versions)
    {
        var parts = mcVersion.Split('.');
        if (parts.Length < 2 || parts[0] != "1") return null;
        string minor = parts[1];
        string patch = parts.Length >= 3 ? parts[2] : "0";
        string prefix = $"{minor}.{patch}.";
        return versions.FirstOrDefault(v => v.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private void SelectCore(string core)
    {
        if (_selectedMcVersion == null) return;
        if (core == "vanilla")
        {
            _provider = "vanilla";
            _selectedVersionSpec = _selectedMcVersion.Id;
            _selectedCoreReady = true;
            ApplyAutoServerName();
            UpdateCoreCardSelectionVisuals();
            UpdateSubmitState();
            return;
        }

        if (!_coreCards.TryGetValue(core, out var info) || !info.Supported || string.IsNullOrWhiteSpace(info.Spec))
        {
            return;
        }

        if (_provider == core)
        {
            // Toggle back to vanilla
            _provider = "vanilla";
            _selectedVersionSpec = _selectedMcVersion.Id;
            _selectedCoreReady = true;
        }
        else
        {
            _provider = core;
            _selectedVersionSpec = info.Spec;
            _selectedCoreReady = true;
        }

        ApplyAutoServerName();
        UpdateCoreCardSelectionVisuals();
        UpdateSubmitState();
    }

    private void UpdateCoreCardSelectionVisuals()
    {
        foreach (var core in CoreOrder)
        {
            if (!_coreCards.TryGetValue(core, out var info)) continue;
            bool selected = _provider == core;
            SurfaceMotion.Card(info.Card, selected);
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

    private void Param_Changed(object sender, TextChangedEventArgs e)
    {
        if (sender == NameBox && !_suppressNameTrack)
        {
            _customNameEdited = !string.IsNullOrWhiteSpace(NameBox.Text) && NameBox.Text != _lastAutoName;
        }
        UpdateSubmitState();
    }
    private void Eula_Changed(object sender, RoutedEventArgs e) => UpdateSubmitState();

    private static bool IsValidInstanceName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        string trimmed = name.Trim();
        if (trimmed.Length == 0 || trimmed.Length > 100) return false;
        return !trimmed.Any(char.IsControl);
    }

    private static bool TryParsePort(string? raw, out int port)
        => int.TryParse((raw ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port)
           && port is >= 1024 and <= 65535;

    private static bool TryParseMemoryMiB(string? raw, out int mem)
        => int.TryParse((raw ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out mem)
           && mem is >= 512 and <= 65536;

    private void UpdateSubmitState()
    {
        if (SubmitOfficialBtn == null) return;
        bool validParams = IsValidInstanceName(NameBox.Text)
            && TryParsePort(PortBox.Text, out _)
            && TryParseMemoryMiB(MemoryBox.Text, out _)
            && OfficialEulaCheck.IsChecked == true;

        SubmitOfficialBtn.IsEnabled = _selectedMcVersion != null
            && _selectedCoreReady
            && !string.IsNullOrWhiteSpace(_selectedVersionSpec)
            && validParams;
    }

    private async void SubmitOfficial_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedMcVersion == null || !_selectedCoreReady || string.IsNullOrWhiteSpace(_selectedVersionSpec))
        {
            _notify("请先选择一个可用的 Minecraft 版本与服务端核心", true);
            return;
        }
        if (OfficialEulaCheck.IsChecked != true)
        {
            _notify("请先阅读并勾选接受 Minecraft EULA", true);
            return;
        }
        string eula = "--accept-eula";
        string java = string.IsNullOrWhiteSpace(JavaBox.Text) ? "auto" : JavaBox.Text.Trim();
        try
        {
            var res = await _rpc.CallAsync([
                "install-async", _provider, NameBox.Text.Trim(), _selectedVersionSpec,
                PortBox.Text.Trim(), MemoryBox.Text.Trim(), java, eula
            ]);
            _notify("已加入后台安装队列：" + (res?["title"]?.GetValue<string>() ?? _selectedVersionSpec), false);
            _onSubmitted();
        }
        catch (Exception ex)
        {
            _notify("提交安装失败：" + ex.Message, true);
        }
    }

    internal bool IsMrpackSubmitEnabled => SubmitMrpackBtn.IsEnabled;
    internal string MrpackPathValue => MrpackPathBox.Text;
    internal string MrpackNameValue
    {
        get => MrpackNameBox.Text;
        set => MrpackNameBox.Text = value;
    }
    internal string MrpackPreviewValue => MrpackPreviewText.Text;
    internal Task SelectMrpackFileForTestAsync(string filePath) => InspectMrpackSelectionAsync(filePath);
    internal void TriggerMrpackSubmitForTest() => SubmitMrpack_Click(SubmitMrpackBtn, new RoutedEventArgs());

    private async void BrowseMrpack_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择 Modrinth 整合包 (.mrpack)",
            Filter = "Modrinth Modpack (*.mrpack)|*.mrpack"
        };
        if (dlg.ShowDialog() != true) return;
        await InspectMrpackSelectionAsync(dlg.FileName);
    }

    private static string NormalizeMrpackPath(string? path)
    {
        string trimmed = (path ?? "").Trim();
        if (string.IsNullOrEmpty(trimmed)) return "";
        try { return System.IO.Path.GetFullPath(trimmed); }
        catch { return trimmed; }
    }

    private void MrpackParam_Changed(object sender, TextChangedEventArgs e)
    {
        if (sender == MrpackNameBox && !_suppressMrpackNameTrack)
        {
            _mrpackCustomNameEdited = !string.IsNullOrWhiteSpace(MrpackNameBox.Text) && MrpackNameBox.Text != _lastMrpackAutoName;
        }
        else if (sender == MrpackPathBox && !_suppressMrpackPathTrack)
        {
            string normCurrent = NormalizeMrpackPath(MrpackPathBox.Text);
            if (!string.Equals(normCurrent, _mrpackInspectedPath, StringComparison.OrdinalIgnoreCase))
            {
                _mrpackInspectSeq++;
                _mrpackReady = false;
                _mrpackInspectedPath = null;
                MrpackPreviewText.Text = string.IsNullOrEmpty(normCurrent)
                    ? "尚未选择整合包文件"
                    : "文件路径已修改，请通过「浏览并解析 .mrpack」重新解析后再导入";
            }
        }
        UpdateMrpackSubmitState();
    }

    private void UpdateMrpackSubmitState()
    {
        if (SubmitMrpackBtn == null) return;
        bool pathMatches = _mrpackReady
            && !string.IsNullOrEmpty(_mrpackInspectedPath)
            && string.Equals(NormalizeMrpackPath(MrpackPathBox.Text), _mrpackInspectedPath, StringComparison.OrdinalIgnoreCase);

        bool nameValid = IsValidInstanceName(MrpackNameBox.Text);
        bool portValid = TryParsePort(MrpackPortBox.Text, out _);
        bool memValid = TryParseMemoryMiB(MrpackMemBox.Text, out _);

        if (MrpackNameHint != null)
        {
            MrpackNameHint.Visibility = (_mrpackReady && !nameValid) ? Visibility.Visible : Visibility.Collapsed;
        }
        if (MrpackPortHint != null)
        {
            MrpackPortHint.Visibility = !portValid ? Visibility.Visible : Visibility.Collapsed;
        }
        if (MrpackMemHint != null)
        {
            MrpackMemHint.Visibility = !memValid ? Visibility.Visible : Visibility.Collapsed;
        }

        SubmitMrpackBtn.IsEnabled = pathMatches && nameValid && portValid && memValid;
    }

    private async Task InspectMrpackSelectionAsync(string filePath)
    {
        string normPath = NormalizeMrpackPath(filePath);
        long seq = ++_mrpackInspectSeq;
        _mrpackReady = false;
        _mrpackInspectedPath = null;

        _suppressMrpackPathTrack = true;
        MrpackPathBox.Text = normPath;
        _suppressMrpackPathTrack = false;

        if (!_mrpackCustomNameEdited)
        {
            _lastMrpackAutoName = "";
            _suppressMrpackNameTrack = true;
            MrpackNameBox.Text = "";
            _suppressMrpackNameTrack = false;
        }

        MrpackPreviewText.Text = "正在解析整合包元数据…";
        UpdateMrpackSubmitState();

        try
        {
            var res = await _rpc.CallAsync(["inspect-mrpack", normPath]);
            if (seq != _mrpackInspectSeq
                || !string.Equals(NormalizeMrpackPath(MrpackPathBox.Text), normPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string name = res?["name"]?.GetValue<string>() ?? "Imported Pack";
            _mrpackInspectedPath = normPath;
            _mrpackReady = true;

            if (!_mrpackCustomNameEdited || string.IsNullOrWhiteSpace(MrpackNameBox.Text))
            {
                _lastMrpackAutoName = name;
                _suppressMrpackNameTrack = true;
                MrpackNameBox.Text = name;
                _suppressMrpackNameTrack = false;
                _mrpackCustomNameEdited = false;
            }

            MrpackPreviewText.Text =
                $"整合包：{name} | MC {res?["minecraftVersion"]} | 核心：{res?["provider"]} {res?["providerVersion"]} | " +
                $"服务端文件：{res?["serverFiles"]}（自动排除纯客户端 {res?["clientOnlySkipped"]} 项）";
            UpdateMrpackSubmitState();
        }
        catch (Exception ex)
        {
            if (seq != _mrpackInspectSeq
                || !string.Equals(NormalizeMrpackPath(MrpackPathBox.Text), normPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _mrpackReady = false;
            _mrpackInspectedPath = null;
            MrpackPreviewText.Text = "解析失败：" + ex.Message;
            UpdateMrpackSubmitState();
            _notify("解析 .mrpack 失败：" + ex.Message, true);
        }
    }

    private async void SubmitMrpack_Click(object sender, RoutedEventArgs e)
    {
        string? confirmedPath = _mrpackInspectedPath;
        if (!_mrpackReady
            || string.IsNullOrWhiteSpace(confirmedPath)
            || !string.Equals(NormalizeMrpackPath(MrpackPathBox.Text), confirmedPath, StringComparison.OrdinalIgnoreCase))
        {
            UpdateMrpackSubmitState();
            _notify("请先选择并成功解析有效的 .mrpack 文件后再开始导入", true);
            return;
        }
        if (!IsValidInstanceName(MrpackNameBox.Text))
        {
            UpdateMrpackSubmitState();
            _notify("实例名称不能为空且长度须在 1–100 个非控制字符以内", true);
            return;
        }
        if (!TryParsePort(MrpackPortBox.Text, out _))
        {
            UpdateMrpackSubmitState();
            _notify("端口必须为 1024–65535 之间的整数", true);
            return;
        }
        if (!TryParseMemoryMiB(MrpackMemBox.Text, out _))
        {
            UpdateMrpackSubmitState();
            _notify("最大内存必须为 512–65536 MiB 之间的整数", true);
            return;
        }

        string eula = MrpackEulaCheck.IsChecked == true ? "--accept-eula" : "--review-eula";
        try
        {
            var res = await _rpc.CallAsync([
                "import-mrpack-async", confirmedPath, MrpackNameBox.Text.Trim(),
                MrpackPortBox.Text.Trim(), MrpackMemBox.Text.Trim(), "auto", eula
            ]);
            _notify("已提交整合包导入任务：" + (res?["title"]?.GetValue<string>() ?? ""), false);
            _onSubmitted();
        }
        catch (Exception ex)
        {
            _notify("提交导入失败：" + ex.Message, true);
        }
    }

    private void BrowseCopy_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new WinForms.FolderBrowserDialog { Description = "选择已停服的 Minecraft 服务端目录" };
        if (dlg.ShowDialog() == WinForms.DialogResult.OK) CopyDirBox.Text = dlg.SelectedPath;
    }

    private async void SubmitCopy_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(CopyDirBox.Text))
        {
            _notify("请先选择源目录", true);
            return;
        }
        if (!IsValidInstanceName(CopyNameBox.Text))
        {
            _notify("实例名称不能为空且长度须在 1–100 个非控制字符以内", true);
            return;
        }
        if (!TryParsePort(CopyPortBox.Text, out _))
        {
            _notify("端口必须为 1024–65535 之间的整数", true);
            return;
        }
        if (!TryParseMemoryMiB(CopyMemBox.Text, out _))
        {
            _notify("最大内存必须为 512–65536 MiB 之间的整数", true);
            return;
        }
        if (CopyTrustCheck.IsChecked != true)
        {
            _notify("请先确认源目录已停服且来源可信", true);
            return;
        }
        string javaMajor = (CopyJavaBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "21";
        try
        {
            var res = await _rpc.CallAsync([
                "import-copy-async", CopyDirBox.Text.Trim(), CopyNameBox.Text.Trim(),
                CopyPortBox.Text.Trim(), CopyMemBox.Text.Trim(), javaMajor, "--trusted-stopped"
            ]);
            _notify("已提交目录导入任务：" + (res?["title"]?.GetValue<string>() ?? ""), false);
            _onSubmitted();
        }
        catch (Exception ex)
        {
            _notify("提交目录导入失败：" + ex.Message, true);
        }
    }
}
