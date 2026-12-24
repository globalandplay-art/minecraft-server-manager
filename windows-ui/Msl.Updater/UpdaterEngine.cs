using System.Diagnostics;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Text.Json;
using Msl.Updater.Security;

namespace Msl.Updater;

public enum TransactionPhase
{
    Prepare,
    Backup,
    Stage,
    Apply,
    Verify,
    Commit,
    Failed,
    Rollback,
    Restored
}

public sealed record TransactionJournal(
    string TransactionId,
    string InstallDir,
    string BackupDir,
    string StagingDir,
    string SourceVersion,
    long SourceBuildNumber,
    string TargetVersion,
    long TargetBuildNumber,
    string ArtifactSha256,
    TransactionPhase Phase,
    List<string> BackedUpFiles,
    List<string> AppliedFiles,
    string UpdatedAtUtc,
    string? ErrorMessage,
    bool SkipFileRollback = false
);

public sealed record UpdaterOptions(
    string InstallDir,
    string BundleDir,
    string Channel,
    string StateFilePath,
    string? JournalPath = null,
    int WaitPid = 0,
    string? PinnedRootPem = null,
    UpdateEnvironment Environment = UpdateEnvironment.Production,
    bool NoRelaunch = false,
    string? InjectFailPhase = null
);

/// <summary>
/// Standalone transactional updater engine (DIST-006 / DIST-007).
/// Re-verifies Ed25519 trust + manifest + SHA-256 independently, protects user data directories,
/// backs up whitelisted program files, applies updates transactionally, and rolls back automatically
/// on failure or crash recovery without ever lowering the anti-downgrade high-water mark.
/// </summary>
public static class UpdaterEngine
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    private static readonly HashSet<string> WhitelistedProgramFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "MSL.Desktop.exe",
        "MSL.jar",
        "MSL.Updater.exe",
        "msl.cmd",
        "trust.json",
        "trust.json.sig",
        "MSL.version",
        "MSL.files",
        "MSL.receipt"
    };

    public static string DefaultActiveJournalPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MSL", "updates", "active-transaction.json");

    public static TransactionJournal Apply(UpdaterOptions opts)
    {
        string installDir = ValidateInstallDirectory(opts.InstallDir);
        string bundleDir = Path.GetFullPath(opts.BundleDir);
        if (!Directory.Exists(bundleDir))
            throw new DirectoryNotFoundException($"Update bundle directory not found: {bundleDir}");

        string txId = "tx-" + DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6];
        string txRoot = Path.Combine(Path.GetDirectoryName(installDir) ?? Path.GetTempPath(), ".msl-update-tx-" + txId);
        string backupDir = Path.Combine(txRoot, "backup");
        string stagingDir = Path.Combine(txRoot, "stage");
        string journalPath = string.IsNullOrWhiteSpace(opts.JournalPath)
            ? DefaultActiveJournalPath
            : Path.GetFullPath(opts.JournalPath);

        // 1. PREPARE: Independently verify Ed25519 trust chain, manifest signature, anti-downgrade, and artifact SHA-256
        var stateStore = new UpdateStateStore(opts.StateFilePath);
        var persisted = stateStore.Load();
        var (srcVersion, srcBuild) = ReadInstalledVersion(installDir);
        long effectiveCurrentBuild = Math.Max(srcBuild, persisted.LastAcceptedBuildNumber);

        var rootKey = UpdateSignatureVerifier.ParsePublicKeyPem(
            string.IsNullOrWhiteSpace(opts.PinnedRootPem) ? MslPinnedKeys.RootPublicKeyPem : opts.PinnedRootPem);

        byte[] trustRaw = File.ReadAllBytes(Path.Combine(bundleDir, "trust.json"));
        byte[] trustSig = File.ReadAllBytes(Path.Combine(bundleDir, "trust.json.sig"));
        byte[] manifestRaw = File.ReadAllBytes(Path.Combine(bundleDir, "update.json"));
        byte[] manifestSig = File.ReadAllBytes(Path.Combine(bundleDir, "update.json.sig"));

        var now = DateTimeOffset.UtcNow;
        var trust = UpdateSignatureVerifier.VerifyTrustMetadata(trustRaw, trustSig, rootKey, persisted.MinTrustVersion, now);
        var metaOnly = UpdateSignatureVerifier.VerifyManifestMetadataOnly(
            trust, manifestRaw, manifestSig, opts.Environment, opts.Channel, "windows", "x64", effectiveCurrentBuild, now);

        string artifactPath = Path.Combine(bundleDir, metaOnly.FileName);
        var manifest = UpdateSignatureVerifier.VerifyManifestWithTrust(
            trust, manifestRaw, manifestSig, opts.Environment, opts.Channel, "windows", "x64", effectiveCurrentBuild, artifactPath, now);

        EnsureInstallDirectoryWritable(installDir);
        EnsureSufficientDiskSpace(installDir, manifest.FileSize);

        if (opts.WaitPid > 0)
        {
            WaitForProcessExit(opts.WaitPid, TimeSpan.FromSeconds(30));
            WaitForLocksReleased(installDir, TimeSpan.FromSeconds(15));
        }

        var journal = new TransactionJournal(
            txId, installDir, backupDir, stagingDir,
            srcVersion, srcBuild, manifest.Version, manifest.BuildNumber, manifest.Sha256,
            TransactionPhase.Prepare, new List<string>(), new List<string>(),
            DateTimeOffset.UtcNow.ToString("O"), null);
        WriteJournal(journalPath, journal);

        try
        {
            // 2. BACKUP: Save whitelisted existing program files (never touches Minecraft user data)
            Directory.CreateDirectory(backupDir);
            Directory.CreateDirectory(stagingDir);
            journal = journal with { Phase = TransactionPhase.Backup, UpdatedAtUtc = DateTimeOffset.UtcNow.ToString("O") };
            WriteJournal(journalPath, journal);

            foreach (string fileName in WhitelistedProgramFiles)
            {
                string srcPath = Path.Combine(installDir, fileName);
                if (File.Exists(srcPath))
                {
                    File.Copy(srcPath, Path.Combine(backupDir, fileName), overwrite: true);
                    journal.BackedUpFiles.Add(fileName);
                }
            }
            WriteJournal(journalPath, journal);

            // 3. STAGE
            journal = journal with { Phase = TransactionPhase.Stage, UpdatedAtUtc = DateTimeOffset.UtcNow.ToString("O") };
            WriteJournal(journalPath, journal);

            bool isExeInstaller = artifactPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            bool isZipPayload = artifactPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
            if (!isExeInstaller && !isZipPayload)
                throw new SecurityException($"Unsupported artifact format: {manifest.FileName}");

            var stagedFiles = new List<string>();
            if (isZipPayload)
            {
                ExtractWhitelistedZip(artifactPath, stagingDir, stagedFiles);
            }

            // 4. APPLY
            journal = journal with { Phase = TransactionPhase.Apply, UpdatedAtUtc = DateTimeOffset.UtcNow.ToString("O") };
            WriteJournal(journalPath, journal);

            if (string.Equals(opts.InjectFailPhase, "apply", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Simulated apply failure (fault injection)");

            if (isZipPayload)
                EnsureTargetFilesNotLocked(installDir, stagedFiles);

            if (isExeInstaller)
            {
                var psi = new ProcessStartInfo
                {
                    FileName = artifactPath,
                    Arguments = $"/S /D={installDir}",
                    UseShellExecute = false
                };
                using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to launch installer");
                if (!proc.WaitForExit(180_000))
                {
                    try { proc.Kill(entireProcessTree: true); } catch { }
                    throw new TimeoutException("Installer timed out");
                }
                if (proc.ExitCode != 0)
                    throw new InvalidOperationException($"Installer exited with code {proc.ExitCode}");
                // Setup.exe (Transaction.exe) owns the full transaction, --installer-probe,
                // MSL.files digest, and HKCU ManifestHash. Never overwrite root files from a
                // partial backup if a post-commit --self-check fails.
                journal = journal with { SkipFileRollback = true };
                journal.AppliedFiles.Add("MSL.version");
            }
            else
            {
                foreach (string fileName in stagedFiles)
                {
                    string stagedFile = Path.Combine(stagingDir, fileName);
                    string destFile = Path.Combine(installDir, fileName);
                    File.Copy(stagedFile, destFile, overwrite: true);
                    journal.AppliedFiles.Add(fileName);
                }
                File.WriteAllText(Path.Combine(installDir, "MSL.version"), $"{manifest.Version}|{manifest.BuildNumber}", new UTF8Encoding(false));
                if (!journal.AppliedFiles.Contains("MSL.version", StringComparer.OrdinalIgnoreCase))
                    journal.AppliedFiles.Add("MSL.version");
            }
            WriteJournal(journalPath, journal);

            // 5. VERIFY
            journal = journal with { Phase = TransactionPhase.Verify, UpdatedAtUtc = DateTimeOffset.UtcNow.ToString("O") };
            WriteJournal(journalPath, journal);

            if (string.Equals(opts.InjectFailPhase, "verify", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Simulated new-version verification failure (fault injection)");

            string desktopExe = Path.Combine(installDir, "MSL.Desktop.exe");
            if (!File.Exists(desktopExe) || new FileInfo(desktopExe).Length == 0)
                throw new InvalidOperationException("Verification failed: MSL.Desktop.exe missing or empty after apply");

            // Real PE startup health check (--self-check) whenever a real Windows executable is installed
            byte[] header = new byte[2];
            using (var hfs = File.OpenRead(desktopExe)) { _ = hfs.Read(header, 0, 2); }
            if (header[0] == (byte)'M' && header[1] == (byte)'Z')
            {
                var checkPsi = new ProcessStartInfo
                {
                    FileName = desktopExe,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = installDir
                };
                checkPsi.ArgumentList.Add("--self-check");
                using var checkProc = Process.Start(checkPsi)
                    ?? throw new InvalidOperationException("Verification failed: could not start new MSL.Desktop.exe --self-check");
                if (!checkProc.WaitForExit(15_000))
                {
                    try { checkProc.Kill(entireProcessTree: true); } catch { }
                    throw new TimeoutException("Verification failed: new MSL.Desktop.exe --self-check timed out");
                }
                if (checkProc.ExitCode != 0)
                    throw new InvalidOperationException($"Verification failed: new MSL.Desktop.exe --self-check exited with code {checkProc.ExitCode}");
            }

            string verFile = Path.Combine(installDir, "MSL.version");
            var expectedMarker = FormattableString.Invariant($"{manifest.Version}|{manifest.BuildNumber}");
            if (!File.Exists(verFile) || !File.ReadAllBytes(verFile).SequenceEqual(Encoding.UTF8.GetBytes(expectedMarker)))
                throw new InvalidOperationException("Verification failed: MSL.version mismatch");

            // 6. COMMIT: Record monotonic anti-downgrade high-water mark ONLY after verification succeeds
            stateStore.RecordAccepted(trust.TrustVersion, manifest.BuildNumber, manifest.Version);
            journal = journal with { Phase = TransactionPhase.Commit, UpdatedAtUtc = DateTimeOffset.UtcNow.ToString("O") };
            WriteJournal(journalPath, journal);

            try { if (Directory.Exists(txRoot)) Directory.Delete(txRoot, recursive: true); } catch { }

            if (!opts.NoRelaunch)
                TryLaunchDesktop(installDir);

            return journal;
        }
        catch (Exception ex)
        {
            journal = journal with
            {
                Phase = TransactionPhase.Failed,
                ErrorMessage = ex.Message,
                UpdatedAtUtc = DateTimeOffset.UtcNow.ToString("O")
            };
            WriteJournal(journalPath, journal);

            // Automatic rollback (never lowers UpdateStateStore high-water mark)
            journal = RollbackFromJournal(journalPath, journal, opts.NoRelaunch);
            return journal;
        }
    }

    /// <summary>
    /// Recovers an interrupted/crashed transaction from its persisted journal on next startup.
    /// </summary>
    public static TransactionJournal Recover(string journalPath, bool noRelaunch = true)
    {
        if (!File.Exists(journalPath))
            throw new FileNotFoundException("Transaction journal not found", journalPath);
        var journal = JsonSerializer.Deserialize<TransactionJournal>(File.ReadAllText(journalPath), JsonOpts)
            ?? throw new InvalidOperationException("Corrupted transaction journal");
        if (journal.Phase is TransactionPhase.Commit or TransactionPhase.Restored)
            return journal;
        return RollbackFromJournal(journalPath, journal, noRelaunch);
    }

    private static TransactionJournal RollbackFromJournal(string journalPath, TransactionJournal journal, bool noRelaunch)
    {
        journal = journal with { Phase = TransactionPhase.Rollback, UpdatedAtUtc = DateTimeOffset.UtcNow.ToString("O") };
        WriteJournal(journalPath, journal);

        string installDir = ValidateInstallDirectory(journal.InstallDir);
        var backedUp = new HashSet<string>(journal.BackedUpFiles, StringComparer.OrdinalIgnoreCase);

        // Remove newly introduced whitelisted files that did not exist before update
        if (!journal.SkipFileRollback)
        {
            foreach (string applied in journal.AppliedFiles)
            {
                if (!WhitelistedProgramFiles.Contains(applied)) continue;
                if (!backedUp.Contains(applied))
                {
                    string p = Path.Combine(installDir, applied);
                    if (File.Exists(p)) try { File.Delete(p); } catch { }
                }
            }
        }

        // Restore backed-up files only if APPLY actually modified files and Setup.exe did not already commit its own transaction
        if (journal.AppliedFiles.Count > 0 && !journal.SkipFileRollback)
        {
            foreach (string fileName in journal.BackedUpFiles)
            {
                if (!WhitelistedProgramFiles.Contains(fileName)) continue;
                string backupFile = Path.Combine(journal.BackupDir, fileName);
                if (File.Exists(backupFile))
                {
                    File.Copy(backupFile, Path.Combine(installDir, fileName), overwrite: true);
                }
            }
        }

        journal = journal with { Phase = TransactionPhase.Restored, UpdatedAtUtc = DateTimeOffset.UtcNow.ToString("O") };
        WriteJournal(journalPath, journal);

        try
        {
            string? txDir = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(journal.BackupDir)));
            if (!string.IsNullOrEmpty(txDir)
                && Path.GetFileName(txDir).StartsWith(".msl-update-tx-", StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(txDir))
            {
                Directory.Delete(txDir, recursive: true);
            }
        }
        catch { }

        if (!noRelaunch)
            TryLaunchDesktop(installDir);

        return journal;
    }

    private static void ExtractWhitelistedZip(string zipPath, string stagingDir, List<string> extracted)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            string normalized = entry.FullName.Replace('/', '\\');
            if (normalized.Contains("..") || Path.IsPathRooted(normalized) || normalized.Contains('\\'))
                throw new SecurityException($"Rejected non-whitelisted or nested path in update zip: {entry.FullName}");
            if (!WhitelistedProgramFiles.Contains(entry.Name))
                throw new SecurityException($"Rejected non-whitelisted program file in update zip: {entry.Name}");
            string dest = Path.GetFullPath(Path.Combine(stagingDir, entry.Name));
            if (!dest.StartsWith(Path.GetFullPath(stagingDir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new SecurityException("ZipSlip path traversal detected");
            entry.ExtractToFile(dest, overwrite: true);
            extracted.Add(entry.Name);
        }
    }

    private static string ValidateInstallDirectory(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir))
            throw new SecurityException("Install directory is required");
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir));
        if (!Path.IsPathRooted(full) || full.Length <= 3)
            throw new SecurityException($"Unsafe install directory: {full}");

        for (string? p = full; p != null; p = Path.GetDirectoryName(p))
        {
            if (Directory.Exists(p) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                throw new SecurityException($"Install path contains reparse point/symlink: {p}");
        }

        // Guard against overlapping MSL user data directories
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var protectedDirs = new List<string>();
        if (!string.IsNullOrWhiteSpace(local))
        {
            protectedDirs.Add(Path.Combine(local, "MSL-Data"));
            string pointer = Path.Combine(local, "MSL", "data-dir.txt");
            if (File.Exists(pointer))
            {
                string custom = File.ReadAllText(pointer).Trim().TrimStart('\uFEFF').Trim();
                if (!string.IsNullOrWhiteSpace(custom)) protectedDirs.Add(Path.GetFullPath(custom));
            }
        }
        foreach (string dataDir in protectedDirs)
        {
            string normData = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDir));
            if (IsSameOrChild(full, normData) || IsSameOrChild(normData, full))
                throw new SecurityException($"Install directory overlaps protected user data directory: {normData}");
        }

        Directory.CreateDirectory(full);
        return full;
    }

    private static bool IsSameOrChild(string parent, string child) =>
        string.Equals(parent, child, StringComparison.OrdinalIgnoreCase)
        || child.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static void EnsureInstallDirectoryWritable(string installDir)
    {
        string probe = Path.Combine(installDir, ".msl-write-probe-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            File.WriteAllBytes(probe, new byte[] { 0x4D, 0x53, 0x4C });
            File.Delete(probe);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new UnauthorizedAccessException($"安装目录缺少写入权限（请检查普通用户目录权限）：{installDir}", ex);
        }
    }

    private static void EnsureTargetFilesNotLocked(string installDir, IEnumerable<string> fileNames)
    {
        foreach (string fileName in fileNames)
        {
            string dest = Path.Combine(installDir, fileName);
            if (!File.Exists(dest)) continue;
            try
            {
                using var fs = new FileStream(dest, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException ex)
            {
                throw new IOException($"目标程序文件正在被占用，无法替换：{fileName}", ex);
            }
        }
    }

    private static void EnsureSufficientDiskSpace(string installDir, long artifactBytes)
    {
        string? root = Path.GetPathRoot(installDir);
        if (string.IsNullOrWhiteSpace(root)) return;
        var drive = new DriveInfo(root);
        long needed = Math.Max(50L * 1024 * 1024, artifactBytes * 3);
        if (drive.AvailableFreeSpace < needed)
            throw new IOException($"Insufficient disk space on {root}: available {drive.AvailableFreeSpace}, required {needed}");
    }

    private static void WaitForLocksReleased(string installDir, TimeSpan timeout)
    {
        var files = new List<string>
        {
            Path.Combine(installDir, "MSL.jar"),
            Path.Combine(installDir, "runtime", "bin", "server", "jvm.dll")
        };
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(local))
        {
            files.Add(Path.Combine(local, "MSL-Data", "daemon.lock"));
            string pointer = Path.Combine(local, "MSL", "data-dir.txt");
            if (File.Exists(pointer))
            {
                try
                {
                    string custom = File.ReadAllText(pointer).Trim().TrimStart('\uFEFF').Trim();
                    if (!string.IsNullOrWhiteSpace(custom))
                        files.Add(Path.Combine(Path.GetFullPath(custom), "daemon.lock"));
                }
                catch { }
            }
        }

        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            bool anyLocked = false;
            foreach (string path in files.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(path)) continue;
                try
                {
                    using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
                }
                catch (IOException)
                {
                    anyLocked = true;
                    break;
                }
                catch (UnauthorizedAccessException)
                {
                    // Ignore unreadable unrelated paths so update pre-check handles permissions explicitly
                }
            }
            if (!anyLocked) return;
            Thread.Sleep(150);
        }
    }

    private static void WaitForProcessExit(int pid, TimeSpan timeout)
    {
        try
        {
            using var proc = Process.GetProcessById(pid);
            if (!proc.WaitForExit((int)timeout.TotalMilliseconds))
                throw new TimeoutException($"Timed out waiting for MSL.Desktop (PID {pid}) to exit");
        }
        catch (ArgumentException)
        {
            // Already exited
        }
    }

    private static (string Version, long Build) ReadInstalledVersion(string installDir)
    {
        string verFile = Path.Combine(installDir, "MSL.version");
        if (!File.Exists(verFile)) return ("unknown", 0);
        string text = File.ReadAllText(verFile).Trim();
        var parts = text.Split('|', 2, StringSplitOptions.TrimEntries);
        long build = parts.Length == 2 && long.TryParse(parts[1], out long b) ? b : 0;
        return (parts[0], build);
    }

    private static void WriteJournal(string path, TransactionJournal journal)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        File.WriteAllText(tmp, JsonSerializer.Serialize(journal, JsonOpts), new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }

    private static void TryLaunchDesktop(string installDir)
    {
        string exe = Path.Combine(installDir, "MSL.Desktop.exe");
        if (!File.Exists(exe)) return;
        try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = installDir }); }
        catch { }
    }
}
