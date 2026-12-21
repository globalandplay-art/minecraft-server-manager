using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Controls;
using Msl.Desktop.Services;

namespace Msl.Desktop.Pages;

public partial class ConfigView : UserControl
{
    private sealed record ConfigDraft(
        string Name, string Port, string Mem, string MaxPlayers, string Motd,
        string Gamemode, string Difficulty, string World, string Seed,
        bool Pvp, bool Whitelist, bool Flight, bool Hardcore, bool Online,
        bool AutoRestart, string MaxRestarts, string Retention
    );

    private readonly IRpcClient _rpc;
    private readonly Action<string, bool> _notify;
    private readonly Func<Task> _refreshInstances;

    private InstanceItem? _current;
    private string? _loadedInstanceId;
    private long _loadSeq;
    private bool _suppressDirty;
    private bool _isDirty;
    private long _editRevision;
    private readonly Dictionary<string, ConfigDraft> _savedDrafts = new();
    private readonly Dictionary<string, long> _savedDraftRevisions = new();

    public bool HasUnsavedChanges => _isDirty && _loadedInstanceId != null && _loadedInstanceId == _current?.Id;
    public string? LoadedInstanceId => _loadedInstanceId;
    public string? BoundInstanceId => _current?.Id;

    private readonly Grid? _dialogHost;
    private bool _saving;
    private bool _restoredDraft;
    private bool _connected=true;
    public void SetConnected(bool value) { if (_connected!=value) { _connected=value; UpdateSave(); } }
    private void UpdateSave()
    {
        UndoBtn.IsEnabled = !_saving && HasUnsavedChanges;
        ReloadConfigBtn.IsEnabled = !_saving && _current != null;
        string? issue=HasUnsavedChanges ? Invalid(CaptureForm()) : null;
        SaveConfigBtn.Content=_saving?"保存中…":"保存设置";
        SaveConfigBtn.IsEnabled = _connected && issue==null && !_saving && HasUnsavedChanges && _current?.State == "STOPPED";
        if (!_connected) { ConfigStatusText.Text="连接中断，已保留草稿"; return; }
        if (issue!=null) {ConfigStatusText.Text=issue;return;}
        if (_current == null || _loadedInstanceId != _current.Id) return;
        ConfigStatusText.Text = _current.State != "STOPPED"
            ? (_isDirty ? "修改已保留，停服后可保存" : "停服后可保存更改")
            : _isDirty ? (_restoredDraft ? "已恢复未保存的草稿" : "修改尚未保存") : "配置已载入";
    }

    public ConfigView(IRpcClient rpc, Action<string, bool> notify, Func<Task> refreshInstances, Action<string, string> sendCommand, Grid? dialogHost = null)
    {
        InitializeComponent();
        _rpc = rpc;
        _dialogHost = dialogHost;
        InitControls();
        _notify = notify;
        _refreshInstances = refreshInstances;

        foreach (var tb in new[] { NameBox, PortBox, MemBox, MaxPlayersBox, MotdBox, WorldBox, SeedBox, MaxRestartBox })
        {
            tb.TextChanged += (_, _) => MarkDirty();
        }
        GamemodeBox.SelectionChanged += (_, _) => MarkDirty();
        DifficultyBox.SelectionChanged += (_, _) => MarkDirty();
        foreach (var cb in new[] { PvpCheck, WhitelistCheck, FlightCheck, HardcoreCheck, OnlineCheck, AutoRestartCheck })
        {
            cb.Checked += (_, _) => MarkDirty();
            cb.Unchecked += (_, _) => MarkDirty();
        }
    }

    private void MarkDirty()
    {
        if (_suppressDirty || _loadedInstanceId == null || _loadedInstanceId != _current?.Id) return;
        _restoredDraft = false;
        _isDirty = !_baseline.TryGetValue(_loadedInstanceId, out var saved) || saved != CaptureForm();
        if (!_isDirty) _savedDrafts.Remove(_loadedInstanceId);
        _editRevision++;
        _savedDraftRevisions[_loadedInstanceId] = _editRevision;
        if (_saving) _savedDrafts[_loadedInstanceId]=CaptureForm();
        UpdateSave();
    }

    public void PreserveCurrentDraft()
    {
        if (_loadedInstanceId != null)
        {
            _savedDrafts[_loadedInstanceId] = CaptureForm();
            _savedDraftRevisions[_loadedInstanceId] = _editRevision;
        }
    }

