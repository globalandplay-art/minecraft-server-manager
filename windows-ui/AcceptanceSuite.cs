using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Msl.Desktop.Controls;
using Msl.Desktop.Models;
using Msl.Desktop.Pages;
using Msl.Desktop.Services;

namespace Msl.Desktop;

/// <summary>
/// Full acceptance suite for exit confirmation, cross-instance isolation, async staleness,
/// empty/disconnect states, and task cancellation using both the real Java daemon and a controllable mock RPC.
/// </summary>
public static class AcceptanceSuite
{
    private sealed record CheckResult(string Name, bool Passed, string Detail, string Mode);

    public static async Task RunAsync(MainWindow realWindow, string outDir, LocalRpcClient realRpc)
    {
        Directory.CreateDirectory(outDir);
        string tracePath = Path.Combine(outDir, "trace.log");
        void Trace(string m) => File.AppendAllText(tracePath, $"[{DateTime.Now:HH:mm:ss.fff}] {m}{Environment.NewLine}", new UTF8Encoding(false));
        Trace("AcceptanceSuite started");
        var results = new List<CheckResult>();
        void Pass(string name, string detail, string mode) { results.Add(new CheckResult(name, true, detail, mode)); Trace("PASS " + name); }
        void Fail(string name, string detail, string mode) { results.Add(new CheckResult(name, false, detail, mode)); Trace("FAIL " + name + " -> " + detail); }
        void Assert(bool cond, string name, string okDetail, string failDetail, string mode)
        {
            if (cond) Pass(name, okDetail, mode);
            else Fail(name, failDetail, mode);
        }

        try
        {
            // =========================================================================
            // PART 1: REAL JAVA DAEMON + REAL WPF WINDOW
            // =========================================================================
            await WaitUntilAsync(async () =>
            {
                await Task.Delay(250);
                return realWindow.Dispatcher.Invoke(() => realWindow.InstancesPageView.SummaryText.Text.Contains("共 "));
            }, 15000);

            var listRes = await realRpc.CallAsync(["list"]);
            var arr = listRes?.AsArray() ?? new JsonArray();
            InstanceItem? a = null, b = null;
            foreach (var n in arr)
            {
                if (n == null) continue;
                var it = InstanceItem.FromJson(n);
                if (it.Name == "实例A") a = it;
                if (it.Name == "实例B") b = it;
            }
            Assert(a != null && b != null, "Real-01. 启动并读取真实隔离实例 A/B",
                $"成功读取实例A ({a?.Id}) 与实例B ({b?.Id})", $"实例读取不足: count={arr.Count}", "Real WPF + Real Java Daemon");

            // Exit via Titlebar CloseBtn (×), verify tooltip, single modal, default Cancel focus, Esc closes
            await realWindow.Dispatcher.InvokeAsync(async () =>
            {
                var closeBtn = FindByName<Button>(realWindow, "CloseBtn");
                Assert((closeBtn?.ToolTip?.ToString() ?? "") == "安全退出 MSL",
                    "Real-02. 标题栏 × Tooltip 为「安全退出 MSL」",
                    $"ToolTip={closeBtn?.ToolTip}", $"ToolTip={closeBtn?.ToolTip}", "Real WPF");

                Click(closeBtn!);
                await FlushUiAsync();
                bool visibleAfterX = realWindow.Visibility == Visibility.Visible;
                int modalCount1 = realWindow.ModalCount;
                string modalText = CollectAllText(realWindow.OverlayHostView);
                var cancelBtn = FindButtonByText(realWindow.OverlayHostView, "取消");
                bool cancelFocused = cancelBtn != null && (cancelBtn.IsFocused
                    || ReferenceEquals(Keyboard.FocusedElement, cancelBtn)
                    || ReferenceEquals(FocusManager.GetFocusedElement(realWindow), cancelBtn));

                // Rapid duplicate triggers (CloseBtn + RequestSafeExit + Window.Close / Alt+F4) -> still 1 modal
                Click(closeBtn!);
                realWindow.RequestSafeExit();
                realWindow.Close();
                await FlushUiAsync();
                int modalCountAfterDup = realWindow.ModalCount;

                // Cancel with Esc -> stays visible & on same page
                PressKey(realWindow.OverlayHostView, Key.Escape);
                await FlushUiAsync();
                int modalCountAfterEsc = realWindow.ModalCount;

                Assert(visibleAfterX && modalCount1 == 1 && modalText.Contains("安全退出 MSL？") && cancelFocused && modalCountAfterDup == 1 && modalCountAfterEsc == 0,
                    "Real-03. ×/Alt+F4/连点去重与 Esc 取消",
                    "窗口保持可见，单弹窗默认聚焦取消，连点保持 ModalCount=1，Esc 取消无误",
                    $"visible={visibleAfterX}, m1={modalCount1}, titleOk={modalText.Contains("安全退出 MSL？")}, focus={cancelFocused}, dup={modalCountAfterDup}, afterEsc={modalCountAfterEsc}",
                    "Real WPF");

                // Alt+F4 (Window.Close) trigger
                realWindow.Close();
                await FlushUiAsync();
                bool altF4Modal = realWindow.ModalCount == 1 && realWindow.Visibility == Visibility.Visible;
                PressKey(realWindow.OverlayHostView, Key.Escape);
                await FlushUiAsync();
                Assert(altF4Modal && realWindow.ModalCount == 0,
                    "Real-04. Alt+F4 (Window.Close) 触发安全退出弹窗",
                    "Window.Close 被 Closing 拦截并弹出确认框，Esc 可取消",
                    $"altF4Modal={altF4Modal}, m={realWindow.ModalCount}", "Real WPF");

                // Settings -> SafeExitBtn trigger
                realWindow.RunSelfTestStep("settings");
                await Task.Delay(250);
                realWindow.SettingsPageView.SwitchSection("about");
                await FlushUiAsync();
                var safeExitBtn = FindByName<Button>(realWindow.SettingsPageView, "SafeExitBtn");
                Click(safeExitBtn!);
                await FlushUiAsync();
                bool settingsModal = realWindow.ModalCount == 1;
                Click(FindButtonByText(realWindow.OverlayHostView, "取消")!);
                await FlushUiAsync();
                Assert(settingsModal && realWindow.ModalCount == 0,
                    "Real-05. 设置页安全退出按钮统一入口",
                    "设置页点击安全退出触发统一弹窗并正常取消",
                    $"settingsModal={settingsModal}", "Real WPF");

                // Hidden window -> Tray menu RequestSafeExit restores window and shows modal
                realWindow.Visibility = Visibility.Hidden;
                realWindow.ShowInTaskbar = false;
                realWindow.RequestSafeExit();
                await FlushUiAsync();
                bool restored = realWindow.Visibility == Visibility.Visible && realWindow.ShowInTaskbar && realWindow.ModalCount == 1;
                Click(FindButtonByText(realWindow.OverlayHostView, "取消")!);
                await FlushUiAsync();
                Assert(restored && realWindow.ModalCount == 0,
                    "Real-06. 隐藏窗口后托盘菜单恢复窗口再弹窗",
                    "托盘退出先恢复主窗口与任务栏再显示确认框",
                    $"restored={restored}", "Real WPF (Tray callback)");
            }).Task.Unwrap();

            if (a != null && b != null)
            {
                // Instance switching & per-instance draft / player / say isolation on real daemon
                realWindow.Dispatcher.Invoke(() => realWindow.RunSelfTestStep("instances"));
                await Task.Delay(400);
                realWindow.Dispatcher.Invoke(() => realWindow.RunSelfTestOpen(a));
                await Task.Delay(700);

                // Write console draft on A + player/say on ConfigView A
                realWindow.Dispatcher.Invoke(() =>
                {
                    var cmdBox = FindByName<TextBox>(realWindow.WorkspacePageView, "CommandBox");
                    if (cmdBox != null) cmdBox.Text = "say only-for-A";
                    realWindow.RunSelfTestTab("players");
                });
                await Task.Delay(500);
                realWindow.Dispatcher.Invoke(() =>
                {
                    var playerBox = FindByName<TextBox>(realWindow.WorkspacePageView, "PlayerBox");
                    var sayBox = FindByName<TextBox>(realWindow.WorkspacePageView, "SayBox");
                    (playerBox ?? throw new InvalidOperationException("找不到玩家管理输入框")).Text = "SteveA";
                    if (sayBox != null) sayBox.Text = "NoticeA";
                });

                // Switch directly to B
                realWindow.Dispatcher.Invoke(() => realWindow.RunSelfTestOpen(b));
                await Task.Delay(800);

                realWindow.Dispatcher.Invoke(() => realWindow.RunSelfTestTab("players"));
                await Task.Delay(500);
                var snapB = realWindow.Dispatcher.Invoke(() =>
                {
                    var ws = realWindow.SnapshotWorkspace();
                    var playerBox = FindByName<TextBox>(realWindow.WorkspacePageView, "PlayerBox");
                    var sayBox = FindByName<TextBox>(realWindow.WorkspacePageView, "SayBox");
                    realWindow.RunSelfTestTab("console");
                    return (ws, p: playerBox?.Text ?? "<missing>", s: sayBox?.Text ?? "");
                });
                await Task.Delay(300);
                var cmdTextOnB = realWindow.Dispatcher.Invoke(() => FindByName<TextBox>(realWindow.WorkspacePageView, "CommandBox")?.Text ?? "<null>");

                // Switch back to A -> draft A must return, player/say stay cleared
                realWindow.Dispatcher.Invoke(() => realWindow.RunSelfTestOpen(a));
                await Task.Delay(600);
                var cmdTextBackOnA = realWindow.Dispatcher.Invoke(() => FindByName<TextBox>(realWindow.WorkspacePageView, "CommandBox")?.Text ?? "<null>");

                Assert(snapB.ws.CurrentId == b.Id && snapB.p == "" && snapB.s == "" && cmdTextOnB == "" && cmdTextBackOnA == "say only-for-A",
                    "Real-07. 实例 A→B 切换草稿、玩家框与控制台历史隔离",
                    $"B绑定ID={snapB.ws.CurrentId}，B草稿/玩家/公告清空，切回A恢复A草稿「{cmdTextBackOnA}」",
                    $"id={snapB.ws.CurrentId} vs {b.Id}, p='{snapB.p}', s='{snapB.s}', cmdB='{cmdTextOnB}', cmdBackA='{cmdTextBackOnA}'",
                    "Real WPF + Real Java Daemon");
            }

            // =========================================================================
            // PART 2: CONTROLLABLE MOCK RPC + REAL WPF WINDOWS
            // =========================================================================
            await RunMockSuiteAsync(results);
        }
        catch (Exception ex)
        {
            Fail("Suite-Exception", ex.ToString(), "Harness");
        }
        finally
        {
            var sb = new StringBuilder();
            int passCount = results.Count(r => r.Passed);
            int failCount = results.Count(r => !r.Passed);
            sb.AppendLine($"MSL Desktop Acceptance Suite: {passCount} PASSED / {failCount} FAILED (Total {results.Count})");
            sb.AppendLine(new string('-', 72));
            foreach (var r in results)
            {
                sb.AppendLine($"[{(r.Passed ? "PASS" : "FAIL")}] {r.Name} ({r.Mode})");
                sb.AppendLine($"       {r.Detail}");
            }
            File.WriteAllText(Path.Combine(outDir, "acceptance.txt"), sb.ToString(), new UTF8Encoding(false));
            try { await realRpc.CallAsync(["shutdown"], 15_000); } catch { }
            Environment.Exit(failCount > 0 ? 1 : 0);
        }
    }

    private static async Task RunMockSuiteAsync(List<CheckResult> results)
    {
        void Pass(string name, string detail) => results.Add(new CheckResult(name, true, detail, "Real WPF + Mock IRpcClient"));
        void Fail(string name, string detail) => results.Add(new CheckResult(name, false, detail, "Real WPF + Mock IRpcClient"));
        void Assert(bool cond, string name, string okDetail, string failDetail)
        {
            if (cond) Pass(name, okDetail);
            else Fail(name, failDetail);
        }

        // Preserve user's default data-dir pointer before testing PromptChangeDataDir
        string pointerFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MSL", "data-dir.txt");
        bool hadPointer = File.Exists(pointerFile);
        string? prevPointerContent = hadPointer ? File.ReadAllText(pointerFile, Encoding.UTF8) : null;

        try
        {
            await Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var rpc = new MockRpcClient();
                var gate = new TaskCompletionSource<JsonNode?>();
                int calls = 0;
                rpc.Handler = args =>
                {
                    if (args[0] != "vanilla-catalog") return Task.FromResult<JsonNode?>(new JsonArray());
                    calls++;
                    return gate.Task;
                };
                var wizard = new WizardPage(rpc, (_,_) => {}, () => {});
                var first = wizard.RefreshCatalogAsync();
                bool single = calls == 1 && ReferenceEquals(first, wizard.RefreshCatalogAsync());
                gate.SetResult(JsonNode.Parse("""
                    [{"id":"26.3","type":"release"},{"id":"preview","type":"snapshot"},
                     {"id":"alpha","type":"old_alpha"},{"id":"24w14potato","type":"snapshot"}]
                    """));
                await first;
                var release = wizard.ReleaseListHost.Children[0];
                wizard.ExpSnapshot.IsExpanded = wizard.ExpOld.IsExpanded = wizard.ExpAprilFools.IsExpanded = true;
                bool groups = wizard.SnapshotListHost.Children.Count == 1 && wizard.OldListHost.Children.Count == 1
                    && wizard.AprilFoolsListHost.Children.Count == 1 && wizard.VersionStatusText.Text.Contains("4 个版本");
                gate = new();
                var refresh = wizard.RefreshCatalogAsync();
                wizard.SwitchSection("copy", false);
                gate.SetResult(new JsonArray("26.4",null));
                await refresh;
                bool preserved = wizard.CatalogState == WizardPage.RefreshState.Failed &&
                    wizard.CopyPanel.Visibility == Visibility.Visible && wizard.ReleaseListHost.Children[0] == release;
                wizard.SwitchSection("official", false);
                wizard.OpenVersionStep2ById("26.3");
                wizard.NameBox.Text = "draft";
                gate = new();
                foreach (var bad in new[] { """{"type":"bad"}""", "{}", """{"type":"release","releaseTime":"invalid"}""" })
                {
                    var item = JsonNode.Parse(bad)!;
                    item["id"] = "bad";
                    gate.SetResult(new JsonArray(JsonNode.Parse("""{"id":"26.4","type":"release"}"""),item));
                    await wizard.RefreshCatalogAsync();
                    preserved &= wizard.CatalogState == WizardPage.RefreshState.Failed && wizard.ReleaseListHost.Children[0] == release;
                    gate = new();
                }
                gate.SetResult(JsonNode.Parse("""[{"id":"26.4","type":"release"},{"id":"26.3","type":"release"}]"""));
                await wizard.RefreshCatalogAsync();
                Assert(single && groups && preserved && calls == 6 && wizard.LatestVersionText.Text == "26.4"
                    && wizard.NameBox.Text == "draft" && wizard.SelectedMcVersionText.Text == "26.3",
                    "009 目录刷新互斥、分组、失败保留、导航及配置", "OK", $"single={single} groups={groups} preserved={preserved} calls={calls}");

                foreach (var version in new[] { "26.2", "26.3" })
                {
                    var registry = new CommandCompletion(version,"vanilla",["OnlineA"]);
                    bool Has(string input,string candidate) => registry.Suggest(input,input.Length)?.Values.Contains(candidate) == true;
                    var middle = registry.Suggest("/ga creative @a",3);
                    bool correct = Has("/execute as @a run ga","gamemode") && Has("/execute if entity @a run ga","gamerule")
                        && !Has("/gamemode invalid ","OnlineA") && Has("/ga","gamemode") && Has("/ga","gamerule") && Has("/gamemode ","creative")
                        && Has("/gamemode creative ","OnlineA") && Has("/gamerule advance_time ","true")
                        && Has("/give @a[nbt={tag:\"a b\"}] minecraft:sto","minecraft:stone")
                        && Has("/setblock ~ ~ ~ sto","stone") && Has("/summon zom","zombie")
                        && Has("/effect give @a sp","speed") && Has("/enchant @p sha","sharpness")
                        && Has("/execute in ","overworld") && Has("/time set ","day")
                        && middle is { Start: 1, End: 3 } && !Has("/ga","give")
                        && CommandCompletion.Normalize("/say  \"你好\"") == "say  \"你好\""
                        && CommandCompletion.Normalize("list\nstop") == null && CommandCompletion.Normalize("/") == null;
                    Assert(correct, $"010 指令树、资源及单行校验 {version}", "OK", "Unexpected completion");
                }
            }).Task.Unwrap();
            // 1. Safe-exit: shutdown failure, timeout, single-submission guard, and eventual success
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await FlushUiAsync();

