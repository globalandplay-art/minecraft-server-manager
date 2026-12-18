using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using Msl.Desktop.Models;
using Msl.Desktop.Services;

namespace Msl.Desktop;

public partial class App : System.Windows.Application
{
    private Mutex? _instanceMutex;
    private CancellationTokenSource? _pipeCts;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var args = e.Args;
        if (args is ["--self-check"])
        {
            try
            {
                _ = Msl.Updater.Security.UpdateSignatureVerifier.ParsePublicKeyPem(Msl.Updater.Security.MslPinnedKeys.RootPublicKeyPem);
                Shutdown(0);
            }
            catch
            {
                Shutdown(1);
            }
            return;
        }
        TryRecoverInterruptedUpdateOnStartup();
        if (args is ["--installer-probe"])
        {
            // Never use the configured data directory or an existing user's daemon.
            var probe = Path.Combine(Path.GetTempPath(), "MSL-probe-" + Guid.NewGuid().ToString("N"));
            var client = new LocalRpcClient(probe, Path.Combine(AppContext.BaseDirectory, "MSL.jar"),
                Path.Combine(AppContext.BaseDirectory, "runtime", "bin", "java.exe")) { TrackProbe = true };
            int status = 1;
            try
            {
                ThemeManager.Apply(Resources, new UiSettings().ThemeMode, new UiSettings().AccentScheme);
                // Avoid normal page initialization starting background polling during shutdown.
                if (Task.Run(() => client.CallAsync(new[] { "list" }, 20000)).GetAwaiter().GetResult() is System.Text.Json.Nodes.JsonArray { Count: 0 })
                    status = 0;
            }
            catch { status = 1; }
            finally
            {
                try
                {
                    Task.Run(() => client.CallAsync(new[] { "shutdown" }, 10000)).GetAwaiter().GetResult();
                    if (client.ProbeProcess is not { } daemon || !daemon.WaitForExit(15000) || daemon.ExitCode != 0)
                        status = 1;
                    else
                    {
                        try {
                        // Only remove the empty probe directories and known scratch files.
                        foreach (var file in new[] { "daemon.lock", "daemon.log" })
                            File.Delete(Path.Combine(probe, file));
                        foreach (var sub in new[] { "cache", "instances", "runtimes" })
                            if (Directory.Exists(Path.Combine(probe, sub))) Directory.Delete(Path.Combine(probe, sub));
                        Directory.Delete(probe); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    }
                }
                catch { status = 1; }
            }
            client.ProbeAlias?.Dispose();
            Shutdown(status);
            return;
        }
        string dataDir = UiSettings.ResolveDefaultDataDirectory();
        string? jarPath = null;
        string? javaPath = null;
        string? selfTestDir = null;
        string? acceptanceDir = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--data" when i + 1 < args.Length:
                    dataDir = args[++i];
                    break;
                case "--jar" when i + 1 < args.Length:
                    jarPath = args[++i];
                    break;
                case "--java" when i + 1 < args.Length:
                    javaPath = args[++i];
                    break;
                case "--selftest" when i + 1 < args.Length:
                    selfTestDir = args[++i];
                    break;
                case "--acceptance" when i + 1 < args.Length:
                    acceptanceDir = args[++i];
                    break;
            }
        }

        dataDir = Path.GetFullPath(dataDir);
        string errLogPath = Path.Combine(dataDir, "ui-startup-error.log");
        DispatcherUnhandledException += (_, exArgs) =>
        {
            try
            {
                Directory.CreateDirectory(dataDir);
                File.WriteAllText(errLogPath, exArgs.Exception.ToString());
            }
            catch { }
        };
        AppDomain.CurrentDomain.UnhandledException += (_, exArgs) =>
        {
            try
            {
                Directory.CreateDirectory(dataDir);
                File.WriteAllText(errLogPath, exArgs.ExceptionObject?.ToString() ?? "Unknown unhandled exception");
            }
            catch { }
        };

        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dataDir.ToLowerInvariant())))[..16];
        string mutexName = $"Local\\MSL-Desktop-{hash}";
        string pipeName = $"MSL-Desktop-Pipe-{hash}";

        _instanceMutex = new Mutex(true, mutexName, out bool createdNew);
        if (!createdNew)
        {
            TrySignalExistingInstance(pipeName);
            Shutdown(0);
            return;
        }

        var settings = UiSettings.Load(dataDir);
        ThemeManager.Apply(Resources, settings.ThemeMode, settings.AccentScheme);

        var rpc = new LocalRpcClient(dataDir, jarPath, javaPath);
        var window = new MainWindow(rpc, settings);
        MainWindow = window;
        window.Show();

        if (acceptanceDir != null)
        {
            _ = AcceptanceSuite.RunAsync(window, acceptanceDir, rpc);
        }
        else if (selfTestDir != null)
        {
            _ = SelfTest.RunAsync(window, selfTestDir, rpc);
        }

        _pipeCts = new CancellationTokenSource();
        _ = ListenActivationPipeAsync(pipeName, window, _pipeCts.Token);
    }

    private static void TrySignalExistingInstance(string pipeName)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.Out);
            client.Connect(1500);
            client.WriteByte(1);
            client.Flush();
        }
        catch { }
    }

    private async Task ListenActivationPipeAsync(string pipeName, MainWindow window, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                _ = server.ReadByte();
                Dispatcher.Invoke(window.RestoreFromTray);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(200, ct).ConfigureAwait(false);
            }
        }
    }

    private static void TryRecoverInterruptedUpdateOnStartup()
    {
        try
        {
            string? overridePath = Environment.GetEnvironmentVariable("MSL_ACTIVE_UPDATE_JOURNAL");
            string journalPath = !string.IsNullOrWhiteSpace(overridePath)
                ? Path.GetFullPath(overridePath)
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MSL", "updates", "active-transaction.json");
            if (!File.Exists(journalPath)) return;

            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(journalPath));
            if (!doc.RootElement.TryGetProperty("Phase", out var phaseEl)) return;
            string phaseStr = phaseEl.ValueKind == System.Text.Json.JsonValueKind.Number
                ? phaseEl.GetInt32().ToString()
                : (phaseEl.GetString() ?? "");
            // Terminal phases: Commit (5), Restored (8), Prepare (0)
            if (phaseStr is "Commit" or "Restored" or "Prepare" or "5" or "8" or "0") return;

            string updaterExe = Path.Combine(AppContext.BaseDirectory, "MSL.Updater.exe");
            if (!File.Exists(updaterExe)) return;

            string tempRunnerDir = Path.Combine(Path.GetTempPath(), "msl-recover-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(tempRunnerDir);
            string staged = Path.Combine(tempRunnerDir, "MSL.Updater.exe");
            File.Copy(updaterExe, staged, overwrite: true);

            var psi = new ProcessStartInfo
            {
                FileName = staged,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = tempRunnerDir
            };
            psi.ArgumentList.Add("recover");
            psi.ArgumentList.Add("--journal");
            psi.ArgumentList.Add(journalPath);
            psi.ArgumentList.Add("--no-relaunch");
            using var proc = Process.Start(psi);
            proc?.WaitForExit(15000);
        }
        catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _pipeCts?.Cancel();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
