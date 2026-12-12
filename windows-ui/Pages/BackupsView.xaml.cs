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
        public override string ToString()
        {
            string ts = CreatedAt.Length >= 19 ? CreatedAt[..19].Replace('T', ' ') : CreatedAt;
            string dims = WorldDirs.Count > 0 ? $" [{string.Join(", ", WorldDirs)}]" : "";
            string notePart = string.IsNullOrWhiteSpace(Note) ? "" : $" · 备注：{Note}";
            return $"{ts}  |  {WorldName}{dims}  |  {SizeBytes / 1024.0:F1} KiB{notePart}  ({File})";
        }
    }

    public BackupsView(IRpcClient rpc, Action<string, bool> notify, Action onTaskSubmitted, Grid? overlayHost = null)
    {
        InitializeComponent();
        _rpc = rpc;
        _notify = notify;
        _onTaskSubmitted = onTaskSubmitted;
        _overlayHost = overlayHost;
        UpdateActionButtons();
    }

    public IReadOnlyList<FrameworkElement> GetAnimationModules() => [InfoGroup, ToolbarGroup, BackupListBox];

    public void BindInstance(InstanceItem? item, bool forceSwitch)
    {
        bool switched = forceSwitch || _current?.Id != item?.Id;
        _current = item;
        if (!switched) return;

        _loadedInstanceId = null;
        _loadSeq++;
        NoteBox.Clear();
        BackupListBox.SelectedItem = null;
        BackupListBox.ItemsSource = null;
        UpdateActionButtons();

        if (item == null)
        {
            InfoGroup.Text = "未选择实例，请先在列表或上方选择器中选择实例。";
            return;
        }

        InfoGroup.Text = $"正在读取「{item.Name}」的备份列表…（备份与恢复要求服务器处于停服状态）";
        _ = RefreshAsync();
    }

    private void BackupList_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateActionButtons();

    private void UpdateActionButtons()
    {
        bool hasInstance = _current != null;
        bool loadedForCurrent = hasInstance && _loadedInstanceId == _current!.Id;
        bool hasSelection = loadedForCurrent && BackupListBox.SelectedItem is BackupRow;
        CreateBackupBtn.IsEnabled = hasInstance;
        RefreshBackupBtn.IsEnabled = hasInstance;
        RestoreBackupBtn.IsEnabled = hasSelection;
        DeleteBackupBtn.IsEnabled = hasSelection;
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => _ = RefreshAsync();

    public async Task RefreshAsync()
    {
        if (_current == null) return;
        string targetId = _current.Id;
        string targetName = _current.Name;
        long seq = ++_loadSeq;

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
            _loadedInstanceId = targetId;
            InfoGroup.Text = $"「{targetName}」共 {rows.Count} 份世界备份（恢复前会自动为当前世界创建保护快照）。";
            UpdateActionButtons();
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

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null) return;
        string targetId = _current.Id;
        try
        {
            var res = await _rpc.CallAsync(["backup-create-async", targetId, NoteBox.Text.Trim()]);
            if (_current?.Id == targetId) NoteBox.Clear();
            _notify("已加入后台备份队列：" + (res?["title"]?.GetValue<string>() ?? ""), false);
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
