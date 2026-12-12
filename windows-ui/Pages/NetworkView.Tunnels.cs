using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using Msl.Desktop.Services;

namespace Msl.Desktop.Pages;

public partial class NetworkView
{
    private sealed record FrpNode(string Id, string Name, string Host, int Vip, double Load, bool Available, bool PublicGame)
    {
        public string Caption => $"{Name}  ·  {(Vip < 0 ? "等级未知" : Vip == 0 ? "免费" : $"VIP {Vip}")}  ·  {(Load < 0 ? "负载未知" : $"负载 {Load:0.#}%")}";
    }
    private readonly List<FrpNode> _nodes = [];
    private string _operation = "";
    private TunnelEntry? _editing;
    private long _editorGeneration;
    private bool UseVault => _vaultMode || SakuraKeyBox.Password.Trim().Length == 0;

    private Task<JsonNode?> Manage(JsonObject form) => _rpc.CallAsync(
        ["sakura-manage", _current!.Id, UseVault ? "vault" : "key",
         UseVault ? VaultPwdBox.Password : SakuraKeyBox.Password.Trim(), form.ToJsonString()], 85000);

    private Task<JsonNode?> ReadInventory() => _rpc.CallAsync(UseVault
        ? ["sakura-unlock", VaultPwdBox.Password] : ["sakura-query", SakuraKeyBox.Password.Trim()]);

    private async void RefreshInventory(object sender, RoutedEventArgs e)
    {
        bool vault = UseVault;
        await ExecuteTunnelAsync(RefreshTunnels, vault ? ["sakura-unlock", VaultPwdBox.Password]
            : ["sakura-query", SakuraKeyBox.Password.Trim()], "刷新失败，请检查凭据和网络。", "隧道列表已更新");
    }

