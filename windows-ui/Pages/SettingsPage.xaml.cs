using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Msl.Desktop.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Services;

using WinForms = System.Windows.Forms;

namespace Msl.Desktop.Pages;

public partial class SettingsPage : UserControl
{
    private readonly IRpcClient _rpc;
    private readonly Action<ThemeModePreference, AccentSchemeId> _onAppearanceChanged;
    private readonly Action<string, bool> _notify;
    private readonly Action _onSafeExit;
    private readonly Action<string> _onRequestChangeDataDir;
    private readonly UpdateService? _updateService;
    private readonly Action<bool, bool, string>? _onUpdatePrefsChanged;
    private readonly Action? _onInstallUpdate;

    private ThemeModePreference _mode;
    private AccentSchemeId _scheme;
    private string _updateChannel = "stable";
    private bool _initializing = true;
    private string _activeSection = "personalization";
    private string _requestedSection = "personalization";
    private bool _isExitingSection;
    private UiMotion.TransitionHandle? _sectionTransition;
    private readonly Dictionary<AccentSchemeId, RadioButton> _paletteButtons = new();

    public SettingsPage(
        IRpcClient rpc,
        UiSettings initial,
        Action<ThemeModePreference, AccentSchemeId> onAppearanceChanged,
        Action<string, bool> notify,
        Action onSafeExit,
        Action<string> onRequestChangeDataDir,
        UpdateService? updateService = null,
        Action<bool, bool, string>? onUpdatePrefsChanged = null,
        Action? onInstallUpdate = null)
    {
        InitializeComponent();
        _rpc = rpc;
        _onAppearanceChanged = onAppearanceChanged;
        _notify = notify;
        _onSafeExit = onSafeExit;
        _onRequestChangeDataDir = onRequestChangeDataDir;
        _updateService = updateService;
        _onUpdatePrefsChanged = onUpdatePrefsChanged;
        _onInstallUpdate = onInstallUpdate;

        _mode = initial.ThemeMode;
        _scheme = initial.AccentScheme;
        _updateChannel = string.IsNullOrWhiteSpace(initial.UpdateChannel) ? "stable" : initial.UpdateChannel;
        DataDirBox.Text = _rpc.DataDirectory;

        switch (_mode)
        {
            case ThemeModePreference.Light: ModeLight.IsChecked = true; break;
            case ThemeModePreference.Dark: ModeDark.IsChecked = true; break;
            default: ModeSystem.IsChecked = true; break;
        }

        AutoCheckBox.IsChecked = initial.AutoCheckUpdates;
        AutoDownloadBox.IsChecked = initial.AutoDownloadUpdates;
        if (_updateChannel.Equals("beta", StringComparison.OrdinalIgnoreCase)) ChannelBeta.IsChecked = true;
        else ChannelStable.IsChecked = true;

        if (_updateService != null)
        {
            _updateService.StateChanged += OnUpdateStateChanged;
            ApplyUpdateSnapshot(_updateService.GetSnapshot());
        }

        BuildPaletteCards();
        BuildSemanticBadges();
        _initializing = false;
        RefreshRuntimesAsync();
    }

    public FrameworkElement AnimationViewport => Scroller;

    public IReadOnlyList<FrameworkElement> GetAnimationModules()
    {
        var list = new List<FrameworkElement> { HeaderGroup };
        if (PersonalizationPanel.Visibility == Visibility.Visible)
        {
            foreach (var child in PersonalizationPanel.Children.OfType<FrameworkElement>()) list.Add(child);
        }
        else if (RuntimePanel.Visibility == Visibility.Visible)
        {
            foreach (var child in RuntimePanel.Children.OfType<FrameworkElement>()) list.Add(child);
        }
        else if (UpdatesPanel.Visibility == Visibility.Visible)
        {
            foreach (var child in UpdatesPanel.Children.OfType<FrameworkElement>()) list.Add(child);
        }
        else if (AboutPanel.Visibility == Visibility.Visible)
        {
            list.Add(AboutPanel);
        }
        return list;
    }

    public string DisplayedSection => _activeSection;
    public string RequestedSection => _requestedSection;

