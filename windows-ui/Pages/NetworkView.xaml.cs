using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using Msl.Desktop.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Services;

namespace Msl.Desktop.Pages;

public partial class NetworkView : UserControl
{
    private readonly IRpcClient _rpc;
    private readonly Action<string, bool> _notify;
    private readonly Func<Task> _refreshInstances;
    private readonly Action _onTaskSubmitted;

    private InstanceItem? _current;
    private long _probeGeneration;
    private long _sakuraStatusGeneration;
    private bool _sakuraInstallSubmitting;
    private bool _suppressTargetReset;
    private readonly List<TunnelEntry> _tunnels = [];

    private sealed record TunnelEntry(string Id, string Name, string Protocol, string LocalHost,
        int LocalPort, string Remote, bool Online, int Target, string NodeId, string Endpoint, bool Blocked)
    {
        public string Title => $"{Name}  ·  #{Id}  ·  {(Online ? "在线" : "离线")}";
        public string Route => $"{Protocol.ToUpperInvariant()}  {LocalHost}:{LocalPort}  →  {Remote}";
        public string Label => Blocked ? "已停用" : !System.Text.RegularExpressions.Regex.IsMatch(Id, "^[0-9]+$") ? "编号无效"
            : Protocol != "tcp" ? "需要 TCP" : LocalHost != "127.0.0.1" ? "地址不符"
            : LocalPort != Target ? "端口不符" : "可匹配";
        public bool Compatible => Label == "可匹配";
        public string Detail => $"{Title}\n{Route}\n{Reason}";
        public string Reason => Blocked ? "此隧道已停用，请在管理面板核对状态。" : Compatible ? "本地映射与实例一致，公网连通性待验证。"
            : Label == "编号无效" ? "隧道编号无效，请重新查询。"
            : $"{Label}。需要 TCP 127.0.0.1:{Target}。离线 TCP 隧道可点击「修正映射」。";
    }

    private long _context;
    private bool _busy, _queried, _vaultMode;
    private string _client = "";
    private bool Bound => _current is { TunnelProvider: "SakuraFrp", TunnelId.Length: > 0 };
    private void ResetTunnels()
    {
        ++_context;
        CloseEditor();
        _queried = _busy = _vaultMode = false;
        _client = "";
        _tunnels.Clear();
        TunnelListBox.ItemsSource = null;
        SakuraKeyBox.Clear();
        VaultPwdBox.Clear();
        UpdateActions();
    }

    private void CredentialsChanged(object sender, RoutedEventArgs e)
    {
        if (FrpBind == null) return;
        if ((sender == SakuraKeyBox || _vaultMode) && _queried)
        {
            CloseEditor();
            _queried = _vaultMode = false;
            _tunnels.Clear();
            TunnelListBox.ItemsSource = null;
        }
        UpdateActions();
    }

    private void TunnelChanged(object sender, SelectionChangedEventArgs e) => UpdateActions();

