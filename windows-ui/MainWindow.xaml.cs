using System.Drawing;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Msl.Desktop.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Pages;
using Msl.Desktop.Services;
using WinForms = System.Windows.Forms;
using DrawingColor = System.Drawing.Color;
using MediaColor = System.Windows.Media.Color;

namespace Msl.Desktop;

public partial class MainWindow : Window
{
    private readonly IRpcClient _rpc;
    private readonly UiSettings _settings;
    private readonly DispatcherTimer _poller;

    private readonly InstancesPage _instancesPage;
    private readonly WizardPage _wizardPage;
    private readonly SettingsPage _settingsPage;
    private readonly WorkspacePage _workspacePage;

    private WinForms.NotifyIcon? _trayIcon;
    private bool _allowClose;
    private bool _pollingInstances;
    private bool _suppressPrimaryNav;
    private bool _suppressSideNavSwitch;
    private string _activePrimary = "";
    private string _displayedPrimary = "";
    private double _sidebarWidth;
    private long _navGeneration;
    private bool _isPrimaryExiting;
    private bool _isSidebarEntering;
    private bool _deferredInstanceSidebarSync;
    private PrimaryTarget? _pendingPrimaryTarget;
    private UiMotion.TransitionHandle? _primaryTransition;
    private UiMotion.TransitionHandle? _sidebarExitTransition;
    private UiMotion.TransitionHandle? _sidebarEnterTransition;

    private sealed record PrimaryTarget(
        string Key,
        double SidebarWidth,
        Func<IEnumerable<UIElement>>? SideItemsFactory,
        Action PrepareIncoming,
        Action? AfterLayout);
    private string _activeWorkspaceTab = "console";
    private string _activeWizardTab = "official";
    private string _activeSettingsTab = "personalization";
    private readonly HashSet<string> _completedTasks = [];
    private readonly HashSet<string> _knownTasks = [];
    private readonly HashSet<string> _cancellingTasks = [];
    private readonly Dictionary<string, DateTime> _taskTimestamps = new();
    private readonly List<FeedMessage> _messages = [];
    private List<TaskItem> _latestTasks = [];
    private IReadOnlyList<InstanceItem> _latestInstances = [];
    private string _daemonStatusMessage = "已就绪 · 正在连接本地后台守护进程…";
    private bool _taskFeedOpen;
    private bool _hasUnreadActivity;

    private ModalDialogSession? _exitModalSession;
    private bool _shutdownInProgress;
    private readonly UpdateService _updateService;

    private readonly Dictionary<string, RadioButton> _workspaceNavs = new();
    private readonly Dictionary<string, RadioButton> _wizardNavs = new();
    private readonly Dictionary<string, RadioButton> _settingsNavs = new();

    private sealed record FeedMessage(DateTime OccurredAt, string Message, bool IsError);

