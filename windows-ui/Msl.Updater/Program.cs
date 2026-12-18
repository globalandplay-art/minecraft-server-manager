using Msl.Updater;
using Msl.Updater.Security;

static string? GetArg(string[] args, string name)
{
    for (int i = 0; i < args.Length - 1; i++)
        if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            return args[i + 1];
    return null;
}

static bool HasFlag(string[] args, string name) =>
    args.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));

if (args.Length == 0 || HasFlag(args, "--help"))
{
    Console.WriteLine("MSL.Updater apply --install-dir DIR --bundle-dir DIR --channel stable|beta|dev --state-file PATH [--wait-pid PID] [--no-relaunch]");
    Console.WriteLine("MSL.Updater recover --journal PATH [--no-relaunch]");
    return 0;
}

try
{
    string cmd = args[0].ToLowerInvariant();
    if (cmd == "recover")
    {
        string journal = GetArg(args, "--journal") ?? throw new ArgumentException("--journal is required");
        var res = UpdaterEngine.Recover(journal, noRelaunch: HasFlag(args, "--no-relaunch"));
        Console.WriteLine($"RECOVERED phase={res.Phase} installDir={res.InstallDir}");
        return res.Phase is TransactionPhase.Restored or TransactionPhase.Commit ? 0 : 1;
    }

    if (cmd == "apply")
    {
        string installDir = GetArg(args, "--install-dir") ?? throw new ArgumentException("--install-dir is required");
        string bundleDir = GetArg(args, "--bundle-dir") ?? throw new ArgumentException("--bundle-dir is required");
        string channel = GetArg(args, "--channel") ?? "stable";
        string stateFile = GetArg(args, "--state-file") ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MSL", "update-state.json");
        string? journalPath = GetArg(args, "--journal");
        int waitPid = int.TryParse(GetArg(args, "--wait-pid"), out int pid) ? pid : 0;
        string? rootPemPath = GetArg(args, "--root-pem");
        string? rootPem = !string.IsNullOrWhiteSpace(rootPemPath) ? File.ReadAllText(rootPemPath) : null;
        var env = string.Equals(GetArg(args, "--env"), "development", StringComparison.OrdinalIgnoreCase)
            ? UpdateEnvironment.Development
            : UpdateEnvironment.Production;

        var result = UpdaterEngine.Apply(new UpdaterOptions(
            InstallDir: installDir,
            BundleDir: bundleDir,
            Channel: channel,
            StateFilePath: stateFile,
            JournalPath: journalPath,
            WaitPid: waitPid,
            PinnedRootPem: rootPem,
            Environment: env,
            NoRelaunch: HasFlag(args, "--no-relaunch"),
            InjectFailPhase: GetArg(args, "--inject-fail")
        ));

        Console.WriteLine($"UPDATER phase={result.Phase} target={result.TargetVersion}#{result.TargetBuildNumber} err={result.ErrorMessage ?? "none"}");
        return result.Phase == TransactionPhase.Commit ? 0 : 2;
    }

    Console.Error.WriteLine($"Unknown command: {cmd}");
    return 1;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"UPDATER_ERROR: {ex.Message}");
    return 1;
}
