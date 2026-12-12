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
    private readonly Action<string, string> _sendCommand;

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
    private void UpdateSave()
    {
        SaveConfigBtn.IsEnabled = !_saving && HasUnsavedChanges && _current?.State == "STOPPED";
        if (_current == null || _loadedInstanceId != _current.Id) return;
        ConfigStatusText.Text = _current.State != "STOPPED"
            ? (_isDirty ? "修改已保留，停服后可保存" : "停服后可保存更改")
            : _isDirty ? "有未保存的修改" : "配置已载入";
    }

    public ConfigView(IRpcClient rpc, Action<string, bool> notify, Func<Task> refreshInstances, Action<string, string> sendCommand, Grid? dialogHost = null)
    {
        InitializeComponent();
        _rpc = rpc;
        _dialogHost = dialogHost;
        _notify = notify;
        _refreshInstances = refreshInstances;
        _sendCommand = sendCommand;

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
        PlayerBox.TextChanged += (_, _) => UpdatePlayerActionState();
        SayBox.TextChanged += (_, _) => UpdatePlayerActionState();
        UpdatePlayerActionState();
    }

    private void MarkDirty()
    {
        if (_suppressDirty || _loadedInstanceId == null || _loadedInstanceId != _current?.Id) return;
        _isDirty = true;
        _editRevision++;
        _savedDraftRevisions[_loadedInstanceId] = _editRevision;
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

    public IReadOnlyList<FrameworkElement> GetAnimationModules() => [ConfigGroup, PlayerGroup];

    public void BindInstance(InstanceItem? item, bool forceSwitch)
    {
        bool switched = forceSwitch || _current?.Id != item?.Id;
        if (switched && _isDirty && _loadedInstanceId != null && _loadedInstanceId != item?.Id)
        {
            // Automatically preserve dirty draft even when leaving via Back_Click, list view, or primary navigation.
            PreserveCurrentDraft();
        }
        _current = item;
        if (!switched) { UpdateSave(); UpdatePlayerActionState(); return; }

        // Immediately end previous instance's submittable state and clear transient player/say targets
        _loadedInstanceId = null;
        _isDirty = false;
        _editRevision++;
        _loadSeq++;
        SaveConfigBtn.IsEnabled = false;
        ClearPlayerInputs();
        UpdatePlayerActionState();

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
            _loadedInstanceId = item.Id;
            _isDirty = true;
            _editRevision = _savedDraftRevisions.TryGetValue(item.Id, out var rev) ? rev : (_editRevision + 1);
            UpdateSave();
            
            return;
        }

        ClearConfigInputs();
        _ = LoadAsync();
    }

    private void ClearPlayerInputs()
    {
        PlayerBox.Clear();
        SayBox.Clear();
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

    private void UpdatePlayerActionState()
    {
        bool hasInstance = _current?.State == "RUNNING";
        PlayerHint.Visibility = hasInstance ? Visibility.Collapsed : Visibility.Visible;
        bool hasPlayer = hasInstance && !string.IsNullOrWhiteSpace(PlayerBox.Text);
        WlAddBtn.IsEnabled = hasPlayer;
        WlRemBtn.IsEnabled = hasPlayer;
        OpAddBtn.IsEnabled = hasPlayer;
        OpRemBtn.IsEnabled = hasPlayer;
        KickBtn.IsEnabled = hasPlayer;
        BanBtn.IsEnabled = hasPlayer;
        SayBtn.IsEnabled = hasInstance && !string.IsNullOrWhiteSpace(SayBox.Text);
    }

    private void Reload_Click(object sender, RoutedEventArgs e)
    {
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
        _ = LoadAsync();
    }

    public async Task LoadAsync()
    {
        if (_current == null) return;
        string targetId = _current.Id;
        long seq = ++_loadSeq;
        _loadedInstanceId = null;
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
        if (_saving || !_isDirty || _current.State != "STOPPED") return;
        _saving = true;
        UpdateSave();
        string saveTargetId = _loadedInstanceId;
        long submittedRevision = _editRevision;
        try
        {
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
            if (_current?.Id == saveTargetId && _loadedInstanceId == saveTargetId)
            {
                if (_editRevision == submittedRevision)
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

    private void PlayerCmd_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || sender is not Button btn || btn.Tag is not string prefix) return;
        string player = PlayerBox.Text.Trim();
        if (string.IsNullOrEmpty(player)) { _notify("请先输入玩家 ID", true); return; }
        if (_current.State != "RUNNING") return;
        var id = _current.Id;
        if (prefix is "op " or "ban ")
        {
            if (_dialogHost == null) return;
            var impact = prefix == "op " ? "将获得管理员权限" : "将无法加入服务器";
            OverlayHelper.ShowConfirm(_dialogHost, $"{btn.Content}？", $"在「{_current.Name}」中，玩家 {player} {impact}。", btn.Content.ToString()!, true, () =>
            {
                if (_current?.Id == id && _current.State == "RUNNING" && PlayerBox.Text.Trim() == player)
                    _sendCommand(id, prefix + player);
            });
            return;
        }
        _sendCommand(id, prefix + player);
    }

    private void Say_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null) return;
        string msg = SayBox.Text.Trim();
        if (string.IsNullOrEmpty(msg)) return;
        SayBox.Clear();
        _sendCommand(_current.Id, "say " + msg);
    }
}
