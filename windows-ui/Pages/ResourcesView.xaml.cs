using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Services;

namespace Msl.Desktop.Pages;

public partial class ResourcesView : UserControl
{
    private readonly IRpcClient _rpc;
    private readonly Action<string, bool> _notify;
    private readonly Action _onTaskSubmitted;

    private InstanceItem? _current;
    private readonly Dictionary<string, JsonNode> _pendingUpdates = new();
    private long _installedSeq;
    private long _searchSeq;
    private long _versionsSeq;
    private string? _loadedInstalledInstanceId;
    private string? _loadedVersionProjectId;
    private string? _loadedVersionInstanceId;

    private List<HitRow> _allMarketHits = [];

    private sealed record InstalledRow(string File, bool Enabled, long Size, string ProjectId, string Title, string VersionNumber, bool CanRollback)
    {
        public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? File : Title;
        public string FileSubLabel => string.IsNullOrWhiteSpace(Title) ? "" : $"|  {File}  ·  v{VersionNumber}";
        public string StatusLabel => Enabled ? "已启用" : "已禁用";
        public Visibility RollbackVisibility => CanRollback ? Visibility.Visible : Visibility.Collapsed;
        public string MetaLine => $"{Size / 1024.0:F1} KiB{(string.IsNullOrEmpty(ProjectId) ? "  ·  本地 JAR" : "  ·  Modrinth")}";

        public override string ToString()
        {
            string tag = Enabled ? "[已启用] " : "[已禁用] ";
            string label = string.IsNullOrWhiteSpace(Title) ? File : $"{Title} ({File} · v{VersionNumber})";
            return $"{tag}{label} · {Size / 1024.0:F1} KiB{(CanRollback ? " [可回滚]" : "")}";
        }
    }

    private static readonly Dictionary<string, System.Windows.Media.Imaging.BitmapImage?> _iconThumbCache = new(StringComparer.Ordinal);