    public MainWindow(IRpcClient rpc, UiSettings settings, bool enableTray = true)
    {
        InitializeComponent();
        var refreshInstancesButton = new CatalogRefreshButton
        {
            Name = "RefreshInstancesButton", ToolTip = "刷新服务器列表"
        };
        System.Windows.Automation.AutomationProperties.SetName(refreshInstancesButton, "刷新服务器列表");
        InstanceHeader.Children.Add(refreshInstancesButton);
        refreshInstancesButton.Click += async (_, _) =>
        {
            if (_pollingInstances || _isPrimaryExiting || _activePrimary != "instances" || _taskFeedOpen) return;
            refreshInstancesButton.ShowState(WizardPage.RefreshState.Refreshing);
            try { await RefreshAllAsync(); }
            finally { refreshInstancesButton.ShowState(WizardPage.RefreshState.Idle); }
        };
        _rpc = rpc;
        _settings = settings;
        try
        {
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(
                new Uri("pack://application:,,,/Assets/msl-launcher.ico", UriKind.Absolute));
        }
        catch { }

        _instancesPage = new InstancesPage(
            openWorkspace: OpenWorkspaceFor,
            openWizard: mode =>
            {
                _activeWizardTab = mode switch
                {
                    1 => "mrpack",
                    2 => "copy",
                    _ => "official"
                };
                if (_wizardNavs.TryGetValue(_activeWizardTab, out var wzRb)) wzRb.IsChecked = true;
                if (_activePrimary == "wizard") _wizardPage?.SwitchSection(_activeWizardTab);
                else NavWizard.IsChecked = true;
            },
            runInstanceAction: RunInstanceAction,
            acceptEula: PromptAcceptEula,
            refresh: RefreshAllAsync
        );

        _wizardPage = new WizardPage(_rpc, NotifyStatus, () =>
        {
            FlashTaskTrigger(markUnread: true);
            _ = PollTasksAsync();
            NavInstances.IsChecked = true;
        });

        _updateService = new UpdateService();
        _updateService.Configure(_settings.AutoCheckUpdates, _settings.AutoDownloadUpdates, _settings.UpdateChannel, _settings.LastUpdateCheckUtc);
        _updateService.StateChanged += snap =>
        {
            if (!string.IsNullOrWhiteSpace(snap.LastCheckUtc) && snap.LastCheckUtc != _settings.LastUpdateCheckUtc)
            {
                _settings.LastUpdateCheckUtc = snap.LastCheckUtc;
                try { _settings.Save(_rpc.DataDirectory); } catch { }
            }
        };
        _updateService.UpdateDiscovered += snap =>
        {
            Dispatcher.BeginInvoke(() => NotifyStatus($"发现新版本 MSL {snap.AvailableVersion}（Build #{snap.AvailableBuildNumber}），可在「设置 → 软件更新」查看详情。", false));
        };
        _updateService.UpdateReadyToInstall += snap =>
        {
            Dispatcher.BeginInvoke(() => NotifyStatus($"新版本 MSL {snap.AvailableVersion} 已下载并完成安全验证，请前往「设置 → 软件更新」确认安装。", false));
        };

        _settingsPage = new SettingsPage(
            _rpc,
            _settings,
            onAppearanceChanged: (mode, scheme) =>
            {
                _settings.ThemeMode = mode;
                _settings.AccentScheme = scheme;
                _settings.Save(_rpc.DataDirectory);
                ThemeManager.Apply(System.Windows.Application.Current.Resources, mode, scheme);
                NotifyStatus($"已应用：{ThemeManager.GetPalette(scheme).Name}", false);
            },
            notify: NotifyStatus,
            onSafeExit: RequestSafeExit,
            onRequestChangeDataDir: PromptChangeDataDir,
            updateService: _updateService,
            onUpdatePrefsChanged: (autoCheck, autoDownload, channel) =>
            {
                _settings.AutoCheckUpdates = autoCheck;
                _settings.AutoDownloadUpdates = autoDownload;
                _settings.UpdateChannel = channel;
                _settings.Save(_rpc.DataDirectory);
                _updateService.Configure(autoCheck, autoDownload, channel, _settings.LastUpdateCheckUtc);
                NotifyStatus($"已保存更新设置（通道：{channel}）", false);
            },
            onInstallUpdate: RequestInstallUpdate
        );

        _workspacePage = new WorkspacePage(
            _rpc,
            runInstanceAction: RunInstanceAction,
            sendServerCommand: SendServerCommandAsync,
            acceptEula: PromptAcceptEula,
            notify: NotifyStatus,
            refreshInstances: RefreshAllAsync,
            onTaskSubmitted: () =>
            {
                FlashTaskTrigger(markUnread: true);
                _ = PollTasksAsync();
            },
            overlayHost: OverlayHost,
            onBackToList: () => NavInstances.IsChecked = true,
            onCurrentInstanceChanged: SyncWorkspaceResourcesAvailability
        );

        _wizardPage.InitializeMarket(() => { FlashTaskTrigger(markUnread: true); _ = PollTasksAsync(); });
        BuildSecondaryNavItems();
        _workspacePage.OpenWhite += () => _workspaceNavs["players"].IsChecked = true;
        if (enableTray)
        {
            SetupTray();
            _updateService.StartBackgroundSchedule();
        }
        Closed += (_, _) => _updateService.Dispose();

        WindowBorder.SizeChanged += (_, _) => UpdateWindowCornerClip();
        StateChanged += (_, _) =>
        {
            bool max = WindowState == WindowState.Maximized;
            WindowFrame.Margin = max ? new Thickness(7) : new Thickness(16);
            WindowShadow.Visibility = max ? Visibility.Collapsed : Visibility.Visible;
            WindowBorder.CornerRadius = max ? new CornerRadius(0) : new CornerRadius(8);
            TitleBarBorder.CornerRadius = max ? new CornerRadius(0) : new CornerRadius(8, 8, 0, 0);
            LeftSidebar.CornerRadius = max ? new CornerRadius(0) : new CornerRadius(0, 0, 0, 8);
            UpdateWindowCornerClip();
        };
        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Dispatcher.BeginInvoke(RequestSafeExit);
            }
        };
        PreviewKeyDown += (_, e) =>
        {
            if (_taskFeedOpen && e.Key == Key.Escape && OverlayHost.Children.Count == 0)
            {
                e.Handled = true;
                CloseTaskFeedOverlay();
            }
        };

        NavInstances.IsChecked = true;

        _poller = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
        _poller.Tick += async (_, _) => await PollTickAsync();
        _poller.Start();
        _ = PollTickAsync();
    }

    private void UpdateWindowCornerClip()
    {
        if (WindowBorder.ActualWidth <= 0 || WindowBorder.ActualHeight <= 0) return;
        double r = WindowState == WindowState.Maximized ? 0 : 8;
        var clip = new RectangleGeometry(new Rect(0, 0, WindowBorder.ActualWidth, WindowBorder.ActualHeight), r, r);
        clip.Freeze();
        WindowBorder.Clip = clip;
        OverlayHost.Clip = clip;
    }

    private readonly List<UIElement> _wizardRows = new();

    private void DecorateMenu(RadioButton item, string key, Func<Task>? action)
    {
        item.Resources["MenuIcon"] = Geometry.Parse(key switch
        {
            "console" => "M2,3 H22 V21 H2 Z M6,8 L10,12 6,16 M13,16 H18",
            "network" => "M9,2 H15 V8 H9 Z M12,8 V12 M5,16 V12 H19 V16 M2,16 H8 V22 H2 Z M16,16 H22 V22 H16 Z",
            "resources" => "M2,4 H9 C6,-2 18,-2 15,4 H21 V11 C15,8 15,20 21,17 V22 H2 Z",
            "backups" => "M12,2 A10,10 0 1 0 12.01,2 Z M2,12 H22 M12,2 Q3,12 12,22 Q21,12 12,2",
            "config" => "M2,5 H7 M11,5 H22 M7,3 H11 V7 H7 Z M2,12 H14 M18,12 H22 M14,10 H18 V14 H14 Z M2,19 H7 M11,19 H22 M7,17 H11 V21 H7 Z",
            "players" => "M9,2 A4,4 0 1 0 9.01,2 Z M2,21 V19 C2,11 16,11 16,19 V21 M16,3 Q23,7 16,11 M18,14 Q23,15 22,21",
            "official" => "M12,2 L22,7 12,12 2,7 Z M2,7 V17 L12,22 22,17 V7 M12,12 V22",
            "mrpack" => "M4,2 H16 L21,7 V22 H4 Z M11,2 V5 H13 V8 H11 V11 H13 V14 H11 V18 H14 V14",
            "copy" => "M2,20 V4 H10 L13,7 H22 V20 Z M7,14 H17 M14,11 L17,14 14,17",
            "downloads" => "M12,2 V16 M6,10 L12,16 18,10 M2,16 V21 H22 V16",
            "personalization" => "M2,3 H20 V10 H2 Z M20,6 H23 V13 H12 V22 H9 V13 H12",
            "runtime" => "M3,10 H18 V16 Q18,21 13,21 H8 Q3,21 3,16 Z M18,11 Q26,14 18,17 M8,7 Q5,5 9,2 M13,7 Q10,5 14,2",
            "updates" => "M3,12 A9,9 0 1 0 12,3 H8 M11,0 L8,3 11,6 M12,17 V8 M8,12 L12,8 16,12",
            _ => "M12,2 V12 M6,5 A10,10 0 1 0 18,5"
        });
        void Fade(string name, bool visible, int enter, int leave)
        {
            if (!item.IsLoaded || item.Template.FindName(name, item) is not UIElement layer) return;
            UiMotion.Tween(layer, OpacityProperty, visible ? 1 : 0,
                UiMotion.AnimationsEnabled ? (visible ? enter : leave) : 0);
        }
        item.MouseEnter += (_, _) => Fade("Hover", item.IsEnabled, 160, 240);
        item.MouseLeave += (_, _) => Fade("Hover", false, 160, 240);
        item.IsEnabledChanged += (_, _) => Fade("Hover", item.IsEnabled && item.IsMouseOver, 160, 240);
        void SelectIndicator(bool selected)
        {
            Fade("Bar", selected, 40, 120);
            if (!item.IsLoaded || item.Template.FindName("Bar", item) is not Border bar) return;
            var scale = bar.RenderTransform as ScaleTransform ?? new ScaleTransform(1, selected ? 0 : 1);
            bar.RenderTransform = scale;
            double start = scale.ScaleY;
            scale.ScaleY = selected ? 1 : 0;
            if (!UiMotion.AnimationsEnabled) { scale.BeginAnimation(ScaleTransform.ScaleYProperty, null); return; }
            var frames = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            for (int k = 0; k <= 30; k++)
            {
                double t = k / 30d;
                double progress = .4 * (1 - Math.Pow(Math.Max(0, 1 - t * 1.5), 2))
                    + .6 * (1 - Math.Pow(1 - t, 2) * Math.Cos(1.5 * Math.PI * t));
                frames.KeyFrames.Add(new LinearDoubleKeyFrame(selected ? start + (1 - start) * progress : start * (1 - t*t),
                    TimeSpan.FromMilliseconds(t * (selected ? 400 : 160))));
            }
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, frames);
        }
        item.Checked += (_, _) => SelectIndicator(true);
        item.Unchecked += (_, _) => SelectIndicator(false);
        item.Loaded += (_, _) =>
        {
            if (item.Template.FindName("Bar", item) is Border bar)
                bar.RenderTransform = new ScaleTransform(1, item.IsChecked == true ? 1 : 0);
            Fade("Bar", item.IsChecked == true, 0, 0);
            Fade("Hover", item.IsEnabled && item.IsMouseOver, 0, 0);
        };
        if (action == null) return;
        var button = new CatalogRefreshButton { Name = "Refresh_" + key, ToolTip = "刷新" + item.Content };
        System.Windows.Automation.AutomationProperties.SetName(button, (string)button.ToolTip);
        item.Tag = button;
        button.Opacity = 0;
        void UpdateRefresh()
        {
            bool show = item.IsEnabled && (item.IsMouseOver || item.IsKeyboardFocusWithin || !button.IsEnabled);
            button.IsHitTestVisible = show;
            UiMotion.Tween(button, OpacityProperty, show ? 1 : 0,
                UiMotion.AnimationsEnabled ? (show ? 120 : 90) : 0);
        }
        item.MouseEnter += (_, _) => UpdateRefresh();
        item.MouseLeave += (_, _) => UpdateRefresh();
        item.IsKeyboardFocusWithinChanged += (_, _) => UpdateRefresh();
        button.IsEnabledChanged += (_, _) => UpdateRefresh();
        item.Loaded += (_, _) => UpdateRefresh();
        button.Click += async (_, e) =>
        {
            e.Handled = true;
            if (!item.IsEnabled || !button.IsEnabled || _isPrimaryExiting || _taskFeedOpen) return;
            button.ShowState(WizardPage.RefreshState.Refreshing);
            try { await action(); }
            catch (Exception ex) { NotifyStatus("刷新失败：" + ex.Message, true); }
            finally { button.ShowState(WizardPage.RefreshState.Idle); }
        };
    }

    private void BuildSecondaryNavItems()
    {
        // Req #3: Removed "更换版本" from workspace secondary menu
        var wsItems = new (string Key, string Label)[]
        {
            ("console", "控制台"),
            ("network", "联机"),
            ("resources", "模组与插件"),
            ("backups", "世界管理"),
            ("config", "服务器设置"),
            ("players", "玩家管理")
        };
        foreach (var (key, label) in wsItems)
        {
            var rb = new RadioButton
            {
                Content = label,
                GroupName = "WorkspaceSideNav",
                Style = (Style)FindResource("SideNavItemStyle")
            };
            rb.Checked += (_, _) =>
            {
                if (_suppressSideNavSwitch || _activePrimary != "workspace" || _activeWorkspaceTab == key) return;
                _activeWorkspaceTab = key;
                _workspacePage.SwitchTab(key);
            };
            DecorateMenu(rb, key, key == "console" ? null : () => _workspacePage.RefreshSectionAsync(key));
            _workspaceNavs[key] = rb;
        }

        var wzItems = new (string Key, string Label)[]
        {
            ("official", "新建服务器"),
            ("mrpack", "导入整合包"),
            ("copy", "导入已有服务器"), ("downloads", "下载资源")
        };
        foreach (var (key, label) in wzItems)
        {
            var rb = new RadioButton
            {
                Content = label,
                GroupName = "WizardSideNav",
                ToolTip = key switch { "official" => "选择 Minecraft 版本和服务端核心，创建新的服务器。", "mrpack" => "通过 .mrpack 整合包创建服务器。", "downloads" => "按服务器版本搜索并安装兼容资源。", _ => "从本地导入已有服务器目录，保留原有世界和配置。" },
                Style = (Style)FindResource("SideNavItemStyle")
            };
            rb.Checked += (_, _) =>
            {
                if (_suppressSideNavSwitch || _activePrimary != "wizard" || _activeWizardTab == key) return;
                _activeWizardTab = key;
                _wizardPage.SwitchSection(key);
            };
            _wizardNavs[key] = rb;
            DecorateMenu(rb, key, key switch
            {
                "official" => () => _wizardPage.RefreshCatalogAsync(),
                "downloads" => _wizardPage.RefreshMarketAsync,
                _ => null
            });
            if (key == "official" && rb.Tag is CatalogRefreshButton refresh)
            {
                _wizardPage.CatalogStateChanged += refresh.ShowState;
                refresh.ShowState(_wizardPage.CatalogState);
            }
            _wizardRows.Add(rb);
        }

        var stItems = new (string Key, string Label)[]
        {
            ("personalization", "外观设置"),
            ("runtime", "运行环境"),
            ("updates", "软件更新"),
            ("about", "安全退出")
        };
        foreach (var (key, label) in stItems)
        {
            var rb = new RadioButton
            {
                Content = label,
                GroupName = "SettingsSideNav",
                ToolTip = key switch
                {
                    "personalization" => "更改明暗模式和主题颜色。",
                    "runtime" => "管理 Java 运行时和服务器数据存储位置。",
                    "updates" => "检查新版本、管理后台下载并安全安装更新。",
                    _ => "保存服务器数据，安全停止所有服务器并退出 MSL。"
                },
                Style = (Style)FindResource("SideNavItemStyle")
            };
            rb.Checked += (_, _) =>
            {
                if (_suppressSideNavSwitch || _activePrimary != "settings" || _activeSettingsTab == key) return;
                _activeSettingsTab = key;
                _settingsPage.SwitchSection(key);
            };
            DecorateMenu(rb, key, key switch
            {
                "runtime" => _settingsPage.ScanRuntimesAsync,
                "updates" => _settingsPage.CheckFromMenuAsync,
                _ => null
            });
            _settingsNavs[key] = rb;
        }
    }

    private void SyncWorkspaceResourcesAvailability(InstanceItem? item)
    {
        if (!_workspaceNavs.TryGetValue("resources", out var resNav)) return;
        bool isVanilla = item != null && item.Provider.Equals("vanilla", StringComparison.OrdinalIgnoreCase);
        resNav.IsEnabled = !isVanilla;
        ToolTipService.SetToolTip(resNav, isVanilla ? "Vanilla 原版服务端不加载模组与插件" : null);

        if (isVanilla && _activeWorkspaceTab == "resources")
        {
            _activeWorkspaceTab = "console";
            _suppressSideNavSwitch = true;
            if (_workspaceNavs.TryGetValue("console", out var conNav)) conNav.IsChecked = true;
            _suppressSideNavSwitch = false;
            if (_activePrimary == "workspace")
            {
                _workspacePage.SwitchTab("console", animateTransition: false);
            }
        }
    }

    private void TopNav_Checked(object sender, RoutedEventArgs e)
    {
        if (_suppressPrimaryNav || (!IsLoaded && ContentHost == null)) return;
        if (_taskFeedOpen) CloseTaskFeedOverlay(animateRestore: false);
        if (sender == NavInstances) ShowInstancesView();
        else if (sender == NavWizard) ShowWizardView();
        else if (sender == NavSettings) ShowSettingsView();
    }

    private (FrameworkElement? View, IReadOnlyList<FrameworkElement> Modules, FrameworkElement Viewport) GetPrimaryPageDescriptor(FrameworkElement? view)
    {
        if (ReferenceEquals(view, _wizardPage)) return (_wizardPage, _wizardPage.GetAnimationModules(), _wizardPage.AnimationViewport);
        if (ReferenceEquals(view, _settingsPage)) return (_settingsPage, _settingsPage.GetAnimationModules(), _settingsPage.AnimationViewport);
        if (ReferenceEquals(view, _workspacePage)) return (_workspacePage, _workspacePage.GetAnimationModules(), _workspacePage);
        if (ReferenceEquals(view, _instancesPage)) return (_instancesPage, _instancesPage.GetAnimationModules(), _instancesPage.AnimationViewport);
        return (null, Array.Empty<FrameworkElement>(), ContentHost);
    }

    private FrameworkElement? GetPrimaryView(string primary) => primary switch
    {
        "wizard" => _wizardPage,
        "settings" => _settingsPage,
        "workspace" => _workspacePage,
        "instances" => _instancesPage,
        _ => null
    };

    private void ExecutePrimarySwap(bool playEnter = true)
    {
        var target = _pendingPrimaryTarget;
        _pendingPrimaryTarget = null;
        _isPrimaryExiting = false;

        var completedContentExit = _primaryTransition;
        var completedSidebarExit = _sidebarExitTransition;
        _primaryTransition = null;
        _sidebarExitTransition = null;

        if (target == null) return;

        _displayedPrimary = target.Key;
        var outgoingView = ContentHost.Children.Count > 0 ? ContentHost.Children[0] as FrameworkElement : null;

        ContentHost.Children.Clear();
        completedContentExit?.ResetAfterSwap();
        LeftNavPanel.Children.Clear();
        completedSidebarExit?.ResetAfterSwap();

        SetLeftNav(target.SidebarWidth > 0, target.SideItemsFactory?.Invoke(), target.SidebarWidth, playEnter: playEnter);
        target.PrepareIncoming();
        var nextView = GetPrimaryView(target.Key);
        if (nextView != null) ContentHost.Children.Add(nextView);
        ContentHost.UpdateLayout();
        target.AfterLayout?.Invoke();
        if (nextView != null) nextView.UpdateLayout();

        var nextDesc = GetPrimaryPageDescriptor(nextView);
        if (playEnter)
        {
            _primaryTransition = UiMotion.PlayEnterModules(nextDesc.Modules, nextDesc.Viewport, rowStaggerMs: 25.0);
        }
        else
        {
            UiMotion.ResetModules(nextDesc.Modules);
        }

        if (target.Key == "instances" && _deferredInstanceSidebarSync && !_isSidebarEntering)
        {
            _deferredInstanceSidebarSync = false;
            SyncInstanceSidebarRows();
        }
    }

    private void TransitionPrimary(string nextPrimary, double sidebarWidth, Func<IEnumerable<UIElement>>? sideItemsFactory, Action prepareIncoming, Action? afterLayout = null)
    {
        var outgoingView = ContentHost.Children.Count > 0 ? ContentHost.Children[0] as FrameworkElement : null;
        _activePrimary = nextPrimary;
        _pendingPrimaryTarget = new PrimaryTarget(nextPrimary, sidebarWidth, sideItemsFactory, prepareIncoming, afterLayout);

        // If an exit is already running, let it finish naturally while updating only the destination.
        if (_isPrimaryExiting)
        {
            return;
        }

        // Freeze any in-progress entrance at its current visual Opacity/Y so exit starts smoothly without snapping.
        _primaryTransition?.FreezeForContinuation();
        _primaryTransition = null;
        _sidebarEnterTransition?.FreezeForContinuation();
        _sidebarEnterTransition = null;
        _isSidebarEntering = false;

        if (outgoingView == null)
        {
            ExecutePrimarySwap(playEnter: true);
            return;
        }

        long gen = ++_navGeneration;
        _isPrimaryExiting = true;

        int remaining = 2;
        void SignalPartDone()
        {
            if (gen != _navGeneration) return;
            remaining--;
            if (remaining == 0) ExecutePrimarySwap(playEnter: true);
        }

        var prevDesc = GetPrimaryPageDescriptor(outgoingView);
        _primaryTransition = UiMotion.PlayExitModules(prevDesc.View, prevDesc.Modules, prevDesc.Viewport, SignalPartDone, restoreOnComplete: false);
        var exiting = UiMotion.PlaySidebarNavExit(LeftNavPanel, SignalPartDone, restoreOnComplete: false, viewport: LeftNavScroller);
        if (gen == _navGeneration && _isPrimaryExiting) _sidebarExitTransition = exiting;
    }

    private void ShowInstancesView()
    {
        if (_activePrimary == "instances" && ContentHost.Children.Count > 0) return;
        TransitionPrimary("instances", 320, BuildInstanceSidebarItems, () => { }, () => _instancesPage.RestoreScrollAndFocus());
    }

    private void ShowWizardView()
    {
        if (_activePrimary == "wizard" && ContentHost.Children.Count > 0) return;
        TransitionPrimary("wizard", 168, () => _wizardRows, () =>
        {
            _suppressSideNavSwitch = true;
            if (_wizardNavs.TryGetValue(_activeWizardTab, out var rb)) rb.IsChecked = true;
            _suppressSideNavSwitch = false;
            _wizardPage.SwitchSection(_activeWizardTab, animateTransition: false);
        });
    }

    private void ShowSettingsView()
    {
        if (_activePrimary == "settings" && ContentHost.Children.Count > 0) return;
        TransitionPrimary("settings", 144, () => _settingsNavs.Values, () =>
        {
            _suppressSideNavSwitch = true;
            if (_settingsNavs.TryGetValue(_activeSettingsTab, out var rb)) rb.IsChecked = true;
            _suppressSideNavSwitch = false;
            _settingsPage.SwitchSection(_activeSettingsTab, animateTransition: false);
        });
    }

    private void OpenWorkspaceFor(InstanceItem item)
    {
        if (_taskFeedOpen) CloseTaskFeedOverlay(animateRestore: false);
        _instancesPage.SaveScrollAndFocus();
        _suppressPrimaryNav = true;
        NavInstances.IsChecked = false;
        NavWizard.IsChecked = false;
        NavSettings.IsChecked = false;
        _suppressPrimaryNav = false;

        if (_activePrimary == "workspace" && ContentHost.Children.Count > 0)
        {
            _workspacePage.BindInstance(item, forceImmediate: true);
            SyncWorkspaceResourcesAvailability(item);
            _suppressSideNavSwitch = true;
            if (_workspaceNavs.TryGetValue(_activeWorkspaceTab, out var rb0)) rb0.IsChecked = true;
            _suppressSideNavSwitch = false;
            _workspacePage.SwitchTab(_activeWorkspaceTab, animateTransition: false);
            _ = PollLogsAsync();
            return;
        }

        TransitionPrimary("workspace", 168, () => _workspaceNavs.Values, () =>
        {
            _activeWorkspaceTab = "console";
            _workspacePage.BindInstance(item, forceImmediate: true);
            SyncWorkspaceResourcesAvailability(item);
            _suppressSideNavSwitch = true;
            if (_workspaceNavs.TryGetValue(_activeWorkspaceTab, out var rb)) rb.IsChecked = true;
            _suppressSideNavSwitch = false;
            _workspacePage.SwitchTab(_activeWorkspaceTab, animateTransition: false);
            _ = PollLogsAsync();
        });
    }

    private IEnumerable<UIElement> BuildInstanceSidebarItems()
    {
        if (_latestInstances.Count == 0)
        {
            var addBtn = new Button
            {
                Content = "+ 添加服务器",
                Style = (Style)FindResource("PrimaryButton"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 4, 0, 0)
            };
            addBtn.Click += (_, _) => NavWizard.IsChecked = true;
            return [addBtn];
        }

        return _latestInstances.Select(inst => _instancesPage.BuildInstanceRow(inst)).ToList();
    }

    private void OnSidebarEnterFinished()
    {
        _isSidebarEntering = false;
        _sidebarEnterTransition = null;
        if (_deferredInstanceSidebarSync && _activePrimary == "instances" && !_taskFeedOpen && !_isPrimaryExiting)
        {
            _deferredInstanceSidebarSync = false;
            SyncInstanceSidebarRows();
        }
    }

    private void SyncInstanceSidebarRows()
    {
        if (_latestInstances.Count == 0)
        {
            SetLeftNav(true, BuildInstanceSidebarItems(), 320, playEnter: false);
            return;
        }

        InstanceHeader.Visibility = Visibility.Visible;
        LeftSidebarInner.Width = Math.Max(120, 320 - 19);
        var byId = new Dictionary<string, UIElement>();
        var stale = new List<UIElement>();
        foreach (UIElement child in LeftNavPanel.Children)
        {
            string? id = _instancesPage.GetRowInstanceId(child);
            if (id != null) byId[id] = child;
            else stale.Add(child);
        }
        foreach (var s in stale) LeftNavPanel.Children.Remove(s);

        var targetIds = _latestInstances.Select(i => i.Id).ToHashSet();
        for (int idx = LeftNavPanel.Children.Count - 1; idx >= 0; idx--)
        {
            var id = _instancesPage.GetRowInstanceId(LeftNavPanel.Children[idx]);
            if (id == null || !targetIds.Contains(id))
            {
                LeftNavPanel.Children.RemoveAt(idx);
            }
        }

        for (int i = 0; i < _latestInstances.Count; i++)
        {
            var inst = _latestInstances[i];
            if (byId.TryGetValue(inst.Id, out var existing))
            {
                _instancesPage.TryUpdateInstanceRow(existing, inst);
                int curIndex = LeftNavPanel.Children.IndexOf(existing);
                if (curIndex != i)
                {
                    if (curIndex >= 0) LeftNavPanel.Children.RemoveAt(curIndex);
                    LeftNavPanel.Children.Insert(Math.Min(i, LeftNavPanel.Children.Count), existing);
                }
            }
            else
            {
                var created = _instancesPage.BuildInstanceRow(inst);
                LeftNavPanel.Children.Insert(Math.Min(i, LeftNavPanel.Children.Count), created);
            }
        }
    }

    private void SetLeftNav(bool visible, IEnumerable<UIElement>? items, double targetWidth = 168, bool playEnter = false)
    {
        if (!visible || items == null)
        {
            ContentHost.Margin = new Thickness(0);
            if (_sidebarWidth > 0)
            {
                _sidebarWidth = 0;
                LeftSidebar.Visibility = Visibility.Collapsed;
            }
            return;
        }

        LeftSidebar.Visibility = Visibility.Visible;
        InstanceHeader.Visibility = _displayedPrimary == "instances" && _latestInstances.Count > 0
            ? Visibility.Visible : Visibility.Collapsed;
        bool instances = _displayedPrimary == "instances";
        LeftSidebar.Padding = instances ? new Thickness(10,12,8,10) : new Thickness(0,12,0,10);
        LeftNavScroller.VerticalScrollBarVisibility = instances ? ScrollBarVisibility.Visible : ScrollBarVisibility.Auto;
        LeftSidebarInner.Width = targetWidth - (instances ? 19 : 1);
        ContentHost.Margin = new Thickness(targetWidth, 0, 0, 0);
        LeftNavPanel.Children.Clear();
        foreach (var item in items) LeftNavPanel.Children.Add(item);

        if (Math.Abs(_sidebarWidth - targetWidth) > 0.5)
        {
            _sidebarWidth = targetWidth;
            LeftSidebar.Width = targetWidth;
            double from = SidebarSurface.Width;
            SidebarSurface.Width = targetWidth;
            SidebarSurface.BeginAnimation(WidthProperty, playEnter && UiMotion.AnimationsEnabled && from > 0
                ? new DoubleAnimation(from, targetWidth, TimeSpan.FromMilliseconds(240))
                  { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop }
                : null);
        }

        if (playEnter)
        {
            LeftNavPanel.UpdateLayout();
            _isSidebarEntering = true;
            _sidebarEnterTransition = UiMotion.PlaySidebarNavEnter(LeftNavPanel, OnSidebarEnterFinished, LeftNavScroller);
        }
        else
        {
            _isSidebarEntering = false;
            UiMotion.ResetModules(LeftNavPanel.Children.OfType<FrameworkElement>());
        }
    }

    private async Task PollTickAsync()
    {
        await RefreshAllAsync();
        await PollLogsAsync();
        await PollTasksAsync();
    }

    public async Task RefreshAllAsync()
    {
        if (_pollingInstances) return;
        _pollingInstances = true;
        try
        {
            var res = await _rpc.CallAsync(["list"]);
            var list = new List<InstanceItem>();
            if (res is JsonArray arr)
            {
                foreach (var n in arr)
                {
                    if (n != null) list.Add(InstanceItem.FromJson(n));
                }
            }
            bool changed = !list.SequenceEqual(_latestInstances);
            _latestInstances = list;
            _wizardPage.UpdateTargets(list);
            _instancesPage.UpdateInstances(list);
            _workspacePage.SetConnected(true);
            _workspacePage.UpdateInstanceList(list);
            if (_activePrimary == "workspace")
            {
                SyncWorkspaceResourcesAvailability(_workspacePage.CurrentInstance);
            }
            if (changed && _activePrimary == "instances" && !_taskFeedOpen)
            {
                if (_isPrimaryExiting || _isSidebarEntering)
                {
                    _deferredInstanceSidebarSync = true;
                }
                else
                {
                    SyncInstanceSidebarRows();
                }
            }
            SetDaemonStatus($"已连接本地 Daemon · 共 {list.Count} 个实例");
        }
        catch (Exception ex)
        {
            _workspacePage.SetConnected(false);
            string msg = "无法连接本地后台守护进程：" + ex.Message;
            SetDaemonStatus(msg);
            _workspacePage.DisableCommandSending();
            _instancesPage.ShowConnectionError(msg);
        }
        finally
        {
            _pollingInstances = false;
        }
    }

    private void SetDaemonStatus(string text)
    {
        _daemonStatusMessage = text;
        ShowTaskConnection();
    }

    public async Task PollLogsAsync()
    {
        if (_activePrimary != "workspace") return;
        var current = _workspacePage.CurrentInstance;
        if (current == null) return;
        string targetId = current.Id;
        try
        {
            var res = await _rpc.CallAsync(["logs", targetId]);
            string raw = res?.GetValue<string>() ?? "";
            _workspacePage.UpdateLogsFor(targetId, raw);
        }
        catch { }
    }

    private Task? _pendingPoll;
    private bool _staleTasks;
    private long _taskEpoch;
    private readonly Dictionary<string,TaskItem> _terminal = new();

    private void ShowTaskConnection() => TaskFeedDaemonText.Text = _staleTasks
        ? "任务同步中断，显示上次结果 · " + _daemonStatusMessage : _daemonStatusMessage;

    public Task PollTasksAsync()
    {
        Dispatcher.VerifyAccess();
        return _pendingPoll is { IsCompleted: false } ? _pendingPoll : _pendingPoll = PollOnceAsync();
    }

    private async Task PollOnceAsync()
    {
        long epoch = _taskEpoch;
        try
        {
            var response = await _rpc.CallAsync(["tasks"], 5000);
            if (epoch != _taskEpoch) return;
            if (response is not JsonArray arr) throw new FormatException();
            var incoming = arr.Select(n => ReadSnapshot(n)).ToDictionary(t => t.Id);
            _staleTasks = false;
            ShowTaskConnection();
            await ApplyTasksAsync(incoming.Values);
        }
        catch (Exception ex)
        {
            if (epoch != _taskEpoch) return;
            System.Diagnostics.Trace.TraceWarning("Task poll failed: {0}", ex.GetType().Name);
            _staleTasks = true;
            ShowTaskConnection();
        }
    }

    private static TaskItem ReadSnapshot(JsonNode? node)
    {
        var task = TaskItem.FromJson(node ?? throw new FormatException());
        if (string.IsNullOrWhiteSpace(task.Id) ||
            task.State is not ("QUEUED" or "RUNNING" or "CANCELLING" or "FAILED" or "CANCELLED" or "SUCCEEDED"))
            throw new FormatException();
        return task;
    }

    private TaskItem MergeTask(TaskItem incoming)
    {
        if (_terminal.TryGetValue(incoming.Id, out var done)) return done;
        var previous = _latestTasks.FirstOrDefault(t => t.Id == incoming.Id);
        if (previous != null)
        {
            if ((previous.Revision > incoming.Revision && incoming.Revision > 0) ||
                (previous.Revision == incoming.Revision && previous.Updated > incoming.Updated) ||
                (previous.State == "CANCELLING" && incoming.IsActive) ||
                (previous.State == "RUNNING" && incoming.State == "QUEUED")) return previous;
            incoming = incoming with
            {
                Type = incoming.Type.Length == 0 ? previous.Type : incoming.Type,
                Title = incoming.Title.Length == 0 ? previous.Title : incoming.Title
            };
        }
        if (!incoming.IsActive) _terminal[incoming.Id] = incoming;
        return incoming;
    }

    private async Task ApplyTasksAsync(IEnumerable<TaskItem> snapshots)
    {
        var tasks = snapshots.Select(MergeTask).ToList();
        bool newlyStarted = false;
        bool newlyCompleted = false;
        bool backupChanged = false;
        int runningCount = 0;
        foreach (var task in tasks)
        {
            if (!_taskTimestamps.ContainsKey(task.Id))
            {
                _taskTimestamps[task.Id] = task.Created?.LocalDateTime ?? DateTime.Now;
            }
            if (_knownTasks.Add(task.Id))
            {
                newlyStarted = true;
            }
            if (!task.IsActive) _cancellingTasks.Remove(task.Id);
            if (task.IsActive)
            {
                runningCount++;
            }
            else if (task.State == "SUCCEEDED" && _completedTasks.Add(task.Id))
            {
                newlyCompleted = true;
                backupChanged |= task.Type is "backup" or "restore";
            }
        }

        _latestTasks = tasks;
        UpdateTaskTriggerVisuals(runningCount);
        RenderUnifiedFeed();

        if (newlyStarted)
        {
            FlashTaskTrigger(markUnread: true);
        }
        if (backupChanged) _workspacePage.RefreshBackupHistory();
        if (newlyCompleted)
        {
            await RefreshAllAsync();
            _settingsPage.RefreshRuntimesAsync();
            FlashTaskTrigger(markUnread: true);
            NotifyStatus("后台任务已完成", false);
        }
    }

    private async Task CancelTaskAsync(string id)
    {
        if (!_latestTasks.Any(t => t.Id == id && t.IsActive && t.State != "CANCELLING") ||
            !_cancellingTasks.Add(id)) return;
        RenderUnifiedFeed();
        try
        {
            var reply = ReadSnapshot(await _rpc.CallAsync(["task-cancel", id]));
            if (reply.Id != id) throw new FormatException();
            ++_taskEpoch;
            var updated = _latestTasks.Where(t => t.Id != id).Append(reply).ToArray();
            await ApplyTasksAsync(updated);
        }
        catch (Exception ex)
        {
            if (_pendingPoll is { IsCompleted: false } prior) await prior;
            await PollTasksAsync();
            if (!_terminal.ContainsKey(id)) NotifyStatus("取消任务失败：" + ex.Message, true);
        }
        finally
        {
            _cancellingTasks.Remove(id);
            RenderUnifiedFeed();
        }
    }

    private void UpdateTaskTriggerVisuals(int runningCount)
    {
        if (runningCount > 0)
        {
            TaskUnreadDot.Visibility = Visibility.Visible;
            TaskBadgeLabel.Text = runningCount.ToString();
            TaskBadgeLabel.Visibility = Visibility.Visible;
            TaskFeedTriggerBtn.Opacity = 1.0;
        }
        else if (_hasUnreadActivity)
        {
            TaskUnreadDot.Visibility = Visibility.Visible;
            TaskBadgeLabel.Visibility = Visibility.Collapsed;
            TaskFeedTriggerBtn.Opacity = 0.88;
        }
        else
        {
            TaskUnreadDot.Visibility = Visibility.Collapsed;
            TaskBadgeLabel.Visibility = Visibility.Collapsed;
            if (!TaskFeedTriggerBtn.IsMouseOver)
            {
                TaskFeedTriggerBtn.Opacity = 0.58;
            }
        }
    }

    private void FlashTaskTrigger(bool markUnread)
    {
        if (markUnread && !_taskFeedOpen) _hasUnreadActivity = true;
        UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));

        if (!UiMotion.AnimationsEnabled) return;

        var brush = new SolidColorBrush(Colors.Transparent);
        TaskPulseBorder.Background = brush;

        MediaColor GetThemeColor(string key, MediaColor fallback) =>
            System.Windows.Application.Current.Resources[key] is SolidColorBrush scb ? scb.Color : fallback;

        var deepTone = GetThemeColor("Msl.PrimaryBtnBg", MediaColor.FromRgb(0x0B, 0x5B, 0xCB));
        var brightTone = GetThemeColor("Msl.AccentBright", MediaColor.FromRgb(0x48, 0x90, 0xF5));
        var lightTone = GetThemeColor("Msl.SelectedBg", MediaColor.FromRgb(0xD5, 0xE6, 0xFD));

        var pulse = new ColorAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(720) };
        pulse.KeyFrames.Add(new DiscreteColorKeyFrame(Colors.Transparent, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        pulse.KeyFrames.Add(new LinearColorKeyFrame(deepTone, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
        pulse.KeyFrames.Add(new LinearColorKeyFrame(brightTone, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(360))));
        pulse.KeyFrames.Add(new LinearColorKeyFrame(lightTone, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(540))));
        pulse.KeyFrames.Add(new LinearColorKeyFrame(Colors.Transparent, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(720))));
        pulse.Completed += (_, _) => TaskPulseBorder.Background = System.Windows.Media.Brushes.Transparent;
        brush.BeginAnimation(SolidColorBrush.ColorProperty, pulse);
    }

    private sealed record FeedRow(Border Card, Action<TaskItem>? Update);
    private readonly Dictionary<object,FeedRow> _feedRows = new();
    private TextBlock? _emptyFeed;

    private void RenderUnifiedFeed()
    {

        var entries = new List<(DateTime Time, bool IsTask, TaskItem? Task, FeedMessage? Msg)>();
        foreach (var t in _latestTasks)
        {
            DateTime ts = _taskTimestamps.TryGetValue(t.Id, out var recorded) ? recorded : DateTime.Now;
            entries.Add((ts, true, t, null));
        }
        foreach (var m in _messages)
        {
            entries.Add((m.OccurredAt, false, null, m));
        }

        // Strict chronological ordering (newest at top)
        entries.Sort((a, b) => b.Time.CompareTo(a.Time));

        var keep = entries.Select(e => (object?)e.Task?.Id ?? e.Msg!).ToHashSet();
        foreach (var key in _feedRows.Keys.Where(k => !keep.Contains(k)).ToArray())
        {
            TaskListPanel.Children.Remove(_feedRows[key].Card);
            _feedRows.Remove(key);
        }
        if (entries.Count == 0)
        {
            _emptyFeed ??= new TextBlock { Text = "暂无后台任务或新消息。",
                Style = (Style)FindResource("MutedText"), Margin = new Thickness(4,12,4,12) };
            if (_emptyFeed.Parent == null) TaskListPanel.Children.Add(_emptyFeed);
            return;
        }
        if (_emptyFeed?.Parent != null) TaskListPanel.Children.Remove(_emptyFeed);

        int position = 0;
        foreach (var entry in entries)
        {
            object key = (object?)entry.Task?.Id ?? entry.Msg!;
            if (_feedRows.TryGetValue(key, out var cached))
            {
                if (entry.Task != null) cached.Update!(entry.Task);
                if (TaskListPanel.Children[position] != cached.Card)
                {
                    TaskListPanel.Children.Remove(cached.Card);
                    TaskListPanel.Children.Insert(position,cached.Card);
                }
                position++;
                continue;
            }
            Action<TaskItem>? update = null;
            var card = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 8)
            };
            card.SetResourceReference(Border.BackgroundProperty, "Msl.WindowBg");
            card.SetResourceReference(Border.BorderBrushProperty, "Msl.BorderSubtle");

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var timeText = new TextBlock
            {
                Text = entry.Time.ToString("HH:mm:ss"),
                Style = (Style)FindResource("MutedText"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(timeText, 0);
            row.Children.Add(timeText);

            if (entry.IsTask && entry.Task != null)
            {
                var desc = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(desc,2);
                row.Children.Add(desc);
                var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var bar = new ProgressBar { Width = 120, Margin = new Thickness(12,0,8,0), VerticalAlignment = VerticalAlignment.Center };
                var unknown = new TextBlock { Text = "进度未知", Style = (Style)FindResource("MutedText"),
                    Margin = new Thickness(12,0,8,0), VerticalAlignment = VerticalAlignment.Center };
                var cancel = new Button { Style = (Style)FindResource("GhostButton"), Padding = new Thickness(8,3,8,3) };
                var id = entry.Task.Id;
                cancel.Click += async (_,_) => await CancelTaskAsync(id);
                actions.Children.Add(bar);
                actions.Children.Add(unknown);
                actions.Children.Add(cancel);
                Grid.SetColumn(actions,3);
                row.Children.Add(actions);
                FrameworkElement? badge = null;
                string? state = null;
                update = task =>
                {
                    if (state != task.State)
                    {
                        if (badge != null) row.Children.Remove(badge);
                        state = task.State;
                        var (bg,fg,glyph) = state switch
                        {
                            "SUCCEEDED" => ("Msl.SuccessBg","Msl.SuccessFg","\uE73E"),
                            "FAILED" => ("Msl.ErrorBg","Msl.ErrorFg","\uEA39"),
                            "QUEUED" or "RUNNING" or "CANCELLING" => ("Msl.WarningBg","Msl.WarningFg","\uE946"),
                            _ => ("Msl.NeutralBadgeBg","Msl.NeutralBadgeFg","\uE71A")
                        };
                        badge = StatusBadgeHelper.CreateBadge($"任务 · {state}",glyph,bg,fg);
                        badge.Margin = new Thickness(0,0,10,0);
                        Grid.SetColumn(badge,1);
                        row.Children.Add(badge);
                    }
                    string text = string.IsNullOrWhiteSpace(task.Stage) ? task.Title : $"{task.Title} — {task.Stage}";
                    if (desc.Text != text) desc.Text = text;
                    if (!task.IsActive)
                    {
                        row.Children.Remove(actions);
                        return;
                    }
                    bool pending = task.State == "CANCELLING" || _cancellingTasks.Contains(task.Id);
                    cancel.Content = pending ? "正在取消…" : "取消";
                    cancel.IsEnabled = !pending;
                    bar.Visibility = task.Progress < 0 ? Visibility.Collapsed : Visibility.Visible;
                    unknown.Visibility = task.Progress < 0 ? Visibility.Visible : Visibility.Collapsed;
                    if (task.Progress >= 0) bar.Value = Math.Min(1,task.Progress)*100;
                };
                update(entry.Task);
            }
            else if (entry.Msg != null)
            {
                var msg = entry.Msg;
                var badge = StatusBadgeHelper.CreateBadge(
                    msg.IsError ? "提示 · 异常" : "消息",
                    msg.IsError ? "\uEA39" : "\uE946",
                    msg.IsError ? "Msl.ErrorBg" : "Msl.NeutralBadgeBg",
                    msg.IsError ? "Msl.ErrorFg" : "Msl.NeutralBadgeFg");
                badge.Margin = new Thickness(0, 0, 10, 0);
                Grid.SetColumn(badge, 1);

                var desc = new TextBlock
                {
                    Text = msg.Message,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(desc, 2);

                row.Children.Add(badge);
                row.Children.Add(desc);
            }

            card.Child = row;
            _feedRows.Add(key,new FeedRow(card,update));
            TaskListPanel.Children.Insert(position++,card);
        }
    }

    private void OpenTaskFeedOverlay()
    {
        if (_taskFeedOpen) return;

        // Flush any in-progress primary transition so its destination page and sidebar commit cleanly
        // before the task overlay takes over, ensuring CloseTaskFeedOverlay returns to the selected page.
        if (_isPrimaryExiting && _pendingPrimaryTarget != null)
        {
            ++_navGeneration;
            _primaryTransition?.FreezeForContinuation();
            _sidebarExitTransition?.FreezeForContinuation();
            ExecutePrimarySwap(playEnter: false);
        }
        else
        {
            _primaryTransition?.Cancel();
            _primaryTransition = null;
            _sidebarEnterTransition?.Cancel();
            _sidebarEnterTransition = null;
            _isSidebarEntering = false;
        }

        _taskFeedOpen = true;
        _hasUnreadActivity = false;
        UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));
        RenderUnifiedFeed();

        TopNavPanel.IsHitTestVisible = false;
        ContentHost.IsHitTestVisible = false;
        TaskFeedOverlay.Visibility = Visibility.Visible;

        if (!UiMotion.AnimationsEnabled)
        {
            TopNavPanel.Opacity = 0;
            TopNavTranslate.X = 28;
            LeftSidebar.Visibility = Visibility.Collapsed;
            TaskOverlayTrans.X = 0;
            TaskOverlayTrans.Y = 0;
            TaskFeedOverlay.Opacity = 1;
            return;
        }

        // Req #7: Secondary menu items exit top-to-bottom to the left, top primary nav exits rightward,
        // and task view slides cleanly from bottom-left at 1:1 scale (no blurry zoom).
        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };

        TopNavPanel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(TopNavPanel.Opacity, 0, TimeSpan.FromMilliseconds(150)) { EasingFunction = easeIn });
        TopNavTranslate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(TopNavTranslate.X, 32, TimeSpan.FromMilliseconds(160)) { EasingFunction = easeIn });

        _sidebarExitTransition?.Cancel();
        _sidebarExitTransition = UiMotion.PlaySidebarNavExit(LeftNavPanel, () =>
        {
            if (!_taskFeedOpen) return;
            LeftSidebar.Visibility = Visibility.Collapsed;
        }, restoreOnComplete: true);

        double curOp = TaskFeedOverlay.Opacity;
        TaskFeedOverlay.BeginAnimation(UIElement.OpacityProperty, null);
        TaskOverlayTrans.BeginAnimation(TranslateTransform.XProperty, null);
        TaskOverlayTrans.BeginAnimation(TranslateTransform.YProperty, null);

        TaskFeedOverlay.Opacity = curOp > 0.05 && curOp < 0.99 ? curOp : 0;
        TaskOverlayTrans.X = -20;
        TaskOverlayTrans.Y = 16;

        var slideDur = TimeSpan.FromMilliseconds(210);
        TaskFeedOverlay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(TaskFeedOverlay.Opacity, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = easeOut });
        TaskOverlayTrans.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-20, 0, slideDur) { EasingFunction = easeOut });
        TaskOverlayTrans.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, slideDur) { EasingFunction = easeOut });
    }

    private void CloseTaskFeedOverlay(bool animateRestore = true)
    {
        if (!_taskFeedOpen) return;
        _taskFeedOpen = false;
        ContentHost.IsHitTestVisible = true;
        TopNavPanel.IsHitTestVisible = true;

        double targetSidebarWidth = _activePrimary == "instances" ? 320 : _activePrimary == "settings" ? 144 : 168;
        _sidebarWidth = targetSidebarWidth;

        _sidebarExitTransition?.Cancel();
        _sidebarExitTransition = null;
        if (!animateRestore || !UiMotion.AnimationsEnabled)
        {
            TopNavPanel.BeginAnimation(UIElement.OpacityProperty, null);
            TopNavTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            TopNavPanel.Opacity = 1;
            TopNavTranslate.X = 0;

            TaskFeedOverlay.BeginAnimation(UIElement.OpacityProperty, null);
            TaskOverlayTrans.BeginAnimation(TranslateTransform.XProperty, null);
            TaskOverlayTrans.BeginAnimation(TranslateTransform.YProperty, null);
            TaskFeedOverlay.Visibility = Visibility.Collapsed;
            TaskFeedOverlay.Opacity = 1;
            TaskOverlayTrans.X = 0;
            TaskOverlayTrans.Y = 0;

            LeftSidebar.Visibility = Visibility.Visible;
            LeftSidebar.Width = targetSidebarWidth;
            ContentHost.Margin = new Thickness(targetSidebarWidth, 0, 0, 0);
            UiMotion.ResetModules(LeftNavPanel.Children.OfType<FrameworkElement>());
            return;
        }

        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };

        TopNavPanel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(TopNavPanel.Opacity, 1, TimeSpan.FromMilliseconds(170)) { EasingFunction = easeOut });
        TopNavTranslate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(TopNavTranslate.X, 0, TimeSpan.FromMilliseconds(190)) { EasingFunction = easeOut });

        double curOpacity = TaskFeedOverlay.Opacity;
        double curX = TaskOverlayTrans.X;
        double curY = TaskOverlayTrans.Y;
        TaskFeedOverlay.BeginAnimation(UIElement.OpacityProperty, null);
        TaskOverlayTrans.BeginAnimation(TranslateTransform.XProperty, null);
        TaskOverlayTrans.BeginAnimation(TranslateTransform.YProperty, null);
        TaskFeedOverlay.Opacity = curOpacity;
        TaskOverlayTrans.X = curX;
        TaskOverlayTrans.Y = curY;

        var hideOverlay = new DoubleAnimation(curOpacity, 0, TimeSpan.FromMilliseconds(150)) { EasingFunction = easeIn };
        hideOverlay.Completed += (_, _) =>
        {
            if (_taskFeedOpen) return;
            TaskFeedOverlay.Visibility = Visibility.Collapsed;
            TaskFeedOverlay.BeginAnimation(UIElement.OpacityProperty, null);
            TaskOverlayTrans.BeginAnimation(TranslateTransform.XProperty, null);
            TaskOverlayTrans.BeginAnimation(TranslateTransform.YProperty, null);
            TaskFeedOverlay.Opacity = 1;
            TaskOverlayTrans.X = 0;
            TaskOverlayTrans.Y = 0;
        };
        TaskFeedOverlay.BeginAnimation(UIElement.OpacityProperty, hideOverlay);
        TaskOverlayTrans.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(curX, -12, TimeSpan.FromMilliseconds(150)) { EasingFunction = easeIn });
        TaskOverlayTrans.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(curY, 10, TimeSpan.FromMilliseconds(150)) { EasingFunction = easeIn });

        LeftSidebar.Visibility = Visibility.Visible;
        LeftSidebar.Width = targetSidebarWidth;
        ContentHost.Margin = new Thickness(targetSidebarWidth, 0, 0, 0);
        LeftNavPanel.UpdateLayout();
        _isSidebarEntering = true;
        _sidebarEnterTransition = UiMotion.PlaySidebarNavEnter(LeftNavPanel, OnSidebarEnterFinished, LeftNavScroller);
    }

    private void OpenTaskFeed_Click(object sender, RoutedEventArgs e)
    {
        if (_taskFeedOpen) CloseTaskFeedOverlay();
        else OpenTaskFeedOverlay();
    }

    private void CloseTaskFeed_Click(object sender, RoutedEventArgs e) => CloseTaskFeedOverlay();

    private void ClearMessages_Click(object sender, RoutedEventArgs e)
    {
        _messages.Clear();
        _hasUnreadActivity = false;
        UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));
        RenderUnifiedFeed();
    }

    private void TaskFeedTrigger_MouseEnter(object sender, MouseEventArgs e) => TaskFeedTriggerBtn.Opacity = 1.0;

    private void TaskFeedTrigger_MouseLeave(object sender, MouseEventArgs e)
    {
        UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));
    }

    private async void RunInstanceAction(string id, string command)
    {
        SetDaemonStatus($"正在执行 {command} …");
        try
        {
            var res = await _rpc.CallAsync([command, id], command is "stop" or "restart" ? 150_000 : 60_000);
            string msg = res?.GetValueKind() == System.Text.Json.JsonValueKind.String
                ? res.GetValue<string>()
                : $"操作完成：{command}";
            NotifyStatus(msg, false);
            await RefreshAllAsync();
            await PollLogsAsync();
        }
        catch (Exception ex)
        {
            NotifyStatus("操作失败：" + ex.Message, true);
        }
    }

    private async Task<bool> SendServerCommandAsync(string id, string cmd)
    {
        try
        {
            await _rpc.CallAsync(["command", id, cmd]);
        }
        catch (Exception)
        {
            NotifyStatus("发送指令失败，请检查服务器状态和连接", true);
            return false;
        }
        NotifyStatus("指令已发送", false);
        _ = PollLogsAsync();
        return true;
    }

    private void PromptAcceptEula(InstanceItem item)
    {
        OverlayHelper.ShowConfirm(
            OverlayHost,
            "确认 Minecraft EULA",
            $"启动服务端前请先阅读并同意官方 EULA：\nhttps://www.minecraft.net/eula\n\n确认为实例「{item.Name}」记录接受 EULA 吗？",
            "我已阅读并接受",
            isDanger: false,
            onConfirm: () => RunInstanceAction(item.Id, "accept-eula")
        );
    }

    private void PromptChangeDataDir(string newDir)
    {
        if (_exitModalSession is { IsClosed: false } || _shutdownInProgress) return;
        string normalized = Path.GetFullPath(newDir);
        bool dirSaved = false;
        try
        {
            UiSettings.SaveDefaultDataDirectory(normalized);
            dirSaved = true;
            NotifyStatus($"已保存默认数据目录：{normalized}（尚未切换会话）", false);
        }
        catch (Exception ex)
        {
            NotifyStatus("保存默认目录失败：" + ex.Message, true);
            return;
        }

        _exitModalSession = OverlayHelper.ShowAsyncModal(
            OverlayHost,
            "立即安全停止并切换数据目录？",
            $"默认数据目录已保存为：\n{normalized}\n\n确认将请求后台保存并停止所有正在运行的服务器，成功停服后再重启切换。",
            "稍后手动重启",
            "安全停止并立即切换",
            isDanger: false,
            onConfirmAsync: async session =>
            {
                if (_shutdownInProgress) return;
                _shutdownInProgress = true;
                session.SetBusy(true, "仍在保存：正在安全停止所有运行中的服务器并准备切换…");
                try
                {
                    await CallShutdownWithProgressAsync(session, detail => $"仍在保存：{detail}");
                    _allowClose = true;
                    session.Close(restoreFocus: false);
                    _exitModalSession = null;
                    CleanupTray();
                    try
                    {
                        var exe = Environment.ProcessPath;
                        if (!string.IsNullOrWhiteSpace(exe))
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe)
                            {
                                UseShellExecute = true
                            });
                        }
                    }
                    catch { }
                    Close();
                }
                catch (Exception ex)
                {
                    _shutdownInProgress = false;
                    string savedNote = dirSaved ? $"新的默认目录 {normalized} 已保存，但" : "";
                    bool unreachable = IsDaemonUnreachableException(ex);
                    string statePrefix = unreachable ? "后台不可达（无法确认服务器是否已停止）" : "已失败";
                    session.ShowError($"{savedNote}安全停服{statePrefix}，已留在当前会话：{ex.Message}", "重试安全停止并切换");
                    SetDaemonStatus($"未切换数据目录（新的默认目录已保存）：{ex.Message}");
                }
            },
            onCancel: () =>
            {
                _exitModalSession = null;
                NotifyStatus("已取消立即切换，下次启动时将使用新数据目录", false);
            });
    }

    public void RequestInstallUpdate()
    {
        if (_exitModalSession is { IsClosed: false } || _shutdownInProgress) return;
        var snap = _updateService.GetSnapshot();
        if (snap.Status != UpdateStatus.ReadyToInstall)
        {
            NotifyStatus("更新包尚未完成下载或验证。", true);
            return;
        }

        int runningCount = _latestInstances.Count(i => i.IsActive);
        string title = runningCount > 0 ? "暂时无法安装更新" : $"安装 MSL {snap.AvailableVersion}？";
        string body = runningCount > 0
            ? $"当前仍有 {runningCount} 个 Minecraft 服务器正在运行。确认后将先保存世界并安全停服，然后启动独立更新器完成事务式升级（用户数据与存档不会受影响）。"
            : $"新版本 MSL {snap.AvailableVersion}（Build #{snap.AvailableBuildNumber}）已通过 Ed25519 数字签名与 SHA-256 校验。确认后将安全退出 MSL 并启动独立更新器完成升级（失败时自动回滚旧版本）。";
        string confirmLabel = runningCount > 0 ? "安全停服并更新" : "立即更新";

        _exitModalSession = OverlayHelper.ShowAsyncModal(
            OverlayHost,
            title,
            body,
            "稍后更新",
            confirmLabel,
            isDanger: false,
            onConfirmAsync: async session =>
            {
                if (_shutdownInProgress) return;
                _shutdownInProgress = true;
                _updateService.SetWaitingForServerStop(true);
                session.SetBusy(true, runningCount > 0 ? "正在安全保存并停止 Minecraft 服务器…" : "正在准备退出并启动独立更新器…");
                try
                {
                    await CallShutdownWithProgressAsync(session, detail => $"仍在安全停服：{detail}");
                    session.SetBusy(true, "正在启动独立更新器 MSL.Updater.exe…");
                    _updateService.LaunchIndependentUpdater(Environment.ProcessId);
                    _allowClose = true;
                    session.Close(restoreFocus: false);
                    _exitModalSession = null;
                    CleanupTray();
                    Close();
                }
                catch (Exception ex)
                {
                    _shutdownInProgress = false;
                    _updateService.SetWaitingForServerStop(false);
                    session.ShowError($"无法开始更新：{ex.Message}", "重试");
                    NotifyStatus("更新启动失败：" + ex.Message, true);
                }
            },
            onCancel: () =>
            {
                _exitModalSession = null;
                _updateService.SetWaitingForServerStop(false);
            });
    }

    public void RequestSafeExit()
    {
        if (_allowClose)
        {
            Close();
            return;
        }

        RestoreFromTray();
        if (_exitModalSession is { IsClosed: false } || _shutdownInProgress) return;

        int runningCount = _latestInstances.Count(i => i.IsActive);
        string runningSummary = runningCount > 0
            ? $"当前有 {runningCount} 个正在运行或处理中的服务器。确认后会通知后台保存存档并安全停止服务器，停服成功后才会关闭桌面端。"
            : "确认后会请求后台守护进程安全保存并停止，全部完成后自动退出 MSL。";

        _exitModalSession = OverlayHelper.ShowAsyncModal(
            OverlayHost,
            "安全退出 MSL？",
            runningSummary,
            "取消",
            "保存并退出",
            isDanger: true,
            onConfirmAsync: async session =>
            {
                if (_shutdownInProgress) return;
                _shutdownInProgress = true;
                session.SetBusy(true, "正在安全停止服务器…");
                SetDaemonStatus("正在安全停止服务器…");
                try
                {
                    await CallShutdownWithProgressAsync(session, detail => $"仍在保存：{detail}");
                    _allowClose = true;
                    session.Close(restoreFocus: false);
                    _exitModalSession = null;
                    CleanupTray();
                    Close();
                }
                catch (Exception ex)
                {
                    _shutdownInProgress = false;
                    if (IsDaemonUnreachableException(ex))
                    {
                        session.ShowError(
                            $"后台不可达（状态未知，无法确认正在运行的服务器是否已停止）：{ex.Message}",
                            "重试保存并退出");
                        session.ShowSecondaryOption("仅关闭桌面端", () =>
                        {
                            _allowClose = true;
                            _shutdownInProgress = false;
                            session.Close(restoreFocus: false);
                            _exitModalSession = null;
                            CleanupTray();
                            Close();
                        });
                        SetDaemonStatus("安全退出失败：后台不可达（无法确认服务器是否停止）");
                    }
                    else
                    {
                        session.ShowError($"安全停服已失败，未能关闭服务器：{ex.Message}", "重试保存并退出");
                        SetDaemonStatus("安全退出失败：" + ex.Message);
                    }
                }
            },
            onCancel: () =>
            {
                _exitModalSession = null;
                SetDaemonStatus("已取消退出 · 服务器保持当前状态");
            }
        );
    }

    private async Task CallShutdownWithProgressAsync(ModalDialogSession session, Func<string, string> formatSaving)
    {
        using var cts = new CancellationTokenSource();
        var shutdownTask = _rpc.CallAsync(["shutdown"], 600_000, cts.Token);
        var pollTask = Task.Run(async () =>
        {
            while (!shutdownTask.IsCompleted && !cts.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(450, cts.Token).ConfigureAwait(false);
                    if (shutdownTask.IsCompleted) break;
                    var st = await _rpc.CallAsync(["shutdown-status"], 1_500, cts.Token).ConfigureAwait(false);
                    string? phase = st?["phase"]?.GetValue<string>();
                    string? detail = st?["detail"]?.GetValue<string>();
                    if (phase == "SAVING" && !string.IsNullOrWhiteSpace(detail))
                    {
                        await Dispatcher.InvokeAsync(() =>
                        {
                            if (_shutdownInProgress && !session.IsClosed)
                            {
                                string msg = formatSaving(detail);
                                session.SetBusy(true, msg);
                                SetDaemonStatus(msg);
                            }
                        });
                    }
                }
                catch
                {
                    // Ignore transient status poll errors while waiting for main shutdown RPC
                }
            }
        }, cts.Token);

        try
        {
            await shutdownTask;
        }
        finally
        {
            cts.Cancel();
            try { await pollTask; } catch { }
        }
    }

    private static bool IsDaemonUnreachableException(Exception ex)
    {
        for (Exception? cur = ex; cur != null; cur = cur.InnerException)
        {
            if (cur is System.Net.Sockets.SocketException
                or System.IO.EndOfStreamException
                or System.IO.FileNotFoundException)
            {
                return true;
            }
            if (cur is LocalRpcException lre &&
                (lre.Message.Contains("未运行") || lre.Message.Contains("不可达") || lre.Message.Contains("无法连接")))
            {
                return true;
            }
        }
        return false;
    }

    public void NotifyStatus(string message, bool isError)
    {
        // Req #7 & #10: Never show obstructing top toast; route all notifications into chronological Task & Message feed.
        SetDaemonStatus(message);
        _messages.Add(new FeedMessage(DateTime.Now, message, isError));
        if (_messages.Count > 120) _messages.RemoveRange(0, _messages.Count - 120);
        RenderUnifiedFeed();
        FlashTaskTrigger(markUnread: true);
    }

    public void RestoreFromTray()
    {
        ShowInTaskbar = true;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => RequestSafeExit();

    private void SetupTray()
    {
        try
        {
            System.Drawing.Icon? icon = null;
            try
            {
                var res = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/msl-launcher.ico", UriKind.Absolute));
                if (res != null)
                {
                    using var stream = res.Stream;
                    icon = new System.Drawing.Icon(stream, new System.Drawing.Size(32, 32));
                }
            }
            catch { }

            if (icon == null)
            {
                using var bmp = new Bitmap(16, 16);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(DrawingColor.FromArgb(0x0B, 0x5B, 0xCB));
                    using var ice = new SolidBrush(DrawingColor.FromArgb(0xEA, 0xF2, 0xFE));
                    g.FillRectangle(ice, 3, 4, 3, 8);
                    g.FillRectangle(ice, 10, 4, 3, 8);
                }
                icon = System.Drawing.Icon.FromHandle(bmp.GetHicon());
            }
            var menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("打开 MSL", null, (_, _) => Dispatcher.Invoke(RestoreFromTray));
            menu.Items.Add("安全退出 MSL", null, (_, _) => Dispatcher.Invoke(RequestSafeExit));

            _trayIcon = new WinForms.NotifyIcon
            {
                Icon = icon,
                Text = "MSL · Minecraft Server Launcher",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(RestoreFromTray);
        }
        catch
        {
            _trayIcon = null;
        }
    }

    private void CleanupTray()
    {
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            var oldIcon = _trayIcon.Icon;
            _trayIcon.Dispose();
            oldIcon?.Dispose();
            _trayIcon = null;
        }
    }

    // ---- Acceptance / test helpers ----
    public InstancesPage InstancesPageView => _instancesPage;
    public WorkspacePage WorkspacePageView => _workspacePage;
    public WizardPage WizardPageView => _wizardPage;
    public SettingsPage SettingsPageView => _settingsPage;
    public Grid OverlayHostView => OverlayHost;
    public StackPanel TaskListPanelView => TaskListPanel;
    public bool IsTaskFeedOpen => _taskFeedOpen;
    public string StatusBarText => TaskFeedDaemonText.Text;
    public bool IsAllowCloseSet => _allowClose;
    public bool HasTrayIcon => _trayIcon != null;
    public int ModalCount => OverlayHost.Children.OfType<Grid>().Count();
    public void RunSelfTestChangeDataDir(string newDir) => PromptChangeDataDir(newDir);
    public void RunSelfTestOpenTaskFeed() => OpenTaskFeedOverlay();
    public void RunSelfTestCloseTaskFeed(bool animate = false) => CloseTaskFeedOverlay(animateRestore: animate);
    public bool IsWorkspaceNavEnabled(string key) => _workspaceNavs.TryGetValue(key, out var rb) && rb.IsEnabled;
    public IReadOnlyList<string> WorkspaceNavKeys() => _workspaceNavs.Keys.ToList();

    public void RunSelfTestStep(string key)
    {
        if (_taskFeedOpen) CloseTaskFeedOverlay(animateRestore: false);
        if (key == "instances") NavInstances.IsChecked = true;
        else if (key == "settings") NavSettings.IsChecked = true;
        else if (key == "wizard") NavWizard.IsChecked = true;
    }

    public void RunSelfTestOpen(InstanceItem item) => OpenWorkspaceFor(item);

    public void RunSelfTestTab(string key)
    {
        if (_workspaceNavs.TryGetValue(key, out var rb)) rb.IsChecked = true;
    }

    public string ActiveTabKey() => _activeWorkspaceTab;

    public (string Switcher, string CurrentId, string LogText) SnapshotWorkspace() => _workspacePage.Snapshot();

    public Task<string> RunSelfTestProbe(string host, string port) => _workspacePage.SelfTestProbe(host, port);

    public string RunSelfTestChangeProbeTarget(string host, string port) => _workspacePage.SelfTestChangeProbeTarget(host, port);

    public string SnapshotProbeBadge() => _workspacePage.SelfTestProbeBadge();

    public Task<string> RunSelfTestStaleGuard() => _workspacePage.SelfTestStaleGuard();

    public void RunSelfTestApplyTheme(ThemeModePreference mode, AccentSchemeId scheme)
    {
        _settings.ThemeMode = mode;
        _settings.AccentScheme = scheme;
        _settingsPage.SyncAppearanceSelection(mode, scheme);
        ThemeManager.Apply(System.Windows.Application.Current.Resources, mode, scheme);
    }

    protected override void OnClosed(EventArgs e)
    {
        _poller.Stop();
        CleanupTray();
        base.OnClosed(e);
    }
}
