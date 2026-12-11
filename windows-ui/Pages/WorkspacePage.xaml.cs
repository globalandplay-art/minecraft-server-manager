using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Msl.Desktop.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Services;

namespace Msl.Desktop.Pages;

public partial class WorkspacePage : UserControl
{
    private readonly Action<string, string> _runInstanceAction;
    private readonly Action<InstanceItem> _acceptEula;
    private readonly Action<string, bool> _notify;
    private readonly Grid? _overlayHost;
    private readonly Action? _onBackToList;
    private readonly Action<InstanceItem?>? _onCurrentInstanceChanged;

    private readonly ConsoleView _consoleView;
    private readonly NetworkView _networkView;
    private readonly ResourcesView _resourcesView;
    private readonly BackupsView _backupsView;
    private readonly ConfigView _configView;

    private InstanceItem? _current;
    private readonly ObservableCollection<SwitcherOption> _switcherOptions = [];
    private List<InstanceItem> _allInstances = [];
    private bool _updatingSwitcher;
    private string _activeTab = "console";
    private string _requestedTab = "console";
    private bool _isExitingTab;
    private bool _promptingDirtySwitch;
    private string? _transitionTargetId;
    private UiMotion.TransitionHandle? _tabTransition;

    public InstanceItem? CurrentInstance => _current;
    public bool IsInstanceTransitioning => _transitionTargetId != null;
    public bool IsSwitcherDropDownOpen => InstanceSwitcher.IsDropDownOpen;

    public WorkspacePage(
        IRpcClient rpc,
        Action<string, string> runInstanceAction,
        Action<string, string> sendServerCommand,
        Action<InstanceItem> acceptEula,
        Action<string, bool> notify,
        Func<Task> refreshInstances,
        Action onTaskSubmitted,
        Grid? overlayHost = null,
        Action? onBackToList = null,
        Action<InstanceItem?>? onCurrentInstanceChanged = null)
    {
        InitializeComponent();
        _runInstanceAction = runInstanceAction;
        _acceptEula = acceptEula;
        _notify = notify;
        _overlayHost = overlayHost;
        _onBackToList = onBackToList;
        _onCurrentInstanceChanged = onCurrentInstanceChanged;

        InstanceSwitcher.ItemsSource = _switcherOptions;

        _consoleView = new ConsoleView(sendServerCommand);
        _networkView = new NetworkView(rpc, notify, refreshInstances, onTaskSubmitted);
        _resourcesView = new ResourcesView(rpc, notify, onTaskSubmitted);
        _backupsView = new BackupsView(rpc, notify, onTaskSubmitted, overlayHost);
        _configView = new ConfigView(rpc, notify, refreshInstances, sendServerCommand);
    }

    public void UpdateInstanceList(IReadOnlyList<InstanceItem> items)
    {
        var incoming = items.ToList();
        bool listUnchanged = _allInstances.Count == incoming.Count
            && _allInstances.Select(x => x.Id).SequenceEqual(incoming.Select(x => x.Id))
            && _allInstances.Select(x => x.Name + x.Provider + x.Version).SequenceEqual(incoming.Select(x => x.Name + x.Provider + x.Version));

        _allInstances = incoming;

        if (!listUnchanged)
        {
            _updatingSwitcher = true;
            _switcherOptions.Clear();
            foreach (var item in _allInstances) _switcherOptions.Add(new SwitcherOption(item));
            if (_current != null)
            {
                var match = _switcherOptions.FirstOrDefault(o => o.Item.Id == _current.Id);
                InstanceSwitcher.SelectedItem = match;
            }
            _updatingSwitcher = false;
        }
        else
        {
            // Keep DropDownOpen and keyboard highlight intact; update underlying item data silently
            for (int i = 0; i < _allInstances.Count && i < _switcherOptions.Count; i++)
            {
                _switcherOptions[i].Item = _allInstances[i];
            }
        }

        if (_current == null)
        {
            return;
        }

        var updated = _allInstances.FirstOrDefault(i => i.Id == _current.Id);
        if (IsInstanceTransitioning)
        {
            // Keep all instance actions disabled during instance switch transition so polling never re-enables stale controls
            return;
        }
        if (updated != null)
        {
            ApplyInstanceBinding(updated, forceImmediate: false, preserveSwitcherIfUnchanged: listUnchanged);
        }
        else
        {
            // Currently bound instance vanished from daemon list -> unbind and disable old actions
            UnbindMissingInstance();
        }
    }

