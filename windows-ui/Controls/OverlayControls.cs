using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Msl.Desktop.Controls;

public static class StatusBadgeHelper
{
    public static (string Text, string Glyph, string BgKey, string FgKey) DescribeState(string state) => state switch
    {
        "RUNNING" => ("运行中", "\uE73E", "Msl.SuccessBg", "Msl.SuccessFg"),
        "STARTING" => ("启动中", "\uE946", "Msl.SelectedBg", "Msl.SelectedFg"),
        "STOPPING" => ("停止中", "\uE946", "Msl.WarningBg", "Msl.WarningFg"),
        "CRASHED" => ("异常退出", "\uEA39", "Msl.ErrorBg", "Msl.ErrorFg"),
        "DEGRADED" => ("需恢复", "\uE7BA", "Msl.WarningBg", "Msl.WarningFg"),
        "NOT_INSTALLED" => ("未安装", "\uE7BA", "Msl.WarningBg", "Msl.WarningFg"),
        _ => ("已停止", "\uE71A", "Msl.NeutralBadgeBg", "Msl.NeutralBadgeFg")
    };

    public static Border CreateBadge(string text, string? glyph, string bgKey, string fgKey)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        if (!string.IsNullOrEmpty(glyph))
        {
            sp.Children.Add(CreateVectorGlyph(glyph, fgKey));
        }
        var label = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        label.SetResourceReference(TextBlock.ForegroundProperty, fgKey);
        sp.Children.Add(label);