                var shutdownGate = new TaskCompletionSource<JsonNode?>();
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "shutdown") return shutdownGate.Task;
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                // Open modal & submit shutdown
                w.RequestSafeExit();
                await FlushUiAsync();
                Click(FindButtonByText(w.OverlayHostView, "保存并退出")!);
                await FlushUiAsync();

                // Duplicate trigger while waiting must NOT submit a second shutdown
                w.RequestSafeExit();
                w.Close();
                await FlushUiAsync();
                int shutdownCallsWhilePending = mock.Calls.Count(c => c.Length > 0 && c[0] == "shutdown");

                // Fail shutdown explicitly
                shutdownGate.SetException(new InvalidOperationException("模拟停服异常：世界保存失败"));
                await Task.Delay(120);
                await FlushUiAsync();
                string errText = CollectAllText(w.OverlayHostView);
                bool stayedOpenOnFail = !w.IsAllowCloseSet && w.ModalCount == 1 && errText.Contains("模拟停服异常");

                // Retry and trigger TimeoutException
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "shutdown") return Task.FromException<JsonNode?>(new TimeoutException("停服等待超时"));
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };
                Click(FindButtonByText(w.OverlayHostView, "保存并退出")!);
                await Task.Delay(120);
                await FlushUiAsync();
                string timeoutText = CollectAllText(w.OverlayHostView);
                bool stayedOpenOnTimeout = !w.IsAllowCloseSet && w.ModalCount == 1 && timeoutText.Contains("超时");

                // Retry and succeed -> _allowClose = true, closes cleanly without another modal
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "shutdown") return Task.FromResult<JsonNode?>(JsonNode.Parse("{\"stopped\":true}"));
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };
                Click(FindButtonByText(w.OverlayHostView, "保存并退出")!);
                await Task.Delay(150);
                await FlushUiAsync();
                bool closedCleanly = w.IsAllowCloseSet && !w.IsVisible;

                Assert(shutdownCallsWhilePending == 1 && stayedOpenOnFail && stayedOpenOnTimeout && closedCleanly,
                    "Mock-01. 安全退出：单次提交、停服失败/超时阻断并可重试、成功关闭不二次弹窗",
                    $"pendingShutdownCalls={shutdownCallsWhilePending}, failBlocked={stayedOpenOnFail}, timeoutBlocked={stayedOpenOnTimeout}, closedCleanly={closedCleanly}",
                    $"calls={shutdownCallsWhilePending}, fail={stayedOpenOnFail}, timeout={stayedOpenOnTimeout}, closed={closedCleanly}");
            }).Task.Unwrap();

            // 2. Change data dir: shutdown failure preserves current session and clearly reports whether new dir saved
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "shutdown") return Task.FromException<JsonNode?>(new InvalidOperationException("停服拒绝：进程占用"));
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };
                string tempDir = Path.Combine(Path.GetTempPath(), "msl-mock-dir-test");
                w.RunSelfTestChangeDataDir(tempDir);
                await FlushUiAsync();
                var switchBtn = FindButtonByText(w.OverlayHostView, "安全停止并立即切换");
                Click(switchBtn!);
                await Task.Delay(150);
                await FlushUiAsync();
                string modalTxt = CollectAllText(w.OverlayHostView);
                bool ok = !w.IsAllowCloseSet && w.IsVisible && modalTxt.Contains("已留在当前会话") && modalTxt.Contains("新的默认目录") && modalTxt.Contains("已保存");
                Click(FindButtonByText(w.OverlayHostView, "稍后手动重启")!);
                await w.CloseCleanlyForTestAsync(mock);
                Assert(ok,
                    "Mock-02. 更改数据目录切换停服失败保留当前会话并明确提示目录保存状态",
                    "停服失败后留在当前窗口，明确提示「新的默认目录…已保存」并保留当前会话",
                    $"allowClose={w.IsAllowCloseSet}, visible={w.IsVisible}, text={modalTxt}");
            }).Task.Unwrap();

            // 3. ConfigView: A -> B delayed B + late A + error retry + A -> B -> A + dirty prompt
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var a = MockRpcClient.InstanceA;
                var b = MockRpcClient.InstanceB;
                TaskCompletionSource<JsonNode?>? tcsConfigA = null;
                TaskCompletionSource<JsonNode?>? tcsConfigB = null;
                bool bShouldFailOnce = true;

                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length > 0 && args[0] == "logs") return Task.FromResult<JsonNode?>(new JsonArray("line"));
                    if (args.Length >= 2 && args[0] == "config-get")
                    {
                        if (args[1] == a.Id && tcsConfigA != null) return tcsConfigA.Task;
                        if (args[1] == b.Id && tcsConfigB != null) return tcsConfigB.Task;
                        return Task.FromResult<JsonNode?>(MockRpcClient.ConfigFor(args[1]));
                    }
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(120);

                tcsConfigA = new TaskCompletionSource<JsonNode?>();
                tcsConfigB = new TaskCompletionSource<JsonNode?>();

                // Open A on config tab (pending A load), wait for primary exit swap, then switch to B (pending B load)
                w.RunSelfTestOpen(a);
                await Task.Delay(320);
                w.RunSelfTestTab("config");
                await Task.Delay(260);
                await FlushUiAsync();
                w.RunSelfTestOpen(b);
                await Task.Delay(260);
                await FlushUiAsync();

                var saveBtn = FindByName<Button>(w.WorkspacePageView, "SaveConfigBtn");
                bool disabledWhileBLoading = saveBtn != null && !saveBtn.IsEnabled;

                // Resolve A late -> must NOT enable save or pollute B
                tcsConfigA.SetResult(MockRpcClient.ConfigFor(a.Id, "STALE_A_MOTD"));
                await Task.Delay(100);
                await FlushUiAsync();
                string textAfterLateA = CollectAllText(w.WorkspacePageView);
                bool lateAIgnored = saveBtn != null && !saveBtn.IsEnabled && !textAfterLateA.Contains("STALE_A_MOTD");

                // Resolve B with failure -> retry button appears, SaveConfigBtn stays disabled
                if (bShouldFailOnce)
                {
                    bShouldFailOnce = false;
                    tcsConfigB.SetException(new InvalidOperationException("模拟读取配置失败"));
                }
                await Task.Delay(100);
                await FlushUiAsync();
                var retryBtn = FindButtonByText(w.WorkspacePageView, "重新读取");
                bool errorHasRetry = retryBtn != null && saveBtn != null && !saveBtn.IsEnabled;

                // Retry B cleanly
                tcsConfigB = null; // immediate success for B
                Click(retryBtn!);
                await Task.Delay(120);
                await FlushUiAsync();
                string textAfterBLoad = CollectAllText(w.WorkspacePageView);
                // A clean reload must not be submittable until the first edit.
                var reloaded = FindByName<TextBox>(w.WorkspacePageView, "MotdBox")!;
                bool cleanB = saveBtn is { IsEnabled: false } && textAfterBLoad.Contains("MOTD_B") && reloaded.Text == "MOTD_B";
                reloaded.Text = "EDIT_B";
                bool bLoadedOk = cleanB && saveBtn is { IsEnabled: true };
                FindAll<ConfigView>(w.WorkspacePageView).First().DiscardCurrentDraft();

                // Verify A -> B -> A fast flip ignores late B response
                tcsConfigB = new TaskCompletionSource<JsonNode?>();
                tcsConfigA = null;
                w.RunSelfTestOpen(b);
                await FlushUiAsync();
                w.RunSelfTestOpen(a);
                await Task.Delay(120);
                tcsConfigB.SetResult(MockRpcClient.ConfigFor(b.Id, "LATE_B_SHOULD_NOT_SHOW"));
                await Task.Delay(100);
                await FlushUiAsync();
                bool abaSafe = !CollectAllText(w.WorkspacePageView).Contains("LATE_B_SHOULD_NOT_SHOW");

                // Verify dirty config prompt when A is edited and switcher triggers B
                var motdBox = FindByName<TextBox>(w.WorkspacePageView, "MotdBox");
                var statusLbl = FindByName<TextBlock>(w.WorkspacePageView, "ConfigStatusText");
                if (motdBox != null) motdBox.Text = "MODIFIED_A";
                w.WorkspacePageView.RequestSwitchTo(b);
                await FlushUiAsync();
                bool dirtyPromptShown = w.ModalCount == 1 && CollectAllText(w.OverlayHostView).Contains("未保存");
                bool dirtyBtnClicked = Click(FindButtonByText(w.OverlayHostView, "放弃修改并切换") ?? FindButtonByText(w.OverlayHostView, "取消"));
                await FlushUiAsync();

                await w.CloseCleanlyForTestAsync(mock);
                Assert(disabledWhileBLoading && lateAIgnored && errorHasRetry && bLoadedOk && abaSafe && dirtyPromptShown && dirtyBtnClicked,
                    "Mock-03. 配置页：切换禁保存、延迟旧响应屏蔽、失败重试、A→B→A 竞态、脏表单提示",
                    "B未加载前禁用保存；A延迟返回被忽略；失败显重试；A→B→A无串服；未保存修改弹出确认框",
                    $"disabledB={disabledWhileBLoading}, lateAIgnored={lateAIgnored}, retry={errorHasRetry}, bOk={bLoadedOk}, aba={abaSafe}, dirty={dirtyPromptShown}, clicked={dirtyBtnClicked}, motd={motdBox?.Text}, cfgStatus={statusLbl?.Text}");
            }).Task.Unwrap();

            // 4. BackupsView: clear & disable on switch, confirm modal target-change guard
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var a = MockRpcClient.InstanceA;
                var b = MockRpcClient.InstanceB;
                TaskCompletionSource<JsonNode?>? tcsBackupB = null;

                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length >= 2 && args[0] == "backup-list")
                    {
                        if (args[1] == b.Id && tcsBackupB != null) return tcsBackupB.Task;
                        string file = args[1] == a.Id ? "backup-A.zip" : "backup-B.zip";
                        return Task.FromResult<JsonNode?>(new JsonArray(new JsonObject
                        {
                            ["file"] = file, ["sizeBytes"] = 1024L, ["createdAt"] = "2026-12-10", ["worldName"] = "world", ["note"] = ""
                        }));
                    }
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(120);
                w.RunSelfTestOpen(a);
                await Task.Delay(320);
                w.RunSelfTestTab("backups");
                await Task.Delay(260);

                tcsBackupB = new TaskCompletionSource<JsonNode?>();
                w.RunSelfTestOpen(b);
                await Task.Delay(260);
                await FlushUiAsync();
                var restoreBtn = FindByName<Button>(w.WorkspacePageView, "RestoreBackupBtn");
                var deleteBtn = FindByName<Button>(w.WorkspacePageView, "DeleteBackupBtn");
                bool disabledDuringLoad = restoreBtn != null && !restoreBtn.IsEnabled && deleteBtn != null && !deleteBtn.IsEnabled;

                tcsBackupB.SetResult(new JsonArray(new JsonObject
                {
                    ["file"] = "backup-B.zip", ["sizeBytes"] = 2048L, ["createdAt"] = "2026-12-10", ["worldName"] = "world", ["note"] = ""
                }));
                await Task.Delay(120);
                await FlushUiAsync();

                var backupList = FindByName<ListBox>(w.WorkspacePageView, "BackupListBox");
                bool disabledWithoutSelection = restoreBtn != null && deleteBtn != null && !restoreBtn.IsEnabled && !deleteBtn.IsEnabled;
                if (backupList != null && backupList.Items.Count > 0) backupList.SelectedIndex = 0;
                await FlushUiAsync();
                bool enabledWithSelection = restoreBtn != null && deleteBtn != null && restoreBtn.IsEnabled && deleteBtn.IsEnabled;

                // Click Delete -> modal shows instance B and backup-B.zip -> switch to A while modal open -> confirm must abort
                Click(deleteBtn);
                await FlushUiAsync();
                string confirmText = CollectAllText(w.OverlayHostView);
                bool modalHasNames = w.ModalCount == 1 && confirmText.Contains("实例B") && confirmText.Contains("backup-B.zip");
                w.RunSelfTestOpen(a);
                await Task.Delay(100);
                var confirmDelBtn = FindButtonByText(w.OverlayHostView, "删除");
                Click(confirmDelBtn);
                await Task.Delay(100);
                await FlushUiAsync();
                bool deleteBlockedOnTargetChange = confirmDelBtn != null && !mock.Calls.Any(c => c.Length > 0 && c[0] == "backup-delete");

                await w.CloseCleanlyForTestAsync(mock);
                Assert(disabledDuringLoad && disabledWithoutSelection && enabledWithSelection && modalHasNames && deleteBlockedOnTargetChange,
                    "Mock-04. 备份页：切换禁用、未选禁用、确认框含实例与备份名、弹窗期间切换取消提交",
                    "切换清空列表并禁用恢复/删除，确认框展示目标信息，目标变更后取消提交未发送 backup-delete",
                    $"loadDis={disabledDuringLoad}, unselDis={disabledWithoutSelection}, selEn={enabledWithSelection}, names={modalHasNames}, aborted={deleteBlockedOnTargetChange}");
            }).Task.Unwrap();

            // 5. ResourcesView: switching Modrinth project clears old versions & prevents Project B + Project A version
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var a = MockRpcClient.InstanceA;
                var projATcs = new TaskCompletionSource<JsonNode?>();
                var projBTcs = new TaskCompletionSource<JsonNode?>();

                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length > 0 && args[0] == "modrinth-search")
                    {
                        return Task.FromResult<JsonNode?>(new JsonArray(
                            new JsonObject { ["project_id"] = "proj-A", ["title"] = "ModA", ["description"] = "A", ["downloads"] = 100L, ["server_side"] = "required" },
                            new JsonObject { ["project_id"] = "proj-B", ["title"] = "ModB", ["description"] = "B", ["downloads"] = 200L, ["server_side"] = "required" }));
                    }
                    if (args.Length >= 2 && args[0] == "modrinth-versions")
                    {
                        if (args[1] == "proj-A") return projATcs.Task;
                        if (args[1] == "proj-B") return projBTcs.Task;
                    }
                    return Task.FromResult<JsonNode?>(new JsonArray());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(120);
                w.RunSelfTestOpen(a);
                await Task.Delay(320);
                w.RunSelfTestTab("resources");
                await Task.Delay(260);

                var tabMarket = FindByName<RadioButton>(w.WorkspacePageView, "TabMarket");
                if (tabMarket != null) tabMarket.IsChecked = true;
                await FlushUiAsync();
                var searchBox = FindByName<TextBox>(w.WorkspacePageView, "SearchBox");
                if (searchBox != null) searchBox.Text = "sodium";
                Click(FindByName<Button>(w.WorkspacePageView, "SearchMarketBtn"));
                await Task.Delay(120);
                await FlushUiAsync();

                var resultsList = FindByName<ListBox>(w.WorkspacePageView, "SearchListBox");
                var releaseCombo = FindByName<ComboBox>(w.WorkspacePageView, "ReleaseCombo");
                var installBtn = FindByName<Button>(w.WorkspacePageView, "InstallMarketBtn");

                if (resultsList != null && resultsList.Items.Count >= 2)
                {
                    resultsList.SelectedIndex = 0; // proj-A
                    await FlushUiAsync();
                    resultsList.SelectedIndex = 1; // switch immediately to proj-B
                    await FlushUiAsync();
                }
                bool clearedAndDisabled = releaseCombo != null && releaseCombo.Items.Count == 0 && installBtn != null && !installBtn.IsEnabled;

                // Resolve stale proj-A -> MUST NOT populate proj-B UI
                projATcs.SetResult(new JsonArray(new JsonObject { ["id"] = "ver-A-only", ["version_number"] = "1.0-A", ["version_type"] = "release" }));
                await Task.Delay(100);
                await FlushUiAsync();
                bool staleProjAIgnored = releaseCombo != null && releaseCombo.Items.Count == 0 && installBtn != null && !installBtn.IsEnabled;

                // Resolve proj-B cleanly
                projBTcs.SetResult(new JsonArray(new JsonObject { ["id"] = "ver-B-only", ["version_number"] = "2.0-B", ["version_type"] = "release" }));
                await Task.Delay(100);
                await FlushUiAsync();
                bool projBLoaded = releaseCombo != null && releaseCombo.Items.Count == 1;
                if (releaseCombo != null && releaseCombo.Items.Count > 0) releaseCombo.SelectedIndex = 0;
                await FlushUiAsync();
                Click(installBtn);
                await Task.Delay(80);
                var installCall = mock.Calls.LastOrDefault(c => c.Length > 0 && c[0] == "resources-install-async");
                bool rightPairSubmitted = installCall != null && installCall.Contains("proj-B") && installCall.Contains("ver-B-only");

                await w.CloseCleanlyForTestAsync(mock);
                Assert(clearedAndDisabled && staleProjAIgnored && projBLoaded && rightPairSubmitted,
                    "Mock-05. 模组页：切换项目立即清版本禁安装、屏蔽旧项目延迟版本、仅提交 B+B版本",
                    "切换至 proj-B 后清空版本并禁用安装，proj-A 延迟版本被丢弃，最终提交 proj-B + ver-B-only",
                    $"cleared={clearedAndDisabled}, ignoredA={staleProjAIgnored}, bLoaded={projBLoaded}, call={string.Join(",", installCall ?? [])}");
            }).Task.Unwrap();

                // 6. WizardPage (PCL2 style): 4 version categories + horizontal slide to Step 2 + top params & EULA + core check + centered download
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
                {
                    var mock = new MockRpcClient();
                    var fabricTcs = new TaskCompletionSource<JsonNode?>();

                    mock.Handler = args =>
                    {
                        if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(new JsonArray());
                        if (args.Length > 0 && args[0] == "tasks") return Task.FromResult<JsonNode?>(new JsonArray());
                        if (args.Length > 0 && args[0] == "vanilla-catalog")
                        {
                            return Task.FromResult<JsonNode?>(new JsonArray(
                                new JsonObject { ["id"] = "1.21.4", ["type"] = "release", ["releaseTime"] = "2024-12-03T10:12:57+00:00" },
                                new JsonObject { ["id"] = "26.4-pre-3", ["type"] = "snapshot", ["releaseTime"] = "2026-12-01T13:01:00+00:00" },
                                new JsonObject { ["id"] = "b1.7.3", ["type"] = "old_beta", ["releaseTime"] = "2011-07-08T00:00:00+00:00" },
                                new JsonObject { ["id"] = "24w14potato", ["type"] = "snapshot", ["releaseTime"] = "2024-04-01T00:00:00+00:00" }
                            ));
                        }
                        if (args.Length >= 2 && args[0] == "versions")
                        {
                            if (args[1] == "paper") return Task.FromResult<JsonNode?>(new JsonArray("1.21.4"));
                            if (args[1] == "fabric") return fabricTcs.Task;
                            return Task.FromResult<JsonNode?>(new JsonArray());
                        }
                        return Task.FromResult<JsonNode?>(new JsonArray());
                    };

                    var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                    w.Show();
                    w.RunSelfTestStep("wizard");
                    await Task.Delay(350);
                    await FlushUiAsync();

                    var expRel = FindByName<Expander>(w.WizardPageView, "ExpRelease")!;
                    var expSnap = FindByName<Expander>(w.WizardPageView, "ExpSnapshot")!;
                    var expOld = FindByName<Expander>(w.WizardPageView, "ExpOld")!;
                    var expApril = FindByName<Expander>(w.WizardPageView, "ExpAprilFools")!;
                    var relHost = FindByName<StackPanel>(w.WizardPageView, "ReleaseListHost")!;
                    bool categoriesOk = expRel.IsExpanded && !expSnap.IsExpanded && !expOld.IsExpanded && !expApril.IsExpanded
                        && (expRel.Header?.ToString() ?? "") == "正式版"
                        && (expSnap.Header?.ToString() ?? "") == "预览版"
                        && (expOld.Header?.ToString() ?? "") == "远古版"
                        && (expApril.Header?.ToString() ?? "") == "愚人节版"
                        && relHost.Children.Count == 1;

                    // Click version -> horizontal slide to Step 2
                    w.WizardPageView.OpenVersionStep2ById("1.21.4");
                    await Task.Delay(350);
                    await FlushUiAsync();

                    var step1 = FindByName<StackPanel>(w.WizardPageView, "Step1VersionsView")!;
                    var step2 = FindByName<StackPanel>(w.WizardPageView, "Step2ConfigView")!;
                    var submitBtn = FindByName<Button>(w.WizardPageView, "SubmitOfficialBtn")!;
                    var eulaCheck = FindByName<CheckBox>(w.WizardPageView, "OfficialEulaCheck")!;
                    var nameBox = FindByName<TextBox>(w.WizardPageView, "NameBox")!;
                    bool step2Entered = step2.Visibility == Visibility.Visible && step1.Visibility == Visibility.Collapsed;
                    bool disabledWithoutEula = !submitBtn.IsEnabled;
                    bool autoNameVanilla = nameBox.Text == "1.21.4 原版";

                    // Resolve fabric compatibility, check EULA, select Fabric card, verify auto-name, submit download
                    fabricTcs.SetResult(new JsonArray("1.21.4"));
                    await Task.Delay(120);
                    await FlushUiAsync();
                    eulaCheck.IsChecked = true;
                    await FlushUiAsync();
                    bool enabledWithEula = submitBtn.IsEnabled;

                    var corePanel = FindByName<StackPanel>(w.WizardPageView, "CoreCardsPanel")!;
                    var fabricCard = corePanel.Children.OfType<Border>().FirstOrDefault(b => CollectAllText(b).Contains("Fabric"));
                    if (fabricCard != null)
                    {
                        fabricCard.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                    }
                    await FlushUiAsync();
                    bool autoNameFabric = nameBox.Text == "1.21.4 Fabric";
                    Click(submitBtn);
                    await Task.Delay(100);

                    var installCall = mock.Calls.LastOrDefault(c => c.Length > 0 && c[0] == "install-async");
                    bool submittedFabric = installCall != null && installCall.Contains("fabric") && installCall.Contains("1.21.4") && installCall.Contains("1.21.4 Fabric");

                    await w.CloseCleanlyForTestAsync(mock);
                    Assert(categoriesOk && step2Entered && disabledWithoutEula && enabledWithEula && autoNameVanilla && autoNameFabric && submittedFabric,
                        "Mock-06. 新建向导(PCL2风)：四分类方块图标、版本+核心自动命名、左滑进核心页与居中开始下载",
                        $"cats={categoriesOk}, autoName={autoNameVanilla && autoNameFabric} ('{nameBox.Text}'), eulaGate={disabledWithoutEula && enabledWithEula}, call={string.Join(",", installCall ?? [])}",
                        $"cats={categoriesOk}, step2={step2Entered}, nameVanilla={autoNameVanilla}, nameFabric={autoNameFabric} ('{nameBox.Text}'), disNoEula={disabledWithoutEula}, enEula={enabledWithEula}, sub={submittedFabric}");
                }).Task.Unwrap();

            // 7. Instance Switcher poll preserves dropdown open state & handles disappearing/empty list
            // 8. InstancesPage initial [] Empty state, disconnect Error + Retry, TaskDrawer cancel error
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                JsonNode? currentList = new JsonArray(); // initial empty []!
                bool disconnect = false;
                var cancelTcs = new TaskCompletionSource<JsonNode?>();

                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list")
                    {
                        if (disconnect) return Task.FromException<JsonNode?>(new InvalidOperationException("模拟后台连接断开"));
                        return Task.FromResult<JsonNode?>(currentList?.DeepClone());
                    }
                    if (args.Length > 0 && args[0] == "tasks")
                    {
                        return Task.FromResult<JsonNode?>(new JsonArray(new JsonObject
                        {
                            ["id"] = "t1",
                            ["type"] = "install",
                            ["title"] = "模拟安装任务",
                            ["state"] = "RUNNING",
                            ["progress"] = 0.4,
                            ["stage"] = "进行中",
                            ["error"] = ""
                        }));
                    }
                    if (args.Length > 0 && args[0] == "task-cancel") return cancelTcs.Task;
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(150);
                await FlushUiAsync();

                // Initial [] must show Empty state (not stuck on 正在读取)
                string initialSummary = w.InstancesPageView.SummaryText.Text;
                string bodyText = CollectAllText(w.InstancesPageView);
                bool emptyRendered = initialSummary.Contains("还没有创建") && bodyText.Contains("新建");

                // Load A & B, open switcher dropdown, poll unchanged -> stays open
                currentList = MockRpcClient.DefaultInstancesJson();
                await w.RefreshAllAsync();
                w.RunSelfTestOpen(MockRpcClient.InstanceB);
                await Task.Delay(100);
                var switcher = FindByName<ComboBox>(w.WorkspacePageView, "InstanceSwitcher");
                switcher!.IsDropDownOpen = true;
                await FlushUiAsync();
                await w.RefreshAllAsync();
                await FlushUiAsync();
                bool dropdownKeptOpen = switcher.IsDropDownOpen && w.SnapshotWorkspace().CurrentId == MockRpcClient.InstanceB.Id;
                switcher.IsDropDownOpen = false;

                // Remove B while open -> unbinds cleanly
                currentList = new JsonArray(MockRpcClient.InstanceARaw());
                await w.RefreshAllAsync();
                await FlushUiAsync();
                var startBtn = FindByName<Button>(w.WorkspacePageView, "StartBtn");
                bool unboundWhenMissing = !startBtn!.IsEnabled;

                // Disconnect on Instances page -> Error card + Retry -> Reconnect
                w.RunSelfTestStep("instances");
                disconnect = true;
                await w.RefreshAllAsync();
                await FlushUiAsync();
                var retryHomeBtn = FindButtonByText(w.InstancesPageView, "重试");
                bool errorShown = retryHomeBtn != null && w.InstancesPageView.SummaryText.Text.Contains("连接本地后台失败");
                disconnect = false;
                Click(retryHomeBtn!);
                await Task.Delay(120);
                await FlushUiAsync();
                bool recovered = w.InstancesPageView.SummaryText.Text.Contains("共 1 个");

                // Task cancel failure in relocated bottom-left TaskFeedOverlay: button says 正在取消…, on error restores button + logs into chronological feed
                w.RunSelfTestOpenTaskFeed();
                await FlushUiAsync();
                bool taskFeedVisible = w.IsTaskFeedOpen;
                await w.PollTasksAsync();
                await FlushUiAsync();
                var cancelTaskBtn = FindButtonByText(w.TaskListPanelView, "取消");
                Click(cancelTaskBtn!);
                await FlushUiAsync();
                bool showsCancelling = (cancelTaskBtn!.Content?.ToString() ?? "").Contains("正在取消") && !cancelTaskBtn.IsEnabled;
                cancelTcs.SetException(new InvalidOperationException("模拟取消失败"));
                await Task.Delay(120);
                await FlushUiAsync();
                bool restoredOnCancelFail = cancelTaskBtn.IsEnabled && (cancelTaskBtn.Content?.ToString() ?? "") == "取消" && w.StatusBarText.Contains("取消任务失败");
                var originalHandler = mock.Handler;
                var pending = new TaskCompletionSource<JsonNode?>();
                mock.Handler = args => args[0] == "tasks" ? pending.Task : originalHandler!(args);
                var poll = w.PollTasksAsync();
                bool shared = ReferenceEquals(poll, w.PollTasksAsync());
                pending.SetException(new TimeoutException());
                await poll;
                bool stale = w.StatusBarText.Contains("任务同步中断") &&
                    ReferenceEquals(cancelTaskBtn, FindButtonByText(w.TaskListPanelView, "取消"));
                mock.Handler = originalHandler;
                await w.PollTasksAsync();
                bool reused = ReferenceEquals(cancelTaskBtn, FindButtonByText(w.TaskListPanelView, "取消"));
                mock.Handler = args => args[0] == "task-cancel"
                    ? Task.FromResult<JsonNode?>(JsonNode.Parse("""{"id":"t1","state":"CANCELLED"}"""))
                    : originalHandler!(args);
                Click(cancelTaskBtn!);
                await FlushUiAsync();
                bool cancelled = FindButtonByText(w.TaskListPanelView, "取消") == null;
                await w.PollTasksAsync();
                Assert(shared && stale && reused && cancelled && !w.StatusBarText.Contains("任务同步中断") &&
                    FindButtonByText(w.TaskListPanelView, "取消") == null,
                    "任务轮询互斥、断线恢复、复用及取消终态保护", "OK",
                    $"shared={shared} stale={stale} reused={reused} cancelled={cancelled}");
                w.RunSelfTestCloseTaskFeed();

                await w.CloseCleanlyForTestAsync(mock);
                Assert(emptyRendered && dropdownKeptOpen && unboundWhenMissing && errorShown && recovered && taskFeedVisible && showsCancelling && restoredOnCancelFail,
                    "Mock-07. 空列表首帧、断连重试、下拉轮询保活/失踪解绑、左下角任务与消息全屏展开及取消失败回滚",
                    $"empty={emptyRendered}, dropdown={dropdownKeptOpen}, unbind={unboundWhenMissing}, retryOk={errorShown && recovered}, feed={taskFeedVisible}, taskFail={showsCancelling && restoredOnCancelFail}",
                    $"empty={emptyRendered}, dropdown={dropdownKeptOpen}, unbind={unboundWhenMissing}, err={errorShown}, rec={recovered}, feed={taskFeedVisible}, cancelling={showsCancelling}, restored={restoredOnCancelFail}");
            }).Task.Unwrap();

            // 8. PCL2-style two-phase motion: Settings order/settle, 15-instance viewport culling + sidebar easing, rapid click during log streaming
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var fifteen = new JsonArray();
                for (int i = 1; i <= 15; i++)
                {
                    fifteen.Add(new JsonObject
                    {
                        ["instance"] = new JsonObject
                        {
                            ["id"] = $"00000000-0000-0000-0000-{i:D12}",
                            ["name"] = $"服务器-{i:D2}",
                            ["provider"] = i % 2 == 0 ? "fabric" : "paper",
                            ["version"] = "1.21.1",
                            ["javaMajor"] = 21,
                            ["port"] = 25565 + i,
                            ["memoryMiB"] = 2048
                        },
                        ["status"] = new JsonObject { ["state"] = "STOPPED", ["address"] = "" },
                        ["eula"] = true,
                        ["serverIp"] = "127.0.0.1"
                    });
                }

                int logTick = 0;
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(fifteen.DeepClone());
                    if (args.Length > 0 && args[0] == "tasks") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length > 0 && args[0] == "logs")
                    {
                        logTick++;
                        return Task.FromResult<JsonNode?>(new JsonArray($"[INFO] tick {logTick}"));
                    }
                    if (args.Length > 0 && args[0] == "runtimes") return Task.FromResult<JsonNode?>(new JsonArray());
                    return Task.FromResult<JsonNode?>(new JsonArray());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(500);
                await FlushUiAsync();

                // Scenario A: 15 instances in expanded 460 DIP left sidebar -> off-viewport cards are culled
                var leftNavPanel = FindByName<StackPanel>(w, "LeftNavPanel")!;
                var leftNavScroller = FindByName<ScrollViewer>(w, "LeftNavScroller")!;
                var leftSidebar = FindByName<Border>(w, "LeftSidebar")!;
                leftSidebar.UpdateLayout();
                var allInstModules = leftNavPanel.Children.OfType<FrameworkElement>().ToList();
                var visibleRows = UiMotion.CollectVisibleRows(allInstModules, leftNavScroller);
                bool offscreenCulled = allInstModules.Count == 15 && visibleRows.Count < allInstModules.Count && visibleRows.Count >= 2;
                bool instancesSidebar460 = leftSidebar.Visibility == Visibility.Visible && Math.Abs(leftSidebar.ActualWidth - 320) < 2.0;

                // Scenario B: Settings -> Personalization module order + switch to Runtime + settle check
                w.RunSelfTestStep("settings");
                await Task.Delay(550);
                await FlushUiAsync();
                var settingsModules = w.SettingsPageView.GetAnimationModules();
                bool settingsOrderOk = settingsModules.Count >= 3;
                w.SettingsPageView.SwitchSection("runtime");
                await Task.Delay(550);
                await FlushUiAsync();
                bool settledAtZero = w.SettingsPageView.GetAnimationModules().All(m =>
                    Math.Abs(m.Opacity - 1.0) < 0.01 &&
                    (m.RenderTransform is not TranslateTransform tt || Math.Abs(tt.Y) < 0.01));

                // Sidebar is 144 on Settings, 168 on Wizard, expands to 320 when returning to Instances
                bool sidebarOpenAt188 = leftSidebar.Visibility == Visibility.Visible && Math.Abs(leftSidebar.ActualWidth - 144) < 2.0;
                w.RunSelfTestStep("wizard");
                await Task.Delay(550);
                await FlushUiAsync();
                bool sidebarKept188 = leftSidebar.Visibility == Visibility.Visible && Math.Abs(leftSidebar.ActualWidth - 168) < 2.0;

                // Scenario C: Streaming logs on Workspace -> verify "更换版本" removed + Vanilla disables "模组与插件" + rapid 3-menu click
                var vanillaInst = new InstanceItem(
                    "00000000-0000-0000-0000-999999999999",
                    "原版测试",
                    "vanilla",
                    "1.21.4",
                    21,
                    25590,
                    2048,
                    "STOPPED",
                    true,
                    "127.0.0.1",
                    "",
                    "",
                    "",
                    "",
                    "");
                w.RunSelfTestOpen(vanillaInst);
                await Task.Delay(350);
                bool vanillaDisablesResources = !w.IsWorkspaceNavEnabled("resources");

                var firstInst = InstanceItem.FromJson(fifteen[0]!);
                w.RunSelfTestOpen(firstInst);
                await Task.Delay(550);
                await w.PollLogsAsync();
                bool noSwitchVersionTab = !w.WorkspaceNavKeys().Contains("switch_version")
                    && leftNavPanel.Children.Count == 6
                    && leftNavPanel.Children.OfType<RadioButton>().Select(r => r.Content?.ToString())
                        .SequenceEqual(new[]{"控制台","联机","模组与插件","世界管理","服务器设置","玩家管理"})
                    && leftNavPanel.Children[0] is RadioButton firstRb
                    && (firstRb.Content?.ToString() ?? "") == "控制台"
                    && w.IsWorkspaceNavEnabled("resources");

                // Scenario D: All 4 themes x Light/Dark Contrast >= 4.5:1 + UiSettings persistence
                double minLightAll = double.MaxValue, minDarkAll = double.MaxValue;
                foreach (var p in ThemeManager.Palettes)
                {
                    w.RunSelfTestApplyTheme(ThemeModePreference.Light, p.Id);
                    minLightAll = Math.Min(minLightAll, ThemeAudit.MinRatio(System.Windows.Application.Current.Resources));
                    w.RunSelfTestApplyTheme(ThemeModePreference.Dark, p.Id);
                    minDarkAll = Math.Min(minDarkAll, ThemeAudit.MinRatio(System.Windows.Application.Current.Resources));
                }
                w.RunSelfTestApplyTheme(ThemeModePreference.Light, AccentSchemeId.SkyBlue);

                string tmpSettingsDir = Path.Combine(Path.GetTempPath(), "msl-theme-settings-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tmpSettingsDir);
                File.WriteAllText(Path.Combine(tmpSettingsDir, "ui-settings.json"), "{\"ThemeMode\":\"Dark\",\"AccentScheme\":\"Emerald\"}");
                var loadedTheme = UiSettings.Load(tmpSettingsDir);
                Directory.Delete(tmpSettingsDir, recursive: true);
                bool allThemesAuditOk = minLightAll >= 4.5 && minDarkAll >= 4.5 && loadedTheme.ThemeMode == ThemeModePreference.Dark && loadedTheme.AccentScheme == AccentSchemeId.Emerald;

                // Rapid secondary menu switches (network -> backups -> config) + CopyAddress non-mutating check + mode icon check
                w.RunSelfTestTab("network");
                await Task.Delay(250);
                var modeHost = FindByName<ContentControl>(w.WorkspacePageView, "ConfigModeBadgeHost");
                bool modeBadgeHasIcon = modeHost != null && FindAll<System.Windows.Shapes.Path>(modeHost).Any();
                var copyBtn = FindButtonByText(w.WorkspacePageView, "复制地址");
                if (copyBtn != null) Click(copyBtn);

                w.RunSelfTestTab("backups");
                w.RunSelfTestTab("config");
                await Task.Delay(450);
                bool rapidSecondarySettledOnConfig = w.ActiveTabKey() == "config";
                bool noAccidentalMutate = !mock.Calls.Any(c => c.Length > 0 && c[0] is "start" or "network-set" or "install-async");

                w.RunSelfTestStep("settings");
                bool disabledDuringExit = !w.WorkspacePageView.IsHitTestVisible || !UiMotion.AnimationsEnabled;
                w.RunSelfTestStep("wizard");
                w.RunSelfTestStep("instances");
                await Task.Delay(650);
                await FlushUiAsync();

                var contentHost = FindByName<Grid>(w, "ContentHost")!;
                bool lastTargetWins = contentHost.Children.Count == 1 && ReferenceEquals(contentHost.Children[0], w.InstancesPageView);
                bool sidebarUnifiedWithInstances = leftSidebar.Visibility == Visibility.Visible && Math.Abs(leftSidebar.ActualWidth - 320) < 2.0 && leftNavPanel.Children.Count == 15;
                bool workspaceRestoredHitTest = w.WorkspacePageView.IsHitTestVisible;

                await w.CloseCleanlyForTestAsync(mock);
                Assert(offscreenCulled && instancesSidebar460 && settingsOrderOk && settledAtZero && sidebarOpenAt188 && sidebarKept188 && vanillaDisablesResources && noSwitchVersionTab && allThemesAuditOk && modeBadgeHasIcon && rapidSecondarySettledOnConfig && noAccidentalMutate && disabledDuringExit && lastTargetWins && sidebarUnifiedWithInstances && workspaceRestoredHitTest,
                    "Mock-08. 四套主题(浅/深)对比度与持久化、PCL2 进退场、连切一/二级导航、不误触启停与联机图标表达",
                    $"minLightAll={minLightAll:F2}:1, minDarkAll={minDarkAll:F2}:1, modeIcon={modeBadgeHasIcon}, rapidSub={rapidSecondarySettledOnConfig}, safeClick={noAccidentalMutate}, lastWins={lastTargetWins}",
                    $"culled={offscreenCulled}({visibleRows.Count}/{allInstModules.Count}), sb460={instancesSidebar460}, order={settingsOrderOk}, settle={settledAtZero}, sb188={sidebarOpenAt188}, sbKeep={sidebarKept188}, vanillaGray={vanillaDisablesResources}, noSwitch={noSwitchVersionTab}, minLight={minLightAll:F2}, minDark={minDarkAll:F2}, saved={loadedTheme.AccentScheme}, modeIcon={modeBadgeHasIcon}, rapidSub={rapidSecondarySettledOnConfig}, safeClick={noAccidentalMutate}, disExit={disabledDuringExit}, lastWins={lastTargetWins}, sbInst={sidebarUnifiedWithInstances}, hit={workspaceRestoredHitTest}");
            }).Task.Unwrap();

            // 9. Animation Handoff Regression Suite (no flash-back, synchronized boundary, rapid click-back, mid-nav task overlay, incremental refresh, unscaled expander)
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                string instState = "STOPPED";
                var mock = new MockRpcClient();
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list")
                    {
                        var aRaw = MockRpcClient.InstanceARaw();
                        aRaw["status"]!["state"] = instState;
                        return Task.FromResult<JsonNode?>(new JsonArray(aRaw, MockRpcClient.InstanceBRaw()));
                    }
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length > 0 && args[0] == "runtimes") return Task.FromResult<JsonNode?>(new JsonArray());
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var prevAnimPref = UiMotion.ForceAnimationsForTest;
                UiMotion.ForceAnimationsForTest = true;
                try
                {
                    var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                    w.Width = 1280;
                    w.Height = 820;
                    w.Show();
                    await w.RefreshAllAsync();
                    await Task.Delay(260);
                    await FlushUiAsync();

                    // 9a. PlayExitModules holds opacity=0 & hitTest=false until ResetAfterSwap (zero flash-back)
                    bool exitDone = false;
                    var exitMods = w.SettingsPageView.GetAnimationModules();
                    w.SettingsPageView.UpdateLayout();
                    var manualHandle = UiMotion.PlayExitModules(w.SettingsPageView, exitMods, null, () => exitDone = true, restoreOnComplete: false);
                    await WaitUntilAsync(async () => { await Task.Delay(20); return exitDone; }, 600);
                    bool heldHiddenBeforeReset = exitDone && !w.SettingsPageView.IsHitTestVisible && exitMods.All(m => m.Opacity < 0.05);
                    manualHandle.ResetAfterSwap();
                    bool restoredAfterSwap = w.SettingsPageView.IsHitTestVisible && exitMods.All(m => Math.Abs(m.Opacity - 1.0) < 0.01);

                    // 9b. Mid-shrink rapid primary click (instances -> settings -> (wait 80ms) -> wizard)
                    var leftSidebar = FindByName<Border>(w, "LeftSidebar")!;
                    var leftNavPanel = FindByName<StackPanel>(w, "LeftNavPanel")!;
                    var contentHost = FindByName<Grid>(w, "ContentHost")!;
                    w.RunSelfTestStep("settings");
                    await Task.Delay(80);
                    w.RunSelfTestStep("wizard");
                    await Task.Delay(560);
                    await FlushUiAsync();
                    double contentTx = contentHost.RenderTransform is TranslateTransform ctt ? ctt.X : 0;
                    bool midShrinkWizardOk = ReferenceEquals(contentHost.Children[0], w.WizardPageView)
                        && Math.Abs(leftSidebar.ActualWidth - 168) < 2.0
                        && Math.Abs(contentTx) < 0.5
                        && w.WizardPageView.GetAnimationModules().All(m => Math.Abs(m.Opacity - 1.0) < 0.01);

                    // 9c. Secondary quick click-back (Settings: personalization -> runtime -> personalization)
                    w.RunSelfTestStep("settings");
                    await Task.Delay(450);
                    await FlushUiAsync();
                    var settingsHeading = FindByName<TextBlock>(w.SettingsPageView, "SectionHeading")!;
                    var personalizationPanel = FindByName<StackPanel>(w.SettingsPageView, "PersonalizationPanel")!;
                    w.SettingsPageView.SwitchSection("runtime");
                    await Task.Delay(25);
                    w.SettingsPageView.SwitchSection("personalization");
                    await Task.Delay(320);
                    await FlushUiAsync();
                    bool settingsClickBackOk = w.SettingsPageView.DisplayedSection == "personalization"
                        && settingsHeading.Text == "外观设置"
                        && personalizationPanel.Visibility == Visibility.Visible
                        && w.SettingsPageView.GetAnimationModules().All(m => Math.Abs(m.Opacity - 1.0) < 0.01);

                    // Wizard quick click-back (official -> mrpack -> official) + Expander unscaled height motion
                    w.RunSelfTestStep("wizard");
                    await Task.Delay(450);
                    await FlushUiAsync();
                    var wizardHeading = FindByName<TextBlock>(w.WizardPageView, "SectionHeading")!;
                    var officialPanel = FindByName<Grid>(w.WizardPageView, "OfficialPanel")!;
                    w.WizardPageView.SwitchSection("mrpack");
                    await Task.Delay(25);
                    w.WizardPageView.SwitchSection("official");
                    await Task.Delay(320);
                    await FlushUiAsync();
                    bool wizardClickBackOk = w.WizardPageView.DisplayedSection == "official"
                        && wizardHeading.Text == "新建服务器"
                        && officialPanel.Visibility == Visibility.Visible;

                    var expSnap = FindByName<Expander>(w.WizardPageView, "ExpSnapshot")!;
                    expSnap.ApplyTemplate();
                    var expHost = expSnap.Template.FindName("ContentHost", expSnap) as Border;
                    var expSlide = expSnap.Template.FindName("ContentSlide", expSnap) as Border;
                    bool expanderNoScaleTransform = expHost != null && expSlide != null
                        && expHost.RenderTransform is not ScaleTransform
                        && expSlide.RenderTransform is not ScaleTransform;
                    expSnap.IsExpanded = true;
                    await Task.Delay(280);
                    await FlushUiAsync();
                    bool expanderExpandedAutoHeight = expHost != null && expHost.Visibility == Visibility.Visible && double.IsNaN(expHost.Height);
                    expSnap.IsExpanded = false;
                    await Task.Delay(260);
                    await FlushUiAsync();
                    bool expanderCollapsedHidden = expHost != null && expHost.Visibility == Visibility.Collapsed;

                    // 9d. Open TaskFeed mid-primary-transition (instances -> settings -> 25ms -> OpenTaskFeed -> CloseTaskFeed)
                    w.RunSelfTestStep("instances");
                    await Task.Delay(500);
                    await FlushUiAsync();
                    w.RunSelfTestStep("settings");
                    await Task.Delay(25);
                    w.RunSelfTestOpenTaskFeed();
                    await Task.Delay(260);
                    await FlushUiAsync();
                    var taskOverlay = FindByName<Border>(w, "TaskFeedOverlay")!;
                    bool taskOverlayNoScale = taskOverlay.RenderTransform is not ScaleTransform && taskOverlay.RenderTransform is not TransformGroup;
                    w.RunSelfTestCloseTaskFeed(animate: true);
                    await Task.Delay(450);
                    await FlushUiAsync();
                    var chChild = contentHost.Children.Count > 0 ? contentHost.Children[0] : null;
                    string taskRestoreDiag = $"open={w.IsTaskFeedOpen},child={chChild?.GetType().Name},sbW={leftSidebar.ActualWidth:F1},sbVis={leftSidebar.Visibility}";
                    bool taskOverlayRestoredSettings = !w.IsTaskFeedOpen
                        && ReferenceEquals(chChild, w.SettingsPageView)
                        && Math.Abs(leftSidebar.ActualWidth - 144) < 2.0;

                    // 9e. Incremental instance state update during entrance preserves Border instance in LeftNavPanel
                    w.RunSelfTestStep("instances");
                    await WaitUntilAsync(async () =>
                    {
                        await Task.Delay(20);
                        return ReferenceEquals(contentHost.Children.Count > 0 ? contentHost.Children[0] : null, w.InstancesPageView)
                            && leftNavPanel.Children.Count == 2;
                    }, 1200);
                    var firstRowObj = leftNavPanel.Children.Count > 0 ? leftNavPanel.Children[0] : null;
                    instState = "RUNNING";
                    await w.RefreshAllAsync();
                    await WaitUntilAsync(async () =>
                    {
                        await Task.Delay(25);
                        return firstRowObj != null
                            && leftNavPanel.Children.Count == 2
                            && ReferenceEquals(firstRowObj, leftNavPanel.Children[0])
                            && CollectAllText(firstRowObj).Contains("停止");
                    }, 1500);
                    await FlushUiAsync();
                    bool rowPreservedInPlace = firstRowObj != null
                        && leftNavPanel.Children.Count == 2
                        && ReferenceEquals(firstRowObj, leftNavPanel.Children[0])
                        && CollectAllText(firstRowObj).Contains("停止");

                    await w.CloseCleanlyForTestAsync(mock);
                    Assert(heldHiddenBeforeReset && restoredAfterSwap && midShrinkWizardOk && settingsClickBackOk && wizardClickBackOk && expanderNoScaleTransform && expanderExpandedAutoHeight && expanderCollapsedHidden && taskOverlayNoScale && taskOverlayRestoredSettings && rowPreservedInPlace,
                        "Mock-09. 转场不闪回、侧栏/正文同步、快速连点回退一致、任务浮层中断安全、列表原位更新与折叠无文字拉伸",
                        "heldHidden=True, midShrinkWizard=True, clickBackSync=True, taskOverlayMidNav=True, rowInPlace=True, expander1to1=True",
                        $"heldHidden={heldHiddenBeforeReset}, restored={restoredAfterSwap}, midShrink={midShrinkWizardOk}, setBack={settingsClickBackOk}, wizBack={wizardClickBackOk}, expNoScale={expanderNoScaleTransform}, expExpand={expanderExpandedAutoHeight}, expCollapse={expanderCollapsedHidden}, taskNoScale={taskOverlayNoScale}, taskRestore={taskOverlayRestoredSettings}({taskRestoreDiag}), rowInPlace={rowPreservedInPlace}(cnt={leftNavPanel.Children.Count})");
                }
                finally
                {
                    UiMotion.ForceAnimationsForTest = prevAnimPref;
                }
            }).Task.Unwrap();

            // 10. Sakura status reset on switch / failure unknown display / out-of-order protection & CANCELLING task state
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var a = MockRpcClient.InstanceA;
                var b = MockRpcClient.InstanceB;
                TaskCompletionSource<JsonNode?>? tcsSakuraB = null;
                var aPendingQueue = new Queue<TaskCompletionSource<JsonNode?>>();
                string taskState = "CANCELLING";

                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "tasks")
                    {
                        return Task.FromResult<JsonNode?>(new JsonArray(new JsonObject
                        {
                            ["id"] = "t-cancel-1",
                            ["type"] = "client",
                            ["title"] = "部署 SakuraFrp 官方客户端",
                            ["state"] = taskState,
                            ["progress"] = 0.4,
                            ["stage"] = taskState == "CANCELLING" ? "正在取消…" : "任务已取消",
                            ["error"] = ""
                        }));
                    }
                    if (args.Length >= 2 && args[0] == "sakura-status")
                    {
                        if (args[1] == b.Id && tcsSakuraB != null) return tcsSakuraB.Task;
                        if (args[1] == a.Id && aPendingQueue.Count > 0) return aPendingQueue.Dequeue().Task;
                        return Task.FromResult<JsonNode?>(new JsonObject { ["client"] = "RUNNING" });
                    }
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                w.RunSelfTestOpen(a);
                await Task.Delay(320);
                w.RunSelfTestTab("network");
                await Task.Delay(240);
                await FlushUiAsync();

                var netView = FindAll<NetworkView>(w.WorkspacePageView).FirstOrDefault()!;
                var sakuraStatusText = FindByName<TextBlock>(netView, "SakuraStatusText")!;
                bool aRunningOk = sakuraStatusText.Text == "客户端状态：运行中";

                // Switch to B while B's sakura-status is pending -> immediately shows "正在查询…"
                tcsSakuraB = new TaskCompletionSource<JsonNode?>();
                w.RunSelfTestOpen(b);
                await FlushUiAsync();
                bool clearedOnSwitch = sakuraStatusText.Text == "客户端状态：正在查询…";

                // Fail B's sakura-status -> shows "状态未知" (never leaves A's RUNNING)
                tcsSakuraB.SetException(new InvalidOperationException("守护进程超时"));
                await Task.Delay(80);
                await FlushUiAsync();
                bool errorShowsUnknown = sakuraStatusText.Text.Contains("状态未知") && !sakuraStatusText.Text.Contains("守护进程超时");

                // Concurrent sakura-status on A: older call resolves AFTER newer call -> newer wins
                tcsSakuraB = null;
                w.RunSelfTestOpen(a);
                await Task.Delay(120);
                await FlushUiAsync();
                var oldCall = new TaskCompletionSource<JsonNode?>();
                var newCall = new TaskCompletionSource<JsonNode?>();
                aPendingQueue.Enqueue(oldCall);
                aPendingQueue.Enqueue(newCall);
                var tOld = netView.RefreshSakuraStatusAsync();
                var tNew = netView.RefreshSakuraStatusAsync();
                newCall.SetResult(new JsonObject { ["client"] = "STOPPED" });
                await tNew;
                oldCall.SetResult(new JsonObject { ["client"] = "RUNNING" });
                await tOld;
                await FlushUiAsync();
                bool newestSakuraWon = sakuraStatusText.Text == "客户端状态：已停止";
                netView.CheckTunnelSelection();

                // TaskItem CANCELLING -> renders disabled "正在取消…" button in active card, then settles to Chinese "已取消" in history card
                await w.PollTasksAsync();
                w.RunSelfTestOpenTaskFeed();
                await Task.Delay(120);
                await FlushUiAsync();
                var cancellingBtn = FindButtonByText(w.TaskListPanelView, "正在取消");
                bool cancellingShown = cancellingBtn != null && !cancellingBtn.IsEnabled && CollectAllText(w.ActiveTasksPanelView).Contains("正在取消");
                taskState = "CANCELLED";
                await w.PollTasksAsync();
                await FlushUiAsync();
                bool settledCancelled = FindButtonByText(w.TaskListPanelView, "正在取消") == null && CollectAllText(w.HistoryListPanelView).Contains("已取消");

                await w.CloseCleanlyForTestAsync(mock);
                Assert(aRunningOk && clearedOnSwitch && errorShowsUnknown && newestSakuraWon && cancellingShown && settledCancelled,
                    "Mock-10. 穿透切服即时重置与失败「状态未知」、同服并发序保护及任务 CANCELLING 状态展示",
                    $"clearedOnSwitch={clearedOnSwitch}, errorUnknown={errorShowsUnknown}, newestWon={newestSakuraWon}, cancelling={cancellingShown}, cancelled={settledCancelled}",
                    $"aRun={aRunningOk}, cleared={clearedOnSwitch}('{sakuraStatusText.Text}'), errUnknown={errorShowsUnknown}, newest={newestSakuraWon}, cancelling={cancellingShown}, cancelled={settledCancelled}");
            }).Task.Unwrap();

            // 11. Zero-arg double-click auto-discovery of same-dir MSL.jar, repo ancestor MSL.jar, and bundled runtime/bin/java.exe
            string probeRoot = Path.Combine(Path.GetTempPath(), "msl-autodetect-" + Guid.NewGuid().ToString("N"));
            try
            {
                string sameDir = Path.Combine(probeRoot, "portable");
                string sameJar = Path.Combine(sameDir, "MSL.jar");
                string sameJava = Path.Combine(sameDir, "runtime", "bin", "java.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(sameJava)!);
                File.WriteAllBytes(sameJar, [1, 2, 3]);
                File.WriteAllBytes(sameJava, [1, 2, 3]);
                File.WriteAllText(Path.Combine(sameDir, "runtime", "release"), "JAVA_VERSION=\"21.0.5\"\n");

                string repoLikeRoot = Path.Combine(probeRoot, "repo");
                string repoPublishDir = Path.Combine(repoLikeRoot, "windows-ui", "publish");
                string repoJar = Path.Combine(repoLikeRoot, "app", "build", "libs", "MSL.jar");
                Directory.CreateDirectory(repoPublishDir);
                Directory.CreateDirectory(Path.GetDirectoryName(repoJar)!);
                File.WriteAllBytes(repoJar, [4, 5, 6]);

                bool foundSameJar = string.Equals(LocalRpcClient.ResolveJarPathFrom(sameDir, probeRoot, null), sameJar, StringComparison.OrdinalIgnoreCase);
                bool foundRepoJar = string.Equals(LocalRpcClient.ResolveJarPathFrom(repoPublishDir, probeRoot, null), repoJar, StringComparison.OrdinalIgnoreCase);
                bool foundSameJava = string.Equals(LocalRpcClient.ResolveJavaPathFrom(sameDir, Path.Combine(probeRoot, "emptydata"), null), sameJava, StringComparison.OrdinalIgnoreCase);

                bool missingJarThrows = false;
                try { LocalRpcClient.ResolveJarPathFrom(probeRoot, probeRoot, Path.Combine(probeRoot, "missing.jar")); }
                catch (LocalRpcException) { missingJarThrows = true; }

                Assert(foundSameJar && foundRepoJar && foundSameJava && missingJarThrows,
                    "Mock-11. 无参双击启动自动定位同目录/仓库 MSL.jar 与便携 runtime Java",
                    $"sameJar={foundSameJar}, repoJar={foundRepoJar}, sameJava={foundSameJava}, missingThrows={missingJarThrows}",
                    $"sameJar={foundSameJar}, repoJar={foundRepoJar}, sameJava={foundSameJava}, missingThrows={missingJarThrows}");
            }
            finally
            {
                try { if (Directory.Exists(probeRoot)) Directory.Delete(probeRoot, true); } catch { }
            }

            // 12. Dual Design Style (MSL Modern vs PCL2 Classic): immediate switch, persistence, and >= 4.5:1 contrast across all 4 palettes x Light/Dark
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
            {
                var res = System.Windows.Application.Current.Resources;
                double minPclLight = double.MaxValue, minPclDark = double.MaxValue;
                foreach (var p in ThemeManager.Palettes)
                {
                    ThemeManager.Apply(res, ThemeModePreference.Light, p.Id);
                    minPclLight = Math.Min(minPclLight, ThemeAudit.MinRatio(res));
                    ThemeManager.Apply(res, ThemeModePreference.Dark, p.Id);
                    minPclDark = Math.Min(minPclDark, ThemeAudit.MinRatio(res));
                }

                ThemeManager.Apply(res, ThemeModePreference.Light, AccentSchemeId.SkyBlue);
                bool pclTokensOk = res["Msl.CardCornerRadius"] is CornerRadius cr1 && cr1.TopLeft == 6
                    && res["Msl.TopNavCornerRadius"] is CornerRadius tn1 && Math.Abs(tn1.TopLeft - 13.5) < 0.01
                    && res["Msl.TopNavUnderlineVisibility"] is Visibility v1 && v1 == Visibility.Collapsed
                    && res["Msl.CardShadowEffect"] is System.Windows.Media.Effects.DropShadowEffect;

                string tmpDir = Path.Combine(Path.GetTempPath(), "msl-style-persist-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tmpDir);
                new UiSettings { ThemeMode = ThemeModePreference.Light, AccentScheme = AccentSchemeId.TwilightPurple }.Save(tmpDir);
                var reloaded = UiSettings.Load(tmpDir);
                File.WriteAllText(Path.Combine(tmpDir, "ui-settings.json"), """{"DesignStyle":"MslModern","AccentScheme":"AmberOrange","ThemeMode":"Dark"}""");
                var legacy = UiSettings.Load(tmpDir);
                bool legacyOk = legacy.ThemeMode == ThemeModePreference.Dark && legacy.AccentScheme == AccentSchemeId.AmberOrange;
                Directory.Delete(tmpDir, true);
                bool persistOk = reloaded.AccentScheme == AccentSchemeId.TwilightPurple;

                Assert(minPclLight >= 4.5 && minPclDark >= 4.5 && pclTokensOk && legacyOk && persistOk,
                    "Mock-12. 单风格旧配置迁移、持久化与全色板对比度校验",
                    $"minPclLight={minPclLight:F2}:1, minPclDark={minPclDark:F2}:1, pclTokens={pclTokensOk}, migration={legacyOk}, persist={persistOk}",
                    $"minPclLight={minPclLight:F2}, minPclDark={minPclDark:F2}, pclTokens={pclTokensOk}, migration={legacyOk}, persist={persistOk}");
            });

            // 13. ConfigView draft preservation across Back-to-list + B + return-to-A AND mid-save edits staying dirty
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var a = MockRpcClient.InstanceA;
                var b = MockRpcClient.InstanceB;
                TaskCompletionSource<JsonNode?>? saveGate = null;
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length > 0 && args[0] == "logs") return Task.FromResult<JsonNode?>(new JsonArray("line"));
                    if (args.Length >= 2 && args[0] == "config-get") return Task.FromResult<JsonNode?>(MockRpcClient.ConfigFor(args[1]));
                    if (args.Length > 0 && args[0] == "config-save" && saveGate != null) return saveGate.Task;
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(120);

                w.RunSelfTestOpen(a);
                await Task.Delay(300);
                w.RunSelfTestTab("config");
                await Task.Delay(250);
                await FlushUiAsync();

                var motdBox = FindByName<TextBox>(w.WorkspacePageView, "MotdBox")!;
                var saveBtn = FindByName<Button>(w.WorkspacePageView, "SaveConfigBtn")!;
                var cfgStatus = FindByName<TextBlock>(w.WorkspacePageView, "ConfigStatusText")!;
                motdBox.Text = "DRAFT_A_FROM_BACK_NAV";
                await FlushUiAsync();

                // Click Back to instance list, open B, then return to A
                var backBtn = FindByName<Button>(w.WorkspacePageView, "BackToListBtn");
                Click(backBtn!);
                await Task.Delay(260);
                w.RunSelfTestOpen(b);
                await Task.Delay(300);
                await FlushUiAsync();
                w.RunSelfTestOpen(a);
                await Task.Delay(300);
                await FlushUiAsync();

                bool draftRestoredAcrossBack = motdBox.Text == "DRAFT_A_FROM_BACK_NAV"
                    && cfgStatus.Text.Contains("草稿")
                    && saveBtn.IsEnabled;

                // Start save while user types another edit mid-flight
                saveGate = new TaskCompletionSource<JsonNode?>();
                Click(saveBtn);
                await FlushUiAsync();
                motdBox.Text = "MOTD_TYPED_MID_SAVE";
                await FlushUiAsync();

                saveGate.SetResult(MockRpcClient.ConfigFor(a.Id, "DRAFT_A_FROM_BACK_NAV"));
                await Task.Delay(100);
                await FlushUiAsync();

                bool midSaveEditStaysDirty = motdBox.Text == "MOTD_TYPED_MID_SAVE"
                    && cfgStatus.Text.Contains("尚未保存");

                await w.CloseCleanlyForTestAsync(mock);
                Assert(draftRestoredAcrossBack && midSaveEditStaysDirty,
                    "Mock-13. 配置草稿跨列表返回/切换保留且保存途中新增输入保持未保存标记",
                    $"draftRestoredAcrossBack={draftRestoredAcrossBack}, midSaveEditStaysDirty={midSaveEditStaysDirty}",
                    $"restored={draftRestoredAcrossBack}, motd={motdBox.Text}, cfgStatus={cfgStatus.Text}");
            }).Task.Unwrap();

            // 14. WorkspacePage instance transition guard + same-name distinct-ID targeting + polling suppression
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var sameA = MockRpcClient.InstanceA with { Id = "same-id-1", Name = "SameName", Provider = "vanilla", Version = "1.21.1", Port = 25565, State = "STOPPED", EulaAccepted = true };
                var sameB = MockRpcClient.InstanceB with { Id = "same-id-2", Name = "SameName", Provider = "paper", Version = "1.21.1@1", Port = 25566, State = "STOPPED", EulaAccepted = true };
                var sameList = new List<InstanceItem> { sameA, sameB };
                JsonArray MakeSameListJson() => new JsonArray(
                    JsonNode.Parse($"{{\"id\":\"{sameA.Id}\",\"name\":\"SameName\",\"provider\":\"vanilla\",\"version\":\"1.21.1\",\"port\":25565,\"memoryMiB\":2048,\"state\":\"STOPPED\",\"eulaAccepted\":true}}")!,
                    JsonNode.Parse($"{{\"id\":\"{sameB.Id}\",\"name\":\"SameName\",\"provider\":\"paper\",\"version\":\"1.21.1@1\",\"port\":25566,\"memoryMiB\":2048,\"state\":\"STOPPED\",\"eulaAccepted\":true}}")!
                );

                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MakeSameListJson());
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length > 0 && args[0] == "logs") return Task.FromResult<JsonNode?>(new JsonArray("line"));
                    if (args.Length >= 2 && args[0] == "config-get") return Task.FromResult<JsonNode?>(MockRpcClient.ConfigFor(args[1]));
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var prevAnimPref = UiMotion.ForceAnimationsForTest;
                try
                {
                    UiMotion.ForceAnimationsForTest = true;
                    var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                    w.Show();
                    await WaitUntilAsync(async () => { await Task.Delay(20); return w.IsLoaded && w.WorkspacePageView != null; }, 3000);

                    w.RunSelfTestOpen(sameA);
                    var startBtn = FindByName<Button>(w.WorkspacePageView, "StartBtn")!;
                    var tabHost = FindByName<Grid>(w.WorkspacePageView, "TabContentHost")!;
                    await WaitUntilAsync(async () =>
                    {
                        await Task.Delay(20);
                        return w.WorkspacePageView.IsLoaded
                            && tabHost.Children.Count > 0
                            && tabHost.ActualHeight > 0
                            && (tabHost.Children[0] as FrameworkElement)?.ActualHeight > 0
                            && w.WorkspacePageView.CurrentInstance?.Id == sameA.Id
                            && !w.WorkspacePageView.IsInstanceTransitioning;
                    }, 4000);
                    await Task.Delay(350);
                    await FlushUiAsync();

                    mock.Calls.Clear();
                    w.WorkspacePageView.UpdateInstanceList(sameList);
                    w.WorkspacePageView.RequestSwitchTo(sameB);

                    // Immediately simulate background polling while exit transition is in flight
                    w.WorkspacePageView.UpdateInstanceList(sameList);
                    bool disabledDuringSwitch = w.WorkspacePageView.IsInstanceTransitioning
                        && !startBtn.IsEnabled
                        && !tabHost.IsEnabled;
                    Click(startBtn);
                    int startCallsDuringTransition = mock.Calls.Count(c => c.Length > 0 && c[0] == "start");
                    string diagMid = $"animEnabled={UiMotion.AnimationsEnabled}, wsLoaded={w.WorkspacePageView.IsLoaded}, tabH={tabHost.ActualHeight:F0}, isTrans={w.WorkspacePageView.IsInstanceTransitioning}, startEn={startBtn.IsEnabled}, tabEn={tabHost.IsEnabled}";

                    // Wait for switch transition to settle onto same-id-2 with explicit timeout
                    await WaitUntilAsync(async () =>
                    {
                        await Task.Delay(20);
                        return !w.WorkspacePageView.IsInstanceTransitioning
                            && w.WorkspacePageView.CurrentInstance?.Id == sameB.Id
                            && startBtn.IsEnabled;
                    }, 4000);
                    await FlushUiAsync();
                    bool settledOnB = !w.WorkspacePageView.IsInstanceTransitioning
                        && w.WorkspacePageView.CurrentInstance?.Id == sameB.Id
                        && startBtn.IsEnabled;
                    Click(startBtn);
                    await WaitUntilAsync(async () =>
                    {
                        await Task.Delay(20);
                        return mock.Calls.Any(c => c.Length >= 2 && c[0] == "start" && c[1] == sameB.Id);
                    }, 1500);
                    bool startSubmittedExactB = mock.Calls.Any(c => c.Length >= 2 && c[0] == "start" && c[1] == sameB.Id);

                    // Also verify immediate switch when system animations are disabled
                    UiMotion.ForceAnimationsForTest = false;
                    w.WorkspacePageView.RequestSwitchTo(sameA);
                    bool noAnimImmediateA = !w.WorkspacePageView.IsInstanceTransitioning
                        && w.WorkspacePageView.CurrentInstance?.Id == sameA.Id
                        && startBtn.IsEnabled;

                    string diagBeforeClose = $"mid=[{diagMid}], disabledMid={disabledDuringSwitch}, callsMid={startCallsDuringTransition}, settledB={settledOnB}, submittedB={startSubmittedExactB}, noAnimA={noAnimImmediateA}, finalId={w.WorkspacePageView.CurrentInstance?.Id}";
                    await w.CloseCleanlyForTestAsync(mock);
                    Assert(disabledDuringSwitch && startCallsDuringTransition == 0 && settledOnB && startSubmittedExactB && noAnimImmediateA,
                        "Mock-14. 实例切页动画期禁全栏动作、轮询不误重启用、同名异ID目标严格绑定",
                        $"disabled={disabledDuringSwitch}, callsMid={startCallsDuringTransition}, settledB={settledOnB}, submittedB={startSubmittedExactB}, noAnimA={noAnimImmediateA}",
                        diagBeforeClose);
                }
                finally
                {
                    UiMotion.ForceAnimationsForTest = prevAnimPref;
                }
            }).Task.Unwrap();

            // 15. Safe-exit: live shutdown-status progress beyond delay + Daemon-unreachable explicit desktop-only close
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                // Sub-test A: live shutdown-status polling
                var mockA = new MockRpcClient();
                var slowGate = new TaskCompletionSource<JsonNode?>();
                mockA.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length > 0 && args[0] == "shutdown") return slowGate.Task;
                    if (args.Length > 0 && args[0] == "shutdown-status")
                    {
                        return Task.FromResult<JsonNode?>(JsonNode.Parse("{\"phase\":\"SAVING\",\"detail\":\"正在保存 ServerSlow (1/2)…\",\"done\":0,\"total\":2}"));
                    }
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };
                var wA = new MainWindow(mockA, new UiSettings(), enableTray: false);
                wA.Show();
                await Task.Delay(100);
                wA.RequestSafeExit();
                await FlushUiAsync();
                Click(FindButtonByText(wA.OverlayHostView, "保存并退出")!);
                await Task.Delay(650);
                await FlushUiAsync();
                string progressTxt = CollectAllText(wA.OverlayHostView);
                bool showedSavingProgress = progressTxt.Contains("仍在保存") && progressTxt.Contains("ServerSlow");
                slowGate.SetResult(JsonNode.Parse("\"MSL stopped\""));
                await Task.Delay(140);
                await FlushUiAsync();
                bool closedAfterSaving = wA.IsAllowCloseSet && !wA.IsVisible;

                // Sub-test B: Daemon unreachable offers explicit desktop-only close + warns stop unconfirmed
                var mockB = new MockRpcClient();
                mockB.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length > 0 && args[0] == "shutdown") return Task.FromException<JsonNode?>(new LocalRpcException("后台守护进程未运行"));
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };
                var wB = new MainWindow(mockB, new UiSettings(), enableTray: false);
                wB.Show();
                await Task.Delay(100);
                wB.RequestSafeExit();
                await FlushUiAsync();
                Click(FindButtonByText(wB.OverlayHostView, "保存并退出")!);
                await Task.Delay(120);
                await FlushUiAsync();
                string unreachableTxt = CollectAllText(wB.OverlayHostView);
                var desktopOnlyBtn = FindButtonByText(wB.OverlayHostView, "仅关闭桌面端");
                bool unreachableExplained = unreachableTxt.Contains("后台不可达")
                    && unreachableTxt.Contains("无法确认")
                    && desktopOnlyBtn != null
                    && desktopOnlyBtn.Visibility == System.Windows.Visibility.Visible;
                Click(desktopOnlyBtn!);
                await Task.Delay(80);
                await FlushUiAsync();
                bool desktopClosedExplicitly = wB.IsAllowCloseSet && !wB.IsVisible;

                Assert(showedSavingProgress && closedAfterSaving && unreachableExplained && desktopClosedExplicitly,
                    "Mock-15. 安全退出：停服进度轮询实时反馈与后台不可达时显式「仅关闭桌面端」降级",
                    $"savingProgress={showedSavingProgress}, closed={closedAfterSaving}, unreachableWarn={unreachableExplained}, desktopClose={desktopClosedExplicitly}",
                    $"progress={showedSavingProgress} ({progressTxt}), unreachable={unreachableExplained} ({unreachableTxt}), closed={desktopClosedExplicitly}");
            }).Task.Unwrap();

            // 16. Custom MSL Launcher ICO (Window/Taskbar + Tray) & 4 Uploaded Minecraft Block Icons (Download Cores + Home Instance List)
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list")
                    {
                        return Task.FromResult<JsonNode?>(JsonNode.Parse("""
                        [
                          {"instance":{"id":"ic-rel","name":"正式服","provider":"paper","version":"1.21.4@12","javaMajor":21,"port":25565,"memoryMiB":2048},"status":{"state":"STOPPED"},"eula":true,"serverIp":"127.0.0.1"},
                          {"instance":{"id":"ic-snap","name":"快照服","provider":"vanilla","version":"25w10a","javaMajor":21,"port":25566,"memoryMiB":2048},"status":{"state":"STOPPED"},"eula":true,"serverIp":"127.0.0.1"},
                          {"instance":{"id":"ic-old","name":"远古服","provider":"vanilla","version":"b1.8.1","javaMajor":8,"port":25567,"memoryMiB":2048},"status":{"state":"STOPPED"},"eula":true,"serverIp":"127.0.0.1"},
                          {"instance":{"id":"ic-april","name":"愚人节服","provider":"vanilla","version":"24w14potato","javaMajor":21,"port":25568,"memoryMiB":2048},"status":{"state":"STOPPED"},"eula":true,"serverIp":"127.0.0.1"}
                        ]
                        """));
                    }
                    if (args.Length > 0 && args[0] == "vanilla-catalog")
                    {
                        return Task.FromResult<JsonNode?>(JsonNode.Parse("""
                        [
                          {"id":"1.21.4","type":"release","releaseTime":"2024-12-03T12:00:00+00:00"},
                          {"id":"25w10a","type":"snapshot","releaseTime":"2025-03-05T12:00:00+00:00"},
                          {"id":"b1.8.1","type":"old_beta","releaseTime":"2011-09-19T12:00:00+00:00"},
                          {"id":"24w14potato","type":"snapshot","releaseTime":"2024-04-01T12:00:00+00:00"}
                        ]
                        """));
                    }
                    if (args.Length > 0 && args[0] == "versions") return Task.FromResult<JsonNode?>(new JsonArray("1.21.4", "25w10a"));
                    if (args.Length > 0 && args[0] == "task-list") return Task.FromResult<JsonNode?>(new JsonArray());
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: true);
                w.Show();
                await Task.Delay(180);
                await FlushUiAsync();

                bool windowIconOk = w.Icon != null && w.HasTrayIcon;
                bool catClassifyOk = StatusBadgeHelper.ClassifyVersionCategory("1.21.4@12", "paper") == "release"
                    && StatusBadgeHelper.ClassifyVersionCategory("25w10a", "vanilla") == "snapshot"
                    && StatusBadgeHelper.ClassifyVersionCategory("26.4-rc-2", "vanilla") == "snapshot"
                    && StatusBadgeHelper.ClassifyVersionCategory("b1.8.1", "vanilla") == "old"
                    && StatusBadgeHelper.ClassifyVersionCategory("24w14potato", "vanilla") == "april_fools"
                    && StatusBadgeHelper.ClassifyVersionCategory("21.1.172", "neoforge") == "release";

                var homeBlockImages = FindAll<System.Windows.Controls.Image>(FindByName<StackPanel>(w, "LeftNavPanel")!).ToList();
                var homeTags = homeBlockImages.Select(im => im.Tag?.ToString() ?? "").ToList();
                static bool ValidBlock(System.Windows.Media.Imaging.BitmapSource image)
                {
                    var source = image is System.Windows.Media.Imaging.CroppedBitmap crop ? crop.Source : image;
                    return source.PixelWidth == 128 && source.PixelHeight == 128 &&
                        image.PixelWidth is >= 64 and <= 128 && image.PixelHeight is >= 96 and <= 128;
                }
                bool homeIconsMatch = homeTags.Contains("release") && homeTags.Contains("snapshot")
                    && homeTags.Contains("old") && homeTags.Contains("april_fools")
                    && homeBlockImages.All(im => im.Source is System.Windows.Media.Imaging.BitmapSource b && ValidBlock(b));

                w.RunSelfTestStep("wizard");
                await Task.Delay(350);
                await FlushUiAsync();
                w.WizardPageView.OpenVersionStep2ById("25w10a");
                await Task.Delay(260);
                await FlushUiAsync();

                var corePanel = FindByName<StackPanel>(w.WizardPageView, "CoreCardsPanel")!;
                var coreImgs = FindAll<System.Windows.Controls.Image>(corePanel).ToList();
                bool coreCardsHaveSnapshotIcon = coreImgs.Count >= 5
                    && coreImgs.All(im => (im.Tag?.ToString() ?? "") == "snapshot"
                        && im.Source is System.Windows.Media.Imaging.BitmapSource b && ValidBlock(b));

                bool trayBeforeClose = w.HasTrayIcon;
                await w.CloseCleanlyForTestAsync(mock);
                Assert(windowIconOk && catClassifyOk && homeIconsMatch && coreCardsHaveSnapshotIcon,
                    "Mock-16. 启动器 ICO (任务栏/后台托盘) 与 4 种 Minecraft 方块图标匹配下载核心及首页各版本实例",
                    $"winIcon={windowIconOk}, tray={trayBeforeClose}, classify={catClassifyOk}, homeTags=[{string.Join(",", homeTags)}], coreImgs={coreImgs.Count}",
                    $"winIcon={windowIconOk}, tray={trayBeforeClose}, classify={catClassifyOk}, homeTags=[{string.Join(",", homeTags)}], coreImgs={coreImgs.Count}");
            }).Task.Unwrap();

            // Mock-17: Item 1 UI - Cross-world restore confirmation displays both world names & cancel does not emit RPC
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var raw = MockRpcClient.InstanceARaw();
                raw["levelName"] = "newworld";
                raw["instance"]!["name"] = "跨世界服";
                var item = InstanceItem.FromJson(raw);

                var previewJson = new JsonObject
                {
                    ["file"] = "T-world.zip",
                    ["configuredWorld"] = "newworld",
                    ["targetWorld"] = "world",
                    ["affectedDirs"] = new JsonArray("world", "world_nether"),
                    ["dirsToReplace"] = new JsonArray("world"),
                    ["dirsToMoveAway"] = new JsonArray("world_nether"),
                    ["dirsToCreate"] = new JsonArray(),
                    ["resolvable"] = true,
                    ["reason"] = "",
                    ["fingerprint"] = "fp-1"
                };

                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(new JsonArray(raw));
                    if (args.Length > 0 && args[0] == "backup-list")
                    {
                        return Task.FromResult<JsonNode?>(new JsonArray(new JsonObject
                        {
                            ["file"] = "T-world.zip",
                            ["createdAt"] = "2026-12-12T00:00:00Z",
                            ["worldName"] = "world",
                            ["sizeBytes"] = 2048L,
                            ["note"] = "T",
                            ["worldDirs"] = new JsonArray("world")
                        }));
                    }
                    if (args.Length > 0 && args[0] == "backup-restore-preview")
                    {
                        return Task.FromResult<JsonNode?>(previewJson.DeepClone());
                    }
                    return Task.FromResult<JsonNode?>(new JsonArray());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(120);
                w.RunSelfTestOpen(item);
                await Task.Delay(260);
                w.RunSelfTestTab("backups");
                await Task.Delay(260);
                await FlushUiAsync();

                var listBox = FindByName<ListBox>(w.WorkspacePageView, "BackupListBox");
                var restoreBtn = FindByName<Button>(w.WorkspacePageView, "RestoreBackupBtn");
                if (listBox != null && listBox.Items.Count > 0) listBox.SelectedIndex = 0;
                await FlushUiAsync();
                Click(restoreBtn);
                await Task.Delay(80);
                await FlushUiAsync();

                string modalText = CollectAllText(w.OverlayHostView);
                bool showsBothWorlds = modalText.Contains("world")
                    && modalText.Contains("newworld")
                    && modalText.Contains("world_nether")
                    && modalText.Contains("当前配置世界")
                    && modalText.Contains("本次将覆盖的世界");
                var cancelBtn = FindButtonByText(w.OverlayHostView, "取消");
                Click(cancelBtn);
                await Task.Delay(80);
                await FlushUiAsync();
                bool noRestoreSentOnCancel = !mock.Calls.Any(c => c.Length > 0 && c[0] == "backup-restore-async");

                // Unresolvable metadata / ambiguous scope blocks restore submission
                previewJson = new JsonObject
                {
                    ["file"] = "T-world.zip",
                    ["configuredWorld"] = "newworld",
                    ["targetWorld"] = "",
                    ["affectedDirs"] = new JsonArray(),
                    ["dirsToReplace"] = new JsonArray(),
                    ["dirsToMoveAway"] = new JsonArray(),
                    ["dirsToCreate"] = new JsonArray(),
                    ["resolvable"] = false,
                    ["reason"] = "备份元数据损坏：T-world.zip.json",
                    ["fingerprint"] = ""
                };
                Click(restoreBtn);
                await Task.Delay(80);
                await FlushUiAsync();
                string blockedModalText = CollectAllText(w.OverlayHostView);
                bool unresolvableBlocked = blockedModalText.Contains("无法恢复该备份") && blockedModalText.Contains("备份元数据损坏");
                Click(FindButtonByText(w.OverlayHostView, "知道了"));
                await Task.Delay(60);
                await FlushUiAsync();
                bool zeroRestoreAfterBlocked = !mock.Calls.Any(c => c.Length > 0 && c[0] == "backup-restore-async");

                // Fingerprint change after preview -> confirm aborts and requires re-confirmation without calling backup-restore-async
                previewJson = new JsonObject
                {
                    ["file"] = "T-world.zip",
                    ["configuredWorld"] = "newworld",
                    ["targetWorld"] = "world",
                    ["affectedDirs"] = new JsonArray("world"),
                    ["dirsToReplace"] = new JsonArray("world"),
                    ["dirsToMoveAway"] = new JsonArray(),
                    ["dirsToCreate"] = new JsonArray(),
                    ["resolvable"] = true,
                    ["reason"] = "",
                    ["fingerprint"] = "fp-initial"
                };
                Click(restoreBtn);
                await Task.Delay(80);
                await FlushUiAsync();
                previewJson["fingerprint"] = "fp-changed-while-open";
                Click(FindButtonByText(w.OverlayHostView, "确认恢复"));
                await Task.Delay(120);
                await FlushUiAsync();
                bool reconfirmRequiredOnChange = !mock.Calls.Any(c => c.Length > 0 && c[0] == "backup-restore-async");

                await w.CloseCleanlyForTestAsync(mock);
                Assert(showsBothWorlds && noRestoreSentOnCancel && unresolvableBlocked && zeroRestoreAfterBlocked && reconfirmRequiredOnChange,
                    "Mock-17. 后台统一解析确认目标、损坏范围阻止恢复、取消及指纹变更拦截",
                    $"showsBoth={showsBothWorlds}, noCancel={noRestoreSentOnCancel}, blockCorrupt={unresolvableBlocked}, noBlockedRpc={zeroRestoreAfterBlocked}, fpChangeGuard={reconfirmRequiredOnChange}",
                    $"showsBoth={showsBothWorlds}, noCancel={noRestoreSentOnCancel}, blockCorrupt={unresolvableBlocked}, noBlockedRpc={zeroRestoreAfterBlocked}, fpChangeGuard={reconfirmRequiredOnChange}");
            }).Task.Unwrap();

            // Mock-18: Item 4 - Workspace instance switch vs sidebar tab click / rapid A->B->A / animations disabled
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var a = MockRpcClient.InstanceA;
                var b = MockRpcClient.InstanceB;
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "backup-list")
                    {
                        string id = args.Length > 1 ? args[1] : "";
                        string f = id == a.Id ? "backup-only-A.zip" : "backup-only-B.zip";
                        return Task.FromResult<JsonNode?>(new JsonArray(new JsonObject
                        {
                            ["file"] = f,
                            ["createdAt"] = "2026-12-12T00:00:00Z",
                            ["worldName"] = "world",
                            ["sizeBytes"] = 1024L,
                            ["note"] = id == a.Id ? "fromA" : "fromB",
                            ["worldDirs"] = new JsonArray("world")
                        }));
                    }
                    if (args.Length > 0 && args[0] == "config-get")
                    {
                        string id = args.Length > 1 ? args[1] : a.Id;
                        return Task.FromResult<JsonNode?>(MockRpcClient.ConfigFor(id));
                    }
                    return Task.FromResult<JsonNode?>(new JsonArray());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                try
                {
                    // Case 1: Force animations ON; open A, switch A->B, click sidebar "backups" mid-exit (~30ms)
                    UiMotion.ForceAnimationsForTest = true;
                    await Task.Delay(120);
                    w.RunSelfTestOpen(a);
                    await Task.Delay(380);
                    await FlushUiAsync();

                    var switcher = FindByName<ComboBox>(w.WorkspacePageView, "InstanceSwitcher")!;
                    var tabHost = FindByName<Grid>(w.WorkspacePageView, "TabContentHost")!;
                    var startBtn = FindByName<Button>(w.WorkspacePageView, "StartBtn")!;
                    mock.Calls.Clear();

                    switcher.SelectedIndex = 1; // start switch A -> B
                    await Task.Delay(30);       // mid-exit!
                    bool disabledDuringHandoff = !tabHost.IsEnabled && !startBtn.IsEnabled;
                    w.RunSelfTestTab("backups"); // click left sidebar tab while exiting instance A
                    // Try clicking Start during handoff (must be blocked)
                    Click(startBtn);

                    await WaitUntilAsync(async () =>
                    {
                        await Task.Delay(30);
                        return !w.WorkspacePageView.IsInstanceTransitioning && w.SnapshotWorkspace().CurrentId == b.Id;
                    }, 1200);
                    await Task.Delay(320);
                    await FlushUiAsync();

                    var listBox1 = FindByName<ListBox>(w.WorkspacePageView, "BackupListBox");
                    string backupsText1 = listBox1 != null ? string.Join(" | ", listBox1.Items.Cast<object>().Select(x => x.ToString())) : "";
                    bool case1Ok = disabledDuringHandoff
                        && !w.WorkspacePageView.IsInstanceTransitioning
                        && w.SnapshotWorkspace().CurrentId == b.Id
                        && w.WorkspacePageView.DisplayedTab == "backups"
                        && tabHost.IsEnabled
                        && startBtn.IsEnabled
                        && backupsText1.Contains("backup-only-B.zip")
                        && !mock.Calls.Any(c => c.Length >= 2 && (c[0] == "start" || c[0] == "stop") && c[1] == a.Id);

                    // Case 2: Rapid B -> A -> B click
                    switcher.SelectedIndex = 0; // switch B -> A
                    await Task.Delay(25);
                    switcher.SelectedIndex = 1; // immediately switch back to B before A finishes exit
                    await WaitUntilAsync(async () =>
                    {
                        await Task.Delay(30);
                        return !w.WorkspacePageView.IsInstanceTransitioning;
                    }, 1200);
                    await Task.Delay(320);
                    await FlushUiAsync();
                    bool case2Ok = !w.WorkspacePageView.IsInstanceTransitioning
                        && w.SnapshotWorkspace().CurrentId == b.Id
                        && tabHost.IsEnabled
                        && startBtn.IsEnabled
                        && switcher.SelectedIndex == 1;

                    // Rapid A -> B -> A check (from A back to A)
                    switcher.SelectedIndex = 0;
                    await Task.Delay(450);
                    await FlushUiAsync();
                    switcher.SelectedIndex = 1; // A -> B
                    await Task.Delay(25);
                    switcher.SelectedIndex = 0; // B -> A mid-exit
                    await WaitUntilAsync(async () =>
                    {
                        await Task.Delay(30);
                        return !w.WorkspacePageView.IsInstanceTransitioning;
                    }, 1200);
                    await Task.Delay(320);
                    await FlushUiAsync();
                    bool case2BackToAOk = !w.WorkspacePageView.IsInstanceTransitioning
                        && w.SnapshotWorkspace().CurrentId == a.Id
                        && tabHost.IsEnabled
                        && startBtn.IsEnabled
                        && switcher.SelectedIndex == 0;

                    // Case 3: System animations disabled (ForceAnimationsForTest = false): A -> B + click console
                    UiMotion.ForceAnimationsForTest = false;
                    switcher.SelectedIndex = 1;
                    w.RunSelfTestTab("console");
                    await Task.Delay(120);
                    await FlushUiAsync();
                    bool case3Ok = !w.WorkspacePageView.IsInstanceTransitioning
                        && w.SnapshotWorkspace().CurrentId == b.Id
                        && w.WorkspacePageView.DisplayedTab == "console"
                        && tabHost.IsEnabled
                        && startBtn.IsEnabled;

                    Assert(case1Ok && case2Ok && case2BackToAOk && case3Ok,
                        "Mock-18. 切实例途经左侧栏切换、A->B->A 快速切换与关闭动画收敛一致性",
                        $"case1(A->B+tab)={case1Ok}, case2(B->A->B)={case2Ok}, case2b(A->B->A)={case2BackToAOk}, case3(noAnim)={case3Ok}",
                        $"case1={case1Ok} (handoffDis={disabledDuringHandoff}, trans={w.WorkspacePageView.IsInstanceTransitioning}, id={w.SnapshotWorkspace().CurrentId}, tab={w.WorkspacePageView.DisplayedTab}, tabEn={tabHost.IsEnabled}, startEn={startBtn.IsEnabled}, bkp='{backupsText1}'), case2={case2Ok}, case2b={case2BackToAOk}, case3={case3Ok}");
                }
                finally
                {
                    UiMotion.ForceAnimationsForTest = null;
                    await w.CloseCleanlyForTestAsync(mock);
                }
            }).Task.Unwrap();

            // Mock-19: Item 5 - Consecutive .mrpack file selection (A slow/B fast, A fast/B slow, B fails, submit during inspect, manual name edit)
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var packATcs = new TaskCompletionSource<JsonNode?>();
                var packBTcs = new TaskCompletionSource<JsonNode?>();
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length > 0 && args[0] == "tasks") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length >= 2 && args[0] == "inspect-mrpack")
                    {
                        if (args[1].EndsWith("pack-a.mrpack", StringComparison.OrdinalIgnoreCase)) return packATcs.Task;
                        if (args[1].EndsWith("pack-b.mrpack", StringComparison.OrdinalIgnoreCase)) return packBTcs.Task;
                    }
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(120);
                w.RunSelfTestStep("wizard");
                await Task.Delay(250);
                w.WizardPageView.SwitchSection("mrpack", animateTransition: false);
                await FlushUiAsync();

                string pathA = Path.Combine(Path.GetTempPath(), "pack-a.mrpack");
                string pathB = Path.Combine(Path.GetTempPath(), "pack-b.mrpack");

                // 1) A slow, B fast + 4) Submit during inspect blocked
                var tA = w.WizardPageView.SelectMrpackFileForTestAsync(pathA);
                await FlushUiAsync();
                bool blockedWhileInspectingA = !w.WizardPageView.IsMrpackSubmitEnabled;
                w.WizardPageView.TriggerMrpackSubmitForTest();
                bool zeroImportsDuringInspect = !mock.Calls.Any(c => c.Length > 0 && c[0] == "import-mrpack-async");

                var tB = w.WizardPageView.SelectMrpackFileForTestAsync(pathB);
                await FlushUiAsync();
                packBTcs.SetResult(new JsonObject
                {
                    ["name"] = "PackB",
                    ["minecraftVersion"] = "1.21.1",
                    ["provider"] = "fabric",
                    ["providerVersion"] = "0.16.9",
                    ["serverFiles"] = 12,
                    ["clientOnlySkipped"] = 3
                });
                await tB;
                await FlushUiAsync();
                // Late arrival of A!
                packATcs.SetResult(new JsonObject
                {
                    ["name"] = "PackA",
                    ["minecraftVersion"] = "1.20.1",
                    ["provider"] = "forge",
                    ["providerVersion"] = "47.2.0",
                    ["serverFiles"] = 99,
                    ["clientOnlySkipped"] = 10
                });
                await tA;
                await FlushUiAsync();

                bool aSlowBFastOk = w.WizardPageView.MrpackPathValue.EndsWith("pack-b.mrpack", StringComparison.OrdinalIgnoreCase)
                    && w.WizardPageView.MrpackPreviewValue.Contains("PackB")
                    && !w.WizardPageView.MrpackPreviewValue.Contains("PackA")
                    && w.WizardPageView.MrpackNameValue == "PackB"
                    && w.WizardPageView.IsMrpackSubmitEnabled;

                w.WizardPageView.TriggerMrpackSubmitForTest();
                await FlushUiAsync();
                var call1 = mock.Calls.LastOrDefault(c => c.Length > 0 && c[0] == "import-mrpack-async");
                bool submit1MatchesB = call1 != null && call1[1].EndsWith("pack-b.mrpack", StringComparison.OrdinalIgnoreCase) && call1[2] == "PackB";

                // 2) A fast, B slow -> cleared old A preview & auto name while B pending, then B replaces cleanly
                packATcs = new TaskCompletionSource<JsonNode?>();
                packBTcs = new TaskCompletionSource<JsonNode?>();
                mock.Calls.Clear();
                var tA2 = w.WizardPageView.SelectMrpackFileForTestAsync(pathA);
                packATcs.SetResult(new JsonObject { ["name"] = "PackA", ["minecraftVersion"] = "1.20.1", ["provider"] = "forge", ["providerVersion"] = "47.2.0", ["serverFiles"] = 50, ["clientOnlySkipped"] = 1 });
                await tA2;
                await FlushUiAsync();

                var tB2 = w.WizardPageView.SelectMrpackFileForTestAsync(pathB);
                await FlushUiAsync();
                bool clearedOnSwitchingToB = !w.WizardPageView.IsMrpackSubmitEnabled
                    && !w.WizardPageView.MrpackPreviewValue.Contains("PackA")
                    && w.WizardPageView.MrpackNameValue != "PackA";
                packBTcs.SetResult(new JsonObject { ["name"] = "PackB2", ["minecraftVersion"] = "1.21.4", ["provider"] = "neoforge", ["providerVersion"] = "21.4.1", ["serverFiles"] = 20, ["clientOnlySkipped"] = 0 });
                await tB2;
                await FlushUiAsync();
                bool aFastBSlowOk = clearedOnSwitchingToB
                    && w.WizardPageView.MrpackPreviewValue.Contains("PackB2")
                    && w.WizardPageView.MrpackNameValue == "PackB2"
                    && w.WizardPageView.IsMrpackSubmitEnabled;

                // 3) B inspect failure -> disables submit, clicking submit sends zero RPCs
                packATcs = new TaskCompletionSource<JsonNode?>();
                packBTcs = new TaskCompletionSource<JsonNode?>();
                mock.Calls.Clear();
                var tA3 = w.WizardPageView.SelectMrpackFileForTestAsync(pathA);
                packATcs.SetResult(new JsonObject { ["name"] = "PackA", ["minecraftVersion"] = "1.20.1", ["provider"] = "forge", ["providerVersion"] = "47.2.0", ["serverFiles"] = 50, ["clientOnlySkipped"] = 1 });
                await tA3;
                await FlushUiAsync();

                var tB3 = w.WizardPageView.SelectMrpackFileForTestAsync(pathB);
                packBTcs.SetException(new InvalidOperationException("坏损整合包"));
                await tB3;
                await FlushUiAsync();
                bool failDisabled = !w.WizardPageView.IsMrpackSubmitEnabled && w.WizardPageView.MrpackPreviewValue.Contains("解析失败");
                w.WizardPageView.TriggerMrpackSubmitForTest();
                await FlushUiAsync();
                bool failZeroRpc = !mock.Calls.Any(c => c.Length > 0 && c[0] == "import-mrpack-async");

                // 5) Manual edit preserved across pack switch & submitted with current valid pack
                packATcs = new TaskCompletionSource<JsonNode?>();
                packBTcs = new TaskCompletionSource<JsonNode?>();
                mock.Calls.Clear();
                var tA4 = w.WizardPageView.SelectMrpackFileForTestAsync(pathA);
                packATcs.SetResult(new JsonObject { ["name"] = "PackA", ["minecraftVersion"] = "1.20.1", ["provider"] = "forge", ["providerVersion"] = "47.2.0", ["serverFiles"] = 10, ["clientOnlySkipped"] = 0 });
                await tA4;
                await FlushUiAsync();
                w.WizardPageView.MrpackNameValue = "玩家手动名称";
                await FlushUiAsync();

                var tB4 = w.WizardPageView.SelectMrpackFileForTestAsync(pathB);
                packBTcs.SetResult(new JsonObject { ["name"] = "PackB", ["minecraftVersion"] = "1.21.1", ["provider"] = "fabric", ["providerVersion"] = "0.16.9", ["serverFiles"] = 12, ["clientOnlySkipped"] = 3 });
                await tB4;
                await FlushUiAsync();
                w.WizardPageView.TriggerMrpackSubmitForTest();
                await FlushUiAsync();
                var callManual = mock.Calls.LastOrDefault(c => c.Length > 0 && c[0] == "import-mrpack-async");
                bool manualPreservedOk = w.WizardPageView.MrpackNameValue == "玩家手动名称"
                    && callManual != null
                    && callManual[1].EndsWith("pack-b.mrpack", StringComparison.OrdinalIgnoreCase)
                    && callManual[2] == "玩家手动名称";

                // Late failure of A after B succeeded -> ignored cleanly
                packATcs = new TaskCompletionSource<JsonNode?>();
                packBTcs = new TaskCompletionSource<JsonNode?>();
                mock.Calls.Clear();
                var tA5 = w.WizardPageView.SelectMrpackFileForTestAsync(pathA);
                var tB5 = w.WizardPageView.SelectMrpackFileForTestAsync(pathB);
                packBTcs.SetResult(new JsonObject { ["name"] = "PackB5", ["minecraftVersion"] = "1.21.1", ["provider"] = "fabric", ["providerVersion"] = "0.16.9", ["serverFiles"] = 12, ["clientOnlySkipped"] = 3 });
                await tB5;
                await FlushUiAsync();
                packATcs.SetException(new InvalidOperationException("迟到的 A 错误"));
                await tA5;
                await FlushUiAsync();
                bool lateErrorIgnoredOk = w.WizardPageView.IsMrpackSubmitEnabled
                    && w.WizardPageView.MrpackPreviewValue.Contains("PackB5")
                    && !w.WizardPageView.MrpackPreviewValue.Contains("解析失败");

                await w.CloseCleanlyForTestAsync(mock);
                Assert(blockedWhileInspectingA && zeroImportsDuringInspect && aSlowBFastOk && submit1MatchesB
                    && aFastBSlowOk && failDisabled && failZeroRpc && manualPreservedOk && lateErrorIgnoredOk,
                    "Mock-19. 连续选择 .mrpack 时序号绑定、旧预览清除、手改名保留与提交目标一致",
                    $"inspectBlock={blockedWhileInspectingA && zeroImportsDuringInspect}, aSlowBFast={aSlowBFastOk && submit1MatchesB}, aFastBSlow={aFastBSlowOk}, bFail={failDisabled && failZeroRpc}, manual={manualPreservedOk}, lateErrIgnored={lateErrorIgnoredOk}",
                    $"inspectBlock={blockedWhileInspectingA}/{zeroImportsDuringInspect}, aSlowBFast={aSlowBFastOk}/{submit1MatchesB} (preview='{w.WizardPageView.MrpackPreviewValue}', name='{w.WizardPageView.MrpackNameValue}'), aFastBSlow={aFastBSlowOk}, failDis={failDisabled}, failZero={failZeroRpc}, manual={manualPreservedOk}, lateErrIgnored={lateErrorIgnoredOk}");
            }).Task.Unwrap();

            // Mock-20: Item 5 - Modpack port (1024-65535) & memory (512-65536 MiB) range alignment & inline hints
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length > 0 && args[0] == "tasks") return Task.FromResult<JsonNode?>(new JsonArray());
                    if (args.Length >= 2 && args[0] == "inspect-mrpack")
                    {
                        return Task.FromResult<JsonNode?>(new JsonObject
                        {
                            ["name"] = "BoundPack",
                            ["minecraftVersion"] = "1.21.1",
                            ["provider"] = "fabric",
                            ["providerVersion"] = "0.16.9",
                            ["serverFiles"] = 5,
                            ["clientOnlySkipped"] = 0
                        });
                    }
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(120);
                w.RunSelfTestStep("wizard");
                await Task.Delay(250);
                w.WizardPageView.SwitchSection("mrpack", animateTransition: false);
                await FlushUiAsync();

                string packPath = Path.Combine(Path.GetTempPath(), "bound-pack.mrpack");
                await w.WizardPageView.SelectMrpackFileForTestAsync(packPath);
                await FlushUiAsync();

                var portBox = FindByName<TextBox>(w.WizardPageView, "MrpackPortBox")!;
                var memBox = FindByName<TextBox>(w.WizardPageView, "MrpackMemBox")!;
                var portHint = FindByName<TextBlock>(w.WizardPageView, "MrpackPortHint")!;
                var memHint = FindByName<TextBlock>(w.WizardPageView, "MrpackMemHint")!;

                // Invalid ports: 1023, 65536, empty, non-numeric -> disabled + inline hint + zero RPC
                bool invalidPortsBlocked = true;
                foreach (string badPort in new[] { "1023", "65536", "", "abc" })
                {
                    portBox.Text = badPort;
                    memBox.Text = "512";
                    await FlushUiAsync();
                    w.WizardPageView.TriggerMrpackSubmitForTest();
                    bool disabledAndHint = !w.WizardPageView.IsMrpackSubmitEnabled
                        && portHint.Visibility == Visibility.Visible
                        && portHint.Text.Contains("1024–65535");
                    invalidPortsBlocked &= disabledAndHint;
                }

                // Invalid memories: 511, 65537, empty, non-numeric -> disabled + inline hint + zero RPC
                bool invalidMemsBlocked = true;
                foreach (string badMem in new[] { "511", "65537", "", "xyz" })
                {
                    portBox.Text = "1024";
                    memBox.Text = badMem;
                    await FlushUiAsync();
                    w.WizardPageView.TriggerMrpackSubmitForTest();
                    bool disabledAndHint = !w.WizardPageView.IsMrpackSubmitEnabled
                        && memHint.Visibility == Visibility.Visible
                        && memHint.Text.Contains("512–65536");
                    invalidMemsBlocked &= disabledAndHint;
                }

                bool zeroInvalidRpc = !mock.Calls.Any(c => c.Length > 0 && c[0] == "import-mrpack-async");

                // Valid inclusive boundaries: (1024, 512) and (65535, 65536)
                portBox.Text = "1024";
                memBox.Text = "512";
                await FlushUiAsync();
                bool minEnabled = w.WizardPageView.IsMrpackSubmitEnabled
                    && portHint.Visibility == Visibility.Collapsed
                    && memHint.Visibility == Visibility.Collapsed;
                w.WizardPageView.TriggerMrpackSubmitForTest();
                await FlushUiAsync();
                var minCall = mock.Calls.LastOrDefault(c => c.Length > 0 && c[0] == "import-mrpack-async");
                bool minSubmitted = minCall != null && minCall[3] == "1024" && minCall[4] == "512";

                portBox.Text = "65535";
                memBox.Text = "65536";
                await FlushUiAsync();
                bool maxEnabled = w.WizardPageView.IsMrpackSubmitEnabled
                    && portHint.Visibility == Visibility.Collapsed
                    && memHint.Visibility == Visibility.Collapsed;
                w.WizardPageView.TriggerMrpackSubmitForTest();
                await FlushUiAsync();
                var maxCall = mock.Calls.LastOrDefault(c => c.Length > 0 && c[0] == "import-mrpack-async");
                bool maxSubmitted = maxCall != null && maxCall[3] == "65535" && maxCall[4] == "65536";

                await w.CloseCleanlyForTestAsync(mock);
                Assert(invalidPortsBlocked && invalidMemsBlocked && zeroInvalidRpc && minEnabled && minSubmitted && maxEnabled && maxSubmitted,
                    "Mock-20. 整合包导入端口 (1024–65535) 与内存 (512–65536 MiB) 前后台边界与错误提示一致",
                    $"badPorts={invalidPortsBlocked}, badMems={invalidMemsBlocked}, zeroRpc={zeroInvalidRpc}, min={minSubmitted}, max={maxSubmitted}",
                    $"badPorts={invalidPortsBlocked}, badMems={invalidMemsBlocked}, zeroRpc={zeroInvalidRpc}, minEn={minEnabled}, minSub={minSubmitted}, maxEn={maxEnabled}, maxSub={maxSubmitted}");
            }).Task.Unwrap();

            // Mock-21: Redesigned Task & Message Center (top-right ring+badge, clean sidebar, tiered corner toast, duplicate collapse, filters & clear)
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                var tasksPayload = new JsonArray();
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "tasks") return Task.FromResult<JsonNode?>(tasksPayload.DeepClone());
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(140);
                await w.PollTasksAsync();
                await FlushUiAsync();

                var titleBar = FindByName<Border>(w, "TitleBarBorder")!;
                var leftSidebar = FindByName<Border>(w, "LeftSidebar")!;
                var topNav = FindByName<StackPanel>(w, "TopNavPanel")!;
                var triggerInTitle = FindByName<Button>(titleBar, "TaskFeedTriggerBtn");
                var triggerInSidebar = FindByName<Button>(leftSidebar, "TaskFeedTriggerBtn");
                var ringCanvas = FindByName<Canvas>(w, "TaskRingCanvas")!;
                var ringArc = FindByName<System.Windows.Shapes.Path>(w, "TaskRingArc")!;
                var unreadDot = FindByName<System.Windows.Shapes.Ellipse>(w, "TaskUnreadDot")!;

                double navXIdle = topNav.TranslatePoint(new System.Windows.Point(0, 0), titleBar).X;
                bool relocatedToTitleBar = triggerInTitle != null
                    && triggerInSidebar == null
                    && Math.Abs(triggerInTitle.ActualWidth - 28.0) < 1.0
                    && Math.Abs(triggerInTitle.ActualHeight - 28.0) < 1.0
                    && ringCanvas.Visibility == Visibility.Collapsed;

                // 1) Active task lights progress ring without shifting centered TopNavPanel (0 DIP jitter)
                tasksPayload = new JsonArray(
                    new JsonObject
                    {
                        ["id"] = "t-dl-1",
                        ["type"] = "install",
                        ["title"] = "安装 1.21.4 Fabric 服务端",
                        ["state"] = "RUNNING",
                        ["progress"] = 0.45,
                        ["stage"] = "正在下载服务端核心…",
                        ["error"] = ""
                    },
                    new JsonObject
                    {
                        ["id"] = "t-bk-2",
                        ["type"] = "backup",
                        ["title"] = "备份世界 实例A",
                        ["state"] = "RUNNING",
                        ["progress"] = -1.0,
                        ["stage"] = "正在打包维度目录…",
                        ["error"] = ""
                    });
                await w.PollTasksAsync();
                await FlushUiAsync();
                double navXBusy = topNav.TranslatePoint(new System.Windows.Point(0, 0), titleBar).X;
                bool ringActiveAndZeroNavShift = ringCanvas.Visibility == Visibility.Visible
                    && ringArc.Data != null
                    && Math.Abs(navXBusy - navXIdle) < 0.5;

                // 2) Routine feedback is silent (zero corner toast) and collapses consecutive identical messages (x2)
                w.NotifyStatus("指令已发送", false);
                w.NotifyStatus("指令已发送", false);
                await FlushUiAsync();
                bool routineSilentNoToast = w.CornerToastPanelView.Children.Count == 0
                    && unreadDot.Visibility == Visibility.Visible;

                // 3) Error feedback pops non-blocking corner toast + red dot; clicking "查看" opens overlay on "errors" filter
                w.NotifyStatus("启动失败：端口 25565 已被占用", true);
                await FlushUiAsync();
                bool errorPoppedToast = w.CornerToastPanelView.Children.Count == 1
                    && unreadDot.Visibility == Visibility.Visible
                    && unreadDot.Fill is SolidColorBrush errBrush
                    && errBrush.Color.R > 220 && errBrush.Color.G < 120;

                var toastViewBtn = FindButtonByText(w.CornerToastPanelView, "查看");
                Click(toastViewBtn);
                await Task.Delay(160);
                await FlushUiAsync();
                string errFilterText = CollectAllText(w.HistoryListPanelView);
                bool viewOpenedErrorsFilter = w.IsTaskFeedOpen
                    && w.CornerToastPanelView.Children.Count == 0
                    && unreadDot.Visibility == Visibility.Collapsed
                    && errFilterText.Contains("端口 25565 已被占用")
                    && !errFilterText.Contains("指令已发送");

                // Switch to "all" filter -> verify collapsed "×2" routine entry & active tasks upper card
                w.SelectTaskHistoryFilter("all");
                await FlushUiAsync();
                string allHistoryText = CollectAllText(w.HistoryListPanelView);
                string activeCardText = CollectAllText(w.ActiveTasksPanelView);
                bool collapsedRepeatAndActiveShown = allHistoryText.Contains("指令已发送")
                    && allHistoryText.Contains("×2")
                    && activeCardText.Contains("45%")
                    && activeCardText.Contains("处理中");

                // 4) Close overlay, finish t-dl-1 -> pops completion toast & records Chinese "已完成" badge; Clear clears history while keeping t-bk-2 active
                w.RunSelfTestCloseTaskFeed(animate: false);
                tasksPayload = new JsonArray(
                    new JsonObject
                    {
                        ["id"] = "t-dl-1",
                        ["type"] = "install",
                        ["title"] = "安装 1.21.4 Fabric 服务端",
                        ["state"] = "SUCCEEDED",
                        ["progress"] = 1.0,
                        ["stage"] = "服务端已就绪",
                        ["error"] = ""
                    },
                    new JsonObject
                    {
                        ["id"] = "t-bk-2",
                        ["type"] = "backup",
                        ["title"] = "备份世界 实例A",
                        ["state"] = "RUNNING",
                        ["progress"] = -1.0,
                        ["stage"] = "正在打包维度目录…",
                        ["error"] = ""
                    });
                await w.PollTasksAsync();
                await FlushUiAsync();
                bool completionToastShown = w.CornerToastPanelView.Children.Count == 1
                    && CollectAllText(w.CornerToastPanelView).Contains("后台任务已完成");

                w.RunSelfTestOpenTaskFeed();
                w.SelectTaskHistoryFilter("tasks");
                await FlushUiAsync();
                string taskHistoryText = CollectAllText(w.HistoryListPanelView);
                bool chineseBadgeShown = taskHistoryText.Contains("已完成")
                    && taskHistoryText.Contains("安装 1.21.4 Fabric 服务端")
                    && !taskHistoryText.Contains("SUCCEEDED");

                var clearBtn = FindByName<Button>(w, "ClearMessagesBtn")!;
                Click(clearBtn);
                await FlushUiAsync();
                bool clearedHistoryPreservedActive = !clearBtn.IsEnabled
                    && CollectAllText(w.HistoryListPanelView).Contains("暂无已结束的后台任务记录")
                    && CollectAllText(w.ActiveTasksPanelView).Contains("备份世界 实例A");

                await w.CloseCleanlyForTestAsync(mock);
                Assert(relocatedToTitleBar && ringActiveAndZeroNavShift && routineSilentNoToast && errorPoppedToast
                    && viewOpenedErrorsFilter && collapsedRepeatAndActiveShown && completionToastShown
                    && chineseBadgeShown && clearedHistoryPreservedActive,
                    "Mock-21. 顶栏任务进度环与未读角标、分级角落提示条、普通反馈静默合并及双卡片筛选清空",
                    $"titleTrigger={relocatedToTitleBar}, ringNoShift={ringActiveAndZeroNavShift}, silent={routineSilentNoToast}, errToast={errorPoppedToast && viewOpenedErrorsFilter}, repeat={collapsedRepeatAndActiveShown}, doneToast={completionToastShown && chineseBadgeShown}, clear={clearedHistoryPreservedActive}",
                    $"titleTrigger={relocatedToTitleBar}, ringNoShift={ringActiveAndZeroNavShift}, silent={routineSilentNoToast}, errToast={errorPoppedToast}, viewErr={viewOpenedErrorsFilter}, repeat={collapsedRepeatAndActiveShown}, doneToast={completionToastShown}, cnBadge={chineseBadgeShown}, clear={clearedHistoryPreservedActive}");
            }).Task.Unwrap();

            // Mock-22: UI responsiveness guards (shadow BitmapCache, zero offscreen Effect on cards/expanders, recycled ListBox virtualization, sliding-window incremental logs)
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                var mock = new MockRpcClient();
                mock.Handler = args =>
                {
                    if (args.Length > 0 && args[0] == "list") return Task.FromResult<JsonNode?>(MockRpcClient.DefaultInstancesJson());
                    if (args.Length > 0 && args[0] == "tasks") return Task.FromResult<JsonNode?>(new JsonArray());
                    return Task.FromResult<JsonNode?>(new JsonObject());
                };

                var w = new MainWindow(mock, new UiSettings(), enableTray: false);
                w.Show();
                await Task.Delay(120);
                w.RunSelfTestOpen(MockRpcClient.InstanceA);
                await Task.Delay(160);
                await FlushUiAsync();

                var winShadow = FindByName<Border>(w, "WindowShadow")!;
                var activeCard = FindByName<Border>(w, "ActiveTasksCard")!;
                var historyCard = FindByName<Border>(w, "HistoryTasksCard")!;
                var expRel = FindByName<Expander>(w.WizardPageView, "ExpRelease")!;
                expRel.ApplyTemplate();
                var expCardBorder = expRel.Template.FindName("CardBorder", expRel) as Border;

                bool noCardOffscreenBlur = winShadow.CacheMode is BitmapCache
                    && activeCard.Effect == null
                    && historyCard.Effect == null
                    && expCardBorder != null && expCardBorder.Effect == null;

                var logListBox = FindByName<ListBox>(w.WorkspacePageView, "LogListBox")!;
                var searchListBox = FindByName<ListBox>(w.WizardPageView, "SearchListBox")!;
                bool listVirtualizationOk = VirtualizingPanel.GetIsVirtualizing(logListBox)
                    && VirtualizingPanel.GetVirtualizationMode(logListBox) == VirtualizationMode.Recycling
                    && ScrollViewer.GetCanContentScroll(logListBox)
                    && VirtualizingPanel.GetIsVirtualizing(searchListBox)
                    && VirtualizingPanel.GetVirtualizationMode(searchListBox) == VirtualizationMode.Recycling
                    && ScrollViewer.GetCanContentScroll(searchListBox);

                // Simulate >64 KiB sliding console tail window: second snapshot drops head lines & appends new tail lines
                var batch1 = Enumerable.Range(1, 200).Select(i => $"[12:00:{i % 60:D2}] [Server thread/INFO]: Chunk tick line #{i}").ToArray();
                w.WorkspacePageView.UpdateLogsFor(MockRpcClient.InstanceA.Id, string.Join("\n", batch1));
                await FlushUiAsync();

                int resetCount = 0;
                int addCount = 0;
                if (logListBox.ItemsSource is System.Collections.Specialized.INotifyCollectionChanged incc)
                {
                    incc.CollectionChanged += (_, ev) =>
                    {
                        if (ev.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset) resetCount++;
                        if (ev.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add) addCount++;
                    };
                }

                var batch2 = Enumerable.Range(10, 196).Select(i => $"[12:00:{i % 60:D2}] [Server thread/INFO]: Chunk tick line #{i}").ToArray();
                w.WorkspacePageView.UpdateLogsFor(MockRpcClient.InstanceA.Id, string.Join("\n", batch2));
                await FlushUiAsync();

                bool incrementalSlidingTailOk = resetCount == 0
                    && addCount == 5
                    && w.SnapshotWorkspace().LogText.EndsWith("Chunk tick line #205", StringComparison.Ordinal);

                await w.CloseCleanlyForTestAsync(mock);
                Assert(noCardOffscreenBlur && listVirtualizationOk && incrementalSlidingTailOk,
                    "Mock-22. 窗口阴影位图缓存、内容卡片零离屏模糊、全局 ListBox 回收虚拟化与控制台滑动窗口零重置追加",
                    $"shadowCacheAndFlatCards={noCardOffscreenBlur}, virtualized={listVirtualizationOk}, slidingLogDelta={incrementalSlidingTailOk}",
                    $"noBlur={noCardOffscreenBlur}, virt={listVirtualizationOk}, logDelta={incrementalSlidingTailOk}(resets={resetCount}, adds={addCount})");
            }).Task.Unwrap();
        }
        finally
        {
            if (hadPointer && prevPointerContent != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(pointerFile)!);
                File.WriteAllText(pointerFile, prevPointerContent, Encoding.UTF8);
            }
            else if (!hadPointer && File.Exists(pointerFile))
            {
                File.Delete(pointerFile);
            }
        }
    }

    private static async Task CloseCleanlyForTestAsync(this MainWindow w, MockRpcClient mock)
    {
        mock.Handler = args =>
        {
            if (args.Length > 0 && args[0] == "shutdown") return Task.FromResult<JsonNode?>(JsonNode.Parse("{\"stopped\":true}"));
            return Task.FromResult<JsonNode?>(new JsonObject());
        };
        w.RequestSafeExit();
        await FlushUiAsync();
        var btn = FindButtonByText(w.OverlayHostView, "保存并退出");
        if (btn != null) Click(btn);
        await Task.Delay(80);
        await FlushUiAsync();
    }

    private static bool Click(Button? btn)
    {
        if (btn == null) return false;
        btn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        return true;
    }

    private static void PressKey(UIElement target, Key key)
    {
        var focused = Keyboard.FocusedElement as UIElement ?? target;
        var source = PresentationSource.FromVisual(focused) ?? PresentationSource.FromVisual(target);
        if (source == null) return;
        focused.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        focused.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
    }

    private static async Task FlushUiAsync()
    {
        await System.Windows.Application.Current.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Loaded);
        await Task.Delay(30);
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> cond, int timeoutMs)
    {
        var start = Environment.TickCount64;
        while (Environment.TickCount64 - start < timeoutMs)
        {
            if (await cond()) return;
        }
    }

    private static T? FindByName<T>(DependencyObject root, string name) where T : FrameworkElement
        => FindAll<T>(root).FirstOrDefault(e => e.Name == name);

    private static Button? FindButtonByText(DependencyObject root, string contains)
        => FindAll<Button>(root).FirstOrDefault(b => (b.Content?.ToString() ?? "").Contains(contains));

    private static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) yield return match;
        if (root is not Visual && root is not System.Windows.Media.Media3D.Visual3D) yield break;
        int count = VisualTreeHelper.GetChildrenCount(root);
        if (count > 0)
        {
            for (int i = 0; i < count; i++)
            {
                foreach (var child in FindAll<T>(VisualTreeHelper.GetChild(root, i)))
                    yield return child;
            }
        }
        else
        {
            foreach (var lchild in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                foreach (var child in FindAll<T>(lchild))
                    yield return child;
            }
        }
    }

    private static string CollectAllText(DependencyObject root)
    {
        var sb = new StringBuilder();
        foreach (var tb in FindAll<TextBlock>(root)) sb.AppendLine(tb.Text);
        foreach (var box in FindAll<TextBox>(root)) sb.AppendLine(box.Text);
        foreach (var btn in FindAll<Button>(root)) sb.AppendLine(btn.Content?.ToString());
        return sb.ToString();
    }

    private sealed class MockRpcClient : IRpcClient
    {
        public string DataDirectory => Path.GetTempPath();
        public readonly List<string[]> Calls = new();
        public Func<string[], Task<JsonNode?>>? Handler { get; set; }

        public static readonly InstanceItem InstanceA = InstanceItem.FromJson(InstanceARaw());
        public static readonly InstanceItem InstanceB = InstanceItem.FromJson(InstanceBRaw());

        public Task<JsonNode?> CallAsync(IReadOnlyList<string> args, int timeoutMs = 15000, CancellationToken ct = default)
        {
            var arr = args.ToArray();
            Calls.Add(arr);
            if (Handler != null) return Handler(arr);
            return Task.FromResult<JsonNode?>(new JsonObject());
        }

        public static JsonObject InstanceARaw() => new()
        {
            ["instance"] = new JsonObject
            {
                ["id"] = "11111111-1111-1111-1111-111111111111",
                ["name"] = "实例A",
                ["provider"] = "paper",
                ["version"] = "1.21.1",
                ["javaMajor"] = 21,
                ["port"] = 25565,
                ["memoryMiB"] = 2048
            },
            ["status"] = new JsonObject { ["state"] = "STOPPED", ["address"] = "" },
            ["eula"] = true,
            ["serverIp"] = "127.0.0.1"
        };

        public static JsonObject InstanceBRaw() => new()
        {
            ["instance"] = new JsonObject
            {
                ["id"] = "22222222-2222-2222-2222-222222222222",
                ["name"] = "实例B",
                ["provider"] = "fabric",
                ["version"] = "1.21.1",
                ["javaMajor"] = 21,
                ["port"] = 25566,
                ["memoryMiB"] = 2048
            },
            ["status"] = new JsonObject { ["state"] = "STOPPED", ["address"] = "" },
            ["eula"] = true,
            ["serverIp"] = "127.0.0.1"
        };

        public static JsonArray DefaultInstancesJson() => new(InstanceARaw(), InstanceBRaw());

        public static JsonObject ConfigFor(string id, string? customMotd = null)
        {
            string motd = customMotd ?? (id == InstanceA.Id ? "MOTD_A" : "MOTD_B");
            bool isA = id == InstanceA.Id;
            return new JsonObject
            {
                ["instance"] = (isA ? InstanceARaw()["instance"] : InstanceBRaw()["instance"])!.DeepClone(),
                ["ops"] = new JsonObject
                {
                    ["autoRestart"] = false,
                    ["maxAutoRestarts"] = 3,
                    ["backupRetention"] = 10
                },
                ["properties"] = new JsonObject
                {
                    ["motd"] = motd,
                    ["max-players"] = "20",
                    ["online-mode"] = "true",
                    ["gamemode"] = "survival",
                    ["difficulty"] = "normal",
                    ["level-name"] = "world",
                    ["level-seed"] = "",
                    ["pvp"] = "true",
                    ["white-list"] = "false",
                    ["allow-flight"] = "false",
                    ["hardcore"] = "false",
                    ["view-distance"] = "10"
                }
            };
        }
    }
}