    private void UnbindMissingInstance()
    {
        _current = null;
        _updatingSwitcher = true;
        InstanceSwitcher.SelectedItem = null;
        _updatingSwitcher = false;

        CoreIconHost.Content = null;
        CoreBadgeHost.Content = null;
        StateBadgeHost.Content = StatusBadgeHelper.CreateBadge("实例不存在", "\uE7BA", "Msl.WarningBg", "Msl.WarningFg");
        BoundIdHint.Text = _allInstances.Count == 0 ? "当前没有可用实例" : "当前实例已不存在，请重新选择";

        EulaBtn.Visibility = Visibility.Collapsed;
        RecoverBtn.Visibility = Visibility.Collapsed;
        StartBtn.Content = "启动";
        StartBtn.Style = (Style)FindResource(typeof(Button));
        StartBtn.IsEnabled = false;
        RestartBtn.IsEnabled = false;

        _consoleView.BindInstance(null);
        _networkView.BindInstance(null, true);
        _resourcesView.BindInstance(null, true);
        _backupsView.BindInstance(null, true);
        _configView.BindInstance(null, true);
        _onCurrentInstanceChanged?.Invoke(null);
        _notify(_allInstances.Count == 0 ? "实例列表为空，已进入未绑定状态" : "当前实例已消失，请重新选择实例", true);
    }

    public void BindInstance(InstanceItem item, bool forceImmediate)
    {
        if (!_allInstances.Any(x => x.Id == item.Id))
        {
            _allInstances.Add(item);
            _updatingSwitcher = true;
            _switcherOptions.Add(new SwitcherOption(item));
            _updatingSwitcher = false;
        }

        ApplyInstanceBinding(item, forceImmediate, preserveSwitcherIfUnchanged: false);
    }

    private void ApplyInstanceBinding(InstanceItem item, bool forceImmediate, bool preserveSwitcherIfUnchanged)
    {
        bool switched = forceImmediate || _current == null || _current.Id != item.Id;
        _current = item;

        if (!preserveSwitcherIfUnchanged || switched)
        {
            _updatingSwitcher = true;
            var match = _switcherOptions.FirstOrDefault(o => o.Item.Id == item.Id);
            if (match != null) match.Item = item;
            if (!Equals(InstanceSwitcher.SelectedItem, match))
            {
                InstanceSwitcher.SelectedItem = match;
            }
            _updatingSwitcher = false;
        }

        CoreIconHost.Content = StatusBadgeHelper.CreateVersionBlockIconForInstance(item.Version, item.Provider, 28);
        CoreBadgeHost.Content = StatusBadgeHelper.CreateBadge(
            $"{item.ProviderLabel} {item.Version}", null, "Msl.NeutralBadgeBg", "Msl.NeutralBadgeFg");
        var st = StatusBadgeHelper.DescribeState(item.State);
        StateBadgeHost.Content = StatusBadgeHelper.CreateBadge(st.Text, st.Glyph, st.BgKey, st.FgKey);
        BoundIdHint.Text = item.DisplayAddress;

        EulaBtn.Visibility = item.EulaAccepted ? Visibility.Collapsed : Visibility.Visible;
        RecoverBtn.Visibility = item.State == "DEGRADED" ? Visibility.Visible : Visibility.Collapsed;
        StartBtn.Style = (Style)FindResource(typeof(Button));
        if (item.IsActive)
        {
            StartBtn.Content = "停止";
            StartBtn.IsEnabled = !IsInstanceTransitioning && item.State != "STOPPING";
        }
        else
        {
            StartBtn.Content = "启动";
            StartBtn.IsEnabled = !IsInstanceTransitioning && item.EulaAccepted && item.State != "DEGRADED";
        }
        RestartBtn.IsEnabled = !IsInstanceTransitioning && item.IsActive && item.State != "STOPPING";
        EulaBtn.IsEnabled = !IsInstanceTransitioning;
        RecoverBtn.IsEnabled = !IsInstanceTransitioning;
        TabContentHost.IsEnabled = !IsInstanceTransitioning;
        TabContentHost.IsHitTestVisible = !IsInstanceTransitioning;

        _consoleView.BindInstance(item.Id);
        _networkView.BindInstance(item, switched);
        _resourcesView.BindInstance(item, switched);
        _backupsView.BindInstance(item, switched);
        _configView.BindInstance(item, switched);
        _onCurrentInstanceChanged?.Invoke(item);
    }

