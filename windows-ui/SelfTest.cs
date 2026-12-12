using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Msl.Desktop.Models;
using Msl.Desktop.Services;

namespace Msl.Desktop;

/// <summary>Opt-in acceptance harness: drives the real window and writes a report + screenshots.</summary>
public static class SelfTest
{
    public static async Task RunAsync(MainWindow window, string outDir, LocalRpcClient rpc)
    {
        Directory.CreateDirectory(outDir);
        var log = new StringBuilder();
        void L(string s) { log.AppendLine(s); }

        await Task.Delay(2200);
        window.Dispatcher.Invoke(() =>
        {
            window.RunSelfTestApplyTheme(ThemeModePreference.Light, AccentSchemeId.TotoroBlue);
            window.RunSelfTestStep("instances");
        });
        await Task.Delay(700);
        Shot(window, Path.Combine(outDir, "01-instances.png"));

        // Open B directly from list
        var res = await rpc.CallAsync(["list"]);
        var arr = res!.AsArray();
        InstanceItem? a = null, b = null;
        foreach (var n in arr)
        {
            var it = InstanceItem.FromJson(n!);
            if (it.Name == "实例A") a = it;
            if (it.Name == "实例B") b = it;
        }
        L($"instances found: A={(a != null)} B={(b != null)}");

        if (b != null)
        {
            window.Dispatcher.Invoke(() => window.RunSelfTestOpen(b));
            await Task.Delay(1100);
            var snap = window.Dispatcher.Invoke(window.SnapshotWorkspace);
            L($"open B -> switcher={snap.Switcher} | currentId={snap.CurrentId} | B match={(b.Id == snap.CurrentId ? "PASS" : "FAIL")}");

            // Dark Console screenshot (深色控制台)
            window.Dispatcher.Invoke(() =>
            {
                window.RunSelfTestApplyTheme(ThemeModePreference.Dark, AccentSchemeId.TotoroBlue);
                window.RunSelfTestTab("console");
                if (string.IsNullOrWhiteSpace(window.WorkspacePageView.Snapshot().LogText))
                {
                    window.WorkspacePageView.UpdateLogsFor(b.Id,
                        "[12:00:01] [Server thread/INFO]: Starting minecraft server version 1.21.4\n" +
                        "[12:00:02] [Server thread/INFO]: Preparing level \"world\"\n" +
                        "[12:00:03] [Server thread/WARN]: Ambiguity between arguments [teleport, destination] and [teleport, targets]\n" +
                        "[12:00:04] [MSL] 本地守护进程监控已就绪 · PID=4188\n" +
                        "[12:00:05] [Server thread/INFO]: Done (3.412s)! For help, type \"help\"");
                }
            });
            await Task.Delay(600);
            Shot(window, Path.Combine(outDir, "02-console-dark.png"));

            // Light Network page screenshot (浅色联机页)
            window.Dispatcher.Invoke(() =>
            {
                window.RunSelfTestApplyTheme(ThemeModePreference.Light, AccentSchemeId.TotoroBlue);
                window.RunSelfTestTab("network");
            });
            await Task.Delay(600);

            using var stub = new McStatusStub();
            int stubPort = stub.Start();
            var probeOk = await window.Dispatcher.InvokeAsync(() => window.RunSelfTestProbe("127.0.0.1", stubPort.ToString())).Task.Unwrap();
            L($"probe (stub listener :{stubPort}) result: {probeOk}");
            Shot(window, Path.Combine(outDir, "04-network-light.png"));

            var after = window.Dispatcher.Invoke(() => window.RunSelfTestChangeProbeTarget("127.0.0.1", "25999"));
            L($"after target change detail: {after} | badge={window.Dispatcher.Invoke(window.SnapshotProbeBadge)}");
            L($"stale guard: {await window.Dispatcher.InvokeAsync(() => window.RunSelfTestStaleGuard()).Task.Unwrap()}");
        }

        // Contrast report across Totoro Blue Light & Dark
        L("--- CONTRAST ---");
        foreach (var dark in new[] { false, true })
        foreach (var p in ThemeManager.Palettes)
        {
            window.Dispatcher.Invoke(() => window.RunSelfTestApplyTheme(dark ? ThemeModePreference.Dark : ThemeModePreference.Light, p.Id));
            await Task.Delay(120);
            L(ThemeAudit.Report(window.Dispatcher.Invoke(() => System.Windows.Application.Current.Resources), dark, p));
        }

        // Personalization screenshots (light Emerald, light Purple, dark Amber, 150% DPI)
        window.Dispatcher.Invoke(() => { window.RunSelfTestStep("settings"); window.RunSelfTestApplyTheme(ThemeModePreference.Light, AccentSchemeId.Emerald); });
        await Task.Delay(700);
        Shot(window, Path.Combine(outDir, "05-personalization-light-emerald.png"));

        window.Dispatcher.Invoke(() =>
        {
            window.Width = 840;
            window.Height = 560;
        });
        await Task.Delay(450);
        Shot(window, Path.Combine(outDir, "05b-personalization-150dpi.png"));

        window.Dispatcher.Invoke(() =>
        {
            window.Width = 1260;
            window.Height = 800;
            window.RunSelfTestApplyTheme(ThemeModePreference.Light, AccentSchemeId.SkyBlue, UiDesignStyle.Pcl2Classic);
        });
        await Task.Delay(550);
        Shot(window, Path.Combine(outDir, "06b-personalization-pcl2-light.png"));

        window.Dispatcher.Invoke(() =>
        {
            window.RunSelfTestApplyTheme(ThemeModePreference.Dark, AccentSchemeId.AmberOrange, UiDesignStyle.MslModern);
        });
        await Task.Delay(550);
        Shot(window, Path.Combine(outDir, "06-personalization-dark-amber.png"));

        // Light Version List + Step 2 auto-name + Mrpack Import screenshots (官方源版本列表 + 整合包导入页)
        window.Dispatcher.Invoke(() =>
        {
            window.RunSelfTestApplyTheme(ThemeModePreference.Light, AccentSchemeId.SkyBlue);
            window.RunSelfTestStep("wizard");
        });
        await Task.Delay(3200);
        Shot(window, Path.Combine(outDir, "07-wizard-versions-light.png"));

        window.Dispatcher.Invoke(() => window.WizardPageView.OpenVersionStep2ById("26.4"));
        await Task.Delay(600);
        Shot(window, Path.Combine(outDir, "07b-wizard-step2-light.png"));

        window.Dispatcher.Invoke(() => window.WizardPageView.SwitchSection("mrpack"));
        await Task.Delay(600);
        Shot(window, Path.Combine(outDir, "08-wizard-mrpack-light.png"));

        File.WriteAllText(Path.Combine(outDir, "selftest.txt"), log.ToString(), new UTF8Encoding(false));
        try { await rpc.CallAsync(["shutdown"], 15_000); } catch { }
        Environment.Exit(0);
    }

