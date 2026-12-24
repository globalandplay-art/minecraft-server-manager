using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using Msl.Desktop.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Services;

namespace Msl.Desktop.Pages;

public partial class BackupsView : UserControl
{
    private readonly IRpcClient _rpc;
    private readonly Action<string, bool> _notify;
    private readonly Action _onTaskSubmitted;
    private readonly Grid? _overlayHost;

    private InstanceItem? _current;
    private string? _loadedInstanceId;
    private long _loadSeq;

    public sealed record BackupRow(string File, string CreatedAt, string WorldName, long SizeBytes, string Note, IReadOnlyList<string> WorldDirs)
    {
        public string FormattedTime => DateTimeOffset.TryParse(CreatedAt, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var time)
            ? time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : CreatedAt;
        public string DisplayTitle => string.IsNullOrWhiteSpace(Note) ? FormattedTime : Note;
        public string SourceTag => Note.Contains("自动") ? "自动备份" : "手动备份";
        public string SizeDisplay => SizeBytes >= 1024 * 1024
            ? $"{SizeBytes / (1024.0 * 1024.0):F2} MB"
            : $"{SizeBytes / 1024.0:F1} KiB";
        public string MetaSummary
        {
            get
            {
                string dims = WorldDirs.Count > 0 ? string.Join("、", WorldDirs) : WorldName;
                return string.IsNullOrWhiteSpace(Note) ? dims : $"{FormattedTime}  ·  {dims}";
            }
        }

        public override string ToString()
        {
            string dims = WorldDirs.Count > 0 ? $" [{string.Join(", ", WorldDirs)}]" : "";
            string notePart = string.IsNullOrWhiteSpace(Note) ? "" : $" · 备注：{Note}";
            return $"{FormattedTime}  |  {WorldName}{dims}  |  {SizeDisplay}{notePart}  ({File})";
        }
    }

    public BackupsView(IRpcClient rpc, Action<string, bool> notify, Action onTaskSubmitted, Grid? overlayHost = null)
    {
        InitializeComponent();
        _rpc = rpc;
        _notify = notify;
        _onTaskSubmitted = onTaskSubmitted;
        _overlayHost = overlayHost;
        WorldBlockIconHost.Content = StatusBadgeHelper.CreateVersionBlockIcon("release", 32);
        UpdateActionButtons();
    }

    public IReadOnlyList<FrameworkElement> GetAnimationModules() => [CurrentWorldCard, HistoryCard, PolicyExpander];

    public void BindInstance(InstanceItem? item, bool forceSwitch)
    {
        bool switched = forceSwitch || _current?.Id != item?.Id;
        _current = item;
        if (!switched)
        {
            if (item != null)
            {
                CurrentWorldNameText.Text = string.IsNullOrWhiteSpace(item.LevelName) ? "world" : item.LevelName;
            }
            UpdateActionButtons();
            return;
        }

        _loadedInstanceId = null;
        _loadSeq++;
        BackupListBox.SelectedItem = null;
        BackupListBox.ItemsSource = null;
        BackupListBox.Visibility = Visibility.Collapsed;
        EmptyBackupText.Visibility = Visibility.Visible;
        EmptyBackupText.Text = "正在读取…";
        BackupCountText.Text = "";
        UpdateActionButtons();

        if (item == null)
        {
            CurrentWorldNameText.Text = "当前世界";
            InfoGroup.Text = "请先选择一个服务器实例";
            EmptyBackupText.Text = "暂无世界备份";
            return;
        }

        string activeWorld = string.IsNullOrWhiteSpace(item.LevelName) ? "world" : item.LevelName;
        CurrentWorldNameText.Text = activeWorld;
        InfoGroup.Text = "正在读取备份信息…";
        _ = RefreshAsync();
    }

    private void BackupList_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateActionButtons();