    public IReadOnlyList<FrameworkElement> GetAnimationModules()
    {
        var list = new List<FrameworkElement> { TopInstanceBar };
        list.AddRange(GetActiveViewModules(_activeTab));
        return list;
    }

    private IReadOnlyList<FrameworkElement> GetActiveViewModules(string key) => key switch
    {
        "network" => _networkView.GetAnimationModules(),
        "resources" => _resourcesView.GetAnimationModules(),
        "backups" => _backupsView.GetAnimationModules(),
        "config" => _configView.GetAnimationModules(),
        _ => _consoleView.GetAnimationModules()
    };

    private FrameworkElement GetTabView(string key) => key switch
    {
        "network" => _networkView,
        "resources" => _resourcesView,
        "backups" => _backupsView,
        "config" => _configView,
        _ => _consoleView
    };

    public string DisplayedTab => _activeTab;
    public string RequestedTab => _requestedTab;

    public void SwitchTab(string key, bool animateTransition = true)
    {
        void ApplyTab(string targetKey)
        {
            _activeTab = targetKey;
            TabContentHost.Children.Clear();
            TabContentHost.Children.Add(GetTabView(targetKey));
        }

        if (!animateTransition || TabContentHost.Children.Count == 0)
        {
            _requestedTab = key;
            _isExitingTab = false;
            _tabTransition?.Cancel();
            _tabTransition = null;
            ApplyTab(key);
            UiMotion.ResetModules(GetActiveViewModules(key));
            return;
        }

        if (!_isExitingTab && _activeTab == key && _requestedTab == key) return;
        if (_isExitingTab && _requestedTab == key) return;

        _requestedTab = key;

        if (_isExitingTab && _activeTab == key)
        {
            _isExitingTab = false;
            _tabTransition?.FreezeForContinuation();
            _tabTransition = UiMotion.PlayResumeModules(TabContentHost, GetActiveViewModules(key));
            return;
        }

        if (_isExitingTab) return;

        _tabTransition?.FreezeForContinuation();
        _tabTransition = null;
        _isExitingTab = true;

        var outgoingView = TabContentHost.Children[0] as FrameworkElement;
        var outgoingModules = GetActiveViewModules(_activeTab);
        UiMotion.TransitionHandle? exitHandle = null;
        exitHandle = UiMotion.PlayExitModules(outgoingView, outgoingModules, TabContentHost, () =>
        {
            _isExitingTab = false;
            string targetKey = _requestedTab;
            ApplyTab(targetKey);
            exitHandle?.ResetAfterSwap();
            TabContentHost.UpdateLayout();
            _tabTransition = UiMotion.PlayEnterModules(GetActiveViewModules(targetKey), TabContentHost, rowStaggerMs: 16.0);
        }, restoreOnComplete: false);
        _tabTransition = exitHandle;
    }

    public void UpdateLogsFor(string instanceId, string raw)
    {
        if (_current?.Id != instanceId) return;
        _consoleView.UpdateLogs(instanceId, raw);
    }