    private static void Shot(Window w, string path)
    {
        w.Dispatcher.Invoke(() =>
        {
            w.UpdateLayout();
            var el = (FrameworkElement)w.Content;
            var dpi = VisualTreeHelper.GetDpi(w);
            int pw = (int)Math.Ceiling(el.ActualWidth * dpi.DpiScaleX);
            int ph = (int)Math.Ceiling(el.ActualHeight * dpi.DpiScaleY);
            var rtb = new RenderTargetBitmap(pw, ph, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(path);
            enc.Save(fs);
        });
    }
}

/// <summary>Minimal loopback server answering the Minecraft Server List Ping handshake.</summary>
public sealed class McStatusStub : IDisposable
{
    private System.Net.Sockets.TcpListener? _listener;
    private readonly CancellationTokenSource _cts = new();

    public int Start()
    {
        _listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        _listener.Start();
        _ = Task.Run(async () =>
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    using var c = await _listener.AcceptTcpClientAsync(_cts.Token);
                    using var s = c.GetStream();
                    var buf = new byte[256];
                    await s.ReadAsync(buf, _cts.Token);
                    string json = "{\"version\":{\"name\":\"1.21.1\",\"protocol\":767},\"players\":{\"max\":20,\"online\":3}}";
                    byte[] j = Encoding.UTF8.GetBytes(json);
                    using var body = new MemoryStream();
                    body.WriteByte(0);
                    WriteVarInt(body, j.Length);
                    body.Write(j);
                    using var pkt = new MemoryStream();
                    WriteVarInt(pkt, (int)body.Length);
                    body.Position = 0;
                    body.CopyTo(pkt);
                    await s.WriteAsync(pkt.ToArray(), _cts.Token);
                    await s.FlushAsync(_cts.Token);
                }
                catch { }
            }
        });
        return ((System.Net.IPEndPoint)_listener.LocalEndpoint).Port;
    }

    private static void WriteVarInt(Stream o, int v)
    {
        while ((v & ~0x7F) != 0) { o.WriteByte((byte)((v & 0x7F) | 0x80)); v >>= 7; }
        o.WriteByte((byte)v);
    }

    public void Dispose()
    {
        _cts.Cancel();
        _listener?.Stop();
    }
}

public static class ThemeAudit
{
    public static double MinRatio(ResourceDictionary r)
    {
        return BuildChecks(r).Min(c => c.Ratio);
    }

