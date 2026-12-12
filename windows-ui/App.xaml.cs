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
        ThemeManager.Apply(Resources, settings.ThemeMode, settings.AccentScheme, settings.DesignStyle);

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

    protected override void OnExit(ExitEventArgs e)
    {
        _pipeCts?.Cancel();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