    private static System.Windows.Media.Imaging.BitmapImage? ResolveThumbIcon(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (_iconThumbCache.TryGetValue(url, out var cached)) return cached;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return null;
        }
        try
        {
            if (_iconThumbCache.Count >= 240) _iconThumbCache.Clear();
            var bmp = new System.Windows.Media.Imaging.BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = uri;
            bmp.DecodePixelWidth = 48;
            bmp.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile;
            bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnDemand;
            bmp.EndInit();
            _iconThumbCache[url] = bmp;
            return bmp;
        }
        catch
        {
            _iconThumbCache[url] = null;
            return null;
        }
    }

    private sealed record HitRow(string ProjectId, string Slug, string Title, string Desc, long Downloads, string ServerSide, string Categories, string UpdatedAt, string IconUrl, string LoaderLabel)
    {
        public System.Windows.Media.ImageSource? IconSource => ResolveThumbIcon(IconUrl);
        public string InitialBadge => string.IsNullOrWhiteSpace(Title) ? "M" : Title[..1].ToUpperInvariant();
        public string SlugSuffix => string.IsNullOrWhiteSpace(Slug) ? "" : $"|  {Slug}";
        public string CategoryLabel => string.IsNullOrWhiteSpace(Categories) ? TranslateSide(ServerSide) : Categories;
        public string MetaLine
        {
            get
            {
                string dl = Downloads >= 1_000_000 ? $"{Downloads / 1_000_000.0:F1}M 下载"
                    : Downloads >= 10_000 ? $"{Downloads / 10_000.0:F1} 万下载"
                    : $"{Downloads} 下载";
                string upd = UpdatedAt.Length >= 10 ? $"更新于 {UpdatedAt[..10]}" : "Modrinth";
                return $"{LoaderLabel}  ·  {dl}  ·  {upd}  ·  {TranslateSide(ServerSide)}";
            }
        }

        private static string TranslateSide(string s) => s switch
        {
            "required" => "服务端必需",
            "optional" => "服务端可选",
            _ => "Modrinth"
        };

        public override string ToString() => $"{Title} [{ServerSide}] · {Downloads} 下载 — {Desc}";
    }

    private sealed record ReleaseRow(string Id, string Number, string Type)
    {
        public override string ToString() => $"{Number} ({Type})";
    }

    public ResourcesView(IRpcClient rpc, Action<string, bool> notify, Action onTaskSubmitted)
    {
        InitializeComponent();
        _rpc = rpc;
        _notify = notify;
        _onTaskSubmitted = onTaskSubmitted;
        UpdateInstalledButtons();
        UpdateMarketInstallButton();
    }

    public IReadOnlyList<FrameworkElement> GetAnimationModules() => [ToolbarGroup, BodyGroup];

    internal void UseMarketplace()
    {
        TabMarket.IsChecked = true;
        SearchMarketBtn.IsEnabled = false;
        MarketHintText.Text = "请选择支持模组或插件的服务器。";
    }

    internal static bool SupportsDownloads(InstanceItem item) => ResourceType(item) != null;

    public void BindInstance(InstanceItem? item, bool forceSwitch)
    {
        bool switched = forceSwitch || _current?.Id != item?.Id;
        _current = item;
        if (!switched) return;

        _installedSeq++;
        _searchSeq++;
        _versionsSeq++;
        _loadedInstalledInstanceId = null;
        _loadedVersionProjectId = null;
        _loadedVersionInstanceId = null;
        _pendingUpdates.Clear();
        _allMarketHits = [];

        InstalledListBox.SelectedItem = null;
        InstalledListBox.ItemsSource = null;
        SearchListBox.SelectedItem = null;
        SearchListBox.ItemsSource = null;
        ReleaseCombo.SelectedItem = null;
        ReleaseCombo.ItemsSource = null;
        UpdateInstalledButtons();
        UpdateMarketInstallButton();

        if (item == null)
        {
            UpdatesBanner.Text = "未绑定实例，无法管理模组或插件。";
            SearchMarketBtn.IsEnabled = false;
            MarketHintText.Text = "请选择支持模组或插件的服务器。";
            return;
        }

        bool supported = ResourceType(item) != null;
        RefreshInstalledBtn.IsEnabled = supported;
        CheckUpdatesBtn.IsEnabled = supported;
        ImportJarBtn.IsEnabled = supported;
        SearchMarketBtn.IsEnabled = supported;

        if (TabMarket.IsChecked != true) _ = RefreshInstalledAsync();
        MarketHintText.Text = !supported
            ? "Vanilla 原版不支持模组/插件。"
            : $"当前实例：{item.ProviderLabel} {item.Version} · 将自动按此版本筛选 Modrinth";
    }

    private void InstalledList_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateInstalledButtons();

    private void ReleaseCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateMarketInstallButton();

    private void UpdateInstalledButtons()
    {
        bool validInstance = _current != null && _loadedInstalledInstanceId == _current.Id && ResourceType(_current) != null;
        var row = InstalledListBox.SelectedItem as InstalledRow;
        ToggleResourceBtn.IsEnabled = validInstance && row != null;
        RemoveResourceBtn.IsEnabled = validInstance && row != null;
        RollbackResourceBtn.IsEnabled = validInstance && row != null && row.CanRollback;
        UpdateResourceBtn.IsEnabled = validInstance && row != null && !string.IsNullOrEmpty(row.ProjectId)
            && _pendingUpdates.ContainsKey(row.ProjectId);
    }

    private void UpdateMarketInstallButton()
    {
        bool ready = _current != null
            && SearchListBox.SelectedItem is HitRow hit
            && ReleaseCombo.SelectedItem is ReleaseRow
            && _loadedVersionInstanceId == _current.Id
            && _loadedVersionProjectId == hit.ProjectId;
        InstallMarketBtn.IsEnabled = ready;
    }

    private void SubTab_Checked(object sender, RoutedEventArgs e)
    {
        if (InstalledPanel == null) return;
        InstalledPanel.Visibility = sender == TabInstalled ? Visibility.Visible : Visibility.Collapsed;
        MarketPanel.Visibility = sender == TabMarket ? Visibility.Visible : Visibility.Collapsed;
        UiMotion.PlayDropIn(BodyGroup);
    }

    private void RefreshInstalled_Click(object sender, RoutedEventArgs e) => _ = RefreshInstalledAsync();

    public async Task RefreshInstalledAsync()
    {
        if (_current == null) return;
        string targetId = _current.Id;
        string? type = ResourceType(_current);
        long seq = ++_installedSeq;
        _loadedInstalledInstanceId = null;
        InstalledListBox.SelectedItem = null;
        InstalledListBox.ItemsSource = null;
        UpdateInstalledButtons();

        if (type == null)
        {
            UpdatesBanner.Text = "Vanilla 原版实例不加载模组或插件。";
            return;
        }
        try
        {
            var res = await _rpc.CallAsync(["resources-info", targetId, type]);
            if (seq != _installedSeq || _current?.Id != targetId) return;

            var rows = new List<InstalledRow>();
            if (res is JsonArray arr)
            {
                foreach (var n in arr)
                {
                    if (n == null) continue;
                    rows.Add(new InstalledRow(
                        n["file"]?.GetValue<string>() ?? "",
                        n["enabled"]?.GetValue<bool>() ?? true,
                        n["size"]?.GetValue<long>() ?? 0,
                        n["projectId"]?.GetValue<string>() ?? "",
                        n["projectTitle"]?.GetValue<string>() ?? "",
                        n["versionNumber"]?.GetValue<string>() ?? "",
                        n["canRollback"]?.GetValue<bool>() ?? false
                    ));
                }
            }
            InstalledListBox.ItemsSource = rows;
            _loadedInstalledInstanceId = targetId;
            UpdatesBanner.Text = $"「{_current.Name}」共 {rows.Count} 个{(type == "plugins" ? "插件" : "模组")}";
            UpdateInstalledButtons();
        }
        catch (Exception ex)
        {
            if (seq != _installedSeq || _current?.Id != targetId) return;
            _loadedInstalledInstanceId = null;
            UpdateInstalledButtons();
            UpdatesBanner.Text = "读取资源列表需要实例处于停服状态：" + ex.Message;
        }
    }

    private async void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || _loadedInstalledInstanceId != _current.Id || InstalledListBox.SelectedItem is not InstalledRow row) return;
        string targetId = _current.Id;
        string? type = ResourceType(_current);
        if (type == null) return;
        string baseName = row.Enabled ? row.File : row.File[..^".disabled".Length];
        string cmd = row.Enabled ? "resources-disable" : "resources-enable";
        try
        {
            var res = await _rpc.CallAsync([cmd, targetId, type, baseName]);
            _notify("已更新：" + (res?.GetValue<string>() ?? baseName), false);
            if (_current?.Id == targetId) await RefreshInstalledAsync();
        }
        catch (Exception ex) { _notify(ex.Message, true); }
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null) return;
        string targetId = _current.Id;
        string? type = ResourceType(_current);
        if (type == null) return;
        long seq = ++_installedSeq;
        UpdatesBanner.Text = "正在查询 Modrinth 更新…";
        try
        {
            var res = await _rpc.CallAsync(["resources-updates", targetId, type]);
            if (seq != _installedSeq || _current?.Id != targetId) return;
            _pendingUpdates.Clear();
            if (res is JsonArray arr)
            {
                foreach (var u in arr)
                {
                    if (u?["projectId"]?.GetValue<string>() is { } pid) _pendingUpdates[pid] = u;
                }
            }
            UpdatesBanner.Text = _pendingUpdates.Count == 0
                ? "所有 Modrinth 资源均已是最新兼容版本。"
                : $"发现 {_pendingUpdates.Count} 项可更新资源！选中对应行后点击「更新所选」。";
            UpdateInstalledButtons();
        }
        catch (Exception ex)
        {
            if (seq != _installedSeq || _current?.Id != targetId) return;
            UpdatesBanner.Text = "检查更新失败：" + ex.Message;
        }
    }

    private async void UpdateSelected_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || _loadedInstalledInstanceId != _current.Id
            || InstalledListBox.SelectedItem is not InstalledRow row || string.IsNullOrEmpty(row.ProjectId))
        {
            _notify("请选择一条通过 Modrinth 安装的资源", true);
            return;
        }
        if (!_pendingUpdates.TryGetValue(row.ProjectId, out var upd))
        {
            _notify("请先点击「检查 Modrinth 更新」", true);
            return;
        }
        string targetId = _current.Id;
        try
        {
            var res = await _rpc.CallAsync([
                "resources-update", targetId, ResourceType(_current)!,
                row.ProjectId, upd["latestVersionId"]?.GetValue<string>() ?? "", "--confirm"
            ]);
            _notify("已更新到 v" + (res?["versionNumber"]?.GetValue<string>() ?? ""), false);
            if (_current?.Id == targetId)
            {
                _pendingUpdates.Remove(row.ProjectId);
                await RefreshInstalledAsync();
            }
        }
        catch (Exception ex) { _notify("更新失败：" + ex.Message, true); }
    }

    private async void Rollback_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || _loadedInstalledInstanceId != _current.Id
            || InstalledListBox.SelectedItem is not InstalledRow row || !row.CanRollback)
        {
            _notify("请选择带 [可回滚] 标记的资源", true);
            return;
        }
        string targetId = _current.Id;
        try
        {
            await _rpc.CallAsync(["resources-rollback", targetId, ResourceType(_current)!, row.ProjectId]);
            _notify($"已回滚 {row.Title} 至上一快照版本", false);
            if (_current?.Id == targetId) await RefreshInstalledAsync();
        }
        catch (Exception ex) { _notify("回滚失败：" + ex.Message, true); }
    }

    private async void ImportJar_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || ResourceType(_current) is not { } type) return;
        string targetId = _current.Id;
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "选择可信本地 JAR", Filter = "JAR (*.jar)|*.jar" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var res = await _rpc.CallAsync(["resources-import", targetId, type, dlg.FileName, "--trusted-jar"]);
            _notify("已导入：" + (res?.GetValue<string>() ?? ""), false);
            if (_current?.Id == targetId) await RefreshInstalledAsync();
        }
        catch (Exception ex) { _notify("导入失败：" + ex.Message, true); }
    }

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || _loadedInstalledInstanceId != _current.Id || InstalledListBox.SelectedItem is not InstalledRow row) return;
        string targetId = _current.Id;
        string baseName = row.Enabled ? row.File : row.File[..^".disabled".Length];
        try
        {
            var res = await _rpc.CallAsync(["resources-remove", targetId, ResourceType(_current)!, baseName]);
            _notify("已移入回收区：" + (res?.GetValue<string>() ?? ""), false);
            if (_current?.Id == targetId) await RefreshInstalledAsync();
        }
        catch (Exception ex) { _notify(ex.Message, true); }
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await SearchMarketplaceAsync();

    internal async Task SearchMarketplaceAsync()
    {
        if (_current == null || ResourceType(_current) == null)
        {
            _notify("当前实例类型不支持 Modrinth 搜索", true);
            return;
        }
        string targetId = _current.Id;
        long seq = ++_searchSeq;
        _versionsSeq++;
        _loadedVersionProjectId = null;
        _loadedVersionInstanceId = null;
        SearchListBox.SelectedItem = null;
        SearchListBox.ItemsSource = null;
        ReleaseCombo.SelectedItem = null;
        ReleaseCombo.ItemsSource = null;
        UpdateMarketInstallButton();
        MarketHintText.Text = "正在搜索 Modrinth…";

        try
        {
            string mc = MinecraftVersion(_current);
            var res = await _rpc.CallAsync(["modrinth-search", SearchBox.Text.Trim(), mc, _current.Provider]);
            if (seq != _searchSeq || _current?.Id != targetId) return;

            var hits = new List<HitRow>();
            if (res is JsonArray arr)
            {
                string loaderLabel = $"{_current.ProviderLabel} {mc}";
                foreach (var h in arr)
                {
                    if (h == null) continue;
                    var cats = new List<string>();
                    if (h["display_categories"] is JsonArray dc)
                    {
                        foreach (var c in dc)
                        {
                            string? cv = c?.GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(cv)) cats.Add(cv);
                        }
                    }
                    else if (h["categories"] is JsonArray ca)
                    {
                        foreach (var c in ca)
                        {
                            string? cv = c?.GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(cv)) cats.Add(cv);
                        }
                    }
                    hits.Add(new HitRow(
                        h["project_id"]?.GetValue<string>() ?? "",
                        h["slug"]?.GetValue<string>() ?? "",
                        h["title"]?.GetValue<string>() ?? "",
                        h["description"]?.GetValue<string>() ?? "",
                        h["downloads"]?.GetValue<long>() ?? 0,
                        h["server_side"]?.GetValue<string>() ?? "unknown",
                        string.Join(" / ", cats.Take(2)),
                        h["date_modified"]?.GetValue<string>() ?? "",
                        h["icon_url"]?.GetValue<string>() ?? "",
                        loaderLabel
                    ));
                }
            }
            _allMarketHits = hits;
            ApplyMarketFilter();
        }
        catch (Exception ex)
        {
            if (seq != _searchSeq || _current?.Id != targetId) return;
            MarketHintText.Text = "Modrinth 搜索失败：" + ex.Message;
            _notify("Modrinth 搜索失败：" + ex.Message, true);
        }
    }

    private void Category_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SearchListBox == null) return;
        ApplyMarketFilter();
    }

    private void ResetMarket_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        CategoryCombo.SelectedIndex = 0;
        _allMarketHits = [];
        SearchListBox.SelectedItem = null;
        SearchListBox.ItemsSource = null;
        ReleaseCombo.SelectedItem = null;
        ReleaseCombo.ItemsSource = null;
        _loadedVersionProjectId = null;
        _loadedVersionInstanceId = null;
        UpdateMarketInstallButton();
        MarketHintText.Text = _current == null
            ? "未绑定实例。"
            : $"当前实例：{_current.ProviderLabel} {_current.Version} · 输入关键词后点击搜索";
    }

    private void ApplyMarketFilter()
    {
        string filterTag = (CategoryCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
        var filtered = string.IsNullOrWhiteSpace(filterTag)
            ? _allMarketHits
            : _allMarketHits.Where(h => h.Categories.Contains(filterTag, StringComparison.OrdinalIgnoreCase)).ToList();
        SearchListBox.ItemsSource = filtered;
        MarketHintText.Text = $"找到 {filtered.Count} 条兼容结果，点击项目加载版本。";
    }

    private async void Hit_Selected(object sender, SelectionChangedEventArgs e)
    {
        // Immediately clear previous project's versions and disable install until the new project's versions arrive
        long seq = ++_versionsSeq;
        _loadedVersionProjectId = null;
        _loadedVersionInstanceId = null;
        ReleaseCombo.SelectedItem = null;
        ReleaseCombo.ItemsSource = null;
        UpdateMarketInstallButton();

        if (_current == null || SearchListBox.SelectedItem is not HitRow hit) return;
        string targetId = _current.Id;
        string targetProject = hit.ProjectId;
        MarketHintText.Text = $"正在加载「{hit.Title}」的兼容版本…";

        try
        {
            string mc = MinecraftVersion(_current);
            var res = await _rpc.CallAsync(["modrinth-versions", targetProject, mc, _current.Provider]);
            if (seq != _versionsSeq || _current?.Id != targetId
                || SearchListBox.SelectedItem is not HitRow curHit || curHit.ProjectId != targetProject)
            {
                return;
            }

            var list = new List<ReleaseRow>();
            if (res is JsonArray arr)
            {
                foreach (var v in arr)
                {
                    if (v == null) continue;
                    list.Add(new ReleaseRow(
                        v["id"]?.GetValue<string>() ?? "",
                        v["version_number"]?.GetValue<string>() ?? "",
                        v["version_type"]?.GetValue<string>() ?? "release"
                    ));
                }
            }
            _loadedVersionInstanceId = targetId;
            _loadedVersionProjectId = targetProject;
            ReleaseCombo.ItemsSource = list;
            if (list.Count > 0) ReleaseCombo.SelectedIndex = 0;
            MarketHintText.Text = list.Count > 0
                ? $"「{hit.Title}」共 {list.Count} 个兼容版本"
                : $"「{hit.Title}」暂无匹配当前核心和版本的发布版";
            UpdateMarketInstallButton();
        }
        catch (Exception ex)
        {
            if (seq != _versionsSeq || _current?.Id != targetId) return;
            MarketHintText.Text = "加载项目版本失败：" + ex.Message;
            _notify("加载项目版本失败：" + ex.Message, true);
            UpdateMarketInstallButton();
        }
    }

    private async void InstallMarket_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || SearchListBox.SelectedItem is not HitRow hit || ReleaseCombo.SelectedItem is not ReleaseRow ver
            || _loadedVersionInstanceId != _current.Id || _loadedVersionProjectId != hit.ProjectId)
        {
            _notify("请等待当前选中项目的兼容版本加载完成", true);
            return;
        }
        string confirm = hit.ServerSide is "required" or "optional" ? "--confirm" : "--confirm-unknown";
        var args = new List<string> { "resources-install-async", _current.Id, ResourceType(_current)!, hit.ProjectId, ver.Id, confirm };
        if (WithDepsCheck.IsChecked == true) args.Add("--with-deps");
        try
        {
            await _rpc.CallAsync(args);
            _notify($"已加入后台安装队列：{hit.Title}", false);
            _onTaskSubmitted();
        }
        catch (Exception ex) { _notify("提交安装失败：" + ex.Message, true); }
    }

    private static string? ResourceType(InstanceItem item) => item.Provider switch
    {
        "paper" => "plugins",
        "fabric" or "forge" or "neoforge" or "custom" => "mods",
        _ => null
    };

    private static string MinecraftVersion(InstanceItem item) => item.Provider switch
    {
        "paper" or "fabric" => item.Version.Split('@')[0],
        "forge" => item.Version.Split('-')[0],
        "neoforge" => item.Version.Split('.') is { Length: >= 2 } p
            ? (p[1] == "0" ? $"1.{p[0]}" : $"1.{p[0]}.{p[1]}") : item.Version,
        _ => item.Version
    };
}
