using System.Text.Json.Nodes;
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
    private readonly Action<string,bool> _notify;
    private InstanceItem? _item;
    private JsonNode? _lists;
    private string _kind="online";
    private long _epoch;
    private bool _busy, _reading, _stale;
    private readonly Dictionary<string,Border> _rows=new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Windows.Threading.DispatcherTimer _timer=new(){Interval=TimeSpan.FromSeconds(8)};
    public PlayersView(IRpcClient rpc,Grid? host,Action<string,bool> notify)
    {
        InitializeComponent();
        _rpc=rpc; _notify=notify; _host=host;
        foreach(RadioButton tab in Tabs.Children)
            tab.Checked+=(_,_)=>{_kind=(string)tab.Tag; Render(); if(IsLoaded) _=Refresh();};
        PlayerBox.TextChanged+=(_,_)=>Render();
        _timer.Tick+=async (_,_)=>await Refresh();
        Loaded+=async (_,_)=>{Render(); _timer.Start(); await Refresh();};
        Unloaded+=(_,_)=>{_timer.Stop(); ++_epoch; _reading=_busy=false;};
    }
    private bool _connected=true;
    public void SetConnected(bool connected)
    {
        if (_connected==connected) return;
        _connected=connected;
        _stale=true;
        if(IsLoaded) { Render(); if(connected) _=Refresh(); }
    }
    public void White() => ((RadioButton)Tabs.Children[1]).IsChecked=true;
    public void Bind(InstanceItem? item)
    {
        bool changed=item?.Id!=_item?.Id;
        bool update=changed || item?.State!=_item?.State || item?.OnlineSample!=_item?.OnlineSample;
        _item=item;
        if(changed)
        {
            ++_epoch; _lists=null; _busy=_stale=_reading=false; PlayerBox.Clear();
            Rows.Children.Clear(); _rows.Clear();
            if(IsLoaded) _=Refresh();
        }
        if(update && IsLoaded) Render();
    }
    private async void Refresh_Click(object sender,RoutedEventArgs e)=>await Refresh();
    private async Task Refresh()
    {
        if(!_connected || _reading || _busy || _item==null || !IsLoaded) return;
        var token=_epoch;
        _reading=true;
        try
        {
            var data=await _rpc.CallAsync(["players-get",_item.Id],5000);
            if(token!=_epoch || !_connected)return;
            foreach(var k in new[]{"white","ops","ban"}) if(data?[k] is not JsonArray) throw new FormatException();
            _lists=data; _stale=false;
        }
        catch { if(token==_epoch)_stale=true; }
        finally { if(token==_epoch){_reading=false;Render();} }
    }
    private IEnumerable<JsonObject> Entries(string k)=> (_lists?[k] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>();
    private JsonObject? Find(string k,string n)=>Entries(k).FirstOrDefault(x=>string.Equals(x["name"]?.ToString(),n,StringComparison.OrdinalIgnoreCase));
    private bool Running=>_item?.State=="RUNNING";
    private IEnumerable<string> Online()=>Running ? _item!.OnlineSample.Split(',',StringSplitOptions.RemoveEmptyEntries) : [];
    private bool Ready=>_connected && !_busy && !_stale && _lists!=null && (Running || _item?.State=="STOPPED");
    private void Render()
    {
        string query=PlayerBox.Text.Trim();
        foreach (RadioButton tab in Tabs.Children)
        {
            string key=(string)tab.Tag;
            string title=key switch {"white"=>"白名单","ops"=>"管理员","ban"=>"封禁名单",_=>"在线玩家"};
            string count=key=="online" ? !_connected ? "未知" : Running ? _item!.PlayersText.Split('/')[0] : _item?.State=="STOPPED" ? "0" : "未知" : _lists?[key] is JsonArray items ? items.Count.ToString() : "";
            tab.Content=title+" "+count;
        }
        Add.Visibility=_kind=="online"?Visibility.Collapsed:Visibility.Visible;
        Add.ToolTip=Running?"输入完整玩家名后操作":"停服时无法可靠核验新增玩家身份，请启动服务器后添加";
        Add.Content=_kind switch{"white"=>"加入白名单","ops"=>"设为管理员",_=>"封禁玩家"};
        Add.IsEnabled=Ready && Running && _kind!="online" && System.Text.RegularExpressions.Regex.IsMatch(query,@"\A[a-zA-Z0-9_]{1,16}\z") && Find(_kind,query)==null;
        var names=(_kind=="online"?Online():Entries(_kind).Select(x=>x["name"]!.ToString()))
            .Where(n=>n.Contains(query,StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
        var keep=names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var n in _rows.Keys.Where(n=>!keep.Contains(n)).ToList()){Rows.Children.Remove(_rows[n]);_rows.Remove(n);}
        int index=0;
        foreach(var n in names)
        {
            if(!_rows.TryGetValue(n,out var row))
            {
                var more=new Button{Content="更多",Style=(Style)FindResource("ListAction")};
                more.Click+=(_,_)=>Menu(more,n);
                var dock=new DockPanel();
                var avatar=new TextBlock{FontFamily=new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),Text="\uE77B",FontSize=18,Width=32,VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(avatar,Dock.Left);dock.Children.Add(avatar);
                DockPanel.SetDock(more,Dock.Right);dock.Children.Add(more);
                dock.Children.Add(new TextBlock{Style=(Style)FindResource("ListTitle"),VerticalAlignment=VerticalAlignment.Center});
                row=new Border{Child=dock,Style=(Style)FindResource("ListStandard")};
                SurfaceMotion.Card(row,false,actions:more);
                _rows[n]=row;Rows.Children.Insert(index,row);
            }
            var label=(TextBlock)((DockPanel)row.Child).Children[2];
            var info=Find(_kind,n);
            string extra=_kind switch{"ops"=>"权限等级 "+info?["level"],"ban"=>info?["reason"]+" · "+info?["expires"],_=>""};
            string flags=(Find("ops",n)!=null?" · 管理员":"")+(Find("white",n)!=null?" · 白名单":"");
            string title=(extra.Length==0?n:n+"   "+extra)+(_kind=="online"?flags:Online().Contains(n) && _connected?" · 在线":"");
            if(label.Text!=title){label.Text=title;label.ToolTip=title;}
            index++;
        }
        Hint.Text=!_connected?"连接中断，在线状态未知":_stale?"同步失败，保留上次数据，操作暂不可用":_busy?"正在提交…":_kind=="online"?
            Running?$"在线采样 {names.Count} 人，服务器可能只返回部分玩家":"服务器未运行":
            $"{names.Count} 条记录"+(Running?"":" · 停服时仅可移除已核实的记录");
    }
    private void Menu(Button button,string name)
    {
        var menu=new ContextMenu{PlacementTarget=button};
        void Option(string caption,Action go){var item=new MenuItem{Header=caption};item.Click+=(_,_)=>go();menu.Items.Add(item);}
        Option("复制玩家名称",()=>{try{Clipboard.SetText(name);}catch{_notify("剪贴板不可用",true);}});
        var token=_epoch;
        if(Ready)
        {
            foreach(var (kind,plus,minus) in new[]{("white","加入白名单","移出白名单"),("ops","授予管理员","撤销管理员"),("ban","封禁玩家","解除封禁")})
            {
                bool has=Find(kind,name)!=null;
                if(Running || has) Option(has?minus:plus,()=>{if(token==_epoch)Confirm(name,kind+(has?"-":"+"),has?minus:plus);});
            }
            if(Online().Contains(name)) Option("踢出服务器",()=>{if(token==_epoch)Confirm(name,"kick","踢出服务器");});
        }
        menu.IsOpen=true;
    }
    private void Add_Click(object sender,RoutedEventArgs e)=>Confirm(PlayerBox.Text.Trim(),_kind+"+",Add.Content.ToString()!);
    private void Confirm(string name,string action,string caption)
    {
        if(!Ready || _host==null || _item==null)return;
        var token=_epoch; var id=_item.Id;var running=Running;
        string impact=action switch{"ops+"=>"授予服务器管理权限","ops-"=>"撤销管理权限","ban+"=>"玩家将无法加入服务器","kick"=>"断开当前连接",_=>"更改服务器名单"};
        var uuid=Find(action[..^1],name)?["uuid"]?.ToString()??"";
        OverlayHelper.ShowConfirm(_host,caption+"？",$"服务器「{_item.Name}」 · {name} · {impact}",caption,true,async ()=>{
            if(token!=_epoch || !Ready || Running!=running || _reading || (action=="kick" && !Online().Contains(name)) || (action!="kick" && (Find(action[..^1],name)?["uuid"]?.ToString()??"")!=uuid)){_notify("状态已变化或正在同步，请重试",true);return;}
            _busy=true;Render();
            try {
                await _rpc.CallAsync(["player-change",id,action,name,uuid]);
                if(token!=_epoch)return;
                _busy=false;await Refresh();
                if(token!=_epoch)return;
                bool verified=action!="kick" && !_stale && ((Find(action[..^1],name)!=null)==action.EndsWith("+"));
                _notify(verified?"名单已更新":"已发送，结果待确认",false);
            }catch { if(token==_epoch){_stale=true;_notify("操作结果无法确认，请刷新名单后核对",true);} }
            finally {if(token==_epoch){_busy=false;Render();}}
        });
    }
}