    public void SwitchSection(string key, bool animateTransition = true)
    {
        void ApplySection(string targetKey)
        {
            _activeSection = targetKey;
            PersonalizationPanel.Visibility = targetKey == "personalization" ? Visibility.Visible : Visibility.Collapsed;
            RuntimePanel.Visibility = targetKey == "runtime" ? Visibility.Visible : Visibility.Collapsed;
            UpdatesPanel.Visibility = targetKey == "updates" ? Visibility.Visible : Visibility.Collapsed;
            AboutPanel.Visibility = targetKey == "about" ? Visibility.Visible : Visibility.Collapsed;

            SectionHeading.Text = targetKey switch
            {
                "runtime" => "运行环境",
                "updates" => "软件更新",
                "about" => "安全退出",
                _ => "外观设置"
            };

            if (targetKey == "runtime") RefreshRuntimesAsync();
        }

        if (!animateTransition)
        {
            _requestedSection = key;
            _isExitingSection = false;
            _sectionTransition?.Cancel();
            _sectionTransition = null;
            ApplySection(key);
            UiMotion.ResetModules(GetAnimationModules());
            return;
        }

        if (!_isExitingSection && _activeSection == key && _requestedSection == key) return;
        if (_isExitingSection && _requestedSection == key) return;

        _requestedSection = key;

        // Quick click-back to the section still currently on screen mid-exit: resume smoothly without losing sync.
        if (_isExitingSection && _activeSection == key)
        {
            _isExitingSection = false;
            _sectionTransition?.FreezeForContinuation();
            _sectionTransition = UiMotion.PlayResumeModules(PageRoot, GetAnimationModules());
            return;
        }

        if (_isExitingSection) return;

        _sectionTransition?.FreezeForContinuation();
        _sectionTransition = null;
        _isExitingSection = true;

        var outgoing = GetAnimationModules();
        UiMotion.TransitionHandle? exitHandle = null;
        exitHandle = UiMotion.PlayExitModules(PageRoot, outgoing, Scroller, () =>
        {
            _isExitingSection = false;
            ApplySection(_requestedSection);
            exitHandle?.ResetAfterSwap();
            Scroller.ScrollToVerticalOffset(0);
            PageRoot.UpdateLayout();
            _sectionTransition = UiMotion.PlayEnterModules(GetAnimationModules(), Scroller, rowStaggerMs: 16.0);
        }, restoreOnComplete: false);
        _sectionTransition = exitHandle;
    }

    private void BuildPaletteCards()
    {
        PaletteWrap.Children.Clear();
        _paletteButtons.Clear();

        foreach (var palette in ThemeManager.Palettes)
        {
            var rb = new RadioButton
            {
                GroupName = "AccentPalette",
                Width = 232,
                Margin = new Thickness(0, 0, 10, 10),
                Style = (Style)FindResource("FieldChoice"),
                IsChecked = palette.Id == _scheme
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var swatches = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            swatches.Children.Add(new Border
            {
                Width = 14,
                Height = 14,
                CornerRadius = new CornerRadius(7),
                Background = new SolidColorBrush(palette.Brand),
                Margin = new Thickness(0, 0, 3, 0)
            });
            swatches.Children.Add(new Border
            {
                Width = 10,
                Height = 14,
                CornerRadius = new CornerRadius(3),
                Background = new SolidColorBrush(palette.Action)
            });
            row.Children.Add(swatches);

            var txt = new StackPanel();
            txt.Children.Add(new TextBlock { Text = palette.Name, FontWeight = FontWeights.Bold });
            rb.ToolTip = palette.Description;
            row.Children.Add(txt);

            rb.Content = row;
            rb.Checked += (_, _) =>
            {
                if (_initializing) return;
                _scheme = palette.Id;
                _onAppearanceChanged(_mode, _scheme);
            };
            _paletteButtons[palette.Id] = rb;
            PaletteWrap.Children.Add(rb);
        }
    }

    private void BuildSemanticBadges()
    {
        SemanticPreviewRow.Children.Clear();
        var s = StatusBadgeHelper.CreateBadge("运行中 / 成功", "\uE73E", "Msl.SuccessBg", "Msl.SuccessFg");
        var w = StatusBadgeHelper.CreateBadge("需确认 / 提示", "\uE7BA", "Msl.WarningBg", "Msl.WarningFg");
        w.Margin = new Thickness(8, 0, 8, 0);
        var e = StatusBadgeHelper.CreateBadge("失败 / 终止", "\uEA39", "Msl.ErrorBg", "Msl.ErrorFg");
        SemanticPreviewRow.Children.Add(s);
        SemanticPreviewRow.Children.Add(w);
        SemanticPreviewRow.Children.Add(e);
    }

    public void SyncAppearanceSelection(ThemeModePreference mode, AccentSchemeId scheme)
    {
        _initializing = true;
        _mode = mode;
        _scheme = scheme;
        switch (mode)
        {
            case ThemeModePreference.Light: ModeLight.IsChecked = true; break;
            case ThemeModePreference.Dark: ModeDark.IsChecked = true; break;
            default: ModeSystem.IsChecked = true; break;
        }
        if (_paletteButtons.TryGetValue(scheme, out var rb)) rb.IsChecked = true;
        _initializing = false;
    }

    private void ThemeMode_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        if (sender == ModeSystem) _mode = ThemeModePreference.System;
        else if (sender == ModeLight) _mode = ThemeModePreference.Light;
        else if (sender == ModeDark) _mode = ThemeModePreference.Dark;
        _onAppearanceChanged(_mode, _scheme);
    }