    private void UpdateActions()
    {
        var item = _current;
        bool editing = TunnelEditor.Visibility == Visibility.Visible;
        bool ready = item != null && !_busy && !editing;
        TunnelEditor.IsEnabled = !_busy;
        TunnelListBox.IsEnabled = !_busy && !editing;
        bool stopped = _client is "STOPPED" or "FAILED";
        bool active = _client is "RUNNING" or "CLIENT_RUNNING" or "STARTING_CLIENT" or "WAITING_FOR_GAME" or "RETRY_WAIT";
        using var secret = SakuraKeyBox.SecurePassword;
        using var passphrase = VaultPwdBox.SecurePassword;
        bool key = secret.Length > 0;
        int length = passphrase.Length;
        var row = TunnelListBox.SelectedItem as TunnelEntry;
        bool invalid = Bound && _queried && !_tunnels.Any(t => t.Id == item!.TunnelId && t.Compatible);
        bool game = item?.State is "RUNNING" or "STARTING";
        TargetLabel.Text = item == null ? "未选择实例" : $"TCP  127.0.0.1:{item.Port}";
        SakuraBindingText.Text = Bound ? $"已绑定  #{item!.TunnelId}  {item.TunnelRemote}" : "尚未绑定隧道";
        SakuraKeyBox.IsEnabled = VaultPwdBox.IsEnabled = ready;
        FrpQuery.Content = length == 0 ? "查询隧道" : "查询并保存";
        FrpQuery.IsEnabled = ready && key && (length == 0 || length >= 12);
        FrpUnlock.IsEnabled = ready && length >= 12;
        FrpClear.IsEnabled = ready;
        CreateTunnel.IsEnabled = ready && (key || length >= 12);
        CreateTunnel.ToolTip = key || length >= 12 ? "为当前实例创建 TCP 隧道" : "先输入访问密钥或本地解锁口令";
        ToolTipService.SetShowOnDisabled(CreateTunnel, true);
        RefreshTunnels.IsEnabled = CreateTunnel.IsEnabled;
        FrpBind.Content = Bound ? "解除绑定" : "绑定隧道";
        FrpBind.IsEnabled = ready && stopped && (Bound || row?.Compatible == true);
        FrpBind.ToolTip = active ? "请先停止穿透" : Bound ? "解除当前实例的关联，保留远端隧道" : row?.Reason ?? "请先选择匹配的 TCP 隧道";
        FrpArm.Content = active ? "停止穿透" : "启动穿透";
        FrpArm.IsEnabled = ready && (active || (stopped && Bound && !invalid && game && (_vaultMode ? length >= 12 : key || length >= 12)));
        FrpArm.ToolTip = active ? "停止当前实例的穿透会话" : !Bound ? "请先绑定隧道" : !game ? "请先启动服务器" : invalid ? "请核对绑定" : "使用访问密钥或解锁口令启动穿透";
        TunnelListBox.Visibility = _tunnels.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        TunnelHint.Text = _busy ? "正在处理…" : editing || active ? ""
            : invalid ? "绑定已失效，请核对隧道和端口。"
            : length is > 0 and < 12 ? "口令至少需要 12 位。"
            : row is { Compatible: false } ? row.Reason
            : _queried && _tunnels.Count == 0 ? "暂无隧道" : "";
        TunnelHint.Visibility = TunnelHint.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void NetworkLayoutChanged(object sender, SizeChangedEventArgs e)
    {
        if (!e.WidthChanged || ProbeGroup == null) return;
        bool narrow = e.NewSize.Width < 780;
        PanelGap.Width = new GridLength(narrow ? 0 : 16);
        ProbeColumn.Width = new GridLength(narrow ? 0 : 340);
        Grid.SetColumn(ProbeGroup, narrow ? 0 : 2);
        Grid.SetRow(ProbeGroup, narrow ? 1 : 0);
        ProbeGroup.Margin = new Thickness(0, narrow ? 12 : 0, 0, 0);
    }

    private async void RetryStatus(object sender, RoutedEventArgs e) => await RefreshSakuraStatusAsync();

    private void ManageTunnels(object sender, RoutedEventArgs e)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://www.natfrp.com/user/") { UseShellExecute = true }); }
        catch { _notify("请在浏览器中打开 SakuraFrp 管理面板。", true); }
    }

    private void ToggleBinding(object sender, RoutedEventArgs e)
    {
        if (Bound) SakuraUnbind_Click(sender, e);
        else SakuraBind_Click(sender, e);
    }

    private void ToggleSession(object sender, RoutedEventArgs e)
    {
        if (_client is "STOPPED" or "FAILED") SakuraArm_Click(sender,e);
        else SakuraStop_Click(sender,e);
    }
    public NetworkView(IRpcClient rpc, Action<string, bool> notify, Func<Task> refreshInstances, Action onTaskSubmitted)
    {
        InitializeComponent();
        _rpc = rpc;
        _notify = notify;
        _refreshInstances = refreshInstances;
        _onTaskSubmitted = onTaskSubmitted;
        ResetProbeResult();
    }

    public IReadOnlyList<FrameworkElement> GetAnimationModules() => [ConfigGroup, ProbeGroup];

