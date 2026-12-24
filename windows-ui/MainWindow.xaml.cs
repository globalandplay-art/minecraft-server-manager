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
    private bool _pollTickRunning;
    private int _minimizedPollSkip;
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
    private readonly HashSet<string> _failedTasks = [];
    private readonly HashSet<string> _dismissedTaskIds = [];
    private readonly HashSet<string> _knownTasks = [];
    private readonly HashSet<string> _cancellingTasks = [];
    private readonly Dictionary<string, DateTime> _taskTimestamps = new();
    private readonly List<FeedMessage> _messages = [];
    private List<TaskItem> _latestTasks = [];
    private IReadOnlyList<InstanceItem> _latestInstances = [];
    private string _daemonStatusMessage = "已就绪 · 正在连接本地后台守护进程…";
    private bool _taskFeedOpen;
    private bool _initialTaskSyncDone;
    private bool _isRingSpinning;
    private int _unreadNormalCount;
    private int _unreadErrorCount;
    private long _messageSeq;
    private string _historyFilter = "all";
    private UiMotion.TransitionHandle? _taskFeedEnterTransition;

    private static readonly SolidColorBrush ErrorUnreadDotBrush = CreateFrozenBrush(MediaColor.FromRgb(0xFF, 0x5A, 0x67));
    private static readonly SolidColorBrush ActiveTriggerFillBrush = CreateFrozenBrush(MediaColor.FromArgb(0x3D, 0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush ActiveTriggerStrokeBrush = CreateFrozenBrush(MediaColor.FromArgb(0x6B, 0xFF, 0xFF, 0xFF));

    private static readonly DependencyProperty RingProgressProperty = DependencyProperty.Register(
        nameof(RingProgress),
        typeof(double),
        typeof(MainWindow),
        new PropertyMetadata(0.0, OnRingProgressChanged));

    private double RingProgress
    {
        get => (double)GetValue(RingProgressProperty);
        set => SetValue(RingProgressProperty, value);
    }

    private static SolidColorBrush CreateFrozenBrush(MediaColor color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static void OnRingProgressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MainWindow win) win.UpdateRingArcGeometry((double)e.NewValue);
    }

    private ModalDialogSession? _exitModalSession;
    private bool _shutdownInProgress;
    private readonly UpdateService _updateService;

    private readonly Dictionary<string, RadioButton> _workspaceNavs = new();
    private readonly Dictionary<string, RadioButton> _wizardNavs = new();
    private readonly Dictionary<string, RadioButton> _settingsNavs = new();

    private sealed class FeedMessage
    {
        public required long Id { get; init; }
        public DateTime OccurredAt { get; set; }
        public required string Title { get; init; }
        public string Detail { get; init; } = "";
        public required bool IsError { get; init; }
        public int RepeatCount { get; set; } = 1;
    }

    public MainWindow(IRpcClient rpc, UiSettings settings, bool enableTray = true)
    {
        InitializeComponent();
        AttachOuterCardHover(ActiveTasksCard);
        AttachOuterCardHover(HistoryTasksCard);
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
            Dispatcher.BeginInvoke(() => NotifyImportantInfo(
                $"发现新版本 MSL {snap.AvailableVersion}",
                $"Build #{snap.AvailableBuildNumber} · 可在「设置 → 软件更新」查看详情。"));
        };
        _updateService.UpdateReadyToInstall += snap =>
        {
            Dispatcher.BeginInvoke(() => NotifyImportantInfo(
                $"新版本 MSL {snap.AvailableVersion} 已就绪",
                "已完成下载与安全验证，请前往「设置 → 软件更新」确认安装。"));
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
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && WindowState != WindowState.Minimized)
            {
                _minimizedPollSkip = 0;
            }
        };
        StateChanged += (_, _) =>
        {
            bool max = WindowState == WindowState.Maximized;
            WindowFrame.Margin = max ? new Thickness(7) : new Thickness(16);
            WindowShadow.Visibility = max ? Visibility.Collapsed : Visibility.Visible;
            WindowBorder.CornerRadius = max ? new CornerRadius(0) : new CornerRadius(8);
            TitleBarBorder.CornerRadius = max ? new CornerRadius(0) : new CornerRadius(8, 8, 0, 0);
            LeftSidebar.CornerRadius = max ? new CornerRadius(0) : new CornerRadius(0, 0, 0, 8);
            UpdateWindowCornerClip();
            if (WindowState != WindowState.Minimized)
            {
                _minimizedPollSkip = 0;
                _ = PollTickAsync();
            }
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
        UpdateTaskTriggerVisuals(0);
        RenderUnifiedFeed();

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
        if (_pollTickRunning || _shutdownInProgress) return;
        bool backgrounded = IsLoaded && (WindowState == WindowState.Minimized || (!IsVisible && _trayIcon != null));
        if (backgrounded && (++_minimizedPollSkip % 4) != 0) return;

        _pollTickRunning = true;
        try
        {
            if (backgrounded)
            {
                await Task.WhenAll(RefreshAllAsync(), PollTasksAsync());
            }
            else
            {
                await Task.WhenAll(RefreshAllAsync(), PollLogsAsync(), PollTasksAsync());
            }
        }
        finally
        {
            _pollTickRunning = false;
        }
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
        bool isFirstSync = !_initialTaskSyncDone;
        _initialTaskSyncDone = true;

        bool newlyStarted = false;
        var newlySucceeded = new List<TaskItem>();
        var newlyFailed = new List<TaskItem>();
        bool backupChanged = false;
        int runningCount = 0;

        foreach (var task in tasks)
        {
            if (!_taskTimestamps.ContainsKey(task.Id))
            {
                _taskTimestamps[task.Id] = (task.Updated ?? task.Created)?.LocalDateTime ?? DateTime.Now;
            }
            else if (!task.IsActive && task.Updated.HasValue)
            {
                _taskTimestamps[task.Id] = task.Updated.Value.LocalDateTime;
            }

            bool isNewId = _knownTasks.Add(task.Id);
            if (!task.IsActive) _cancellingTasks.Remove(task.Id);

            if (task.IsActive)
            {
                runningCount++;
                if (isNewId) newlyStarted = true;
            }
            else if (task.State == "SUCCEEDED")
            {
                if (_completedTasks.Add(task.Id) && !isFirstSync)
                {
                    newlySucceeded.Add(task);
                    backupChanged |= task.Type is "backup" or "restore";
                }
            }
            else if (task.State == "FAILED")
            {
                if (_failedTasks.Add(task.Id) && !isFirstSync)
                {
                    newlyFailed.Add(task);
                }
            }
        }

        _latestTasks = tasks;

        if (newlyStarted && !isFirstSync && !_taskFeedOpen)
        {
            _unreadNormalCount++;
        }
        foreach (var done in newlySucceeded)
        {
            _dismissedTaskIds.Remove(done.Id);
            if (!_taskFeedOpen) _unreadNormalCount++;
        }
        foreach (var fail in newlyFailed)
        {
            _dismissedTaskIds.Remove(fail.Id);
            if (!_taskFeedOpen) _unreadErrorCount++;
        }

        UpdateTaskTriggerVisuals(runningCount);
        RenderUnifiedFeed();

        if (newlyStarted)
        {
            FlashTaskTrigger(markUnread: false);
        }
        if (backupChanged) _workspacePage.RefreshBackupHistory();
        if (newlySucceeded.Count > 0)
        {
            await RefreshAllAsync();
            _settingsPage.RefreshRuntimesAsync();
            FlashTaskTrigger(markUnread: false);
            var latestDone = newlySucceeded[^1];
            SetDaemonStatus(string.IsNullOrWhiteSpace(latestDone.Title) ? "后台任务已完成" : $"后台任务已完成：{latestDone.Title}");
            if (!_taskFeedOpen)
            {
                ShowCornerToast(
                    isError: false,
                    title: "后台任务已完成",
                    detail: string.IsNullOrWhiteSpace(latestDone.Title) ? latestDone.Stage : latestDone.Title,
                    targetFilter: "tasks",
                    durationMs: 3800);
            }
        }
        if (newlyFailed.Count > 0)
        {
            FlashTaskTrigger(markUnread: false);
            var latestFail = newlyFailed[^1];
            string errDetail = !string.IsNullOrWhiteSpace(latestFail.Error)
                ? latestFail.Error
                : (!string.IsNullOrWhiteSpace(latestFail.Stage) ? latestFail.Stage : "后台任务执行失败");
            SetDaemonStatus($"后台任务失败：{latestFail.Title}");
            if (!_taskFeedOpen)
            {
                ShowCornerToast(
                    isError: true,
                    title: string.IsNullOrWhiteSpace(latestFail.Title) ? "后台任务失败" : $"任务失败：{latestFail.Title}",
                    detail: errDetail,
                    targetFilter: "errors",
                    durationMs: 5000);
            }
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

    private static void AttachOuterCardHover(Border card)
    {
        card.SetResourceReference(SurfaceMotion.StrokeProperty, "Msl.BorderSubtle");
        card.MouseEnter += (_, _) => card.SetResourceReference(SurfaceMotion.StrokeProperty, "Msl.TintBorder");
        card.MouseLeave += (_, _) => card.SetResourceReference(SurfaceMotion.StrokeProperty, "Msl.BorderSubtle");
    }

    private void UpdateRingArcGeometry(double progress01)
    {
        if (progress01 <= 0.001)
        {
            TaskRingArc.Data = null;
            return;
        }
        const double cx = 13.0, cy = 13.0, r = 9.5;
        double p = Math.Clamp(progress01, 0.03, 0.999);
        double angle = p * 2.0 * Math.PI;
        var startPt = new System.Windows.Point(cx, cy - r);
        var endPt = new System.Windows.Point(cx + r * Math.Sin(angle), cy - r * Math.Cos(angle));
        bool isLargeArc = p > 0.5;

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(startPt, isFilled: false, isClosed: false);
            ctx.ArcTo(endPt, new System.Windows.Size(r, r), 0, isLargeArc, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
        }
        geom.Freeze();
        TaskRingArc.Data = geom;
    }

    private void SetRingProgressSmooth(double target01)
    {
        double clamped = Math.Clamp(target01, 0.05, 0.999);
        if (!UiMotion.AnimationsEnabled || !IsLoaded)
        {
            BeginAnimation(RingProgressProperty, null);
            RingProgress = clamped;
            return;
        }
        double current = RingProgress <= 0.001 ? Math.Min(0.08, clamped) : RingProgress;
        var anim = new DoubleAnimation(current, clamped, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        BeginAnimation(RingProgressProperty, anim);
    }

    private void UpdateTaskTriggerVisuals(int runningCount)
    {
        var activeTasks = _latestTasks.Where(t => t.IsActive).ToList();
        if (activeTasks.Count > 0)
        {
            TaskRingCanvas.Visibility = Visibility.Visible;
            var known = activeTasks.Where(t => t.Progress >= 0).ToList();
            if (known.Count == 0)
            {
                BeginAnimation(RingProgressProperty, null);
                RingProgress = 0.32;
                if (UiMotion.AnimationsEnabled)
                {
                    if (!_isRingSpinning)
                    {
                        _isRingSpinning = true;
                        var spin = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(1100))
                        {
                            RepeatBehavior = RepeatBehavior.Forever
                        };
                        TaskRingRotate.BeginAnimation(RotateTransform.AngleProperty, spin);
                    }
                }
                else if (_isRingSpinning)
                {
                    _isRingSpinning = false;
                    TaskRingRotate.BeginAnimation(RotateTransform.AngleProperty, null);
                    TaskRingRotate.Angle = 0;
                }
            }
            else
            {
                if (_isRingSpinning)
                {
                    _isRingSpinning = false;
                    TaskRingRotate.BeginAnimation(RotateTransform.AngleProperty, null);
                    TaskRingRotate.Angle = 0;
                }
                double avg = known.Average(t => Math.Clamp(t.Progress, 0.0, 1.0));
                SetRingProgressSmooth(Math.Max(0.06, avg));
            }
        }
        else
        {
            if (_isRingSpinning)
            {
                _isRingSpinning = false;
                TaskRingRotate.BeginAnimation(RotateTransform.AngleProperty, null);
                TaskRingRotate.Angle = 0;
            }
            BeginAnimation(RingProgressProperty, null);
            RingProgress = 0;
            TaskRingCanvas.Visibility = Visibility.Collapsed;
        }

        if (!_taskFeedOpen && (_unreadErrorCount > 0 || _unreadNormalCount > 0))
        {
            TaskUnreadDot.Visibility = Visibility.Visible;
            TaskUnreadDot.Fill = _unreadErrorCount > 0 ? ErrorUnreadDotBrush : System.Windows.Media.Brushes.White;
        }
        else
        {
            TaskUnreadDot.Visibility = Visibility.Collapsed;
        }

        ApplyTriggerActiveHighlight();

        var tipParts = new List<string> { "任务与消息" };
        if (activeTasks.Count > 0)
        {
            var known = activeTasks.Where(t => t.Progress >= 0).ToList();
            string pct = known.Count > 0
                ? $" ({(int)Math.Round(known.Average(t => Math.Clamp(t.Progress, 0.0, 1.0)) * 100)}%)"
                : "";
            tipParts.Add($"{activeTasks.Count} 项任务进行中{pct}");
        }
        if (!_taskFeedOpen)
        {
            if (_unreadErrorCount > 0) tipParts.Add($"{_unreadErrorCount} 条未读异常");
            else if (_unreadNormalCount > 0) tipParts.Add($"{_unreadNormalCount} 条新记录");
        }
        TaskFeedTriggerBtn.ToolTip = string.Join(" · ", tipParts);

        bool hasHistoryError = _messages.Any(m => m.IsError)
            || _latestTasks.Any(t => !t.IsActive && !_dismissedTaskIds.Contains(t.Id) && t.State == "FAILED");
        if (activeTasks.Count > 0)
        {
            TaskSummaryBadgeHost.Content = CreateSemanticDotBadge($"{activeTasks.Count} 项进行中", "Msl.SelectedBg", "Msl.SelectedFg");
        }
        else if (hasHistoryError)
        {
            TaskSummaryBadgeHost.Content = CreateSemanticDotBadge("队列空闲 · 含异常记录", "Msl.WarningBg", "Msl.WarningFg");
        }
        else
        {
            TaskSummaryBadgeHost.Content = CreateSemanticDotBadge("队列空闲", "Msl.SuccessBg", "Msl.SuccessFg");
        }
    }

    private void ApplyTriggerActiveHighlight()
    {
        TaskPulseBorder.Background = _taskFeedOpen ? ActiveTriggerFillBrush : System.Windows.Media.Brushes.Transparent;
        TaskPulseBorder.BorderBrush = _taskFeedOpen ? ActiveTriggerStrokeBrush : System.Windows.Media.Brushes.Transparent;
    }

    private void FlashTaskTrigger(bool markUnread)
    {
        if (markUnread && !_taskFeedOpen) _unreadNormalCount++;
        UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));

        if (!UiMotion.AnimationsEnabled) return;

        var startColor = _taskFeedOpen ? MediaColor.FromArgb(0x3D, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x00, 0xFF, 0xFF, 0xFF);
        var peakColor = MediaColor.FromArgb(0x66, 0xFF, 0xFF, 0xFF);
        var brush = new SolidColorBrush(startColor);
        TaskPulseBorder.Background = brush;

        var pulse = new ColorAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(540) };
        pulse.KeyFrames.Add(new DiscreteColorKeyFrame(startColor, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        pulse.KeyFrames.Add(new LinearColorKeyFrame(peakColor, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        pulse.KeyFrames.Add(new LinearColorKeyFrame(startColor, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(540))));
        pulse.Completed += (_, _) => ApplyTriggerActiveHighlight();
        brush.BeginAnimation(SolidColorBrush.ColorProperty, pulse);
    }

    private static Border CreateSemanticDotBadge(string text, string bgKey, string fgKey)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var dot = new System.Windows.Shapes.Ellipse
        {
            Width = 6,
            Height = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 5, 0)
        };
        dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, fgKey);

        var label = new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        label.SetResourceReference(TextBlock.ForegroundProperty, fgKey);

        row.Children.Add(dot);
        row.Children.Add(label);

        var badge = new Border
        {
            Height = 20,
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(7, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = row
        };
        badge.SetResourceReference(Border.BackgroundProperty, bgKey);
        return badge;
    }

    private static Geometry GetTaskTypeIconGeometry(string type) => Geometry.Parse(type switch
    {
        "backup" or "restore" => "M12,3 A9,9 0 1,0 12.01,3 Z M3,12 H21 M12,3 Q5,12 12,21 Q19,12 12,3",
        "runtime" => "M4,10 H17 V15 Q17,20 12,20 H9 Q4,20 4,15 Z M17,11 Q22,13.5 17,16 M8,7 Q6,5 9,2.5 M13,7 Q11,5 14,2.5",
        "client" => "M9,3 H15 V8 H9 Z M12,8 V12 M5,16 V12 H19 V16 M3,16 H8 V21 H3 Z M16,16 H21 V21 H16 Z",
        _ => "M12,3 V15 M8,11 L12,15 L16,11 M4,17 V19 Q4,21 6,21 H18 Q20,21 20,19 V17"
    });

    private sealed class ActiveTaskRow
    {
        public Border Container { get; }
        public Button CancelBtn { get; }
        private readonly System.Windows.Shapes.Path _iconPath;
        private readonly TextBlock _titleText;
        private readonly TextBlock _percentText;
        private readonly TextBlock _stageText;
        private readonly ProgressBar _determinateBar;
        private readonly Border _indeterminateHost;
        private readonly TranslateTransform _indeterminateTrans;
        private bool _indeterminateAnimating;
        private string _lastType = "";

        public ActiveTaskRow(TaskItem initial, Func<string, Task> onCancel)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _iconPath = new System.Windows.Shapes.Path
            {
                Width = 16,
                Height = 16,
                Stretch = Stretch.Uniform,
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _iconPath.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Msl.LinkFg");

            var iconBox = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(5),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _iconPath
            };
            iconBox.SetResourceReference(Border.BackgroundProperty, "Msl.SelectedBg");
            Grid.SetColumn(iconBox, 0);
            grid.Children.Add(iconBox);

            var middleStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(11, 0, 12, 0)
            };

            var topLine = new Grid();
            topLine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _titleText = new TextBlock
            {
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            _titleText.SetResourceReference(TextBlock.ForegroundProperty, "Msl.TextPrimary");
            Grid.SetColumn(_titleText, 0);

            _percentText = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };
            _percentText.SetResourceReference(TextBlock.ForegroundProperty, "Msl.LinkFg");
            Grid.SetColumn(_percentText, 1);

            topLine.Children.Add(_titleText);
            topLine.Children.Add(_percentText);

            _stageText = new TextBlock
            {
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 6)
            };
            _stageText.SetResourceReference(TextBlock.ForegroundProperty, "Msl.TextSecondary");

            _determinateBar = new ProgressBar
            {
                Height = 4,
                Minimum = 0,
                Maximum = 100
            };
            _determinateBar.SetResourceReference(Control.ForegroundProperty, "Msl.BrandMain");
            _determinateBar.SetResourceReference(Control.BackgroundProperty, "Msl.BorderSubtle");

            _indeterminateTrans = new TranslateTransform(-90, 0);
            var indetPill = new Border
            {
                Width = 96,
                Height = 4,
                CornerRadius = new CornerRadius(2),
                HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransform = _indeterminateTrans
            };
            indetPill.SetResourceReference(Border.BackgroundProperty, "Msl.BrandMain");

            _indeterminateHost = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                ClipToBounds = true,
                Visibility = Visibility.Collapsed,
                Child = indetPill
            };
            _indeterminateHost.SetResourceReference(Border.BackgroundProperty, "Msl.BorderSubtle");
            _indeterminateHost.SizeChanged += (_, _) => RestartIndeterminateIfNeeded();

            middleStack.Children.Add(topLine);
            middleStack.Children.Add(_stageText);
            middleStack.Children.Add(_determinateBar);
            middleStack.Children.Add(_indeterminateHost);
            Grid.SetColumn(middleStack, 1);
            grid.Children.Add(middleStack);

            string taskId = initial.Id;
            CancelBtn = new Button
            {
                Height = 28,
                MinHeight = 28,
                Padding = new Thickness(11, 0, 11, 0),
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            CancelBtn.Click += async (_, _) => await onCancel(taskId);
            Grid.SetColumn(CancelBtn, 2);
            grid.Children.Add(CancelBtn);

            Container = new Border
            {
                MinHeight = 56,
                Padding = new Thickness(10, 8, 10, 8),
                CornerRadius = new CornerRadius(3),
                Background = System.Windows.Media.Brushes.Transparent,
                Child = grid
            };
            SurfaceMotion.Card(Container, selected: false, plain: true, actions: CancelBtn);
        }

        private void RestartIndeterminateIfNeeded()
        {
            if (!_indeterminateAnimating || !UiMotion.AnimationsEnabled) return;
            double trackWidth = _indeterminateHost.ActualWidth > 20 ? _indeterminateHost.ActualWidth : 420;
            var anim = new DoubleAnimation(-96, trackWidth + 16, TimeSpan.FromMilliseconds(1350))
            {
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            _indeterminateTrans.BeginAnimation(TranslateTransform.XProperty, anim);
        }

        public void StopAnimations()
        {
            if (_indeterminateAnimating)
            {
                _indeterminateAnimating = false;
                _indeterminateTrans.BeginAnimation(TranslateTransform.XProperty, null);
            }
            _determinateBar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, null);
        }

        public void Update(TaskItem task, bool cancelRequested, bool isOverlayVisible)
        {
            if (_lastType != task.Type || _iconPath.Data == null)
            {
                _lastType = task.Type;
                _iconPath.Data = GetTaskTypeIconGeometry(task.Type);
            }

            string title = string.IsNullOrWhiteSpace(task.Title) ? "后台任务" : task.Title;
            if (_titleText.Text != title) _titleText.Text = title;

            bool pending = task.State == "CANCELLING" || cancelRequested;
            string pctLabel = pending
                ? "正在取消…"
                : task.State == "QUEUED" && task.Progress <= 0
                    ? "排队中"
                    : task.Progress < 0
                        ? "处理中"
                        : $"{(int)Math.Round(Math.Clamp(task.Progress, 0.0, 1.0) * 100)}%";
            if (_percentText.Text != pctLabel) _percentText.Text = pctLabel;

            string stage = !string.IsNullOrWhiteSpace(task.Stage)
                ? task.Stage
                : pending
                    ? "正在取消并清理临时文件…"
                    : task.State == "QUEUED"
                        ? "正在等待后台工作队列执行…"
                        : "正在处理后台任务…";
            if (_stageText.Text != stage) _stageText.Text = stage;

            string btnLabel = pending ? "正在取消…" : "取消";
            if (!Equals(CancelBtn.Content, btnLabel)) CancelBtn.Content = btnLabel;
            CancelBtn.IsEnabled = !pending;

            if (task.Progress < 0)
            {
                _determinateBar.Visibility = Visibility.Collapsed;
                _indeterminateHost.Visibility = Visibility.Visible;
                if (UiMotion.AnimationsEnabled && isOverlayVisible)
                {
                    if (!_indeterminateAnimating)
                    {
                        _indeterminateAnimating = true;
                        RestartIndeterminateIfNeeded();
                    }
                }
                else
                {
                    _indeterminateAnimating = false;
                    _indeterminateTrans.BeginAnimation(TranslateTransform.XProperty, null);
                    _indeterminateTrans.X = 24;
                }
            }
            else
            {
                if (_indeterminateAnimating)
                {
                    _indeterminateAnimating = false;
                    _indeterminateTrans.BeginAnimation(TranslateTransform.XProperty, null);
                }
                _indeterminateHost.Visibility = Visibility.Collapsed;
                _determinateBar.Visibility = Visibility.Visible;
                double targetVal = Math.Clamp(task.Progress, 0.0, 1.0) * 100.0;
                if (UiMotion.AnimationsEnabled && isOverlayVisible && Container.IsLoaded)
                {
                    var smooth = new DoubleAnimation(_determinateBar.Value, targetVal, TimeSpan.FromMilliseconds(280))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    };
                    _determinateBar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, smooth);
                }
                else
                {
                    _determinateBar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, null);
                    _determinateBar.Value = targetVal;
                }
            }
        }
    }

    private sealed class HistoryFeedRow
    {
        public Border Container { get; }
        private readonly Grid _grid;
        private Border? _badge;
        private string _badgeStateKey = "";
        private readonly TextBlock _titleText;
        private readonly Border _repeatBadge;
        private readonly TextBlock _repeatText;
        private readonly TextBlock _detailText;
        private readonly TextBlock _timeText;
        private readonly Button _copyBtn;
        private string _copyPayload = "";

        public HistoryFeedRow(Style ghostBtnStyle, Action onDismiss)
        {
            _grid = new Grid();
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var textStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 10, 0)
            };

            var titleLine = new Grid();
            titleLine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _titleText = new TextBlock
            {
                FontSize = 13,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            _titleText.SetResourceReference(TextBlock.ForegroundProperty, "Msl.TextPrimary");
            Grid.SetColumn(_titleText, 0);

            _repeatText = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _repeatText.SetResourceReference(TextBlock.ForegroundProperty, "Msl.NeutralBadgeFg");

            _repeatBadge = new Border
            {
                Height = 18,
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5, 0, 5, 0),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
                Child = _repeatText
            };
            _repeatBadge.SetResourceReference(Border.BackgroundProperty, "Msl.NeutralBadgeBg");
            Grid.SetColumn(_repeatBadge, 1);

            titleLine.Children.Add(_titleText);
            titleLine.Children.Add(_repeatBadge);

            _detailText = new TextBlock
            {
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _detailText.SetResourceReference(TextBlock.ForegroundProperty, "Msl.TextSecondary");

            textStack.Children.Add(titleLine);
            textStack.Children.Add(_detailText);
            Grid.SetColumn(textStack, 1);
            _grid.Children.Add(textStack);

            var actionPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
                Opacity = 0
            };

            _copyBtn = new Button
            {
                Style = ghostBtnStyle,
                Content = "复制详情",
                Height = 24,
                MinHeight = 24,
                Padding = new Thickness(7, 0, 7, 0),
                FontSize = 12,
                Margin = new Thickness(0, 0, 4, 0),
                Visibility = Visibility.Collapsed
            };
            _copyBtn.Click += async (_, e) =>
            {
                e.Handled = true;
                try { Clipboard.SetText(_copyPayload); } catch { }
                _copyBtn.Content = "已复制";
                await Task.Delay(1100);
                _copyBtn.Content = "复制详情";
            };

            var removeBtn = new Button
            {
                Style = ghostBtnStyle,
                Content = "×",
                Width = 24,
                Height = 24,
                MinHeight = 24,
                Padding = new Thickness(0),
                FontSize = 13,
                ToolTip = "移除此条记录"
            };
            removeBtn.Click += (_, e) =>
            {
                e.Handled = true;
                onDismiss();
            };

            actionPanel.Children.Add(_copyBtn);
            actionPanel.Children.Add(removeBtn);
            Grid.SetColumn(actionPanel, 2);
            _grid.Children.Add(actionPanel);

            _timeText = new TextBlock
            {
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI"),
                FontSize = 12,
                MinWidth = 56,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            _timeText.SetResourceReference(TextBlock.ForegroundProperty, "Msl.TextMuted");
            Grid.SetColumn(_timeText, 3);
            _grid.Children.Add(_timeText);

            Container = new Border
            {
                MinHeight = 42,
                Padding = new Thickness(10, 5, 10, 5),
                CornerRadius = new CornerRadius(3),
                Background = System.Windows.Media.Brushes.Transparent,
                Child = _grid
            };
            SurfaceMotion.Card(Container, selected: false, plain: true, actions: actionPanel);

            void SyncActionsVisibility()
            {
                bool show = Container.IsMouseOver || Container.IsKeyboardFocusWithin;
                UiMotion.Tween(actionPanel, UIElement.OpacityProperty, show ? 1.0 : 0.0,
                    UiMotion.AnimationsEnabled && Container.IsLoaded ? 110 : 0);
            }
            Container.MouseEnter += (_, _) => SyncActionsVisibility();
            Container.MouseLeave += (_, _) => SyncActionsVisibility();
            Container.IsKeyboardFocusWithinChanged += (_, _) => SyncActionsVisibility();
        }

        public void Update(
            string badgeLabel,
            string bgKey,
            string fgKey,
            string title,
            string detail,
            int repeatCount,
            bool isErrorLevel,
            DateTime time)
        {
            string badgeKey = $"{badgeLabel}|{bgKey}|{fgKey}";
            if (_badgeStateKey != badgeKey)
            {
                _badgeStateKey = badgeKey;
                if (_badge != null) _grid.Children.Remove(_badge);
                _badge = CreateSemanticDotBadge(badgeLabel, bgKey, fgKey);
                Grid.SetColumn(_badge, 0);
                _grid.Children.Add(_badge);
            }

            if (_titleText.Text != title) _titleText.Text = title;

            if (repeatCount > 1)
            {
                string rep = $"×{repeatCount}";
                if (_repeatText.Text != rep) _repeatText.Text = rep;
                _repeatBadge.Visibility = Visibility.Visible;
            }
            else
            {
                _repeatBadge.Visibility = Visibility.Collapsed;
            }

            if (!string.IsNullOrWhiteSpace(detail) && !string.Equals(detail.Trim(), title.Trim(), StringComparison.Ordinal))
            {
                if (_detailText.Text != detail) _detailText.Text = detail;
                _detailText.Visibility = Visibility.Visible;
            }
            else
            {
                _detailText.Text = "";
                _detailText.Visibility = Visibility.Collapsed;
            }

            _copyPayload = string.IsNullOrWhiteSpace(detail) ? title : $"{title}\n{detail}";
            _copyBtn.Visibility = isErrorLevel ? Visibility.Visible : Visibility.Collapsed;

            string formattedTime = time.ToString("HH:mm:ss");
            if (_timeText.Text != formattedTime) _timeText.Text = formattedTime;
        }
    }

    private readonly Dictionary<string, ActiveTaskRow> _activeTaskRows = new();
    private readonly Dictionary<object, HistoryFeedRow> _historyRows = new();
    private TextBlock? _emptyActiveText;
    private TextBlock? _emptyHistoryText;

    private void RenderUnifiedFeed()
    {
        RenderActiveTasks();
        RenderHistoryFeed();
    }

    private void RenderActiveTasks()
    {
        var active = _latestTasks
            .Where(t => t.IsActive)
            .OrderByDescending(t => _taskTimestamps.TryGetValue(t.Id, out var ts) ? ts : DateTime.Now)
            .ToList();

        var keepIds = active.Select(t => t.Id).ToHashSet();
        foreach (var staleId in _activeTaskRows.Keys.Where(id => !keepIds.Contains(id)).ToArray())
        {
            var row = _activeTaskRows[staleId];
            row.StopAnimations();
            ActiveTasksPanel.Children.Remove(row.Container);
            _activeTaskRows.Remove(staleId);
        }

        ActiveTasksCountText.Text = active.Count == 0 ? "空闲" : $"正在执行 {active.Count} 项后台任务";

        if (active.Count == 0)
        {
            _emptyActiveText ??= new TextBlock
            {
                Text = "当前没有正在执行的后台任务。",
                Style = (Style)FindResource("MutedText"),
                FontSize = 13,
                Margin = new Thickness(6, 7, 6, 5)
            };
            if (_emptyActiveText.Parent == null) ActiveTasksPanel.Children.Add(_emptyActiveText);
            return;
        }

        if (_emptyActiveText?.Parent != null) ActiveTasksPanel.Children.Remove(_emptyActiveText);

        for (int i = 0; i < active.Count; i++)
        {
            var task = active[i];
            if (!_activeTaskRows.TryGetValue(task.Id, out var row))
            {
                row = new ActiveTaskRow(task, CancelTaskAsync);
                _activeTaskRows[task.Id] = row;
            }
            row.Update(task, _cancellingTasks.Contains(task.Id), _taskFeedOpen);

            if (i >= ActiveTasksPanel.Children.Count || !ReferenceEquals(ActiveTasksPanel.Children[i], row.Container))
            {
                ActiveTasksPanel.Children.Remove(row.Container);
                ActiveTasksPanel.Children.Insert(Math.Min(i, ActiveTasksPanel.Children.Count), row.Container);
            }
        }
    }

    private sealed record HistoryEntryDescriptor(
        object Key,
        DateTime Time,
        bool IsTask,
        bool IsErrorLevel,
        string BadgeText,
        string BgKey,
        string FgKey,
        string Title,
        string Detail,
        int RepeatCount,
        TaskItem? Task,
        FeedMessage? Message);

    private void RenderHistoryFeed()
    {
        var allEntries = new List<HistoryEntryDescriptor>();

        foreach (var t in _latestTasks)
        {
            if (t.IsActive || _dismissedTaskIds.Contains(t.Id)) continue;
            DateTime ts = _taskTimestamps.TryGetValue(t.Id, out var recorded)
                ? recorded
                : (t.Updated ?? t.Created)?.LocalDateTime ?? DateTime.Now;
            var (badge, bg, fg, isErr, detail) = t.State switch
            {
                "SUCCEEDED" => ("已完成", "Msl.SuccessBg", "Msl.SuccessFg", false,
                    string.IsNullOrWhiteSpace(t.Stage) ? "后台任务执行完成" : t.Stage),
                "FAILED" => ("失败", "Msl.ErrorBg", "Msl.ErrorFg", true,
                    !string.IsNullOrWhiteSpace(t.Error) ? t.Error : (!string.IsNullOrWhiteSpace(t.Stage) ? t.Stage : "后台任务执行失败")),
                _ => ("已取消", "Msl.NeutralBadgeBg", "Msl.NeutralBadgeFg", false,
                    string.IsNullOrWhiteSpace(t.Stage) ? "任务已取消" : t.Stage)
            };
            string title = string.IsNullOrWhiteSpace(t.Title) ? "后台任务" : t.Title;
            allEntries.Add(new HistoryEntryDescriptor(t.Id, ts, true, isErr, badge, bg, fg, title, detail, 1, t, null));
        }

        foreach (var m in _messages)
        {
            var (badge, bg, fg) = m.IsError
                ? ("异常", "Msl.ErrorBg", "Msl.ErrorFg")
                : ("提示", "Msl.SelectedBg", "Msl.SelectedFg");
            allEntries.Add(new HistoryEntryDescriptor(m, m.OccurredAt, false, m.IsError, badge, bg, fg, m.Title, m.Detail, m.RepeatCount, null, m));
        }

        int cntAll = allEntries.Count;
        int cntTasks = allEntries.Count(e => e.IsTask);
        int cntErrors = allEntries.Count(e => e.IsErrorLevel);
        UpdateFilterButtonsVisualState(cntAll, cntTasks, cntErrors);
        ClearMessagesBtn.IsEnabled = cntAll > 0;

        var filtered = allEntries
            .Where(e => _historyFilter switch
            {
                "tasks" => e.IsTask,
                "errors" => e.IsErrorLevel,
                _ => true
            })
            .OrderByDescending(e => e.Time)
            .ToList();

        var keepKeys = filtered.Select(e => e.Key).ToHashSet();
        foreach (var staleKey in _historyRows.Keys.Where(k => !keepKeys.Contains(k)).ToArray())
        {
            HistoryListPanel.Children.Remove(_historyRows[staleKey].Container);
            _historyRows.Remove(staleKey);
        }

        if (filtered.Count == 0)
        {
            _emptyHistoryText ??= new TextBlock
            {
                Style = (Style)FindResource("MutedText"),
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(8, 22, 8, 22)
            };
            _emptyHistoryText.Text = _historyFilter switch
            {
                "errors" => "暂无异常或警告记录。",
                "tasks" => "暂无已结束的后台任务记录。",
                _ => "暂无历史任务或系统消息。"
            };
            if (_emptyHistoryText.Parent == null) HistoryListPanel.Children.Add(_emptyHistoryText);
            return;
        }

        if (_emptyHistoryText?.Parent != null) HistoryListPanel.Children.Remove(_emptyHistoryText);

        var ghostStyle = (Style)FindResource("GhostButton");
        for (int i = 0; i < filtered.Count; i++)
        {
            var entry = filtered[i];
            if (!_historyRows.TryGetValue(entry.Key, out var row))
            {
                var taskRef = entry.Task;
                var msgRef = entry.Message;
                row = new HistoryFeedRow(ghostStyle, () =>
                {
                    if (taskRef != null) _dismissedTaskIds.Add(taskRef.Id);
                    else if (msgRef != null) _messages.Remove(msgRef);
                    UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));
                    RenderHistoryFeed();
                });
                _historyRows[entry.Key] = row;
            }

            row.Update(
                entry.BadgeText,
                entry.BgKey,
                entry.FgKey,
                entry.Title,
                entry.Detail,
                entry.RepeatCount,
                entry.IsErrorLevel,
                entry.Time);

            if (i >= HistoryListPanel.Children.Count || !ReferenceEquals(HistoryListPanel.Children[i], row.Container))
            {
                HistoryListPanel.Children.Remove(row.Container);
                HistoryListPanel.Children.Insert(Math.Min(i, HistoryListPanel.Children.Count), row.Container);
            }
        }
    }

    private void UpdateFilterButtonsVisualState(int cntAll, int cntTasks, int cntErrors)
    {
        FilterAllBtn.Content = $"全部 {cntAll}";
        FilterTasksBtn.Content = $"任务记录 {cntTasks}";
        FilterErrorsBtn.Content = $"异常与警告 {cntErrors}";

        void StylePill(Button btn, string key)
        {
            bool active = string.Equals(_historyFilter, key, StringComparison.Ordinal);
            btn.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            if (active)
            {
                btn.SetResourceReference(Control.BackgroundProperty, "Msl.CardBg");
                btn.SetResourceReference(Control.BorderBrushProperty, "Msl.BorderSubtle");
                btn.SetResourceReference(Control.ForegroundProperty, "Msl.LinkFg");
            }
            else
            {
                btn.Background = System.Windows.Media.Brushes.Transparent;
                btn.BorderBrush = System.Windows.Media.Brushes.Transparent;
                btn.SetResourceReference(Control.ForegroundProperty, "Msl.TextSecondary");
            }
        }

        StylePill(FilterAllBtn, "all");
        StylePill(FilterTasksBtn, "tasks");
        StylePill(FilterErrorsBtn, "errors");
    }

    private void HistoryFilter_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string key })
        {
            SelectTaskHistoryFilter(key);
        }
    }

    public void SelectTaskHistoryFilter(string filter)
    {
        _historyFilter = filter is "tasks" or "errors" ? filter : "all";
        RenderHistoryFeed();
    }

    private void ShowCornerToast(bool isError, string title, string? detail, string targetFilter, int durationMs)
    {
        while (CornerToastPanel.Children.Count >= 3)
        {
            if (CornerToastPanel.Children[0] is FrameworkElement oldest && oldest.Tag is Action stopOldest)
            {
                stopOldest();
            }
            else
            {
                CornerToastPanel.Children.RemoveAt(0);
            }
        }

        CornerToastPanel.Visibility = Visibility.Visible;

        var rootGrid = new Grid();
        var accentStripe = new Border
        {
            Width = 3,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        accentStripe.SetResourceReference(Border.BackgroundProperty, isError ? "Msl.ErrorFg" : "Msl.SuccessFg");
        rootGrid.Children.Add(accentStripe);

        var contentGrid = new Grid { Margin = new Thickness(12, 9, 10, 11) };
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconPath = new System.Windows.Shapes.Path
        {
            Width = 16,
            Height = 16,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.9,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 1, 9, 0),
            Data = Geometry.Parse(isError
                ? "M12,3 A9,9 0 1,0 12.01,3 Z M12,8 V12.8 M12,16 H12.02"
                : "M12,3 A9,9 0 1,0 12.01,3 Z M8.3,12.3 L10.8,14.8 L15.8,9.5")
        };
        iconPath.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, isError ? "Msl.ErrorFg" : "Msl.SuccessFg");
        Grid.SetColumn(iconPath, 0);
        contentGrid.Children.Add(iconPath);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "Msl.TextPrimary");
        textStack.Children.Add(titleBlock);

        if (!string.IsNullOrWhiteSpace(detail) && !string.Equals(detail.Trim(), title.Trim(), StringComparison.Ordinal))
        {
            var detailBlock = new TextBlock
            {
                Text = detail,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 36,
                Margin = new Thickness(0, 2, 0, 0)
            };
            detailBlock.SetResourceReference(TextBlock.ForegroundProperty, "Msl.TextSecondary");
            textStack.Children.Add(detailBlock);
        }
        Grid.SetColumn(textStack, 1);
        contentGrid.Children.Add(textStack);

        var ghostStyle = (Style)FindResource("GhostButton");
        var btnStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(6, -1, 0, 0)
        };

        var viewBtn = new Button
        {
            Style = ghostStyle,
            Content = "查看",
            Height = 24,
            MinHeight = 24,
            Padding = new Thickness(7, 0, 7, 0),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold
        };
        viewBtn.SetResourceReference(Control.ForegroundProperty, "Msl.LinkFg");

        var closeBtn = new Button
        {
            Style = ghostStyle,
            Content = "×",
            Width = 22,
            Height = 24,
            MinHeight = 24,
            Padding = new Thickness(0),
            FontSize = 13,
            Margin = new Thickness(2, 0, 0, 0),
            ToolTip = "关闭提示"
        };
        btnStack.Children.Add(viewBtn);
        btnStack.Children.Add(closeBtn);
        Grid.SetColumn(btnStack, 2);
        contentGrid.Children.Add(btnStack);
        rootGrid.Children.Add(contentGrid);

        var timerScale = new ScaleTransform(1.0, 1.0);
        var timerBar = new Border
        {
            Height = 2,
            VerticalAlignment = VerticalAlignment.Bottom,
            Opacity = 0.45,
            RenderTransformOrigin = new System.Windows.Point(0, 0.5),
            RenderTransform = timerScale
        };
        timerBar.SetResourceReference(Border.BackgroundProperty, isError ? "Msl.ErrorFg" : "Msl.SuccessFg");
        rootGrid.Children.Add(timerBar);

        var trans = new TranslateTransform(0, 0);
        var toastCard = new Border
        {
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 6, 0, 0),
            ClipToBounds = true,
            RenderTransform = trans,
            Child = rootGrid
        };
        toastCard.SetResourceReference(Border.BackgroundProperty, "Msl.ToastBg");
        toastCard.SetResourceReference(Border.BorderBrushProperty, isError ? "Msl.ErrorBorder" : "Msl.BorderSubtle");
        toastCard.SetResourceReference(Border.EffectProperty, "Msl.CardShadowEffect");

        bool dismissed = false;
        double remainingMs = Math.Max(800, durationMs);
        DateTime lastTickUtc = DateTime.UtcNow;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };

        void RemoveImmediate()
        {
            if (dismissed) return;
            dismissed = true;
            timer.Stop();
            CornerToastPanel.Children.Remove(toastCard);
            if (CornerToastPanel.Children.Count == 0)
            {
                CornerToastPanel.Visibility = Visibility.Collapsed;
            }
        }

        void DismissAnimated()
        {
            if (dismissed) return;
            if (!UiMotion.AnimationsEnabled || !toastCard.IsLoaded)
            {
                RemoveImmediate();
                return;
            }
            dismissed = true;
            timer.Stop();
            var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fadeOut = new DoubleAnimation(toastCard.Opacity, 0, TimeSpan.FromMilliseconds(150)) { EasingFunction = easeIn };
            fadeOut.Completed += (_, _) =>
            {
                CornerToastPanel.Children.Remove(toastCard);
                if (CornerToastPanel.Children.Count == 0)
                {
                    CornerToastPanel.Visibility = Visibility.Collapsed;
                }
            };
            toastCard.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            trans.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(trans.X, 14, TimeSpan.FromMilliseconds(150)) { EasingFunction = easeIn });
        }

        toastCard.Tag = (Action)RemoveImmediate;
        closeBtn.Click += (_, _) => DismissAnimated();
        viewBtn.Click += (_, _) =>
        {
            RemoveImmediate();
            SelectTaskHistoryFilter(targetFilter);
            OpenTaskFeedOverlay();
        };

        timer.Tick += (_, _) =>
        {
            if (dismissed)
            {
                timer.Stop();
                return;
            }
            var now = DateTime.UtcNow;
            if (!toastCard.IsMouseOver)
            {
                remainingMs -= (now - lastTickUtc).TotalMilliseconds;
                timerScale.ScaleX = Math.Clamp(remainingMs / durationMs, 0.0, 1.0);
                if (remainingMs <= 0)
                {
                    DismissAnimated();
                    return;
                }
            }
            lastTickUtc = now;
        };

        CornerToastPanel.Children.Add(toastCard);

        if (UiMotion.AnimationsEnabled)
        {
            toastCard.Opacity = 0;
            trans.X = 16;
            trans.Y = 4;
            var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
            toastCard.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(190)) { EasingFunction = easeOut });
            trans.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = easeOut });
            trans.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(4, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = easeOut });
        }

        timer.Start();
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
        _unreadNormalCount = 0;
        _unreadErrorCount = 0;
        UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));
        RenderUnifiedFeed();

        TopNavPanel.IsHitTestVisible = false;
        ContentHost.IsHitTestVisible = false;
        TaskFeedOverlay.Visibility = Visibility.Visible;

        _taskFeedEnterTransition?.Cancel();
        _taskFeedEnterTransition = null;

        if (!UiMotion.AnimationsEnabled)
        {
            TopNavPanel.Opacity = 0;
            TopNavTranslate.X = 28;
            LeftSidebar.Visibility = Visibility.Collapsed;
            TaskOverlayTrans.X = 0;
            TaskOverlayTrans.Y = 0;
            TaskFeedOverlay.Opacity = 1;
            UiMotion.ResetModules([TaskFeedHeaderModule, ActiveTasksCard, HistoryTasksCard]);
            return;
        }

        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };

        TopNavPanel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(TopNavPanel.Opacity, 0, TimeSpan.FromMilliseconds(150)) { EasingFunction = easeIn });
        TopNavTranslate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(TopNavTranslate.X, 28, TimeSpan.FromMilliseconds(160)) { EasingFunction = easeIn });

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
        TaskOverlayTrans.X = 0;
        TaskOverlayTrans.Y = 0;

        TaskFeedOverlay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(TaskFeedOverlay.Opacity, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = easeOut });
        TaskFeedOverlay.UpdateLayout();
        _taskFeedEnterTransition = UiMotion.PlayEnterModules(
            [TaskFeedHeaderModule, ActiveTasksCard, HistoryTasksCard],
            TaskFeedBodyGrid,
            rowStaggerMs: 25.0);
    }

    private void CloseTaskFeedOverlay(bool animateRestore = true)
    {
        if (!_taskFeedOpen) return;
        _taskFeedOpen = false;
        foreach (var row in _activeTaskRows.Values) row.StopAnimations();
        ContentHost.IsHitTestVisible = true;
        TopNavPanel.IsHitTestVisible = true;
        UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));

        double targetSidebarWidth = _activePrimary == "instances" ? 320 : _activePrimary == "settings" ? 144 : 168;
        _sidebarWidth = targetSidebarWidth;

        _taskFeedEnterTransition?.Cancel();
        _taskFeedEnterTransition = null;
        UiMotion.ResetModules([TaskFeedHeaderModule, ActiveTasksCard, HistoryTasksCard]);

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
        double curY = TaskOverlayTrans.Y;
        TaskFeedOverlay.BeginAnimation(UIElement.OpacityProperty, null);
        TaskOverlayTrans.BeginAnimation(TranslateTransform.XProperty, null);
        TaskOverlayTrans.BeginAnimation(TranslateTransform.YProperty, null);
        TaskFeedOverlay.Opacity = curOpacity;
        TaskOverlayTrans.X = 0;
        TaskOverlayTrans.Y = curY;

        var hideOverlay = new DoubleAnimation(curOpacity, 0, TimeSpan.FromMilliseconds(145)) { EasingFunction = easeIn };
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
        TaskOverlayTrans.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(curY, -8, TimeSpan.FromMilliseconds(145)) { EasingFunction = easeIn });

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
        foreach (var t in _latestTasks.Where(t => !t.IsActive))
        {
            _dismissedTaskIds.Add(t.Id);
        }
        _unreadNormalCount = 0;
        _unreadErrorCount = 0;
        UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));
        RenderUnifiedFeed();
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

    private void RecordFeedMessage(string title, string detail, bool isError)
    {
        if (_messages.Count > 0)
        {
            var last = _messages[^1];
            if (last.IsError == isError
                && string.Equals(last.Title, title, StringComparison.Ordinal)
                && string.Equals(last.Detail, detail, StringComparison.Ordinal))
            {
                last.RepeatCount++;
                last.OccurredAt = DateTime.Now;
                return;
            }
        }

        _messages.Add(new FeedMessage
        {
            Id = ++_messageSeq,
            OccurredAt = DateTime.Now,
            Title = title,
            Detail = detail,
            IsError = isError
        });
        if (_messages.Count > 120) _messages.RemoveRange(0, _messages.Count - 120);
    }

    private void NotifyImportantInfo(string title, string detail)
    {
        SetDaemonStatus($"{title} · {detail}");
        RecordFeedMessage(title, detail, isError: false);
        if (!_taskFeedOpen) _unreadNormalCount++;
        UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));
        RenderUnifiedFeed();
        FlashTaskTrigger(markUnread: false);
        if (!_taskFeedOpen)
        {
            ShowCornerToast(isError: false, title: title, detail: detail, targetFilter: "all", durationMs: 3800);
        }
    }

    public void NotifyStatus(string message, bool isError)
    {
        SetDaemonStatus(message);
        RecordFeedMessage(message, "", isError);
        if (!_taskFeedOpen)
        {
            if (isError) _unreadErrorCount++;
            else _unreadNormalCount++;
        }
        UpdateTaskTriggerVisuals(_latestTasks.Count(t => t.IsActive));
        RenderUnifiedFeed();

        if (isError)
        {
            FlashTaskTrigger(markUnread: false);
            if (!_taskFeedOpen)
            {
                string toastTitle = "操作异常";
                string toastDetail = message;
                int colon = message.IndexOf('：');
                if (colon > 0 && colon <= 18 && colon < message.Length - 1)
                {
                    toastTitle = message[..colon].Trim();
                    toastDetail = message[(colon + 1)..].Trim();
                }
                ShowCornerToast(isError: true, title: toastTitle, detail: toastDetail, targetFilter: "errors", durationMs: 5000);
            }
        }
    }

    public void RestoreFromTray()
    {
        ShowInTaskbar = true;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        _minimizedPollSkip = 0;
        _ = PollTickAsync();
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
    public Panel TaskListPanelView => TaskFeedBodyGrid;
    public StackPanel ActiveTasksPanelView => ActiveTasksPanel;
    public StackPanel HistoryListPanelView => HistoryListPanel;
    public StackPanel CornerToastPanelView => CornerToastPanel;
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
        foreach (var child in CornerToastPanel.Children.OfType<FrameworkElement>().ToArray())
        {
            if (child.Tag is Action stopToast) stopToast();
        }
        foreach (var row in _activeTaskRows.Values) row.StopAnimations();
        CleanupTray();
        base.OnClosed(e);
    }
}