    public void DiscardCurrentDraft()
    {
        if (_loadedInstanceId != null)
        {
            _savedDrafts.Remove(_loadedInstanceId);
            _savedDraftRevisions.Remove(_loadedInstanceId);
        }
        if (_current != null)
        {
            _savedDrafts.Remove(_current.Id);
            _savedDraftRevisions.Remove(_current.Id);
        }
        _isDirty = false;
        _editRevision++;
    }

    public IReadOnlyList<FrameworkElement> GetAnimationModules() => ConfigGroup.Children.OfType<FrameworkElement>().ToArray();

    public void BindInstance(InstanceItem? item, bool forceSwitch)
    {
        bool switched = forceSwitch || _current?.Id != item?.Id;
        if (switched && _isDirty && _loadedInstanceId != null && _loadedInstanceId != item?.Id)
        {
            // Automatically preserve dirty draft even when leaving via Back_Click, list view, or primary navigation.
            PreserveCurrentDraft();
        }
        _current = item;
        if (!switched) { UpdateSave(); return; }

        // Immediately end previous instance's submittable state and clear transient player/say targets
        _loadedInstanceId = null;
        _restoredDraft = false;
        _isDirty = false;
        _editRevision++;
        _loadSeq++;
        SaveConfigBtn.IsEnabled = false;

        if (item == null)
        {
            ReloadConfigBtn.IsEnabled = false;
            ClearConfigInputs();
            ConfigStatusText.Text = "未绑定实例，无法读取或保存配置";
            return;
        }

        ReloadConfigBtn.IsEnabled = true;
        if (_savedDrafts.TryGetValue(item.Id, out var draft))
        {
            ApplyDraft(draft);
            _restoredDraft = true;
            _loadedInstanceId = item.Id;
            _isDirty = !_baseline.TryGetValue(item.Id,out var original) || original!=draft;
            _editRevision = _savedDraftRevisions.TryGetValue(item.Id, out var rev) ? rev : (_editRevision + 1);
            UpdateSave();
            
            return;
        }

        ClearConfigInputs();
        _ = LoadAsync();
    }

    private void ClearConfigInputs()
    {
        _suppressDirty = true;
        NameBox.Text = "";
        PortBox.Text = "";
        MemBox.Text = "";
        MaxPlayersBox.Text = "";
        MotdBox.Text = "";
        WorldBox.Text = "";
        SeedBox.Text = "";
        _suppressDirty = false;
    }

    private void Reload_Click(object sender, RoutedEventArgs e) => _ = ReloadFromMenuAsync();

    internal async Task ReloadFromMenuAsync()
    {
        if (!ReloadConfigBtn.IsEnabled) return;
        if (_current == null || _saving) return;
        var id = _current.Id;
        if (HasUnsavedChanges)
        {
            if (_dialogHost == null) return;
            OverlayHelper.ShowConfirm(_dialogHost, "重新读取配置？", $"将放弃「{_current.Name}」尚未保存的修改。", "放弃并读取", true, () =>
            {
                if (_current?.Id != id || _saving) return;
                _savedDrafts.Remove(id);
                _ = LoadAsync();
            });
            return;
        }
        _savedDrafts.Remove(id);
        await LoadAsync();
    }