    public void BindInstance(InstanceItem? item, bool forceSwitch)
    {
        
        ApplyLocal.IsEnabled = ApplyLan.IsEnabled = ApplyDirect.IsEnabled = item?.State == "STOPPED";
        BindHint.Visibility = item != null && item.State != "STOPPED" ? Visibility.Visible : Visibility.Collapsed;
        if (item == null)
        {
            _current = null;
            ResetTunnels();
            _sakuraStatusGeneration++;
            if (SakuraStatusText != null) SakuraStatusText.Text = "客户端状态：未选择实例";
            ResetProbeResult();
            return;
        }
        bool switched = forceSwitch || _current == null || _current.Id != item.Id;
        bool changed = _current?.Id != item.Id || _current?.Port != item.Port;
        _current = item;
        if (changed) ResetTunnels();
        else UpdateActions();

        AddressBox.Text = item.DisplayAddress;
        var st = StatusBadgeHelper.DescribeState(item.State);
        GameStateBadgeHost.Content = StatusBadgeHelper.CreateBadge(st.Text, st.Glyph, st.BgKey, st.FgKey);

        // Configuration mode uses neutral badge (independent of probe result)
        string modeLabel = item.TunnelProvider == "SakuraFrp" ? "SakuraFrp 穿透"
            : item.ServerIp == "127.0.0.1" ? "仅本机回环"
            : item.ServerIp == "all" ? "双栈监听 (all)"
            : item.ServerIp.Contains(':') ? "IPv6 直连"
            : "局域网 / IPv4";
        ConfigModeBadgeHost.Content = StatusBadgeHelper.CreateBadge(modeLabel, "\uE774", "Msl.NeutralBadgeBg", "Msl.NeutralBadgeFg");

        if (switched)
        {
            _suppressTargetReset = true;
            ProbeHostBox.Text = item.ServerIp == "all" || string.IsNullOrWhiteSpace(item.ServerIp) ? "127.0.0.1" : item.ServerIp;
            ProbePortBox.Text = item.Port.ToString();
            _suppressTargetReset = false;

            // Reset probe result and SakuraFrp client status immediately on instance switch so stale results never leak
            ResetProbeResult();
            _sakuraStatusGeneration++;
            SakuraStatusText.Text = "客户端状态：正在查询…";

            if (item.TunnelProvider == "SakuraFrp") ModeSakura.IsChecked = true;
            else if (item.ServerIp == "127.0.0.1") ModeLocal.IsChecked = true;
            else if (item.ServerIp == "all" || item.ServerIp.Contains(':')) ModeDirect.IsChecked = true;
            else ModeLan.IsChecked = true;

            _ = RefreshAddressesAsync();
        }
        _ = RefreshSakuraStatusAsync();
    }

    private void NetMode_Checked(object sender, RoutedEventArgs e)
    {
        if (LocalPanel == null) return;
        LocalPanel.Visibility = sender == ModeLocal ? Visibility.Visible : Visibility.Collapsed;
        LanPanel.Visibility = sender == ModeLan ? Visibility.Visible : Visibility.Collapsed;
        DirectPanel.Visibility = sender == ModeDirect ? Visibility.Visible : Visibility.Collapsed;
        SakuraPanel.Visibility = sender == ModeSakura ? Visibility.Visible : Visibility.Collapsed;
        UiMotion.PlayDropIn(DetailHost);
    }

