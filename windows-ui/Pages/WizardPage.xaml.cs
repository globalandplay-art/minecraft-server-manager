using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Msl.Desktop.Controls;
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

    private static readonly string[] CoreOrder = ["vanilla", "paper", "fabric", "forge", "neoforge"];

    private static readonly HashSet<string> KnownAprilFoolsIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "24w14potato", "23w13a_or_b", "22w13oneblockatatime", "20w14infinite",
        "3D Shareware v1.34", "1.RV-Pre1", "15w14a", "25w14craftmine"
    };

    public WizardPage(IRpcClient rpc, Action<string, bool> notify, Action onSubmitted)
    {
        InitializeComponent();
        _rpc = rpc;
        _notify = notify;
        _onSubmitted = onSubmitted;
        LatestBlockIconHost.Content = StatusBadgeHelper.CreateVersionBlockIcon("release", 28);
        BuildCoreCards();
        UpdateMrpackSubmitState();
        _ = LoadCatalogAsync(forceRefresh: false);
    }

    public FrameworkElement AnimationViewport => Scroller;

    public IReadOnlyList<FrameworkElement> GetAnimationModules()
    {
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
                list.Add(FilterCard);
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
            OfficialPanel.Visibility = targetKey == "official" ? Visibility.Visible : Visibility.Collapsed;
            MrpackPanel.Visibility = targetKey == "mrpack" ? Visibility.Visible : Visibility.Collapsed;
            CopyPanel.Visibility = targetKey == "copy" ? Visibility.Visible : Visibility.Collapsed;

            (SectionHeading.Text, SectionSubtitle.Text) = targetKey switch
            {
                "mrpack" => ("导入 .mrpack 整合包", "解析 Modrinth 整合包清单并自动下载服务端文件，自动跳过纯客户端模组。"),
                "copy" => ("复制导入现有目录", "安全复制本地已停服的 Minecraft 服务端目录，自动校验世界存档与启动脚本。"),
                _ => ("官方源新建", "参照 PCL2 选择游戏版本，再配置顶部实例参数与服务端核心后开始下载。")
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
        exitHandle = UiMotion.PlayExitModules(PageRoot, outgoing, Scroller, () =>
        {
            _isExitingSection = false;
            ApplySection(_requestedSection);
            exitHandle?.ResetAfterSwap();
            Scroller.ScrollToVerticalOffset(0);
            PageRoot.UpdateLayout();
            _sectionTransition = UiMotion.PlayEnterModules(GetAnimationModules(), Scroller, rowStaggerMs: 16.0);
        }, restoreOnComplete: false);
        _sectionTransition = exitHandle;
    }

    private void ReloadVersions_Click(object sender, RoutedEventArgs e)
    {
        _providerCache.Clear();
        _ = LoadCatalogAsync(forceRefresh: true);
    }

    private async Task LoadCatalogAsync(bool forceRefresh)
    {
        long seq = ++_catalogLoadSeq;
        _catalogReady = false;
        _releases = [];
        _snapshots = [];
        _olds = [];
        _aprilFools = [];
        _snapshotPopulated = false;
        _oldPopulated = false;
        _aprilPopulated = false;

        LatestReleaseCard.Visibility = Visibility.Collapsed;
        ReleaseListHost.Children.Clear();
        SnapshotListHost.Children.Clear();
        OldListHost.Children.Clear();
        AprilFoolsListHost.Children.Clear();
        VersionStatusText.Text = "正在拉取官方版本目录…";

        try
        {
            JsonNode? res = null;
            try
            {
                res = await _rpc.CallAsync(["vanilla-catalog"], 25_000);
            }
            catch (Exception ex) when (ex.Message.Contains("Unknown", StringComparison.OrdinalIgnoreCase))
            {
                // Fallback only for minimal mocks/legacy endpoints lacking vanilla-catalog
                res = await _rpc.CallAsync(["versions", "vanilla"], 25_000);
            }
            if (seq != _catalogLoadSeq) return;

            if (res is JsonArray arr)
            {
                foreach (var n in arr)
                {
                    if (n == null) continue;
                    string id;
                    string type = "release";
                    string rawTime = "";

                    if (n is JsonObject obj)
                    {
                        id = obj["id"]?.GetValue<string>() ?? "";
                        type = obj["type"]?.GetValue<string>() ?? "release";
                        rawTime = obj["releaseTime"]?.GetValue<string>() ?? "";
                    }
                    else
                    {
                        id = n.GetValue<string>();
                    }
                    if (string.IsNullOrWhiteSpace(id)) continue;

                    var cat = ClassifyVersion(id, type, rawTime);
                    string dateText = FormatReleaseTime(rawTime);
                    var entry = new CatalogEntry(id, cat, dateText);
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
            ApplyVersionFilter();
            int total = _releases.Count + _snapshots.Count + _olds.Count + _aprilFools.Count;
            VersionStatusText.Text = $"共 {total} 个版本（正式 {_releases.Count} · 预览 {_snapshots.Count}）";
        }
        catch (Exception ex)
        {
            if (seq != _catalogLoadSeq) return;
            _catalogReady = false;
            VersionStatusText.Text = "拉取版本失败：" + ex.Message;
            _notify("拉取版本列表失败：" + ex.Message, true);
        }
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

    private void VersionFilter_Changed(object sender, TextChangedEventArgs e) => ApplyVersionFilter();

    private void ApplyVersionFilter()
    {
        if (!_catalogReady) return;
        string q = VersionFilterBox.Text.Trim();
        bool filtering = !string.IsNullOrEmpty(q);

        // Latest release card
        if (!filtering && _releases.Count > 0)
        {
            var latest = _releases[0];
            LatestVersionText.Text = latest.Id;
            LatestVersionSubText.Text = string.IsNullOrEmpty(latest.DateText)
                ? "最新正式版"
                : $"最新正式版，发布于 {latest.DateText}";
            LatestReleaseCard.Visibility = Visibility.Visible;
        }
        else
        {
            LatestReleaseCard.Visibility = Visibility.Collapsed;
        }

        List<CatalogEntry> FilterList(List<CatalogEntry> src) =>
            filtering ? src.Where(v => v.Id.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList() : src;

        var relFiltered = FilterList(_releases);
        var snapFiltered = FilterList(_snapshots);
        var oldFiltered = FilterList(_olds);
        var aprilFiltered = FilterList(_aprilFools);

        ExpRelease.Header = "正式版";
        ExpSnapshot.Header = "预览版";
        ExpOld.Header = "远古版";
        ExpAprilFools.Header = "愚人节版";

        _versionRows.Clear();
        PopulateCategoryHost(ReleaseListHost, relFiltered);

        if (filtering)
        {
            _snapshotPopulated = true;
            _oldPopulated = true;
            _aprilPopulated = true;
            PopulateCategoryHost(SnapshotListHost, snapFiltered);
            PopulateCategoryHost(OldListHost, oldFiltered);
            PopulateCategoryHost(AprilFoolsListHost, aprilFiltered);
            ExpRelease.IsExpanded = relFiltered.Count > 0;
            ExpSnapshot.IsExpanded = snapFiltered.Count > 0;
            ExpOld.IsExpanded = oldFiltered.Count > 0;
            ExpAprilFools.IsExpanded = aprilFiltered.Count > 0;
        }
        else
        {
            _snapshotPopulated = ExpSnapshot.IsExpanded;
            _oldPopulated = ExpOld.IsExpanded;
            _aprilPopulated = ExpAprilFools.IsExpanded;
            if (_snapshotPopulated) PopulateCategoryHost(SnapshotListHost, snapFiltered); else SnapshotListHost.Children.Clear();
            if (_oldPopulated) PopulateCategoryHost(OldListHost, oldFiltered); else OldListHost.Children.Clear();
            if (_aprilPopulated) PopulateCategoryHost(AprilFoolsListHost, aprilFiltered); else AprilFoolsListHost.Children.Clear();
        }
    }

    private void CategoryExpander_Expanded(object sender, RoutedEventArgs e)
    {
        if (!_catalogReady) return;
        string q = VersionFilterBox.Text.Trim();
        List<CatalogEntry> FilterList(List<CatalogEntry> src) =>
            string.IsNullOrEmpty(q) ? src : src.Where(v => v.Id.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        if (sender == ExpSnapshot && !_snapshotPopulated)
        {
            _snapshotPopulated = true;
            PopulateCategoryHost(SnapshotListHost, FilterList(_snapshots));
        }
        else if (sender == ExpOld && !_oldPopulated)
        {
            _oldPopulated = true;
            PopulateCategoryHost(OldListHost, FilterList(_olds));
        }
        else if (sender == ExpAprilFools && !_aprilPopulated)
        {
            _aprilPopulated = true;
            PopulateCategoryHost(AprilFoolsListHost, FilterList(_aprilFools));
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
                Text = "暂无匹配版本",
                Style = (Style)FindResource("MutedText"),
                Margin = new Thickness(8, 6, 8, 6)
            });
            return;
        }

        foreach (var entry in entries)
        {
            host.Children.Add(BuildVersionRow(entry));
        }
        UpdateVersionRowSelectionVisuals();
    }

    private Border BuildVersionRow(CatalogEntry entry)
    {
        var row = new Border
        {
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Transparent,
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 0, 3),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Tag = entry
        };
        row.MouseEnter += (_, _) =>
        {
            bool selected = _selectedMcVersion?.Id == entry.Id;
            row.SetResourceReference(Border.BorderBrushProperty, selected ? "Msl.FocusBorder" : "Msl.TintBorder");
        };
        row.MouseLeave += (_, _) =>
        {
            bool selected = _selectedMcVersion?.Id == entry.Id;
            if (selected) row.SetResourceReference(Border.BorderBrushProperty, "Msl.TintBorder");
            else row.BorderBrush = Brushes.Transparent;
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
        var icon = StatusBadgeHelper.CreateVersionBlockIcon(catKey, 26);
        icon.Margin = new Thickness(0, 0, 12, 0);
        Grid.SetColumn(icon, 0);
        grid.Children.Add(icon);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock
        {
            Text = entry.Id,
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"),
            FontSize = 14,
            FontWeight = FontWeights.Normal
        });
        textStack.Children.Add(new TextBlock
        {
            Text = entry.DateText,
            FontSize = 11.5,
            FontWeight = FontWeights.Normal,
            Style = (Style)FindResource("MutedText"),
            Margin = new Thickness(0, 1, 0, 0)
        });
        Grid.SetColumn(textStack, 1);
        grid.Children.Add(textStack);

        var checkIcon = new Path
        {
            Width = 12,
            Height = 10,
            Stretch = Stretch.Uniform,
            Data = Geometry.Parse("M1.5,5.5 L4.5,8.5 L10.5,2"),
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
        _versionRows[entry.Id] = (row, checkIcon, entry);
        return row;
    }

    private void UpdateVersionRowSelectionVisuals()
    {
        foreach (var (id, tuple) in _versionRows)
        {
            bool selected = _selectedMcVersion?.Id == id;
            if (selected)
            {
                tuple.Row.SetResourceReference(Border.BackgroundProperty, "Msl.SelectedBg");
                tuple.Row.SetResourceReference(Border.BorderBrushProperty, "Msl.TintBorder");
                tuple.CheckIcon.Visibility = Visibility.Visible;
            }
            else
            {
                tuple.Row.Background = Brushes.Transparent;
                tuple.Row.BorderBrush = Brushes.Transparent;
                tuple.CheckIcon.Visibility = Visibility.Collapsed;
            }
        }

        if (LatestReleaseBtn != null)
        {
            bool latestSelected = _releases.Count > 0 && _selectedMcVersion?.Id == _releases[0].Id;
            if (latestSelected)
            {
                LatestReleaseBtn.SetResourceReference(Border.BackgroundProperty, "Msl.SelectedBg");
                LatestReleaseBtn.SetResourceReference(Border.BorderBrushProperty, "Msl.TintBorder");
                LatestCheckIcon.Visibility = Visibility.Visible;
            }
            else
            {
                LatestReleaseBtn.Background = Brushes.Transparent;
                LatestReleaseBtn.SetResourceReference(Border.BorderBrushProperty, "Msl.BorderSubtle");
                LatestCheckIcon.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void LatestRelease_MouseEnter(object sender, MouseEventArgs e)
    {
        bool latestSelected = _releases.Count > 0 && _selectedMcVersion?.Id == _releases[0].Id;
        LatestReleaseBtn.SetResourceReference(Border.BorderBrushProperty, latestSelected ? "Msl.FocusBorder" : "Msl.TintBorder");
    }

    private void LatestRelease_MouseLeave(object sender, MouseEventArgs e)
    {
        bool latestSelected = _releases.Count > 0 && _selectedMcVersion?.Id == _releases[0].Id;
        LatestReleaseBtn.SetResourceReference(Border.BorderBrushProperty, latestSelected ? "Msl.TintBorder" : "Msl.BorderSubtle");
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
            kv.Value.IconHost.Content = StatusBadgeHelper.CreateVersionBlockIcon(catKey, 24);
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
        _stepTransition = UiMotion.PlayHorizontalSlideTransition(Step1VersionsView, Step2ConfigView, forward: true);
        Scroller.ScrollToVerticalOffset(0);

        _ = CheckCoresForVersionAsync(entry.Id);
    }

    private void BackToVersions_Click(object sender, RoutedEventArgs e)
    {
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
                Style = (Style)FindResource("MslCard"),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = new Thickness(0, 0, 0, 8),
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
                Width = 24,
                Height = 24,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Content = StatusBadgeHelper.CreateVersionBlockIcon("release", 24)
            };
            var nameBlock = new TextBlock
            {
                Text = title,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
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
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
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
                    _providerCache[core] = versions;
                }

                if (seq != _coreCheckSeq || _selectedMcVersion?.Id != mcVersion) return;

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
                if (seq != _coreCheckSeq || _selectedMcVersion?.Id != mcVersion) return;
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
            info.Card.SetResourceReference(Border.BackgroundProperty, selected ? "Msl.SelectedBg" : "Msl.CardBg");
            info.Card.SetResourceReference(Border.BorderBrushProperty, selected ? "Msl.TintBorder" : "Msl.BorderSubtle");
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