    public async Task LoadAsync()
    {
        if (_current == null) return;
        string targetId = _current.Id;
        long seq = ++_loadSeq;
        _loadedInstanceId = null;
        _restoredDraft = false;
        _isDirty = false;
        SaveConfigBtn.IsEnabled = false;
        ConfigStatusText.Text = $"正在读取「{_current.Name}」配置…";

        try
        {
            var res = await _rpc.CallAsync(["config-get", targetId]);
            if (seq != _loadSeq || _current?.Id != targetId || res == null) return;

            var inst = res["instance"];
            var props = res["properties"];
            var ops = res["ops"];

            _suppressDirty = true;
            NameBox.Text = inst?["name"]?.GetValue<string>() ?? "";
            PortBox.Text = (inst?["port"]?.GetValue<int>() ?? 25565).ToString();
            MemBox.Text = (inst?["memoryMiB"]?.GetValue<int>() ?? 2048).ToString();
            MaxPlayersBox.Text = props?["max-players"]?.GetValue<string>() ?? "20";
            MotdBox.Text = props?["motd"]?.GetValue<string>() ?? "";
            WorldBox.Text = props?["level-name"]?.GetValue<string>() ?? "world";
            SeedBox.Text = props?["level-seed"]?.GetValue<string>() ?? "";
            SelectComboText(GamemodeBox, props?["gamemode"]?.GetValue<string>() ?? "survival");
            SelectComboText(DifficultyBox, props?["difficulty"]?.GetValue<string>() ?? "normal");

            PvpCheck.IsChecked = (props?["pvp"]?.GetValue<string>() ?? "true") == "true";
            WhitelistCheck.IsChecked = (props?["white-list"]?.GetValue<string>() ?? "false") == "true";
            FlightCheck.IsChecked = (props?["allow-flight"]?.GetValue<string>() ?? "false") == "true";
            HardcoreCheck.IsChecked = (props?["hardcore"]?.GetValue<string>() ?? "false") == "true";
            OnlineCheck.IsChecked = (props?["online-mode"]?.GetValue<string>() ?? "true") == "true";

            AutoRestartCheck.IsChecked = ops?["autoRestart"]?.GetValue<bool>() ?? false;
            MaxRestartBox.Text = (ops?["maxAutoRestarts"]?.GetValue<int>() ?? 3).ToString();
            _loadedBackupRetention = ops?["backupRetention"]?.GetValue<int>() ?? 10;
            _suppressDirty = false;

            _loadedInstanceId = targetId;
            _baseline[targetId] = CaptureForm();
            _isDirty = false;
            _editRevision++;
            bool running = _current.IsActive;
            UpdateSave();
            ConfigStatusText.Text = running
                ? "服务器运行中，停服后可保存更改"
                : $"已载入「{_current.Name}」配置";
        }
        catch (Exception ex)
        {
            if (seq != _loadSeq || _current?.Id != targetId) return;
            _loadedInstanceId = null;
            SaveConfigBtn.IsEnabled = false;
            ConfigStatusText.Text = $"读取配置失败：{ex.Message} · 请点击「重新读取」重试";
            _notify("读取配置失败：" + ex.Message, true);
        }
    }

    private int _loadedBackupRetention = 10;

    private ConfigDraft CaptureForm() => new(
        NameBox.Text, PortBox.Text, MemBox.Text, MaxPlayersBox.Text, MotdBox.Text,
        GetComboTagOrContent(GamemodeBox, "survival"),
        GetComboTagOrContent(DifficultyBox, "normal"),
        WorldBox.Text, SeedBox.Text,
        PvpCheck.IsChecked == true, WhitelistCheck.IsChecked == true,
        FlightCheck.IsChecked == true, HardcoreCheck.IsChecked == true, OnlineCheck.IsChecked == true,
        AutoRestartCheck.IsChecked == true, MaxRestartBox.Text, _loadedBackupRetention.ToString()
    );

    private void ApplyDraft(ConfigDraft d)
    {
        _suppressDirty = true;
        NameBox.Text = d.Name;
        PortBox.Text = d.Port;
        MemBox.Text = d.Mem;
        MaxPlayersBox.Text = d.MaxPlayers;
        MotdBox.Text = d.Motd;
        SelectComboText(GamemodeBox, d.Gamemode);
        SelectComboText(DifficultyBox, d.Difficulty);
        WorldBox.Text = d.World;
        SeedBox.Text = d.Seed;
        PvpCheck.IsChecked = d.Pvp;
        WhitelistCheck.IsChecked = d.Whitelist;
        FlightCheck.IsChecked = d.Flight;
        HardcoreCheck.IsChecked = d.Hardcore;
        OnlineCheck.IsChecked = d.Online;
        AutoRestartCheck.IsChecked = d.AutoRestart;
        MaxRestartBox.Text = d.MaxRestarts;
        if (int.TryParse(d.Retention, out int ret)) _loadedBackupRetention = ret;
        _suppressDirty = false;
    }

    private static string GetComboTagOrContent(ComboBox box, string fallback)
    {
        if (box.SelectedItem is ComboBoxItem cbi)
        {
            return cbi.Tag?.ToString() ?? cbi.Content?.ToString() ?? fallback;
        }
        return fallback;
    }