    private void ProbeTarget_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressTargetReset || !IsLoaded && ProbeDetailText == null) return;
        if (ProbeResultBadgeHost == null || ProbeDetailText == null) return;
        ResetProbeResult();
    }

    public void ResetProbeResult()
    {
        _probeGeneration++;
        if (ProbeResultBadgeHost == null || ProbeDetailText == null) return;
        ProbeResultBadgeHost.Content = StatusBadgeHelper.CreateBadge("待探测", "\uE946", "Msl.NeutralBadgeBg", "Msl.NeutralBadgeFg");
        ProbeDetailText.Text = "待探测 · 请点击「立即探测」验证目标地址。";
    }

    public static bool IsLoopbackTarget(string host)
    {
        string clean = host.Trim().Trim('[', ']');
        return clean.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || clean.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || clean.Equals("::1", StringComparison.OrdinalIgnoreCase)
            || clean.Equals("0:0:0:0:0:0:0:1", StringComparison.OrdinalIgnoreCase);
    }

    public static (string BadgeText, string DetailText) FormatProbeSuccess(string host, int port, string version, int online, int max)
    {
        string formatted = host.Contains(':') && !host.StartsWith('[') ? $"[{host}]:{port}" : $"{host}:{port}";
        if (IsLoopbackTarget(host))
        {
            return ($"本机探测成功 · {formatted}", $"本机探测成功 · {formatted}\n版本：{version} · 在线：{online}/{max}");
        }
        return ($"外部可达 · {formatted}", $"外部可达 · {formatted}\n版本：{version} · 在线：{online}/{max}");
    }

    public async Task<string> SelfTestProbe(string host, string port)
    {
        _suppressTargetReset = true;
        ProbeHostBox.Text = host;
        ProbePortBox.Text = port;
        _suppressTargetReset = false;
        RunProbe_Click(this, new RoutedEventArgs());
        for (int i = 0; i < 60; i++)
        {
            await Task.Delay(100);
            string text = ProbeDetailText.Text;
            if (!text.StartsWith("正在探测") && !text.StartsWith("待探测")) return text.Replace("\n", " | ");
        }
        return "timeout";
    }

    public string SelfTestProbeBadge() =>
        ((ProbeResultBadgeHost.Content as System.Windows.Controls.Border)?.Child as System.Windows.Controls.StackPanel)?
            .Children.OfType<TextBlock>().LastOrDefault()?.Text ?? "";

    public async Task<string> SelfTestStaleGuard()
    {
        // Start a probe to a non-routable address (slow), immediately retarget; the late result must not overwrite the new "待探测" state.
        _suppressTargetReset = true;
        ProbeHostBox.Text = "10.255.255.1";
        ProbePortBox.Text = "25565";
        _suppressTargetReset = false;
        RunProbe_Click(this, new RoutedEventArgs());
        await Task.Delay(300);
        ProbeHostBox.Text = "127.0.0.1";
        ProbePortBox.Text = "25998";
        string immediate = SelfTestProbeBadge();
        await Task.Delay(11_000);
        string later = SelfTestProbeBadge();
        return $"immediately after retarget='{immediate}', after old request finished='{later}' => {(later == "待探测" ? "PASS" : "FAIL")}";
    }

    public string SelfTestChangeProbeTarget(string host, string port)
    {
        ProbeHostBox.Text = host;
        ProbePortBox.Text = port;
        return (ProbeDetailText.Text.Replace("\n", " | "));
    }

    private async void RunProbe_Click(object sender, RoutedEventArgs e)
    {
        string rawHost = ProbeHostBox.Text.Trim().Trim('[', ']');
        string portText = ProbePortBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(rawHost) || !int.TryParse(portText, out int port))
        {
            _notify("请输入有效的主机地址和端口", true);
            return;
        }

        long myGen = ++_probeGeneration;
        string? targetInstanceId = _current?.Id;

        ProbeResultBadgeHost.Content = StatusBadgeHelper.CreateBadge("探测中…", "\uE946", "Msl.SelectedBg", "Msl.SelectedFg");
        ProbeDetailText.Text = $"正在探测 {rawHost}:{port} …";

        try
        {
            var res = await _rpc.CallAsync(["probe", rawHost, portText], 10_000);
            // Guard against stale delayed responses after target/instance switch
            if (myGen != _probeGeneration || _current?.Id != targetInstanceId) return;

            string ver = res?["version"]?["name"]?.GetValue<string>() ?? "Minecraft";
            int online = res?["players"]?["online"]?.GetValue<int>() ?? 0;
            int max = res?["players"]?["max"]?.GetValue<int>() ?? 0;

            var (badgeText, detailText) = FormatProbeSuccess(rawHost, port, ver, online, max);
            ProbeResultBadgeHost.Content = StatusBadgeHelper.CreateBadge(badgeText, "\uE73E", "Msl.SuccessBg", "Msl.SuccessFg");
            ProbeDetailText.Text = detailText;
        }
        catch (Exception ex)
        {
            if (myGen != _probeGeneration || _current?.Id != targetInstanceId) return;
            ProbeResultBadgeHost.Content = StatusBadgeHelper.CreateBadge("暂不可达", "\uEA39", "Msl.ErrorBg", "Msl.ErrorFg");
            ProbeDetailText.Text = "探测未通过：" + ex.Message;
        }
    }

    private async void RefreshAddresses_Click(object sender, RoutedEventArgs e) => await RefreshAddressesAsync();

    internal async Task RefreshAddressesAsync()
    {
        try
        {
            var res = await _rpc.CallAsync(["network-addresses"]);
            var lans = new List<string>();
            if (res?["lanIpv4"] is JsonArray lanArr)
            {
                foreach (var n in lanArr) if (n != null) lans.Add(n.GetValue<string>());
            }
            LanCombo.ItemsSource = lans;
            if (lans.Count > 0) LanCombo.SelectedIndex = 0;

            var directs = new List<string>();
            int v6Count = 0, v4Count = 0;
            if (res?["publicIpv6"] is JsonArray v6Arr)
            {
                v6Count = v6Arr.Count;
                foreach (var n in v6Arr) if (n != null) directs.Add(n.GetValue<string>() + " (公网 IPv6)");
            }
            if (res?["publicIpv4"] is JsonArray v4Arr)
            {
                v4Count = v4Arr.Count;
                foreach (var n in v4Arr) if (n != null) directs.Add(n.GetValue<string>() + " (公网 IPv4)");
            }
            directs.Add("all (监听所有网卡 IPv4 + IPv6 双栈)");
            DirectCombo.ItemsSource = directs;
            DirectCombo.SelectedIndex = 0;
            DirectHintText.Text = $"已探测到本机公网 IPv4：{v4Count} 个 · 全局单播 IPv6：{v6Count} 个";
        }
        catch (Exception ex)
        {
            _notify("扫描网卡地址失败：" + ex.Message, true);
        }
    }

    private void BindLocal_Click(object sender, RoutedEventArgs e) => _ = ApplyBindAsync("127.0.0.1");

    private void BindLan_Click(object sender, RoutedEventArgs e)
    {
        if (LanCombo.SelectedItem is string ip) _ = ApplyBindAsync(ip);
        else _notify("未检测到可用局域网私有 IPv4 地址", true);
    }

    private void BindDirect_Click(object sender, RoutedEventArgs e)
    {
        if (DirectCombo.SelectedItem is string sel)
        {
            string target = sel.StartsWith("all", StringComparison.Ordinal) ? "all" : sel.Split(' ')[0];
            _ = ApplyBindAsync(target);
        }
    }

    private async Task ApplyBindAsync(string target)
    {
        if (_current == null) return;
        try
        {
            var res = await _rpc.CallAsync(["bind-game", _current.Id, target]);
            _notify("监听地址已保存：" + (res?.GetValue<string>() ?? target) + "（下次启动生效）", false);
            await _refreshInstances();
        }
        catch (Exception ex)
        {
            _notify("保存监听地址失败：" + ex.Message, true);
        }
    }

    private void CopyAddress_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(AddressBox.Text);
            _notify("已复制连接地址：" + AddressBox.Text, false);
        }
        catch (Exception ex)
        {
            _notify("复制地址失败（剪贴板暂不可用）：" + ex.Message, true);
        }
    }

    private async Task ExecuteTunnelAsync(Button action, string[] args, string failure, string success)
    {
        if (_current == null || _busy || !action.IsEnabled) return;
        long context = _context;
        _busy = true;
        UpdateActions();
        try
        {
            var result = await _rpc.CallAsync(args);
            if (context != _context) return;
            switch (args[0])
            {
                case "sakura-query":
                case "sakura-unlock":
                    _vaultMode = args[0] == "sakura-unlock";
                    PopulateTunnels(result);
                    break;
                case "sakura-vault-clear":
                    _queried = _vaultMode = false;
                    _tunnels.Clear();
                    TunnelListBox.ItemsSource = null;
                    VaultPwdBox.Clear();
                    SakuraKeyBox.Clear();
                    break;
                case "tunnel-bind":
                case "tunnel-unbind":
                    await _refreshInstances();
                    break;
                default:
                    await RefreshSakuraStatusAsync();
                    break;
            }
            if (context == _context) _notify(success, false);
        }
        catch (Exception)
        {
            if (context == _context) _notify(failure, true);
        }
        finally
        {
            if (context == _context) { _busy = false; UpdateActions(); }
        }
    }

    private async void SakuraQuerySave_Click(object sender, RoutedEventArgs e)
    {
        string key = SakuraKeyBox.Password.Trim(), pwd = VaultPwdBox.Password;
        if (key.Length == 0) { _notify("请输入有效的访问密钥。", true); return; }
        await ExecuteTunnelAsync(FrpQuery, pwd.Length == 0 ? ["sakura-query", key] : ["sakura-query", key, pwd],
            "查询失败，请检查密钥和网络。", pwd.Length == 0 ? "已更新隧道列表" : "已更新列表并加密保存凭据");
    }

    private async void SakuraUnlock_Click(object sender, RoutedEventArgs e) =>
        await ExecuteTunnelAsync(FrpUnlock, ["sakura-unlock", VaultPwdBox.Password],
            "解锁查询失败，请检查已保存的凭据、口令和网络。", "已更新隧道列表");

    private async void SakuraClearVault_Click(object sender, RoutedEventArgs e) =>
        await ExecuteTunnelAsync(FrpClear, ["sakura-vault-clear"], "未能清除凭据，请重试。", "已清除凭据");

    private async void SakuraBind_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || TunnelListBox.SelectedItem is not TunnelEntry { Compatible: true } t || t.LocalPort != _current.Port) return;
        await ExecuteTunnelAsync(FrpBind, ["tunnel-bind", _current.Id, "SakuraFrp", t.Id, t.Protocol, t.LocalHost, t.LocalPort.ToString(), t.Endpoint.Length > 0 ? t.Endpoint : t.Remote],
            "请刷新实例，核对端口和绑定状态。", "已绑定隧道");
    }

    private async void SakuraUnbind_Click(object sender, RoutedEventArgs e)
    {
        if (_current != null) await ExecuteTunnelAsync(FrpBind, ["tunnel-unbind", _current.Id], "请刷新实例并检查绑定状态。", "已解除绑定");
    }

    private async void SakuraArm_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || !Bound) return;
        string key = SakuraKeyBox.Password.Trim();
        await ExecuteTunnelAsync(FrpArm, !_vaultMode && key.Length > 0 ? ["sakura-arm", _current.Id, key]
            : ["sakura-arm-vault", _current.Id, VaultPwdBox.Password], "无法启动穿透，请核对服务器状态、凭据和已绑定的隧道。", "已提交穿透启动请求");
    }

    private async void SakuraStop_Click(object sender, RoutedEventArgs e)
    {
        if (_current != null) await ExecuteTunnelAsync(FrpArm, ["sakura-stop", _current.Id], "停止失败，请刷新客户端状态。", "已停止穿透");
    }

    private async void SakuraInstallClient_Click(object sender, RoutedEventArgs e)
    {
        if (_sakuraInstallSubmitting) return;
        _sakuraInstallSubmitting = true;
        if (SakuraInstallBtn != null) SakuraInstallBtn.IsEnabled = false;
        try
        {
            var res = await _rpc.CallAsync(["install-sakura-client-async"]);
            string state = res?["state"]?.GetValue<string>() ?? "";
            string msg = state == "RUNNING"
                ? "SakuraFrp 客户端部署正在进行中（已自动复用当前任务）"
                : "已提交 SakuraFrp 官方客户端部署任务";
            _notify(msg, false);
            _onTaskSubmitted();
        }
        catch (Exception) { _notify("部署请求失败，请检查后台服务。", true); }
        finally
        {
            _sakuraInstallSubmitting = false;
            if (SakuraInstallBtn != null) SakuraInstallBtn.IsEnabled = true;
        }
    }

    public Task RefreshSakuraStatusAsync()
    {
        return RefreshSakuraStatusInternalAsync();
    }

    private async Task RefreshSakuraStatusInternalAsync()
    {
        if (_current == null) return;
        string id = _current.Id;
        long seq = ++_sakuraStatusGeneration;
        try
        {
            var res = await _rpc.CallAsync(["sakura-status", id]);
            if (_current?.Id != id || seq != _sakuraStatusGeneration) return;
            _client = res?["client"]?.GetValue<string>() ?? "";
            SakuraStatusText.Text = "客户端状态：" + (_client switch
            {
                "RUNNING" or "CLIENT_RUNNING" => "运行中",
                "STOPPED" => "已停止",
                "STARTING_CLIENT" => "正在启动",
                "WAITING_FOR_GAME" => "等待游戏服务器",
                "RETRY_WAIT" => "等待重试",
                "FAILED" => "启动失败，请核对凭据和映射",
                _ => "状态未知"
            });
            UpdateActions();
        }
        catch (Exception)
        {
            if (_current?.Id != id || seq != _sakuraStatusGeneration) return;
            _client = "";
            SakuraStatusText.Text = "客户端状态：状态未知，请稍后刷新";
            UpdateActions();
        }
    }

    internal void CheckTunnelSelection()
    {
        int port = _current!.Port;
        JsonObject Row(string id, int local, string protocol = "tcp") => new()
        {
            ["id"] = id, ["localPort"] = local, ["protocol"] = protocol, ["localHost"] = "127.0.0.1"
        };
        void LoadRows(params JsonNode[] rows) => PopulateTunnels(new JsonObject { ["tunnels"] = new JsonArray(rows) });
        try
        {
            LoadRows(Row("1", port + 1), Row("2", port, "udp"));
            if (TunnelListBox.SelectedItem != null) throw new InvalidOperationException("错误匹配");
            TunnelListBox.SelectedIndex = 0;
            if (FrpBind.IsEnabled || !TunnelHint.Text.Contains(port.ToString())) throw new InvalidOperationException("错误映射提示");
            LoadRows(Row("3", port), Row("4", port));
            if (TunnelListBox.SelectedItem != null) throw new InvalidOperationException("多条误选");
            LoadRows(Row("4", port));
            if (TunnelListBox.SelectedItem is not TunnelEntry { Id: "4" }) throw new InvalidOperationException("唯一匹配");
            LoadRows(Row("3", port), Row("4", port));
            if (TunnelListBox.SelectedItem is not TunnelEntry { Id: "4" }) throw new InvalidOperationException("刷新丢失选择");
        }
        finally { PopulateTunnels(null); _queried = false; UpdateActions(); }
    }

    private void PopulateTunnels(JsonNode? inv)
    {
        if (_current == null) return;
        string? previous = (TunnelListBox.SelectedItem as TunnelEntry)?.Id;
        var rows = new List<TunnelEntry>();
        var hosts = new Dictionary<string,string>();
        if (inv?["nodes"] is JsonArray nodes)
            foreach (var node in nodes)
                if (node != null) hosts[node["id"]?.ToString() ?? ""] = node["host"]?.ToString() ?? "";
        if (inv?["tunnels"] is JsonArray arr)
        {
            foreach (var n in arr)
            {
                if (n == null) continue;
                string nodeId = n["node"]?.ToString() ?? "";
                string remote = n["remote"]?.ToString() ?? "";
                string host = hosts.GetValueOrDefault(nodeId, "");
                string endpoint = int.TryParse(remote, out int number) && number is > 0 and <= 65535 && host.Length > 0
                    ? $"{host}:{number}" : remote.Contains(':') ? remote : "";
                rows.Add(new TunnelEntry(
                    n["id"]?.GetValue<string>() ?? "",
                    n["name"]?.GetValue<string>() ?? "",
                    n["protocol"]?.GetValue<string>().ToLowerInvariant() ?? "",
                    n["localHost"]?.GetValue<string>() ?? "",
                    n["localPort"]?.GetValue<int>() ?? 0,
                    n["remote"]?.GetValue<string>() ?? "",
                    n["providerOnline"]?.GetValue<bool>() ?? false, _current.Port, nodeId, endpoint, n["blocked"]?.GetValue<bool>() == true
                ));
            }
        }
        TunnelListBox.ItemsSource = null;
        _queried = true;
        _tunnels.Clear();
        _tunnels.AddRange(rows.OrderByDescending(t => t.Compatible));
        TunnelListBox.ItemsSource = _tunnels;
        var matches = _tunnels.Where(t => t.Compatible).ToList();
        TunnelListBox.SelectedItem = matches.FirstOrDefault(t => Bound && t.Id == _current.TunnelId)
            ?? matches.FirstOrDefault(t => t.Id == previous)
            ?? (matches.Count == 1 ? matches[0] : null);
        UpdateActions();
    }
}
