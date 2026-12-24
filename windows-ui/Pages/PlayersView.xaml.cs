using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Msl.Desktop.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Services;

namespace Msl.Desktop.Pages;

public partial class PlayersView : UserControl
{
    private readonly IRpcClient _rpc;
    private readonly Grid? _host;
    private readonly Action<string, bool> _notify;
    private InstanceItem? _item;
    private JsonNode? _lists;
    private string _filter = "all";
    private long _epoch;
    private bool _busy, _reading, _stale;
    private bool _connected = true;
    private readonly Dictionary<string, Border> _rows = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Windows.Threading.DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(8) };

    public PlayersView(IRpcClient rpc, Grid? host, Action<string, bool> notify)
    {
        InitializeComponent();
        _rpc = rpc;
        _notify = notify;
        _host = host;
        PlayerBox.TextChanged += (_, _) => Render();
        _timer.Tick += async (_, _) => await Refresh();
        Loaded += async (_, _) => { Render(); _timer.Start(); await Refresh(); };
        Unloaded += (_, _) => { _timer.Stop(); ++_epoch; _reading = _busy = false; };
    }

    public void SetConnected(bool connected)
    {
        if (_connected == connected) return;
        _connected = connected;
        _stale = true;
        if (IsLoaded) { Render(); if (connected) _ = Refresh(); }
    }

    public void White()
    {
        for (int i = 0; i < FilterBox.Items.Count; i++)
        {
            if (FilterBox.Items[i] is ComboBoxItem cbi && (string?)cbi.Tag == "white")
            {
                FilterBox.SelectedIndex = i;
                break;
            }
        }
    }

    public void Bind(InstanceItem? item)
    {
        bool changed = item?.Id != _item?.Id;
        bool update = changed || item?.State != _item?.State || item?.OnlineSample != _item?.OnlineSample;
        _item = item;
        if (changed)
        {
            ++_epoch;
            _lists = null;
            _busy = _stale = _reading = false;
            PlayerBox.Clear();
            Rows.Children.Clear();
            _rows.Clear();
            if (IsLoaded) _ = Refresh();
        }
        if (update) Render();
    }

    public Task RefreshFromSidebarAsync() => Refresh(true);

    private void FilterBox_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (FilterBox.SelectedItem is ComboBoxItem cbi && cbi.Tag is string tag)
        {
            _filter = tag;
            if (IsLoaded) Render();
        }
    }

    private async Task Refresh(bool manual = false, bool allowWhileBusy = false)
    {
        if (!_connected || _reading || (_busy && !allowWhileBusy) || _item == null || (!manual && !IsLoaded)) return;
        var token = _epoch;
        _reading = true;
        try
        {
            var data = await _rpc.CallAsync(["players-get", _item.Id], 5000);
            if (token != _epoch || !_connected) return;
            foreach (var k in new[] { "white", "ops", "ban" })
                if (data?[k] is not JsonArray) throw new FormatException();
            _lists = data;
            _stale = false;
        }
        catch { if (token == _epoch) _stale = true; }
        finally { if (token == _epoch) { _reading = false; Render(); } }
    }

    private IEnumerable<JsonObject> Entries(string k) =>
        (_lists?[k] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>();

    private JsonObject? Find(string k, string n) =>
        Entries(k).FirstOrDefault(x => string.Equals(x["name"]?.ToString(), n, StringComparison.OrdinalIgnoreCase));

    private bool Running => _item?.State == "RUNNING";
    private HashSet<string> OnlineSet => Running
        ? new HashSet<string>(_item!.OnlineSample.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.OrdinalIgnoreCase)
        : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private bool Ready => _connected && !_busy && !_stale && _lists != null && (Running || _item?.State == "STOPPED");

    private List<string> CollectAllKnownNames(HashSet<string> online)
    {
        var all = new HashSet<string>(online, StringComparer.OrdinalIgnoreCase);
        foreach (var k in new[] { "white", "ops", "ban" })
            foreach (var entry in Entries(k))
                if (entry["name"]?.ToString() is { Length: > 0 } name)
                    all.Add(name);
        return all.OrderByDescending(n => online.Contains(n)).ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private bool MatchesFilter(string name, string filter, HashSet<string> online) => filter switch
    {
        "online" => online.Contains(name),
        "offline" => !online.Contains(name),
        "white" => Find("white", name) != null,
        "ops" => Find("ops", name) != null,
        "ban" => Find("ban", name) != null,
        _ => true
    };

    private void Render()
    {
        string query = PlayerBox.Text.Trim();
        var online = OnlineSet;
        var allKnown = CollectAllKnownNames(online);

        // Update filter counts in ComboBox
        foreach (var obj in FilterBox.Items)
        {
            if (obj is not ComboBoxItem cbi || cbi.Tag is not string key) continue;
            string label = key switch
            {
                "online" => "在线玩家",
                "offline" => "离线玩家",
                "white" => "白名单",
                "ops" => "管理员",
                "ban" => "封禁名单",
                _ => "全部玩家"
            };
            int count = allKnown.Count(n => MatchesFilter(n, key, online));
            cbi.Content = $"{label}  {count}";
        }

        Add.IsEnabled = Ready && Running && Regex.IsMatch(query, @"\A[a-zA-Z0-9_]{3,16}\z");
        Add.ToolTip = Running
            ? "输入 3–16 位完整玩家名后点击添加到白名单 / 管理员"
            : "停服时无法可靠核验新增玩家身份，请启动服务器后添加";

        var visible = allKnown
            .Where(n => MatchesFilter(n, _filter, online))
            .Where(n => string.IsNullOrEmpty(query)
                || n.Contains(query, StringComparison.OrdinalIgnoreCase)
                || (Find("white", n)?["uuid"]?.ToString()?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                || (Find("ops", n)?["uuid"]?.ToString()?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                || (Find("ban", n)?["uuid"]?.ToString()?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();

        var keep = visible.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var n in _rows.Keys.Where(n => !keep.Contains(n)).ToList())
        {
            Rows.Children.Remove(_rows[n]);
            _rows.Remove(n);
        }

        int index = 0;
        foreach (var n in visible)
        {
            if (!_rows.TryGetValue(n, out var row))
            {
                var more = new Button { Content = "⋯", Style = (Style)FindResource("ListAction"), MinWidth = 32, Height = 28, Padding = new Thickness(6, 0, 6, 0), ToolTip = "更多操作" };
                more.Click += (_, _) => Menu(more, n);
                var dock = new DockPanel();
                var avatar = new TextBlock
                {
                    FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),
                    Text = "\uE77B",
                    FontSize = 18,
                    Width = 32,
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(avatar, Dock.Left);
                dock.Children.Add(avatar);
                DockPanel.SetDock(more, Dock.Right);
                dock.Children.Add(more);

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock { Style = (Style)FindResource("ListTitle"), FontSize = 14 });
                info.Children.Add(new TextBlock { Style = (Style)FindResource("ListSubtitle"), FontSize = 12 });
                dock.Children.Add(info);

                var host = new Grid();
                host.Children.Add(dock);
                row = new Border { Child = host, Style = (Style)FindResource("ListStandard"),
                    Height = 42, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0) };
                SurfaceMotion.Card(row, false, plain: true, actions: more);
                _rows[n] = row;
                Rows.Children.Insert(index, row);
            }

            var infoStack = (StackPanel)((Grid)row.Child).Children.OfType<DockPanel>().Single().Children[2];
            var titleBlock = (TextBlock)infoStack.Children[0];
            var subBlock = (TextBlock)infoStack.Children[1];

            var tags = new List<string>();
            tags.Add(!_connected ? "状态未知" : online.Contains(n) ? "在线" : "离线");
            if (Find("ops", n) != null) tags.Add("管理员");
            if (Find("white", n) != null) tags.Add("白名单");
            if (Find("ban", n) != null) tags.Add("已封禁");

            string subText = string.Join(" · ", tags);
            if (titleBlock.Text != n) titleBlock.Text = n;
            if (subBlock.Text != subText) { subBlock.Text = subText; subBlock.ToolTip = subText; }
            index++;
        }

        EmptyPlayers.Visibility = visible.Count == 0 && _connected && !_stale && _lists != null
            ? Visibility.Visible : Visibility.Collapsed;
        string statusSuffix = !_connected ? " · 连接中断，在线状态未知"
            : _stale ? " · 同步失败，保留上次可信数据"
            : _busy ? " · 正在提交…"
            : Running ? "" : " · 服务器已停止";
        Hint.Text = $"共 {allKnown.Count} 名已知玩家"
            + (_connected && !_stale ? $" · 列表显示 {online.Count} 人在线" : "")
            + (visible.Count != allKnown.Count ? $" · 当前显示 {visible.Count} 名" : "")
            + statusSuffix;
        Hint.ToolTip = "在线状态来自 Minecraft 状态包 players.sample（原版最多返回 12 人，开启 hide-online-players 时可能不显示）。";
    }

    private void Menu(Button button, string name)
    {
        var menu = new ContextMenu { PlacementTarget = button };
        void Option(string caption, Action go)
        {
            var item = new MenuItem { Header = caption };
            item.Click += (_, _) => go();
            menu.Items.Add(item);
        }
        Option("复制玩家名称", () => { try { Clipboard.SetText(name); } catch { _notify("剪贴板不可用", true); } });
        var token = _epoch;
        if (Ready)
        {
            foreach (var (kind, plus, minus) in new[]
            {
                ("white", "加入白名单", "移出白名单"),
                ("ops", "授予管理员", "撤销管理员"),
                ("ban", "封禁玩家", "解除封禁")
            })
            {
                bool has = Find(kind, name) != null;
                if (Running || has)
                    Option(has ? minus : plus, () => { if (token == _epoch) Confirm(name, kind + (has ? "-" : "+"), has ? minus : plus); });
            }
            if (OnlineSet.Contains(name))
                Option("踢出服务器", () => { if (token == _epoch) Confirm(name, "kick", "踢出服务器"); });
        }
        menu.IsOpen = true;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        string name = PlayerBox.Text.Trim();
        if (!Regex.IsMatch(name, @"\A[a-zA-Z0-9_]{3,16}\z")) return;
        string targetKind = _filter is "ops" or "ban" ? _filter : "white";
        string caption = targetKind switch { "ops" => "授予管理员", "ban" => "封禁玩家", _ => "加入白名单" };
        Confirm(name, targetKind + "+", caption);
    }

    private void Confirm(string name, string action, string caption)
    {
        if (!Ready || _host == null || _item == null) return;
        var token = _epoch;
        var id = _item.Id;
        var running = Running;
        string impact = action switch
        {
            "ops+" => "授予服务器管理权限",
            "ops-" => "撤销管理权限",
            "ban+" => "玩家将无法加入服务器",
            "kick" => "断开当前连接",
            _ => "更改服务器名单"
        };
        var uuid = action == "kick" ? "" : (Find(action[..^1], name)?["uuid"]?.ToString() ?? "");
        OverlayHelper.ShowConfirm(_host, caption + "？", $"服务器「{_item.Name}」 · {name} · {impact}", caption, true, async () =>
        {
            if (token != _epoch || !Ready || Running != running || _reading
                || (action == "kick" && !OnlineSet.Contains(name))
                || (action != "kick" && (Find(action[..^1], name)?["uuid"]?.ToString() ?? "") != uuid))
            {
                _notify("状态已变化或正在同步，请重试", true);
                return;
            }
            _busy = true;
            Render();
            try
            {
                await _rpc.CallAsync(["player-change", id, action, name, uuid]);
                if (token != _epoch) return;
                if (running) await Task.Delay(600);
                if (token != _epoch) return;
                await Refresh(manual: true, allowWhileBusy: true);
                if (token != _epoch) return;
                bool verified = action != "kick" && !_stale && ((Find(action[..^1], name) != null) == action.EndsWith("+"));
                if (running && action != "kick" && !verified && !_stale)
                {
                    await Task.Delay(900);
                    if (token != _epoch) return;
                    await Refresh(manual: true, allowWhileBusy: true);
                    if (token != _epoch) return;
                    verified = !_stale && ((Find(action[..^1], name) != null) == action.EndsWith("+"));
                }
                _notify(verified ? "名单已更新" : "已发送，结果待确认", false);
            }
            catch
            {
                if (token == _epoch)
                {
                    _stale = true;
                    _notify("操作结果无法确认，请刷新名单后核对", true);
                }
            }
            finally { if (token == _epoch) { _busy = false; Render(); } }
        });
    }
}
