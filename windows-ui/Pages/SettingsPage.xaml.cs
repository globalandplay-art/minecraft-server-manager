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
    private readonly Action<ThemeModePreference, AccentSchemeId, UiDesignStyle> _onAppearanceChanged;
    private readonly Action<string, bool> _notify;
    private readonly Action _onSafeExit;
    private readonly Action<string> _onRequestChangeDataDir;

    private ThemeModePreference _mode;
    private AccentSchemeId _scheme;
    private UiDesignStyle _designStyle;
    private bool _initializing = true;
    private string _activeSection = "personalization";
    private string _requestedSection = "personalization";
    private bool _isExitingSection;
    private UiMotion.TransitionHandle? _sectionTransition;
    private readonly Dictionary<AccentSchemeId, RadioButton> _paletteButtons = new();

    public SettingsPage(
        IRpcClient rpc,
        UiSettings initial,
        Action<ThemeModePreference, AccentSchemeId, UiDesignStyle> onAppearanceChanged,
        Action<string, bool> notify,
        Action onSafeExit,
        Action<string> onRequestChangeDataDir)
    {
        InitializeComponent();
        _rpc = rpc;
        _onAppearanceChanged = onAppearanceChanged;
        _notify = notify;
        _onSafeExit = onSafeExit;
        _onRequestChangeDataDir = onRequestChangeDataDir;

        _mode = initial.ThemeMode;
        _scheme = initial.AccentScheme;
        _designStyle = initial.DesignStyle;
        DataDirBox.Text = _rpc.DataDirectory;

        switch (_mode)
        {
            case ThemeModePreference.Light: ModeLight.IsChecked = true; break;
            case ThemeModePreference.Dark: ModeDark.IsChecked = true; break;
            default: ModeSystem.IsChecked = true; break;
        }
        StylePcl2Classic.IsChecked = _designStyle == UiDesignStyle.Pcl2Classic;
        StyleMslModern.IsChecked = _designStyle != UiDesignStyle.Pcl2Classic;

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
            AboutPanel.Visibility = targetKey == "about" ? Visibility.Visible : Visibility.Collapsed;

            (SectionHeading.Text, SectionSubtitle.Text) = targetKey switch
            {
                "runtime" => ("Java 与数据目录", "查看本机自动缓存的 Temurin 运行时与受保护的实例数据目录。"),
                "about" => ("关于与安全退出", "确认运行架构信息并安全停止所有服务端与后台守护进程。"),
                _ => ("个性化", "外观模式与四套八阶主题配色均在此配置，选择后立即生效并持久保存。")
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
                Style = (Style)FindResource("SideNavItemStyle"),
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
            txt.Children.Add(new TextBlock { Text = palette.Description, Style = (Style)FindResource("MutedText"), FontSize = 11 });
            row.Children.Add(txt);

            rb.Content = row;
            rb.Checked += (_, _) =>
            {
                if (_initializing) return;
                _scheme = palette.Id;
                _onAppearanceChanged(_mode, _scheme, _designStyle);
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

    public void SyncAppearanceSelection(ThemeModePreference mode, AccentSchemeId scheme, UiDesignStyle designStyle = UiDesignStyle.MslModern)
    {
        _initializing = true;
        _mode = mode;
        _scheme = scheme;
        _designStyle = designStyle;
        switch (mode)
        {
            case ThemeModePreference.Light: ModeLight.IsChecked = true; break;
            case ThemeModePreference.Dark: ModeDark.IsChecked = true; break;
            default: ModeSystem.IsChecked = true; break;
        }
        StylePcl2Classic.IsChecked = designStyle == UiDesignStyle.Pcl2Classic;
        StyleMslModern.IsChecked = designStyle != UiDesignStyle.Pcl2Classic;
        if (_paletteButtons.TryGetValue(scheme, out var rb)) rb.IsChecked = true;
        _initializing = false;
    }

    private void DesignStyle_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        _designStyle = sender == StylePcl2Classic ? UiDesignStyle.Pcl2Classic : UiDesignStyle.MslModern;
        _onAppearanceChanged(_mode, _scheme, _designStyle);
    }

    private void ThemeMode_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        if (sender == ModeSystem) _mode = ThemeModePreference.System;
        else if (sender == ModeLight) _mode = ThemeModePreference.Light;
        else if (sender == ModeDark) _mode = ThemeModePreference.Dark;
        _onAppearanceChanged(_mode, _scheme, _designStyle);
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

    public async void RefreshRuntimesAsync()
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
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
                row.Children.Add(StatusBadgeHelper.CreateBadge($"Java {n["major"]}", "\uE73E", "Msl.SuccessBg", "Msl.SuccessFg"));
                row.Children.Add(new TextBlock
                {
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
}