    private void CopyEndpoint(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: TunnelEntry row }) return;
        if (row.Endpoint.Length == 0) { _notify("节点地址不可用，请刷新后重试。",true); return; }
        try { Clipboard.SetText(row.Endpoint); _notify("已复制 " + row.Endpoint,false); }
        catch { _notify("剪贴板正忙，请重试。",true); }
    }

    private void CloseEditor()
    {
        ++_editorGeneration;
        _operation = "";
        _editing = null;
        _nodes.Clear();
        NodeBox.ItemsSource = null;
        TunnelEditor.Visibility = Visibility.Collapsed;
    }

    private void CancelEditor(object sender, RoutedEventArgs e) { CloseEditor(); UpdateActions(); }

    private async void OpenEditor(object sender, RoutedEventArgs e)
    {
        if (_busy || _current == null || sender is not Button { Tag: string op } button) return;
        var row = op == "create" ? null : button.DataContext as TunnelEntry;
        if (op != "create" && (row == null || row.Protocol != "tcp" || row.Online || (Bound && row.Id == _current.TunnelId)))
        {
            _notify("仅可管理离线且未绑定的 TCP 隧道，请先停止穿透并解除绑定。",true);
            return;
        }
        CloseEditor();
        long generation = _editorGeneration;
        _editing = row;
        _operation = op;
        bool create = op == "create", remove = op == "delete", nodes = create || op == "move";
        CreateFields.Visibility = create ? Visibility.Visible : Visibility.Collapsed;
        NodeFields.Visibility = nodes ? Visibility.Visible : Visibility.Collapsed;
        AutoBind.Visibility = create && !Bound && _client is ("STOPPED" or "FAILED") ? Visibility.Visible : Visibility.Collapsed;
        AutoBind.IsChecked = AutoBind.Visibility == Visibility.Visible;
        NewName.Text = _current.Name;
        NewRemote.Clear();
        EditorTitle.Text = op switch { "create" => "创建 TCP 隧道", "edit" => "修正本地映射", "move" => "迁移节点", _ => "删除隧道" };
        EditorDetail.Text = op switch {
            "create" => $"本地地址  127.0.0.1:{_current.Port}",
            "edit" => $"#{row!.Id} {row.Name}  ·  {row.LocalHost}:{row.LocalPort} → 127.0.0.1:{_current.Port}，远程端口保持不变。",
            "move" => $"#{row!.Id} {row.Name}  ·  迁移后公网地址可能改变。",
            _ => $"确定永久删除 #{row!.Id} {row.Name}（{row.Route}）？其他设备也会失去此隧道，操作无法撤销。"
        };
        EditorError.Text = "";
        ConfirmChange.Content = create ? "创建" : op == "move" ? "确认迁移" : "确认修正";
        ConfirmChange.Visibility = remove ? Visibility.Collapsed : Visibility.Visible;
        ConfirmRemoval.Visibility = remove ? Visibility.Visible : Visibility.Collapsed;
        FriendsOnly.IsChecked = PublicGame.IsChecked = false;
        ConfirmChange.IsEnabled = !nodes;
        NodeHint.Text = "正在获取节点…";
        PingNode.IsEnabled = false;
        TunnelEditor.Visibility = Visibility.Visible;
        UpdateActions();
        UiMotion.PlayDropIn(TunnelEditor);
        TunnelEditor.BringIntoView();
        if (!nodes) return;
        try
        {
            var result = await Manage(new JsonObject { ["op"] = "nodes" });
            if (generation != _editorGeneration) return;
            if (result is not JsonArray list) throw new InvalidOperationException();
            foreach (var n in list.OfType<JsonObject>())
                _nodes.Add(new FrpNode(n["id"]!.ToString(),n["name"]!.ToString(),n["host"]!.ToString(),
                    n["vip"]!.GetValue<int>(),n["load"]!.GetValue<double>(),n["available"]!.GetValue<bool>(),n["publicGame"]!.GetValue<bool>()));
            ShowNodes();
        }
        catch { if (generation == _editorGeneration) NodeHint.Text = "加载失败，请检查凭据、网络及后台版本后重试。"; }
    }

    private void FilterNodes(object sender, RoutedEventArgs e) { if (_nodes.Count > 0) ShowNodes(); }
    private void ShowNodes()
    {
        bool scope = PublicGame.IsChecked == true || FriendsOnly.IsChecked == true;
        var options = _nodes.Where(n => scope && n.Available && n.Id != _editing?.NodeId &&
            (PublicGame.IsChecked != true || n.PublicGame)).OrderBy(n => n.Vip)
            .ThenBy(n => n.Load < 0 ? double.MaxValue : n.Load).ToList();
        NodeBox.ItemsSource = options;
        NodeBox.SelectedIndex = -1;
        NodeHint.Text = !scope ? "请先选择联机用途" : options.Count == 0 ? "没有符合条件的可用节点" : $"可选 {options.Count} 个节点";
    }

    private void NodeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PingNode == null) return;
        ConfirmChange.IsEnabled = PingNode.IsEnabled = NodeBox.SelectedItem is FrpNode;
        NodeHint.Text = (NodeBox.SelectedItem as FrpNode)?.Host ?? "";
    }

    private async void CheckDelay(object sender, RoutedEventArgs e)
    {
        if (NodeBox.SelectedItem is not FrpNode node) return;
        long generation = _editorGeneration;
        PingNode.IsEnabled = false;
        NodeHint.Text = "正在测试…";
        string result = "未收到响应，节点可能禁用了 ICMP";
        try
        {
            using var ping = new System.Net.NetworkInformation.Ping();
            var reply = await ping.SendPingAsync(node.Host, 2000);
            if (reply.Status == System.Net.NetworkInformation.IPStatus.Success) result = $"{reply.RoundtripTime} ms";
        }
        catch { /* No response does not imply TCP failure. */ }
        if (generation == _editorGeneration && ReferenceEquals(node,NodeBox.SelectedItem))
        { NodeHint.Text = result; PingNode.IsEnabled = true; }
    }

    private async void SaveEditor(object sender, RoutedEventArgs e)
    {
        if (_busy || _current == null || _operation == "") return;
        string op = _operation, name = NewName.Text.Trim(), remote = NewRemote.Text.Trim();
        var instance = _current;
        var row = _editing;
        var node = NodeBox.SelectedItem as FrpNode;
        if (op == "create" && (name.Length is 0 or > 64 || name.Any(char.IsControl)))
        { EditorError.Text = "请输入 1 至 64 个字符的名称。"; return; }
        if (op == "create" && remote.Length > 0 && (!remote.All(char.IsAsciiDigit) || remote.StartsWith('0') ||
            !int.TryParse(remote, out int number) || number is < 1 or > 65535))
        { EditorError.Text = "端口范围为 1 至 65535，留空自动分配。"; return; }
        if ((op == "create" || op == "move") && node == null) return;
        long context = _context;
        bool bind = op == "create" && AutoBind.IsChecked == true && !Bound;
        var form = new JsonObject {
            ["op"] = op, ["id"] = row?.Id, ["name"] = row?.Name ?? name, ["remote"] = row?.Remote ?? remote,
            ["node"] = node?.Id, ["port"] = instance.Port, ["public"] = PublicGame.IsChecked == true,
            ["oldHost"] = row?.LocalHost, ["oldNode"] = row?.NodeId, ["oldPort"] = row?.LocalPort ?? 0
        };
        _busy = true;
        UpdateActions();
        EditorError.Text = "正在提交…";
        string? saved = null;
        try
        {
            var reply = await Manage(form);
            if (context != _context) return;
            if (reply?["bound"] != null) { EditorError.Text = "有实例仍绑定此隧道，请先解除绑定。"; return; }
            if (reply?["code"] != null) {
                EditorError.Text = reply["code"]!.GetValue<int>() switch {
                    401 or 403 => "请检查密钥、节点权限和账户状态。",
                    400 or 409 or 422 => "请检查名称、端口占用和节点限制。",
                    429 => "操作过于频繁，请稍后再试。",
                    _ => "服务商未确认结果，请刷新核对。"
                };
                return;
            }
            bool partial = reply?["partial"] != null;
            saved = partial ? row!.Id : reply?["id"]?.ToString() ?? throw new InvalidOperationException();
            CloseEditor();
            bool viaVault = UseVault;
            var inventory = await ReadInventory();
            if (context != _context) return;
            _vaultMode = viaVault;
            PopulateTunnels(inventory);
            var updated = _tunnels.FirstOrDefault(t => t.Id == saved);
            if (updated != null) TunnelListBox.SelectedItem = updated;
            if (partial) { _notify("已删除，但客户端可能仍在线，请检查其他设备。",true); return; }
            if (op == "delete") { _notify(updated == null ? "隧道已删除" : "已提交删除，请稍后刷新。", updated != null); return; }
            if (updated == null) { _notify($"已提交 #{saved}，请稍后刷新，勿重复提交。",true); return; }
            if (bind && !Bound && updated.Compatible && _client is ("STOPPED" or "FAILED"))
            {
                await _rpc.CallAsync(["tunnel-bind-new", instance.Id, "SakuraFrp", saved, "tcp", "127.0.0.1",
                    instance.Port.ToString(), updated.Endpoint.Length > 0 ? updated.Endpoint : updated.Remote]);
                if (context != _context) return;
                await _refreshInstances();
                if (context == _context) _notify("已创建并绑定隧道，尚未启动穿透。",false);
            }
            else _notify(bind ? "已创建，请核对映射后手动绑定。" : $"已更新隧道 #{saved}",bind);
        }
        catch
        {
            if (context != _context) return;
            CloseEditor();
            _notify(saved == null ? "操作结果未确认，请先刷新隧道，避免重复提交。" : $"服务商已处理 #{saved}，请刷新列表并核对绑定。",true);
        }
        finally { if (context == _context) { _busy = false; UpdateActions(); } }
    }
}