    private static void SelectComboText(ComboBox box, string value)
    {
        foreach (var item in box.Items)
        {
            if (item is ComboBoxItem cbi &&
                (string.Equals(cbi.Tag?.ToString(), value, StringComparison.OrdinalIgnoreCase)
                 || string.Equals(cbi.Content?.ToString(), value, StringComparison.OrdinalIgnoreCase)))
            {
                box.SelectedItem = cbi;
                return;
            }
        }
        if (box.Items.Count > 0) box.SelectedIndex = 0;
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || _loadedInstanceId == null || _loadedInstanceId != _current.Id)
        {
            _notify("当前配置尚未完成加载或与实例不一致，无法保存", true);
            return;
        }
        if (!_connected || _saving || !_isDirty || _current.State != "STOPPED") return;
        var submitted = CaptureForm();
        if (Invalid(submitted) is {} error) { _notify(error,true); return; }
        _saving = true;
        UpdateSave();
        string saveTargetId = _loadedInstanceId;
        long submittedRevision = _editRevision;
        try
        {
            if (_baseline.TryGetValue(saveTargetId, out var previous) && previous.World != submitted.World)
            {
                var result = await _rpc.CallAsync(["world-check",saveTargetId,submitted.World]);
                if (_current?.Id != saveTargetId || _editRevision != submittedRevision || _dialogHost == null) return;
                string action = result?["exists"]?.GetValue<bool>() == true ? "切换到已有世界" : "下次启动将创建新世界";
                if (_confirmedWorld != (saveTargetId,submitted.World))
                {
                    OverlayHelper.ShowConfirm(_dialogHost,"切换世界？",action+"，旧世界会保留。建议先备份。","确认保存",true,() =>
                    {
                        if (_current?.Id == saveTargetId && CaptureForm() == submitted)
                        { _confirmedWorld = (saveTargetId,submitted.World); Save_Click(sender,e); }
                    });
                    return;
                }
                _confirmedWorld = default;
            }
            var payload = new
            {
                name = NameBox.Text.Trim(),
                port = int.Parse(PortBox.Text.Trim()),
                memoryMiB = int.Parse(MemBox.Text.Trim()),
                properties = new Dictionary<string, string>
                {
                    ["motd"] = MotdBox.Text,
                    ["max-players"] = MaxPlayersBox.Text.Trim(),
                    ["gamemode"] = GetComboTagOrContent(GamemodeBox, "survival"),
                    ["difficulty"] = GetComboTagOrContent(DifficultyBox, "normal"),
                    ["level-name"] = WorldBox.Text.Trim(),
                    ["level-seed"] = SeedBox.Text.Trim(),
                    ["pvp"] = (PvpCheck.IsChecked == true).ToString().ToLowerInvariant(),
                    ["white-list"] = (WhitelistCheck.IsChecked == true).ToString().ToLowerInvariant(),
                    ["allow-flight"] = (FlightCheck.IsChecked == true).ToString().ToLowerInvariant(),
                    ["hardcore"] = (HardcoreCheck.IsChecked == true).ToString().ToLowerInvariant(),
                    ["online-mode"] = (OnlineCheck.IsChecked == true).ToString().ToLowerInvariant()
                },
                ops = new
                {
                    autoRestart = AutoRestartCheck.IsChecked == true,
                    maxAutoRestarts = int.Parse(MaxRestartBox.Text.Trim()),
                    backupRetention = _loadedBackupRetention
                }
            };
            string json = JsonSerializer.Serialize(payload);
            await _rpc.CallAsync(["config-save", saveTargetId, json]);
            _baseline[saveTargetId] = submitted;
            if (_current?.Id == saveTargetId && _loadedInstanceId == saveTargetId)
            {
                if (CaptureForm() == submitted)
                {
                    _savedDrafts.Remove(saveTargetId);
                    _savedDraftRevisions.Remove(saveTargetId);
                    _isDirty = false;
                    ConfigStatusText.Text = $"已保存「{_current.Name}」配置（下次启动生效）";
                }
                else
                {
                    // Edits typed while save RPC was in flight must remain marked unsaved
                    _isDirty = true;
                    _savedDrafts[saveTargetId] = CaptureForm();
                    _savedDraftRevisions[saveTargetId] = _editRevision;
                    ConfigStatusText.Text = "配置已保存，但保存期间新输入的修改尚未保存";
                }
            }
            else if (!_savedDraftRevisions.TryGetValue(saveTargetId, out var storedRev) || storedRev <= submittedRevision)
            {
                _savedDrafts.Remove(saveTargetId);
                _savedDraftRevisions.Remove(saveTargetId);
            }
            _notify("配置已保存（下次启动生效）", false);
            await _refreshInstances();
        }
        catch (Exception ex) { _notify("保存配置失败：" + ex.Message, true); }
        finally { _saving = false; UpdateSave(); }
    }

    private readonly Dictionary<string,ConfigDraft> _baseline = new();
    private (string?,string?) _confirmedWorld;
    public event Action? ManageWhite;
    private void White_Click(object sender,RoutedEventArgs e) => ManageWhite?.Invoke();
    private void Undo_Click(object sender,RoutedEventArgs e)
    {
        if (_loadedInstanceId is {} id && !_saving && _baseline.TryGetValue(id,out var d))
        { ApplyDraft(d); MarkDirty(); }
    }
    private static string? Invalid(ConfigDraft d)
    {
        if (string.IsNullOrWhiteSpace(d.Name)) return "请输入服务器名称";
        if (!int.TryParse(d.Port,out int p) || p is <1024 or >65535) return "端口范围为 1024～65535";
        if (!int.TryParse(d.Mem,out int m) || m is <512 or >65536) return "内存范围为 512～65536 MiB";
        if (!int.TryParse(d.MaxPlayers,out int n) || n is <1 or >1000) return "玩家人数范围为 1～1000";
        if (!int.TryParse(d.MaxRestarts,out int k) || k is <0 or >5) return "重启次数范围为 0～5";
        if (string.IsNullOrWhiteSpace(d.World) || d.World.Trim()!=d.World || d.World is "." or ".." || d.World.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0) return "世界文件夹名称无效";
        return null;
    }
    private void Step_Click(object sender,RoutedEventArgs e)
    {
        var tag=((Button)sender).Tag.ToString()!;
        bool players=tag.StartsWith("players");
        var box=players?MaxPlayersBox:MaxRestartBox;
        if (int.TryParse(box.Text,out var n)) box.Text=Math.Clamp((long)n+(tag.EndsWith("+")?1:-1),players?1:0,players?1000:5).ToString();
    }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct PhysicalMemory
    {
        public uint Size, Load;
        public ulong Total, Available, Page, FreePage, Virtual, FreeVirtual, Extended;
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref PhysicalMemory status);
    private void InitControls()
    {
        bool syncing=false;
        MemBox.TextChanged+=(_,_)=>{
            if (!int.TryParse(MemBox.Text,out var value)) return;
            syncing=true; Memory.Value=value; syncing=false;
            var mem=new PhysicalMemory { Size=64 };
            if (GlobalMemoryStatusEx(ref mem))
            {
                var available=mem.Available/1048576;
                MemoryHint.Text=$"可用 {available} MiB · 共 {mem.Total/1048576} MiB"+((long)value>(long)available?" · 超出当前可用内存":"");
            }
        };
        Memory.ValueChanged+=(_,_)=>{if(!syncing) MemBox.Text=Math.Round(Memory.Value).ToString();};
        OnlineCheck.Unchecked+=(_,_)=>{
            if (_suppressDirty || _current == null || _loadedInstanceId != _current.Id) return;
            var id=_current.Id;
            OnlineCheck.IsChecked=true;
            if (_dialogHost!=null) OverlayHelper.ShowConfirm(_dialogHost,"关闭正版验证？",
                "服务器将不再验证正版账户，玩家可能冒用他人身份。UUID、权限与存档归属可能变化，白名单不能替代身份验证。保存设置后生效。","确认关闭",true,()=>{
                    if (_current?.Id!=id || _loadedInstanceId!=id) return;
                    _suppressDirty=true; OnlineCheck.IsChecked=false; _suppressDirty=false; MarkDirty();
                });
        };
    }
    private async void OpenWorld_Click(object sender,RoutedEventArgs e)
    {
        if (_loadedInstanceId is not {} id) return;
        var name=WorldBox.Text;
        try {
            var v=await _rpc.CallAsync(["world-check",id,name]);
            if (_current?.Id!=id || name!=WorldBox.Text) return;
            if (v?["exists"]?.GetValue<bool>()!=true) { _notify("世界目录尚未创建",true); return; }
            var dir=v!["path"]!.GetValue<string>();
            if (System.IO.Directory.Exists(dir)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir){UseShellExecute=true});
        } catch { _notify("无法打开世界目录，请检查目录名称和连接",true); }
    }
}