        var border = new Border
        {
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(8, 2, 8, 2),
            Child = sp
        };
        border.SetResourceReference(Border.BackgroundProperty, bgKey);
        return border;
    }

    private static FrameworkElement CreateVectorGlyph(string glyph, string fgKey)
    {
        if (glyph == "\uE73E")
        {
            // Running: solid circle
            var solidDot = new System.Windows.Shapes.Ellipse
            {
                Width = 7,
                Height = 7,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            solidDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, fgKey);
            return solidDot;
        }
        if (glyph == "\uE71A")
        {
            // Stopped: hollow circle
            var hollowDot = new System.Windows.Shapes.Ellipse
            {
                Width = 7,
                Height = 7,
                StrokeThickness = 1.5,
                Fill = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            hollowDot.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, fgKey);
            return hollowDot;
        }

        string pathData = glyph switch
        {
            "\uE946" => "M5,1 A4,4 0 1,1 4.99,1 M5,2.6 L5,5 L6.7,6", // Clock
            "\uEA39" => "M2,2 L8,8 M8,2 L2,8",                         // Cross / Error
            "\uE774" => "M1.2,4.6 A5.2,5.2 0 0,1 8.8,4.6 M2.8,6.6 A3,3 0 0,1 7.2,6.6 M5,8.4 L5,8.8", // Network/Signal
            _ => "M5,1.2 L9.2,8.8 L0.8,8.8 Z M5,4 L5,6.2"             // Warning triangle
        };
        var path = new System.Windows.Shapes.Path
        {
            Width = 10,
            Height = 10,
            Data = Geometry.Parse(pathData),
            StrokeThickness = 1.5,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 5, 0)
        };
        path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, fgKey);
        return path;
    }

    public static Border CreateCoreIcon(string provider, double boxSize = 28, double iconSize = 14)
    {
        var box = new Border
        {
            Width = boxSize,
            Height = boxSize,
            CornerRadius = new CornerRadius(boxSize >= 36 ? 9 : 7),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center
        };
        box.SetResourceReference(Border.BackgroundProperty, "Msl.SecondaryBtnBg");
        box.SetResourceReference(Border.BorderBrushProperty, "Msl.BorderSubtle");
        var iconPath = new System.Windows.Shapes.Path
        {
            Width = iconSize,
            Height = iconSize,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Data = Geometry.Parse(provider switch
            {
                "paper" => "M3,2 L11,2 L15,6 L15,16 L3,16 Z M11,2 L11,6 L15,6 M6,10 L12,10 M6,13 L10,13",
                "fabric" => "M3,4 L15,4 L15,14 L3,14 Z M3,8 L15,8 M8,4 L8,14",
                "forge" or "neoforge" => "M2,6 L16,6 L13,10 L13,15 L5,15 L5,10 Z M7,3 L11,3",
                _ => "M9,2 L16,6 L16,13 L9,17 L2,13 L2,6 Z M9,2 L9,9 M9,9 L16,6 M9,9 L2,6"
            })
        };
        iconPath.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Msl.LinkFg");
        box.Child = iconPath;
        return box;
    }

    private static readonly Dictionary<string, BitmapSource> _blockIconCache = new();

    private static readonly HashSet<string> AprilFoolsVersionIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "24w14potato", "23w13a_or_b", "22w13oneblockatatime", "20w14infinite", "20w14∞",
        "3D Shareware v1.34", "1.RV-Pre1", "15w14a", "25w14craftmine", "26w14a"
    };

    /// <summary>
    /// Classifies an instance or catalog version into release, snapshot, old, or april_fools.
    /// </summary>
    public static string ClassifyVersionCategory(string? version, string? provider = null)
    {
        if (string.IsNullOrWhiteSpace(version)) return "release";
        string v = version.Trim();
        int at = v.IndexOf('@');
        if (at > 0) v = v[..at];

        if (string.Equals(provider, "neoforge", StringComparison.OrdinalIgnoreCase))
        {
            // NeoForge versions track modern Minecraft releases (e.g. 21.1.172 -> 1.21.1)
            return "release";
        }
        if (string.Equals(provider, "forge", StringComparison.OrdinalIgnoreCase))
        {
            int dash = v.IndexOf('-');
            if (dash > 0) v = v[..dash];
        }

        if (AprilFoolsVersionIds.Contains(v)) return "april_fools";
        if (v.StartsWith("b1.", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("a1.", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("c0.", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("rd-", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("in-", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("inf-", StringComparison.OrdinalIgnoreCase))
        {
            return "old";
        }
        if (System.Text.RegularExpressions.Regex.IsMatch(v, @"^\d{2}w\d{2}[a-z]$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            || v.Contains("-pre", StringComparison.OrdinalIgnoreCase)
            || v.Contains("-rc", StringComparison.OrdinalIgnoreCase)
            || v.Contains("-snapshot", StringComparison.OrdinalIgnoreCase))
        {
            return "snapshot";
        }
        return "release";
    }

    public static FrameworkElement CreateVersionBlockIconForInstance(string? version, string? provider = null, double size = 34)
    {
        return CreateVersionBlockIcon(ClassifyVersionCategory(version, provider), size);
    }

    /// <summary>
    /// Creates crisp Minecraft block icons from uploaded artwork assets:
    /// release=Grass Block, snapshot=Command Block, old=Cobblestone, april_fools=Gold Block.
    /// </summary>
    public static FrameworkElement CreateVersionBlockIcon(string categoryKey, double size = 28)
    {
        if (!_blockIconCache.TryGetValue(categoryKey, out var bmp))
        {
            bmp = TrimBlockPadding(LoadEmbeddedBlockBitmap(categoryKey) ?? RenderIsometricBlockBitmap(categoryKey));
            if (!bmp.IsFrozen) bmp.Freeze();
            _blockIconCache[categoryKey] = bmp;
        }

        var img = new System.Windows.Controls.Image
        {
            Source = bmp,
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            Tag = categoryKey
        };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        return img;
    }

    private static BitmapSource TrimBlockPadding(BitmapSource source)
    {
        var pixels = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int w = pixels.PixelWidth, h = pixels.PixelHeight;
        var data = new byte[w * h * 4];
        pixels.CopyPixels(data, w * 4, 0);
        int left = w, top = h, right = -1, bottom = -1;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if (data[(y * w + x) * 4 + 3] == 0) continue;
            left = Math.Min(left, x);
            right = Math.Max(right, x);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y);
        }
        if (right < 0 || (left == 0 && top == 0 && right == w - 1 && bottom == h - 1)) return source;
        return new CroppedBitmap(source, new System.Windows.Int32Rect(left, top, right-left+1, bottom-top+1));
    }

    private static BitmapSource? LoadEmbeddedBlockBitmap(string categoryKey)
    {
        string file = categoryKey switch
        {
            "release" => "block-release.png",
            "snapshot" => "block-snapshot.png",
            "april_fools" => "block-april-fools.png",
            _ => "block-old.png"
        };
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.UriSource = new Uri($"pack://application:,,,/Assets/{file}", UriKind.Absolute);
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
        catch
        {
            return null;
        }
    }

    private static BitmapSource RenderIsometricBlockBitmap(string categoryKey)
    {
        const int w = 24, h = 24;
        var wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        uint[] px = new uint[w * h];

        static uint C(byte r, byte g, byte b, byte a = 255) => ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;
        static uint Shade(uint col, double factor)
        {
            byte a = (byte)(col >> 24);
            byte r = (byte)Math.Clamp((int)Math.Round(((col >> 16) & 0xFF) * factor), 0, 255);
            byte g = (byte)Math.Clamp((int)Math.Round(((col >> 8) & 0xFF) * factor), 0, 255);
            byte b = (byte)Math.Clamp((int)Math.Round((col & 0xFF) * factor), 0, 255);
            return C(r, g, b, a);
        }

        // Standard isometric diamond cube projected into 24x24:
        // Top diamond centered at (11.5, 6), width=20, height=10; vertical depth=10.
        for (int py = 0; py < h; py++)
        {
            for (int pxX = 0; pxX < w; pxX++)
            {
                double x = pxX + 0.5 - 12.0; // -11.5 .. +11.5
                double y = py + 0.5 - 6.5;   // center of top diamond

                double dx = Math.Abs(x) / 10.0;
                double dy = Math.Abs(y) / 5.0;

                // Top face: |x|/10 + |y|/5 <= 1
                if (dx + dy <= 1.0)
                {
                    int u = Math.Clamp((int)((x / 10.0 + y / 5.0 + 1.0) * 4.0), 0, 7);
                    int v = Math.Clamp((int)((-x / 10.0 + y / 5.0 + 1.0) * 4.0), 0, 7);
                    px[py * w + pxX] = SampleFacePixel(categoryKey, face: 0, u, v, C, Shade);
                    continue;
                }

                // Side faces: horizontal span |x| <= 10, vertical below top edge to +10.5 depth
                if (Math.Abs(x) <= 10.0)
                {
                    double topEdgeY = (1.0 - dx) * 5.0; // relative to center (6.5): 0..5
                    double bottomEdgeY = topEdgeY + 10.5;
                    if (y > topEdgeY && y <= bottomEdgeY)
                    {
                        double tY = (y - topEdgeY) / 10.5;
                        int v = Math.Clamp((int)(tY * 8.0), 0, 7);
                        int face = x < 0 ? 1 : 2;
                        int u = Math.Clamp((int)((x < 0 ? (x + 10.0) / 10.0 : x / 10.0) * 8.0), 0, 7);
                        px[py * w + pxX] = SampleFacePixel(categoryKey, face, u, v, C, Shade);
                    }
                }
            }
        }

        wb.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);
        return wb;
    }

    private static uint SampleFacePixel(
        string cat,
        int face, // 0=top, 1=left, 2=right
        int u,
        int v,
        Func<byte, byte, byte, byte, uint> C,
        Func<uint, double, uint> Shade)
    {
        int hash = ((u * 37 + v * 17 + face * 13) ^ (u * v * 7)) & 7;
        double sideMul = face == 0 ? 1.0 : (face == 1 ? 0.88 : 0.72);

        if (cat == "release")
        {
            // Grass block: lush green top, 2-3px green grass lip on left/right sides over textured brown dirt
            uint grass = hash switch
            {
                0 or 1 => C(96, 178, 70, 255),
                2 or 3 => C(110, 194, 80, 255),
                _ => C(82, 160, 58, 255)
            };
            if (face == 0) return grass;
            int lip = (u % 3 == 1) ? 2 : 1;
            if (v <= lip) return Shade(grass, sideMul);
            uint dirt = hash switch
            {
                0 or 1 => C(150, 107, 74, 255),
                2 => C(116, 80, 52, 255),
                3 => C(166, 121, 86, 255),
                _ => C(134, 94, 63, 255)
            };
            return Shade(dirt, sideMul);
        }

        if (cat == "snapshot")
        {
            // Command block: copper/brown frame + silver center panel + cyan/amber/red logic nodes
            bool isBorder = u == 0 || u == 7 || v == 0 || v == 7;
            bool isInnerPanel = u is >= 2 and <= 5 && v is >= 2 and <= 5;
            if (isBorder)
            {
                uint frame = (u + v) % 2 == 0 ? C(196, 121, 78, 255) : C(170, 98, 59, 255);
                return Shade(frame, sideMul);
            }
            if (isInnerPanel)
            {
                if (u == 3 && v == 3) return Shade(C(66, 206, 198, 255), sideMul); // cyan node
                if (u == 4 && v == 4) return Shade(C(238, 178, 60, 255), sideMul); // gold node
                if (u == 4 && v == 2) return Shade(C(224, 92, 72, 255), sideMul);  // redstone node
                return Shade(C(176, 178, 184, 255), sideMul);
            }
            return Shade(C(208, 134, 90, 255), sideMul);
        }

        if (cat == "april_fools")
        {
            // Gold block: bright warm metallic gold with diagonal top gleam & crisp bevels
            bool edge = u == 0 || u == 7 || v == 0 || v == 7;
            if (edge) return Shade(C(235, 182, 28, 255), sideMul);
            bool gleam = (u + v) is 4 or 5 or 6;
            uint gold = gleam ? C(254, 242, 118, 255) : (hash < 3 ? C(249, 212, 48, 255) : C(238, 192, 34, 255));
            return Shade(gold, sideMul);
        }

        // Old alpha/beta ("old"): classic grey cobblestone
        uint cobble = hash switch
        {
            0 or 1 => C(168, 168, 168, 255),
            2 or 3 => C(112, 112, 112, 255),
            4 => C(186, 186, 186, 255),
            5 => C(94, 94, 94, 255),
            _ => C(140, 140, 140, 255)
        };
        if (v == 2 || u == 4 || (u + v) == 6) cobble = Shade(cobble, 0.85);
        return Shade(cobble, sideMul);
    }
}

public sealed class ModalDialogSession
{
    private readonly Grid _host;
    private readonly Grid _backdrop;
    private readonly TextBlock _bodyBlock;
    private readonly TextBlock _errorBlock;
    private readonly Button _cancelBtn;
    private readonly Button _secondaryBtn;
    private readonly Button _confirmBtn;
    private readonly IInputElement? _previousFocus;
    private Action? _onSecondaryClick;
    private bool _closed;

    internal ModalDialogSession(
        Grid host,
        Grid backdrop,
        TextBlock bodyBlock,
        TextBlock errorBlock,
        Button cancelBtn,
        Button secondaryBtn,
        Button confirmBtn,
        IInputElement? previousFocus)
    {
        _host = host;
        _backdrop = backdrop;
        _bodyBlock = bodyBlock;
        _errorBlock = errorBlock;
        _cancelBtn = cancelBtn;
        _secondaryBtn = secondaryBtn;
        _confirmBtn = confirmBtn;
        _previousFocus = previousFocus;
        _secondaryBtn.Click += (_, _) =>
        {
            if (IsBusy || _closed) return;
            _onSecondaryClick?.Invoke();
        };
    }

    public bool IsBusy { get; private set; }
    public bool IsClosed => _closed;

    public void SetBusy(bool busy, string? statusMessage = null, string? retryConfirmLabel = null)
    {
        IsBusy = busy;
        _cancelBtn.IsEnabled = !busy;
        _secondaryBtn.IsEnabled = !busy;
        _confirmBtn.IsEnabled = !busy;
        if (busy) _secondaryBtn.Visibility = Visibility.Collapsed;
        if (statusMessage != null) _bodyBlock.Text = statusMessage;
        if (retryConfirmLabel != null) _confirmBtn.Content = retryConfirmLabel;
        if (!busy) _cancelBtn.Focus();
    }

    public void ShowSecondaryOption(string label, Action onClick)
    {
        _onSecondaryClick = onClick;
        _secondaryBtn.Content = label;
        _secondaryBtn.Visibility = Visibility.Visible;
        _secondaryBtn.IsEnabled = !IsBusy;
    }

    public void HideSecondaryOption()
    {
        _onSecondaryClick = null;
        _secondaryBtn.Visibility = Visibility.Collapsed;
    }

    public void ShowError(string errorText, string? retryConfirmLabel = null)
    {
        IsBusy = false;
        _cancelBtn.IsEnabled = true;
        _secondaryBtn.IsEnabled = true;
        _confirmBtn.IsEnabled = true;
        if (retryConfirmLabel != null) _confirmBtn.Content = retryConfirmLabel;
        _errorBlock.Text = errorText;
        _errorBlock.Visibility = Visibility.Visible;
        _cancelBtn.Focus();
    }

    public void Close(bool restoreFocus = true)
    {
        if (_closed) return;
        _closed = true;
        _host.Children.Remove(_backdrop);
        if (restoreFocus && _previousFocus != null)
        {
            _host.Dispatcher.BeginInvoke(() => Keyboard.Focus(_previousFocus),
                System.Windows.Threading.DispatcherPriority.Input);
        }
    }
}

public static class OverlayHelper
{
    public static void ShowToast(Grid overlayHost, string message, bool isError)
    {
        var icon = new TextBlock
        {
            Text = isError ? "\uEA39" : "\uE73E",
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        icon.SetResourceReference(TextBlock.ForegroundProperty, isError ? "Msl.ErrorFg" : "Msl.SuccessFg");

        var text = new TextBlock
        {
            Text = message,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 520,
            VerticalAlignment = VerticalAlignment.Center
        };
        text.SetResourceReference(TextBlock.ForegroundProperty, isError ? "Msl.ErrorFg" : "Msl.TextPrimary");

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(icon);
        row.Children.Add(text);

        var pill = new Border
        {
            CornerRadius = new CornerRadius(20),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(16, 9, 18, 9),
            Margin = new Thickness(0, 14, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            Child = row,
            RenderTransform = new TranslateTransform()
        };
        pill.SetResourceReference(Border.BackgroundProperty, "Msl.ToastBg");
        pill.SetResourceReference(Border.BorderBrushProperty, isError ? "Msl.ErrorBorder" : "Msl.BrandMain");

        overlayHost.Children.Add(pill);

        if (!Services.UiMotion.AnimationsEnabled)
        {
            _ = AutoRemoveAsync(overlayHost, pill, isError ? 3400 : 2400);
            return;
        }

        var tt = (TranslateTransform)pill.RenderTransform;
        pill.Opacity = 0;
        tt.Y = -14;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        pill.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-14, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });

        _ = AutoRemoveAsync(overlayHost, pill, isError ? 3400 : 2400);
    }

    private static async Task AutoRemoveAsync(Grid host, Border pill, int delayMs)
    {
        await Task.Delay(delayMs);
        if (!host.Children.Contains(pill)) return;
        if (!Services.UiMotion.AnimationsEnabled)
        {
            host.Children.Remove(pill);
            return;
        }
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(180));
        fade.Completed += (_, _) => host.Children.Remove(pill);
        pill.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    public static void ShowConfirm(Grid overlayHost, string title, string message, string confirmLabel, bool isDanger, Action onConfirm, Action? onCancel = null)
    {
        ShowAsyncModal(overlayHost, title, message, "取消", confirmLabel, isDanger, session =>
        {
            session.Close(restoreFocus: false);
            onConfirm();
            return Task.CompletedTask;
        }, onCancel);
    }

    public static ModalDialogSession ShowAsyncModal(
        Grid overlayHost,
        string title,
        string message,
        string cancelLabel,
        string confirmLabel,
        bool isDanger,
        Func<ModalDialogSession, Task> onConfirmAsync,
        Action? onCancel = null)
    {
        var previousFocus = Keyboard.FocusedElement;
        var backdrop = new Grid { Focusable = false };
        backdrop.SetResourceReference(Panel.BackgroundProperty, "Msl.ModalBackdrop");

        var card = new Border
        {
            MaxWidth = 460,
            MinWidth = 360,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(20),
            RenderTransform = new TranslateTransform()
        };
        card.SetResourceReference(Border.CornerRadiusProperty, "Msl.CardCornerRadius");
        card.SetResourceReference(Border.BackgroundProperty, "Msl.CardBg");
        card.SetResourceReference(Border.BorderBrushProperty, "Msl.TintBorder");
        card.SetResourceReference(Border.EffectProperty, "Msl.CardShadowEffect");
        card.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Msl.TextPrimary");
        KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetControlTabNavigation(card, KeyboardNavigationMode.Cycle);

        var stack = new StackPanel();
        var titleBlock = new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) };
        var bodyBlock = new TextBlock { Text = message, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
        bodyBlock.SetResourceReference(TextBlock.ForegroundProperty, "Msl.TextSecondary");

        var errorBorder = new Border
        {
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 0, 0, 14),
            Visibility = Visibility.Collapsed
        };
        errorBorder.SetResourceReference(Border.BackgroundProperty, "Msl.ErrorBg");
        var errorBlock = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, FontSize = 12 };
        errorBlock.SetResourceReference(TextBlock.ForegroundProperty, "Msl.ErrorFg");
        errorBorder.Child = errorBlock;

        var cancelBtn = new Button { Content = cancelLabel, Margin = new Thickness(0, 0, 10, 0) };
        if (Application.Current.TryFindResource("GhostButton") is Style ghostStyle) cancelBtn.Style = ghostStyle;

        var secondaryBtn = new Button { Margin = new Thickness(0, 0, 10, 0), Visibility = Visibility.Collapsed };
        if (Application.Current.TryFindResource("GhostButton") is Style secStyle) secondaryBtn.Style = secStyle;

        var okBtn = new Button { Content = confirmLabel };
        if (Application.Current.TryFindResource(isDanger ? "DangerButton" : "PrimaryButton") is Style okStyle) okBtn.Style = okStyle;

        var session = new ModalDialogSession(overlayHost, backdrop, bodyBlock, errorBlock, cancelBtn, secondaryBtn, okBtn, previousFocus);
        errorBlock.IsVisibleChanged += (_, _) => errorBorder.Visibility = errorBlock.Visibility;

        void TryCancel()
        {
            if (session.IsBusy || session.IsClosed) return;
            session.Close(restoreFocus: true);
            onCancel?.Invoke();
        }

        cancelBtn.Click += (_, _) => TryCancel();
        okBtn.Click += async (_, _) =>
        {
            if (session.IsBusy || session.IsClosed) return;
            errorBlock.Visibility = Visibility.Collapsed;
            await onConfirmAsync(session);
        };
        backdrop.MouseLeftButtonDown += (s, e) => { if (e.Source == backdrop) TryCancel(); };
        card.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                TryCancel();
            }
        };

        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        btnRow.Children.Add(cancelBtn);
        btnRow.Children.Add(secondaryBtn);
        btnRow.Children.Add(okBtn);

        stack.Children.Add(titleBlock);
        stack.Children.Add(bodyBlock);
        stack.Children.Add(errorBorder);
        stack.Children.Add(btnRow);
        card.Child = stack;
        backdrop.Children.Add(card);
        overlayHost.Children.Add(backdrop);

        Services.UiMotion.PlayDropIn(card);
        FocusManager.SetFocusedElement(FocusManager.GetFocusScope(cancelBtn), cancelBtn);
        overlayHost.Dispatcher.BeginInvoke(() =>
        {
            FocusManager.SetFocusedElement(FocusManager.GetFocusScope(cancelBtn), cancelBtn);
            cancelBtn.Focus();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
        return session;
    }

    public static void ShowInputDialog(
        Grid overlayHost,
        string title,
        string prompt,
        string placeholder,
        string confirmLabel,
        Action<string> onConfirm,
        Action? onCancel = null)
    {
        var previousFocus = Keyboard.FocusedElement;
        var backdrop = new Grid { Focusable = false };
        backdrop.SetResourceReference(Panel.BackgroundProperty, "Msl.ModalBackdrop");

        var card = new Border
        {
            MaxWidth = 440,
            MinWidth = 360,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(20),
            RenderTransform = new TranslateTransform()
        };
        card.SetResourceReference(Border.CornerRadiusProperty, "Msl.CardCornerRadius");
        card.SetResourceReference(Border.BackgroundProperty, "Msl.CardBg");
        card.SetResourceReference(Border.BorderBrushProperty, "Msl.TintBorder");
        card.SetResourceReference(Border.EffectProperty, "Msl.CardShadowEffect");
        card.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Msl.TextPrimary");
        KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle);

        var stack = new StackPanel();
        var titleBlock = new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
        var promptBlock = new TextBlock { Text = prompt, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
        promptBlock.SetResourceReference(TextBlock.ForegroundProperty, "Msl.TextMuted");

        var inputBox = new TextBox { Margin = new Thickness(0, 0, 0, 16), ToolTip = placeholder };

        var cancelBtn = new Button { Content = "取消", Margin = new Thickness(0, 0, 8, 0) };
        if (Application.Current.TryFindResource("GhostButton") is Style gs) cancelBtn.Style = gs;

        var okBtn = new Button { Content = confirmLabel };
        if (Application.Current.TryFindResource("PrimaryButton") is Style ps) okBtn.Style = ps;

        bool closed = false;
        void Close(bool restore)
        {
            if (closed) return;
            closed = true;
            overlayHost.Children.Remove(backdrop);
            if (restore && previousFocus != null)
            {
                overlayHost.Dispatcher.BeginInvoke(() => Keyboard.Focus(previousFocus),
                    System.Windows.Threading.DispatcherPriority.Input);
            }
        }

        void Submit()
        {
            string val = inputBox.Text.Trim();
            Close(false);
            onConfirm(val);
        }

        cancelBtn.Click += (_, _) => { Close(true); onCancel?.Invoke(); };
        okBtn.Click += (_, _) => Submit();
        backdrop.MouseLeftButtonDown += (s, e) => { if (e.Source == backdrop) { Close(true); onCancel?.Invoke(); } };
        card.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close(true);
                onCancel?.Invoke();
            }
            else if (e.Key == Key.Enter && InputMethod.Current?.ImeState != InputMethodState.On)
            {
                e.Handled = true;
                Submit();
            }
        };

        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        btnRow.Children.Add(cancelBtn);
        btnRow.Children.Add(okBtn);

        stack.Children.Add(titleBlock);
        stack.Children.Add(promptBlock);
        stack.Children.Add(inputBox);
        stack.Children.Add(btnRow);
        card.Child = stack;
        backdrop.Children.Add(card);
        overlayHost.Children.Add(backdrop);

        Services.UiMotion.PlayDropIn(card);
        overlayHost.Dispatcher.BeginInvoke(() => inputBox.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }
}