    private void ChangeDataDir_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new WinForms.FolderBrowserDialog
        {
            Description = "选择新的 MSL 数据存放目录（用于保存实例、世界存档与缓存）",
            SelectedPath = _rpc.DataDirectory
        };
        if (dlg.ShowDialog() != WinForms.DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedPath)) return;
        _onRequestChangeDataDir(dlg.SelectedPath);
    }

    private void OpenDataDir_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", _rpc.DataDirectory) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _notify("无法打开目录：" + ex.Message, true);
        }
    }

    private void RefreshRuntimes_Click(object sender, RoutedEventArgs e) => RefreshRuntimesAsync();

    internal Task CheckFromMenuAsync() => CheckUpdateBtn.IsEnabled && _updateService != null
        ? _updateService.CheckForUpdatesAsync(manual: true) : Task.CompletedTask;

    public async void RefreshRuntimesAsync() => await ScanRuntimesAsync();

    internal async Task ScanRuntimesAsync()
    {
        RuntimesListPanel.Children.Clear();
        RuntimesListPanel.Children.Add(new TextBlock { Text = "正在扫描本地运行时缓存…", Style = (Style)FindResource("MutedText") });
        try
        {
            var res = await _rpc.CallAsync(["runtimes"]);
            RuntimesListPanel.Children.Clear();
            if (res is not JsonArray arr || arr.Count == 0)
            {
                RuntimesListPanel.Children.Add(new TextBlock
                {
                    Text = "当前尚未下载独立 Temurin 运行时（创建第一个服务器时会自动下载）。",
                    Style = (Style)FindResource("MutedText")
                });
                return;
            }
            foreach (var n in arr)
            {
                if (n == null) continue;
                var row = new StackPanel { Orientation = Orientation.Horizontal, MinHeight = (double)FindResource("ListCompactHeight"), Margin = new Thickness(10,0,10,0) };
                row.Children.Add(StatusBadgeHelper.CreateBadge($"Java {n["major"]}", "\uE73E", "Msl.SuccessBg", "Msl.SuccessFg"));
                row.Children.Add(new TextBlock
                {
                    FontSize = 13,
                    Text = $"  {n["platform"]}/{n["arch"]}  ·  {n["executable"]}",
                    VerticalAlignment = VerticalAlignment.Center
                });
                RuntimesListPanel.Children.Add(row);
            }
        }
        catch (Exception ex)
        {
            RuntimesListPanel.Children.Clear();
            RuntimesListPanel.Children.Add(new TextBlock { Text = "读取运行时失败：" + ex.Message, Style = (Style)FindResource("MutedText") });
        }
    }

    private void SafeExit_Click(object sender, RoutedEventArgs e) => _onSafeExit();

    private void OnUpdateStateChanged(UpdateSnapshot snap)
    {
        Dispatcher.BeginInvoke(() => ApplyUpdateSnapshot(snap));
    }

    private void ApplyUpdateSnapshot(UpdateSnapshot snap)
    {
        UpdateCurrentText.Text = $"{snap.CurrentVersion}（Build #{snap.CurrentBuildNumber} · {snap.Channel}）";
        string dotKey = snap.Status switch
        {
            UpdateStatus.UpToDate or UpdateStatus.ReadyToInstall => "Msl.StatusRunningDot",
            UpdateStatus.Checking or UpdateStatus.UpdateAvailable or UpdateStatus.Downloading or UpdateStatus.Verifying or UpdateStatus.WaitingForServerStop or UpdateStatus.Installing => "Msl.StatusBusyDot",
            _ => "Msl.StatusStoppedDot"
        };
        UpdateStateDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, dotKey);
        string sizeLabel = snap.TotalBytes > 0 ? $" · 安装包 {snap.TotalBytes / (1024.0 * 1024.0):F2} MiB" : "";
        string statusLine = snap.Status switch
        {
            UpdateStatus.Checking => "正在检查 GitHub Releases 更新…",
            UpdateStatus.UpToDate => "当前已是最新版本。",
            UpdateStatus.UpdateAvailable => $"发现新版本：{snap.AvailableVersion}（Build #{snap.AvailableBuildNumber}{sizeLabel}）",
            UpdateStatus.Downloading => $"正在后台下载 {snap.AvailableVersion}…",
            UpdateStatus.Paused => $"已暂停下载 {snap.AvailableVersion}",
            UpdateStatus.Verifying => "正在验证 Ed25519 数字签名与 SHA-256 摘要…",
            UpdateStatus.ReadyToInstall => $"新版本 {snap.AvailableVersion} 已准备就绪并通过安全验证（Build #{snap.AvailableBuildNumber}{sizeLabel}）。",
            UpdateStatus.WaitingForServerStop => "正在等待 Minecraft 服务器安全停止…",
            UpdateStatus.Installing => "正在启动独立更新器…",
            UpdateStatus.Failed => $"更新失败：{snap.ErrorMessage ?? snap.StatusMessage}",
            _ => snap.StatusMessage ?? "就绪"
        };
        UpdateStatusText.Text = statusLine;

        if (!string.IsNullOrWhiteSpace(snap.LastCheckUtc) && DateTimeOffset.TryParse(snap.LastCheckUtc, out var dt))
            UpdateLastCheckText.Text = $"上次检查：{dt.ToLocalTime():yyyy-MM-dd HH:mm:ss}";
        else
            UpdateLastCheckText.Text = "上次检查：尚未检查";

        CheckUpdateBtn.IsEnabled = snap.Status is not (UpdateStatus.Checking or UpdateStatus.Downloading or UpdateStatus.Verifying or UpdateStatus.Installing);

        bool showProgress = snap.Status is UpdateStatus.Downloading or UpdateStatus.Paused or UpdateStatus.Verifying;
        UpdateProgressBox.Visibility = showProgress ? Visibility.Visible : Visibility.Collapsed;
        if (showProgress)
        {
            UpdateProgressBar.Value = snap.ProgressPercent;
            double mbDone = snap.BytesReceived / (1024.0 * 1024.0);
            double mbTotal = snap.TotalBytes / (1024.0 * 1024.0);
            double speedMb = snap.BytesPerSecond / (1024.0 * 1024.0);
            string etaText = snap.EstimatedRemaining is { TotalSeconds: > 0 } eta
                ? $" · 预计剩余 {Math.Ceiling(eta.TotalSeconds):0} 秒"
                : "";
            UpdateProgressDetail.Text = $"{mbDone:F2} / {mbTotal:F2} MiB（{snap.ProgressPercent:F1}%） · {speedMb:F2} MiB/s{etaText}";
        }

        DownloadUpdateBtn.Visibility = snap.Status is UpdateStatus.UpdateAvailable or UpdateStatus.Paused
            ? Visibility.Visible : Visibility.Collapsed;
        DownloadUpdateBtn.Content = snap.Status == UpdateStatus.Paused ? "继续下载" : "下载更新";
        PauseUpdateBtn.Visibility = snap.Status == UpdateStatus.Downloading ? Visibility.Visible : Visibility.Collapsed;
        CancelUpdateBtn.Visibility = snap.Status is UpdateStatus.Downloading or UpdateStatus.Paused ? Visibility.Visible : Visibility.Collapsed;
        InstallUpdateBtn.Visibility = snap.Status == UpdateStatus.ReadyToInstall ? Visibility.Visible : Visibility.Collapsed;

        bool hasNotes = !string.IsNullOrWhiteSpace(snap.ReleaseNotes);
        ReleaseNotesCard.Visibility = hasNotes ? Visibility.Visible : Visibility.Collapsed;
        if (hasNotes) ReleaseNotesText.Text = snap.ReleaseNotes;
    }

    private void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_updateService == null) return;
        _ = _updateService.CheckForUpdatesAsync(manual: true);
    }

    private void DownloadOrResume_Click(object sender, RoutedEventArgs e)
    {
        if (_updateService == null) return;
        _ = _updateService.StartOrResumeDownloadAsync();
    }

    private void PauseDownload_Click(object sender, RoutedEventArgs e) => _updateService?.PauseDownload();
    private void CancelDownload_Click(object sender, RoutedEventArgs e) => _updateService?.CancelDownload();
    private void InstallUpdate_Click(object sender, RoutedEventArgs e) => _onInstallUpdate?.Invoke();

    private void UpdatePref_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _onUpdatePrefsChanged?.Invoke(AutoCheckBox.IsChecked == true, AutoDownloadBox.IsChecked == true, _updateChannel);
    }

    private void UpdateChannel_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _updateChannel = ChannelBeta.IsChecked == true ? "beta" : "stable";
        _onUpdatePrefsChanged?.Invoke(AutoCheckBox.IsChecked == true, AutoDownloadBox.IsChecked == true, _updateChannel);
        if (AutoCheckBox.IsChecked == true && _updateService != null)
        {
            _ = _updateService.CheckForUpdatesAsync(manual: false);
        }
    }
}
