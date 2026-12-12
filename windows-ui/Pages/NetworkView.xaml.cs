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

    private sealed record TunnelEntry(string Id, string Name, string Protocol, string LocalHost, int LocalPort, string Remote, bool Online)
    {
        public override string ToString() => $"#{Id} {Name} ({Protocol} {LocalHost}:{LocalPort} -> {Remote}) {(Online ? "[在线]" : "[离线]")}";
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
            _sakuraStatusGeneration++;
            if (SakuraStatusText != null) SakuraStatusText.Text = "客户端状态：未选择实例";
            ResetProbeResult();
            return;
        }
        bool switched = forceSwitch || _current == null || _current.Id != item.Id;
        _current = item;

        AddressBox.Text = item.DisplayAddress;
        SakuraBindingText.Text = item.TunnelProvider == "SakuraFrp" && !string.IsNullOrWhiteSpace(item.TunnelRemote)
            ? $"当前绑定隧道：#{item.TunnelId} ({item.TunnelRemote})"
            : "当前绑定：无";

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

    private async Task RefreshAddressesAsync()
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

    private async void SakuraQuerySave_Click(object sender, RoutedEventArgs e)
    {
        string key = SakuraKeyBox.Password.Trim();
        string pwd = VaultPwdBox.Password;
        if (string.IsNullOrEmpty(key)) { _notify("请先输入 SakuraFrp 访问密钥", true); return; }
        try
        {
            var args = string.IsNullOrEmpty(pwd) ? new[] { "sakura-query", key } : new[] { "sakura-query", key, pwd };
            var inv = await _rpc.CallAsync(args);
            PopulateTunnels(inv);
            _notify($"已获取 {_tunnels.Count} 条 SakuraFrp 隧道" + (string.IsNullOrEmpty(pwd) ? "" : "并加密保存凭据"), false);
        }
        catch (Exception ex) { _notify("SakuraFrp 查询失败：" + ex.Message, true); }
    }

    private async void SakuraUnlock_Click(object sender, RoutedEventArgs e)
    {
        string pwd = VaultPwdBox.Password;
        if (string.IsNullOrEmpty(pwd)) { _notify("请输入凭据库解锁口令", true); return; }
        try
        {
            var inv = await _rpc.CallAsync(["sakura-unlock", pwd]);
            PopulateTunnels(inv);
            _notify($"凭据已解锁，共获取 {_tunnels.Count} 条隧道", false);
        }
        catch (Exception ex) { _notify("解锁失败：" + ex.Message, true); }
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
        catch (Exception ex) { _notify("提交部署失败：" + ex.Message, true); }
        finally
        {
            _sakuraInstallSubmitting = false;
            if (SakuraInstallBtn != null) SakuraInstallBtn.IsEnabled = true;
        }
    }

    private async void SakuraClearVault_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var res = await _rpc.CallAsync(["sakura-vault-clear"]);
            _tunnels.Clear();
            TunnelListBox.ItemsSource = null;
            _notify(res?.GetValue<string>() ?? "已清除凭据", false);
        }
        catch (Exception ex) { _notify("清除失败：" + ex.Message, true); }
    }

    private async void SakuraBind_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || TunnelListBox.SelectedItem is not TunnelEntry t)
        {
            _notify("请先在列表选择一条映射到 127.0.0.1:" + (_current?.Port ?? 25565) + " 的 TCP 隧道", true);
            return;
        }
        try
        {
            var res = await _rpc.CallAsync(["tunnel-bind", _current.Id, "SakuraFrp", t.Id, t.Protocol, t.LocalHost, t.LocalPort.ToString(), t.Remote]);
            _notify(res?.GetValue<string>() ?? "绑定成功", false);
            await _refreshInstances();
        }
        catch (Exception ex) { _notify("绑定失败：" + ex.Message, true); }
    }

    private async void SakuraUnbind_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null) return;
        try
        {
            var res = await _rpc.CallAsync(["tunnel-unbind", _current.Id]);
            _notify(res?.GetValue<string>() ?? "已解绑", false);
            await _refreshInstances();
        }
        catch (Exception ex) { _notify("解绑失败：" + ex.Message, true); }
    }

    private async void SakuraArm_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null) return;
        string key = SakuraKeyBox.Password.Trim();
        string pwd = VaultPwdBox.Password;
        try
        {
            if (!string.IsNullOrEmpty(key))
            {
                await _rpc.CallAsync(["sakura-arm", _current.Id, key]);
            }
            else if (!string.IsNullOrEmpty(pwd))
            {
                await _rpc.CallAsync(["sakura-arm-vault", _current.Id, pwd]);
            }
            else
            {
                _notify("请输入解锁口令或访问密钥", true);
                return;
            }
            _notify("SakuraFrp 会话已启用", false);
            await RefreshSakuraStatusAsync();
        }
        catch (Exception ex) { _notify("启用 SakuraFrp 失败：" + ex.Message, true); }
    }

    private async void SakuraStop_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null) return;
        try
        {
            await _rpc.CallAsync(["sakura-stop", _current.Id]);
            _notify("已停止 SakuraFrp 会话", false);
            await RefreshSakuraStatusAsync();
        }
        catch (Exception ex) { _notify("停止失败：" + ex.Message, true); }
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
            SakuraStatusText.Text = "客户端状态：" + (res?["client"]?.GetValue<string>() ?? "STOPPED");
        }
        catch (Exception ex)
        {
            if (_current?.Id != id || seq != _sakuraStatusGeneration) return;
            SakuraStatusText.Text = "客户端状态：状态未知（查询失败：" + ex.Message + "）";
        }
    }

    private void PopulateTunnels(JsonNode? inv)
    {
        _tunnels.Clear();
        if (inv?["tunnels"] is JsonArray arr)
        {
            foreach (var n in arr)
            {
                if (n == null) continue;
                _tunnels.Add(new TunnelEntry(
                    n["id"]?.GetValue<string>() ?? "",
                    n["name"]?.GetValue<string>() ?? "",
                    n["protocol"]?.GetValue<string>() ?? "",
                    n["localHost"]?.GetValue<string>() ?? "",
                    n["localPort"]?.GetValue<int>() ?? 0,
                    n["remote"]?.GetValue<string>() ?? "",
                    n["providerOnline"]?.GetValue<bool>() ?? false
                ));
            }
        }
        TunnelListBox.ItemsSource = null;
        TunnelListBox.ItemsSource = _tunnels;
    }
}