    private void InstanceSwitcher_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingSwitcher || _promptingDirtySwitch) return;
        if (InstanceSwitcher.SelectedItem is not SwitcherOption opt) return;
        if (_current != null && opt.Item.Id == _current.Id) return;

        RequestSwitchTo(opt.Item);
    }

    public void RequestSwitchTo(InstanceItem next)
    {
        if (_current != null && _current.Id != next.Id && _configView.HasUnsavedChanges)
        {
            var prev = _current;
            if (_overlayHost != null)
            {
                _promptingDirtySwitch = true;
                OverlayHelper.ShowAsyncModal(
                    _overlayHost,
                    "配置有未保存修改",
                    $"实例「{prev.Name}」的配置表单有尚未保存的更改。\n\n选择「保留草稿并切换」可暂时保存草稿待切回时继续编辑；选择「放弃修改」将丢弃更改。",
                    "保留草稿并切换",
                    "放弃修改并切换",
                    isDanger: true,
                    onConfirmAsync: session =>
                    {
                        session.Close(restoreFocus: false);
                        _configView.DiscardCurrentDraft();
                        _promptingDirtySwitch = false;
                        SwitchInstanceWithTransition(next);
                        return Task.CompletedTask;
                    },
                    onCancel: () =>
                    {
                        _configView.PreserveCurrentDraft();
                        _promptingDirtySwitch = false;
                        SwitchInstanceWithTransition(next);
                    });
                return;
            }
            _configView.PreserveCurrentDraft();
        }
        SwitchInstanceWithTransition(next);
    }

    private void SwitchInstanceWithTransition(InstanceItem next)
    {
        _tabTransition?.Cancel();
        _tabTransition = null;

        if (TabContentHost.Children.Count == 0 || !IsLoaded)
        {
            _transitionTargetId = null;
            BindInstance(next, forceImmediate: true);
            UiMotion.ResetModules(GetActiveViewModules(_activeTab));
            return;
        }

        // Synchronize selector/hint cleanly and disable ALL instance actions & child tabs until switch finishes
        _transitionTargetId = next.Id;
        StartBtn.IsEnabled = false;
        RestartBtn.IsEnabled = false;
        EulaBtn.IsEnabled = false;
        RecoverBtn.IsEnabled = false;
        TabContentHost.IsEnabled = false;
        TabContentHost.IsHitTestVisible = false;
        _updatingSwitcher = true;
        var opt = _switcherOptions.FirstOrDefault(o => o.Item.Id == next.Id);
        if (opt != null) InstanceSwitcher.SelectedItem = opt;
        _updatingSwitcher = false;
        BoundIdHint.Text = $"正在切换至 {next.Name}…";

        var outgoingView = TabContentHost.Children[0] as FrameworkElement;
        var outgoingModules = GetActiveViewModules(_activeTab);
        string targetId = next.Id;
        _tabTransition = UiMotion.PlayExitModules(outgoingView, outgoingModules, TabContentHost, () =>
        {
            if (_transitionTargetId != targetId) return;
            _transitionTargetId = null;
            TabContentHost.IsEnabled = true;
            TabContentHost.IsHitTestVisible = true;
            var latestNext = _allInstances.FirstOrDefault(i => i.Id == targetId) ?? next;
            BindInstance(latestNext, forceImmediate: true);
            TabContentHost.UpdateLayout();
            _tabTransition = UiMotion.PlayEnterModules(GetActiveViewModules(_activeTab), TabContentHost, rowStaggerMs: 16.0);
        });
    }

    public (string Switcher, string CurrentId, string LogText) Snapshot() =>
        (InstanceSwitcher.SelectedItem?.ToString() ?? "", _current?.Id ?? "", _consoleView.DumpText());

    public Task<string> SelfTestProbe(string host, string port) => _networkView.SelfTestProbe(host, port);

    public string SelfTestChangeProbeTarget(string host, string port) => _networkView.SelfTestChangeProbeTarget(host, port);

    public string SelfTestProbeBadge() => _networkView.SelfTestProbeBadge();

    public Task<string> SelfTestStaleGuard() => _networkView.SelfTestStaleGuard();

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_configView.HasUnsavedChanges) _configView.PreserveCurrentDraft();
        _onBackToList?.Invoke();
    }

    private void Power_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null || IsInstanceTransitioning) return;
        _runInstanceAction(_current.Id, _current.IsActive ? "stop" : "start");
    }
    private void Restart_Click(object sender, RoutedEventArgs e) { if (_current != null && !IsInstanceTransitioning) _runInstanceAction(_current.Id, "restart"); }
    private void Recover_Click(object sender, RoutedEventArgs e) { if (_current != null && !IsInstanceTransitioning) _runInstanceAction(_current.Id, "recover"); }
    private void Eula_Click(object sender, RoutedEventArgs e) { if (_current != null && !IsInstanceTransitioning) _acceptEula(_current); }

    private sealed class SwitcherOption
    {
        public InstanceItem Item { get; set; }
        public SwitcherOption(InstanceItem item) => Item = item;
        public override string ToString() => $"{Item.Name} ({Item.ProviderLabel} {Item.Version})";
        public override bool Equals(object? obj) => obj is SwitcherOption other && Item.Id == other.Item.Id;
        public override int GetHashCode() => Item.Id.GetHashCode();
    }
}