    private void AutoBackupCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (AutoBackupIntervalCombo == null || IntervalLabel == null || IntervalPanel == null) return;
        IntervalLabel.Visibility = IntervalPanel.Visibility = AutoBackupCheck.IsChecked == true
            ? Visibility.Visible : Visibility.Collapsed;
        bool loadedForCurrent = _current != null && _loadedInstanceId == _current.Id;
        AutoBackupIntervalCombo.IsEnabled = loadedForCurrent && AutoBackupCheck.IsChecked == true;
    }

    private void UpdateActionButtons()
    {
        bool hasInstance = _current != null;
        bool isRunning = _current?.IsActive == true;
        bool loadedForCurrent = hasInstance && _loadedInstanceId == _current!.Id;
        bool hasSelection = loadedForCurrent && BackupListBox.SelectedItem is BackupRow;

        CreateBackupBtn.IsEnabled = hasInstance;
        RefreshBackupBtn.IsEnabled = hasInstance;
        SavePolicyBtn.IsEnabled = loadedForCurrent;
        RetentionBox.IsEnabled = loadedForCurrent;
        AutoBackupCheck.IsEnabled = loadedForCurrent;
        AutoBackupIntervalCombo.IsEnabled = loadedForCurrent && AutoBackupCheck.IsChecked == true;
        RunningRestoreHint.Visibility = (isRunning && hasSelection) ? Visibility.Visible : Visibility.Collapsed;
        RestoreBackupBtn.IsEnabled = hasSelection && !isRunning;
        DeleteBackupBtn.IsEnabled = hasSelection;
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => _ = RefreshAsync();

    public void RefreshHistoryAfterTask()
    {
        if (_current != null) _ = RefreshAsync(historyOnly: _loadedInstanceId == _current.Id);
    }

    public async Task RefreshAsync(bool historyOnly = false)
    {
        if (_current == null) return;
        string targetId = _current.Id;
        string targetName = _current.Name;
        long seq = ++_loadSeq;
        string? selectedFile = historyOnly ? (BackupListBox.SelectedItem as BackupRow)?.File : null;

        _loadedInstanceId = null;
        BackupListBox.SelectedItem = null;
        BackupListBox.ItemsSource = null;
        UpdateActionButtons();

        try
        {
            var res = await _rpc.CallAsync(["backup-list", targetId]);
            if (seq != _loadSeq || _current?.Id != targetId) return;

            var rows = new List<BackupRow>();
            if (res is JsonArray arr)
            {
                foreach (var n in arr)
                {
                    if (n == null) continue;
                    var dims = new List<string>();
                    if (n["worldDirs"] is JsonArray dArr)
                    {
                        foreach (var dn in dArr)
                        {
                            string? ds = dn?.GetValue<string>();
                            if (!string.IsNullOrWhiteSpace(ds)) dims.Add(ds);
                        }
                    }
                    rows.Add(new BackupRow(
                        n["file"]?.GetValue<string>() ?? "",
                        n["createdAt"]?.GetValue<string>() ?? "",
                        n["worldName"]?.GetValue<string>() ?? "world",
                        n["sizeBytes"]?.GetValue<long>() ?? 0,
                        n["note"]?.GetValue<string>() ?? "",
                        dims
                    ));
                }
            }
            BackupListBox.ItemsSource = rows;
            if (selectedFile != null) BackupListBox.SelectedItem = rows.FirstOrDefault(r => r.File == selectedFile);
            BackupListBox.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyBackupText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyBackupText.Text = "暂无世界备份";
            BackupCountText.Text = rows.Count > 0 ? $"共 {rows.Count} 份" : "";
            _loadedInstanceId = targetId;
            string activeWorld = string.IsNullOrWhiteSpace(_current.LevelName) ? "world" : _current.LevelName;
            CurrentWorldNameText.Text = activeWorld;
            if (rows.Count > 0)
            {
                InfoGroup.Text = $"最后备份：{rows[0].FormattedTime}（{rows[0].WorldName}）";
            }
            else
            {
                InfoGroup.Text = "点击「立即备份」保存当前世界";
            }
            UpdateActionButtons();

            try
            {
                if (historyOnly) return;
                var policy = await _rpc.CallAsync(["backup-policy-get", targetId]);
                if (seq == _loadSeq && _current?.Id == targetId && policy != null)
                {
                    ApplyPolicyUi(policy);
                }
            }
            catch
            {
                // Ignore policy load errors if older daemon
            }
        }
        catch (Exception ex)
        {
            if (seq != _loadSeq || _current?.Id != targetId) return;
            _loadedInstanceId = null;
            UpdateActionButtons();
            InfoGroup.Text = $"加载「{targetName}」备份失败：{ex.Message}";
            _notify("加载备份失败：" + ex.Message, true);
        }
    }

    private void ApplyPolicyUi(JsonNode policy)
    {
        int retention = policy["backupRetention"]?.GetValue<int>() ?? 10;
        bool enabled = policy["autoBackupEnabled"]?.GetValue<bool>() ?? false;
        int interval = policy["autoBackupIntervalMinutes"]?.GetValue<int>() ?? 60;
        string nextAt = policy["nextBackupAt"]?.GetValue<string>() ?? "";

        RetentionBox.Text = retention.ToString();
        AutoBackupCheck.IsChecked = enabled;
        SelectIntervalItem(interval);

        if (enabled && !string.IsNullOrWhiteSpace(nextAt) && DateTimeOffset.TryParse(nextAt, out var dt))
        {
            PolicyStatusText.Text = $"下次自动备份：{dt.LocalDateTime:MM-dd HH:mm}";
        }
        else
        {
            PolicyStatusText.Text = "";
        }
        AutoBackupIntervalCombo.IsEnabled = _current != null && _loadedInstanceId == _current.Id && enabled;
    }

    private void SelectIntervalItem(int minutes)
    {
        foreach (var obj in AutoBackupIntervalCombo.Items)
        {
            if (obj is ComboBoxItem cbi && int.TryParse(cbi.Tag?.ToString(), out int tagVal) && tagVal == minutes)
            {
                AutoBackupIntervalCombo.SelectedItem = cbi;
                return;
            }
        }
        AutoBackupIntervalCombo.SelectedIndex = 2; // 60 min fallback
    }

    private async void SavePolicy_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || _loadedInstanceId != _current.Id) return;
        if (!int.TryParse(RetentionBox.Text.Trim(), out int retention) || retention < 1 || retention > 100)
        {
            _notify("保留份数须为 1 至 100 之间的整数", true);
            return;
        }
        bool enabled = AutoBackupCheck.IsChecked == true;
        int interval = 60;
        if (AutoBackupIntervalCombo.SelectedItem is ComboBoxItem cbi && int.TryParse(cbi.Tag?.ToString(), out int tagVal))
        {
            interval = tagVal;
        }
        string targetId = _current.Id;
        SavePolicyBtn.IsEnabled = false;
        try
        {
            var policy = await _rpc.CallAsync([
                "backup-policy-save",
                targetId,
                retention.ToString(),
                enabled ? "true" : "false",
                interval.ToString()
            ]);
            if (_current?.Id == targetId && policy != null)
            {
                ApplyPolicyUi(policy);
            }
            _notify("已保存备份保留与定时策略", false);
        }
        catch (Exception ex)
        {
            _notify("保存备份策略失败：" + ex.Message, true);
        }
        finally
        {
            UpdateActionButtons();
        }
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null) return;
        string targetId = _current.Id;
        string targetName = _current.Name;

        if (_overlayHost != null)
        {
            OverlayHelper.ShowInputDialog(
                _overlayHost,
                "创建世界备份",
                $"为「{targetName}」创建世界备份。备注可选，留空将使用当前时间。",
                "例如：更新模组前",
                "立即备份",
                note => _ = SubmitCreateBackupAsync(targetId, note));
        }
        else
        {
            _ = SubmitCreateBackupAsync(targetId, "");
        }
    }

    private async Task SubmitCreateBackupAsync(string targetId, string note)
    {
        try
        {
            var res = await _rpc.CallAsync(["backup-create-async", targetId, note]);
            _notify("已开始备份：" + (res?["title"]?.GetValue<string>() ?? ""), false);
            _onTaskSubmitted();
        }
        catch (Exception ex) { _notify("创建备份失败：" + ex.Message, true); }
    }

    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || _loadedInstanceId != _current.Id || BackupListBox.SelectedItem is not BackupRow row)
        {
            _notify("请先等待当前实例备份列表载入并选择要恢复的备份", true);
            return;
        }
        string snapInstanceId = _current.Id;
        string snapInstanceName = _current.Name;
        string snapFile = row.File;
        long snapSeq = _loadSeq;

        JsonNode? preview;
        try
        {
            preview = await _rpc.CallAsync(["backup-restore-preview", snapInstanceId, snapFile]);
        }
        catch (Exception ex)
        {
            _notify("解析恢复目标失败：" + ex.Message, true);
            return;
        }

        if (_current?.Id != snapInstanceId || _loadedInstanceId != snapInstanceId || _loadSeq != snapSeq
            || BackupListBox.SelectedItem is not BackupRow afterRow || afterRow.File != snapFile)
        {
            return;
        }

        bool resolvable = preview?["resolvable"]?.GetValue<bool>() ?? false;
        if (!resolvable)
        {
            string reason = preview?["reason"]?.GetValue<string>() ?? "恢复范围不明确，无法执行恢复";
            if (_overlayHost != null)
            {
                OverlayHelper.ShowConfirm(
                    _overlayHost,
                    "无法恢复该备份",
                    $"目标实例：{snapInstanceName}\n备份文件：{snapFile}\n\n{reason}",
                    "知道了",
                    isDanger: true,
                    onConfirm: () => { });
            }
            _notify("无法恢复：" + reason, true);
            return;
        }

        string configuredWorld = preview?["configuredWorld"]?.GetValue<string>() ?? "world";
        string targetWorld = preview?["targetWorld"]?.GetValue<string>() ?? "";
        string expectedFingerprint = preview?["fingerprint"]?.GetValue<string>() ?? "";

        static List<string> ReadStrList(JsonNode? node)
        {
            var list = new List<string>();
            if (node is JsonArray arr)
            {
                foreach (var n in arr)
                {
                    string? s = n?.GetValue<string>();
                    if (!string.IsNullOrWhiteSpace(s)) list.Add(s);
                }
            }
            return list;
        }

        var affectedDirs = ReadStrList(preview?["affectedDirs"]);
        var dirsReplace = ReadStrList(preview?["dirsToReplace"]);
        var dirsMove = ReadStrList(preview?["dirsToMoveAway"]);
        var dirsCreate = ReadStrList(preview?["dirsToCreate"]);

        bool worldMismatch = !string.Equals(targetWorld, configuredWorld, StringComparison.OrdinalIgnoreCase);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"目标实例：{snapInstanceName}");
        sb.AppendLine($"备份文件：{snapFile}");
        sb.AppendLine($"当前配置世界（level-name）：{configuredWorld}");
        sb.AppendLine($"本次将覆盖的世界：{targetWorld}");
        sb.AppendLine($"受影响的维度目录：{(affectedDirs.Count > 0 ? string.Join("、", affectedDirs) : targetWorld)}");
        if (dirsReplace.Count > 0) sb.AppendLine($"  • 将替换现有目录：{string.Join("、", dirsReplace)}");
        if (dirsMove.Count > 0) sb.AppendLine($"  • 将移走旧维度目录：{string.Join("、", dirsMove)}");
        if (dirsCreate.Count > 0) sb.AppendLine($"  • 将新建目录：{string.Join("、", dirsCreate)}");
        sb.AppendLine();
        sb.Append("恢复前会自动为所有即将被替换或移走的现有目录创建保护快照。");
        if (worldMismatch)
        {
            sb.Append($"\n\n注意：本次恢复目标「{targetWorld}」与当前配置 level-name「{configuredWorld}」不同，恢复不会修改 level-name，启动服务器仍会加载「{configuredWorld}」。");
        }

        void Execute()
        {
            if (_current?.Id != snapInstanceId || _loadedInstanceId != snapInstanceId
                || BackupListBox.SelectedItem is not BackupRow currentRow || currentRow.File != snapFile)
            {
                _notify("操作目标已变化，已取消本次恢复提交", true);
                return;
            }
            _ = RunRestoreAsync(snapInstanceId, snapFile, expectedFingerprint);
        }

        if (_overlayHost != null)
        {
            OverlayHelper.ShowConfirm(
                _overlayHost,
                "确认恢复世界备份？",
                sb.ToString().TrimEnd(),
                "确认恢复",
                isDanger: false,
                onConfirm: Execute);
        }
        else
        {
            Execute();
        }
    }

    private async Task RunRestoreAsync(string instanceId, string file, string expectedFingerprint)
    {
        try
        {
            var fresh = await _rpc.CallAsync(["backup-restore-preview", instanceId, file]);
            bool freshOk = fresh?["resolvable"]?.GetValue<bool>() ?? false;
            string freshFp = fresh?["fingerprint"]?.GetValue<string>() ?? "";
            if (!freshOk)
            {
                string reason = fresh?["reason"]?.GetValue<string>() ?? "恢复范围已失效";
                _notify("恢复已中止：" + reason, true);
                if (_current?.Id == instanceId) await RefreshAsync();
                return;
            }
            if (!string.IsNullOrEmpty(expectedFingerprint) && freshFp != expectedFingerprint)
            {
                _notify("备份归档或恢复目标范围在确认后已发生变化，请重新确认恢复", true);
                if (_current?.Id == instanceId) await RefreshAsync();
                return;
            }

            await _rpc.CallAsync(string.IsNullOrEmpty(expectedFingerprint)
                ? ["backup-restore-async", instanceId, file]
                : ["backup-restore-async", instanceId, file, expectedFingerprint]);
            _notify("已提交后台恢复任务（旧世界将自动快照）", false);
            _onTaskSubmitted();
        }
        catch (Exception ex)
        {
            _notify("恢复失败：" + ex.Message, true);
            if (_current?.Id == instanceId) await RefreshAsync();
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || _loadedInstanceId != _current.Id || BackupListBox.SelectedItem is not BackupRow row)
        {
            _notify("请先选择要删除的备份", true);
            return;
        }
        string snapInstanceId = _current.Id;
        string snapInstanceName = _current.Name;
        string snapFile = row.File;

        void Execute()
        {
            if (_current?.Id != snapInstanceId || _loadedInstanceId != snapInstanceId
                || BackupListBox.SelectedItem is not BackupRow currentRow || currentRow.File != snapFile)
            {
                _notify("操作目标已变化，已取消本次删除提交", true);
                return;
            }
            _ = RunDeleteAsync(snapInstanceId, snapFile);
        }

        if (_overlayHost != null)
        {
            OverlayHelper.ShowConfirm(
                _overlayHost,
                "确认删除备份？",
                $"目标实例：{snapInstanceName}\n备份文件：{snapFile}\n\n删除后该备份文件将永久移除且无法恢复。",
                "确认删除",
                isDanger: true,
                onConfirm: Execute);
        }
        else
        {
            Execute();
        }
    }

    private async Task RunDeleteAsync(string instanceId, string file)
    {
        try
        {
            var res = await _rpc.CallAsync(["backup-delete", instanceId, file]);
            _notify(res?.GetValue<string>() ?? "已删除备份", false);
            if (_current?.Id == instanceId) await RefreshAsync();
        }
        catch (Exception ex) { _notify("删除失败：" + ex.Message, true); }
    }
}