    public static List<(string Name, double Ratio)> BuildChecks(ResourceDictionary r)
    {
        Color C(string key) => ((SolidColorBrush)r[key]).Color;
        Color Over(Color fg, Color bg)
        {
            double a = fg.A / 255.0;
            return Color.FromRgb((byte)(fg.R * a + bg.R * (1 - a)), (byte)(fg.G * a + bg.G * (1 - a)), (byte)(fg.B * a + bg.B * (1 - a)));
        }
        var card = C("Msl.CardBg");
        var win = C("Msl.WindowBg");
        var selected = Over(C("Msl.SelectedBg"), card);
        var titleGrad = (LinearGradientBrush)r["Msl.TitleBarBg"];
        var tbLeft = titleGrad.GradientStops[0].Color;
        var tbRight = titleGrad.GradientStops[^1].Color;
        var tbMid = titleGrad.GradientStops.Count >= 3
            ? titleGrad.GradientStops[titleGrad.GradientStops.Count / 2].Color
            : Color.FromRgb(
                (byte)((tbLeft.R + tbRight.R) / 2),
                (byte)((tbLeft.G + tbRight.G) / 2),
                (byte)((tbLeft.B + tbRight.B) / 2));
        return
        [
            ("标题栏 白字/左端", ThemeManager.ContrastRatio(C("Msl.TitleBarFg"), tbLeft)),
            ("标题栏 白字/中段", ThemeManager.ContrastRatio(C("Msl.TitleBarFg"), tbMid)),
            ("标题栏 白字/右端", ThemeManager.ContrastRatio(C("Msl.TitleBarFg"), tbRight)),
            ("标题栏 悬停白字/中段", ThemeManager.ContrastRatio(C("Msl.TitleBarFg"), Over(C("Msl.TitleBarHoverBg"), tbMid))),
            ("标题栏 选中项文字/选中底", ThemeManager.ContrastRatio(C("Msl.TitleBarSelectedFg"), Over(C("Msl.TitleBarSelectedBg"), tbMid))),
            ("卡片分组标题/卡片", ThemeManager.ContrastRatio(C("Msl.SectionTitleFg"), card)),
            ("主按钮 #EAF2FE/#0B5BCB", ThemeManager.ContrastRatio(C("Msl.PrimaryBtnFg"), C("Msl.PrimaryBtnBg"))),
            ("主按钮 悬停对比度", ThemeManager.ContrastRatio(C("Msl.PrimaryBtnFg"), C("Msl.PrimaryBtnHoverBg"))),
            ("主按钮 按下对比度", ThemeManager.ContrastRatio(C("Msl.PrimaryBtnFg"), C("Msl.PrimaryBtnPressedBg"))),
            ("次要按钮 文字/底", ThemeManager.ContrastRatio(C("Msl.SecondaryBtnFg"), Over(C("Msl.SecondaryBtnBg"), card))),
            ("禁用按钮 文字/底", ThemeManager.ContrastRatio(C("Msl.DisabledFg"), Over(C("Msl.DisabledBg"), card))),
            ("选中导航 文字/选中底", ThemeManager.ContrastRatio(C("Msl.SelectedFg"), selected)),
            ("选中后悬停 文字/底", ThemeManager.ContrastRatio(C("Msl.SelectedFg"), Over(C("Msl.SelectedHoverBg"), card))),
            ("运行中徽章", ThemeManager.ContrastRatio(C("Msl.SuccessFg"), Over(C("Msl.SuccessBg"), card))),
            ("需确认徽章", ThemeManager.ContrastRatio(C("Msl.WarningFg"), Over(C("Msl.WarningBg"), card))),
            ("错误徽章", ThemeManager.ContrastRatio(C("Msl.ErrorFg"), Over(C("Msl.ErrorBg"), card))),
            ("危险按钮 常态", ThemeManager.ContrastRatio(C("Msl.DangerBtnFg"), Over(C("Msl.DangerBtnBg"), card))),
            ("危险按钮 悬停", ThemeManager.ContrastRatio(C("Msl.DangerBtnHoverFg"), C("Msl.DangerBtnHoverBg"))),
            ("正文/卡片", ThemeManager.ContrastRatio(C("Msl.TextPrimary"), card)),
            ("次要文字/窗口", ThemeManager.ContrastRatio(C("Msl.TextSecondary"), win)),
            ("次要文字/卡片", ThemeManager.ContrastRatio(C("Msl.TextSecondary"), card)),
            ("小字/卡片", ThemeManager.ContrastRatio(C("Msl.TextMuted"), card)),
            ("小字/选中底", ThemeManager.ContrastRatio(C("Msl.TextMuted"), selected)),
            ("控制台 正文/深底", ThemeManager.ContrastRatio(C("Msl.ConsoleText"), C("Msl.ConsoleBg"))),
            ("控制台 悬停行", ThemeManager.ContrastRatio(C("Msl.ConsoleText"), C("Msl.ConsoleHoverBg"))),
            ("控制台 时间戳", ThemeManager.ContrastRatio(C("Msl.ConsoleTimestamp"), C("Msl.ConsoleBg"))),
            ("控制台 强调日志", ThemeManager.ContrastRatio(C("Msl.ConsoleAccent"), C("Msl.ConsoleBg")))
        ];
    }

    public static string Report(ResourceDictionary r, bool dark, AccentPalette p)
    {
        var checks = BuildChecks(r);
        var min = checks.OrderBy(c => c.Ratio).First();
        var sb = new StringBuilder();
        sb.AppendLine($"[{(dark ? "深色" : "浅色")} · {p.Name}] 最低对比度 = {min.Ratio:F2}:1 ({min.Name})");
        foreach (var (name, ratio) in checks) sb.AppendLine($"  {name,-20} {ratio:F2}:1 {(ratio >= 4.5 ? "PASS" : "FAIL")}");
        return sb.ToString();
    }
}
