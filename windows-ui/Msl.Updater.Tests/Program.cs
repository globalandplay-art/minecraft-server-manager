using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security;
using System.Text;
using System.Text.Json;
using Msl.Desktop.Services;
using Msl.Updater;
using Msl.Updater.Security;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Security;

int passed = 0, failed = 0;

void Pass(string name) { Console.WriteLine($"[PASS] {name}"); passed++; }
void Fail(string name, Exception ex) { Console.WriteLine($"[FAIL] {name}: {ex.Message}"); failed++; }

static (Ed25519PrivateKeyParameters Priv, string PubPem) GenKey()
{
    var gen = new Ed25519KeyPairGenerator();
    gen.Init(new Ed25519KeyGenerationParameters(new SecureRandom()));
    var kp = gen.GenerateKeyPair();
    using var sw = new StringWriter();
    var pw = new PemWriter(sw);
    pw.WriteObject(kp.Public);
    pw.Writer.Flush();
    return ((Ed25519PrivateKeyParameters)kp.Private, sw.ToString());
}

static byte[] MakeZipBytes(string version, long build, string exeMarker)
{
    using var ms = new MemoryStream();
    using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
    {
        var e1 = zip.CreateEntry("MSL.Desktop.exe");
        using (var s = e1.Open()) s.Write(Encoding.UTF8.GetBytes($"FAKE-PE-{version}-{build}-{exeMarker}"));
        var e2 = zip.CreateEntry("MSL.jar");
        using (var s = e2.Open()) s.Write(Encoding.UTF8.GetBytes($"FAKE-JAR-{version}-{build}"));
    }
    return ms.ToArray();
}

static (byte[] TrustRaw, byte[] TrustSig, byte[] ManifestRaw, byte[] ManifestSig, byte[] Artifact) BuildSignedRelease(
    Ed25519PrivateKeyParameters rootPriv,
    Ed25519PrivateKeyParameters prodPriv,
    string prodPubPem,
    string version,
    long buildNumber,
    string fileName,
    byte[] artifactBytes,
    string channel = "stable")
{
    var now = DateTimeOffset.UtcNow;
    var trustObj = new
    {
        schemaVersion = 1,
        product = "msl",
        trustVersion = 1L,
        rootKeyId = "root-v1",
        publishedAt = now.AddMinutes(-5).ToString("O"),
        expiresAt = now.AddDays(30).ToString("O"),
        authorizedKeys = new[]
        {
            new
            {
                keyId = "production-v1",
                environment = "production",
                publicKeyPem = prodPubPem,
                notBefore = now.AddDays(-1).ToString("O"),
                notAfter = now.AddDays(30).ToString("O")
            }
        },
        revokedKeyIds = Array.Empty<string>()
    };
    byte[] trustRaw = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(trustObj));
    byte[] trustSig = UpdateSignatureVerifier.SignRawBytes(trustRaw, rootPriv);

    string tmp = Path.GetTempFileName();
    File.WriteAllBytes(tmp, artifactBytes);
    string sha = UpdateSignatureVerifier.ComputeSha256Hex(tmp);
    File.Delete(tmp);

    var manifestObj = new
    {
        schemaVersion = 1,
        product = "msl",
        channel,
        version,
        buildNumber,
        publishedAt = now.AddMinutes(-1).ToString("O"),
        expiresAt = now.AddDays(30).ToString("O"),
        keyId = "production-v1",
        platform = "windows",
        arch = "x64",
        fileName,
        fileSize = artifactBytes.LongLength,
        sha256 = sha
    };
    byte[] manifestRaw = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifestObj));
    byte[] manifestSig = UpdateSignatureVerifier.SignRawBytes(manifestRaw, prodPriv);
    return (trustRaw, trustSig, manifestRaw, manifestSig, artifactBytes);
}

string rootTemp = Path.Combine(Path.GetTempPath(), "msl-e2e-update-" + Guid.NewGuid().ToString("N")[..8]);
Directory.CreateDirectory(rootTemp);

try
{
    var (rootPriv, rootPubPem) = GenKey();
    var (prodPriv, prodPubPem) = GenKey();
    var (roguePriv, _) = GenKey();

    string installDir = Path.Combine(rootTemp, "app");
    string userDataDir = Path.Combine(rootTemp, "user-data");
    string cacheDir = Path.Combine(rootTemp, "cache");
    string stateFile = Path.Combine(rootTemp, "update-state.json");
    Directory.CreateDirectory(installDir);
    Directory.CreateDirectory(Path.Combine(userDataDir, "instances", "world1"));

    // Seed v1 installation + user data
    File.WriteAllText(Path.Combine(installDir, "MSL.Desktop.exe"), "FAKE-PE-v1-100");
    File.WriteAllText(Path.Combine(installDir, "MSL.jar"), "FAKE-JAR-v1-100");
    File.WriteAllText(Path.Combine(installDir, "MSL.version"), "2026-12-18_16-00|100");
    string worldMarker = Path.Combine(userDataDir, "instances", "world1", "level.dat");
    File.WriteAllText(worldMarker, "PRECIOUS-MINECRAFT-WORLD-DATA");
    string worldHashBefore = UpdateSignatureVerifier.ComputeSha256Hex(worldMarker);

    // Prepare signed v2 (build 101)
    var v2Zip = MakeZipBytes("2026-12-18_16-30", 101, "V2-OK");
    var v2 = BuildSignedRelease(rootPriv, prodPriv, prodPubPem, "2026-12-18_16-30", 101, "MSL-Windows-x64.zip", v2Zip);

    // Seed partial download (.part) to prove HTTP Range 206 resume works
    string expectedV2Dir = Path.Combine(cacheDir, "2026-12-18_16-30-b101");
    Directory.CreateDirectory(expectedV2Dir);
    int splitAt = v2Zip.Length / 2;
    File.WriteAllBytes(Path.Combine(expectedV2Dir, "MSL-Windows-x64.zip.part"), v2Zip[..splitAt]);

    var handler = new FakeReleasesHandler();
    handler.SetRelease("2026-12-18_16-30", "v2 release notes", v2.TrustRaw, v2.TrustSig, v2.ManifestRaw, v2.ManifestSig, "MSL-Windows-x64.zip", v2.Artifact);

    // 1. E2E: Discover v2 -> Range Resume Download -> Verify -> Upgrade v1 -> v2 -> User Data Preserved
    try
    {
        using var svc = new UpdateService(
            installDir: installDir,
            cacheRoot: cacheDir,
            stateFilePath: stateFile,
            releasesApiUrl: "https://fake.local/releases",
            pinnedRootPem: rootPubPem,
            environment: UpdateEnvironment.Production,
            httpHandler: handler);
        svc.Configure(autoCheck: true, autoDownload: true, channel: "stable");

        var snap = await svc.CheckForUpdatesAsync(manual: true);
        if (snap.Status != UpdateStatus.ReadyToInstall)
            throw new Exception($"Expected ReadyToInstall, got {snap.Status}: {snap.ErrorMessage}");
        if (!handler.SawRangeResume)
            throw new Exception("Expected HTTP Range 206 resume to be used");

        var tx = UpdaterEngine.Apply(new UpdaterOptions(
            InstallDir: installDir,
            BundleDir: svc.PendingBundleDir!,
            Channel: "stable",
            StateFilePath: stateFile,
            PinnedRootPem: rootPubPem,
            Environment: UpdateEnvironment.Production,
            NoRelaunch: true));

        if (tx.Phase != TransactionPhase.Commit)
            throw new Exception($"Expected Commit, got {tx.Phase}: {tx.ErrorMessage}");
        if (!File.ReadAllText(Path.Combine(installDir, "MSL.Desktop.exe")).Contains("V2-OK"))
            throw new Exception("MSL.Desktop.exe was not updated to v2");
        if (File.ReadAllText(Path.Combine(installDir, "MSL.version")) != "2026-12-18_16-30|101")
            throw new Exception("MSL.version mismatch after upgrade");
        if (UpdateSignatureVerifier.ComputeSha256Hex(worldMarker) != worldHashBefore)
            throw new Exception("User Minecraft world data was modified!");

        Pass("1. Two-version E2E upgrade (v1->v2), Range resume, Ed25519+SHA256 verification, user data preserved");
    }
    catch (Exception ex) { Fail("1. Two-version E2E upgrade", ex); }

    // 2. Simulated v3 install failure -> Automatic rollback to v2 + anti-downgrade high-water mark preserved
    try
    {
        var v3Zip = MakeZipBytes("2026-12-18_17-00", 102, "V3-BROKEN");
        var v3 = BuildSignedRelease(rootPriv, prodPriv, prodPubPem, "2026-12-18_17-00", 102, "MSL-Windows-x64.zip", v3Zip);
        string v3Bundle = Path.Combine(rootTemp, "v3-bundle");
        Directory.CreateDirectory(v3Bundle);
        File.WriteAllBytes(Path.Combine(v3Bundle, "trust.json"), v3.TrustRaw);
        File.WriteAllBytes(Path.Combine(v3Bundle, "trust.json.sig"), v3.TrustSig);
        File.WriteAllBytes(Path.Combine(v3Bundle, "update.json"), v3.ManifestRaw);
        File.WriteAllBytes(Path.Combine(v3Bundle, "update.json.sig"), v3.ManifestSig);
        File.WriteAllBytes(Path.Combine(v3Bundle, "MSL-Windows-x64.zip"), v3.Artifact);

        var tx = UpdaterEngine.Apply(new UpdaterOptions(
            InstallDir: installDir,
            BundleDir: v3Bundle,
            Channel: "stable",
            StateFilePath: stateFile,
            PinnedRootPem: rootPubPem,
            Environment: UpdateEnvironment.Production,
            NoRelaunch: true,
            InjectFailPhase: "verify"));

        if (tx.Phase != TransactionPhase.Restored)
            throw new Exception($"Expected Restored after verify failure, got {tx.Phase}");
        if (!File.ReadAllText(Path.Combine(installDir, "MSL.Desktop.exe")).Contains("V2-OK"))
            throw new Exception("Rollback failed to restore v2 MSL.Desktop.exe");
        if (File.ReadAllText(Path.Combine(installDir, "MSL.version")) != "2026-12-18_16-30|101")
            throw new Exception("Rollback failed to restore v2 MSL.version");

        var persisted = new UpdateStateStore(stateFile).Load();
        if (persisted.LastAcceptedBuildNumber != 101)
            throw new Exception($"High-water mark corrupted after rollback: {persisted.LastAcceptedBuildNumber}");

        Pass("2. Simulated v3 failure automatically rolls back to v2 and preserves anti-downgrade high-water mark (101)");
    }
    catch (Exception ex) { Fail("2. Simulated failure & rollback", ex); }

    // 3. Crash / power-loss journal recovery restores v2 cleanly
    try
    {
        string crashBackup = Path.Combine(rootTemp, "crash-backup");
        Directory.CreateDirectory(crashBackup);
        File.Copy(Path.Combine(installDir, "MSL.Desktop.exe"), Path.Combine(crashBackup, "MSL.Desktop.exe"), true);
        File.Copy(Path.Combine(installDir, "MSL.version"), Path.Combine(crashBackup, "MSL.version"), true);
        // Simulate partial corrupted write mid-Apply before power loss
        File.WriteAllText(Path.Combine(installDir, "MSL.Desktop.exe"), "CORRUPTED-HALF-WRITTEN");
        string journalFile = Path.Combine(rootTemp, "crash-journal.json");
        var interrupted = new TransactionJournal(
            "tx-crash", installDir, crashBackup, Path.Combine(rootTemp, "crash-stage"),
            "2026-12-18_16-30", 101, "2026-12-18_17-00", 102, new string('a', 64),
            TransactionPhase.Apply, new List<string> { "MSL.Desktop.exe", "MSL.version" },
            new List<string> { "MSL.Desktop.exe" }, DateTimeOffset.UtcNow.ToString("O"), null);
        File.WriteAllText(journalFile, JsonSerializer.Serialize(interrupted));

        var recovered = UpdaterEngine.Recover(journalFile, noRelaunch: true);
        if (recovered.Phase != TransactionPhase.Restored)
            throw new Exception($"Expected Restored, got {recovered.Phase}");
        if (!File.ReadAllText(Path.Combine(installDir, "MSL.Desktop.exe")).Contains("V2-OK"))
            throw new Exception("Crash recovery did not restore v2 binary");

        Pass("3. Mid-Apply crash/power-loss journal recovery restores v2 cleanly");
    }
    catch (Exception ex) { Fail("3. Crash recovery", ex); }

    // 4. Tampered update artifact rejected by UpdateService and UpdaterEngine
    try
    {
        var v3Zip = MakeZipBytes("2026-12-18_17-30", 103, "V3-CLEAN");
        var v3 = BuildSignedRelease(rootPriv, prodPriv, prodPubPem, "2026-12-18_17-30", 103, "MSL-Windows-x64.zip", v3Zip);
        byte[] tampered = (byte[])v3.Artifact.Clone();
        tampered[0] ^= 0xFF;

        var badHandler = new FakeReleasesHandler();
        badHandler.SetRelease("2026-12-18_17-30", "tampered", v3.TrustRaw, v3.TrustSig, v3.ManifestRaw, v3.ManifestSig, "MSL-Windows-x64.zip", tampered);

        using var svc = new UpdateService(installDir, Path.Combine(rootTemp, "cache-bad"), stateFile, "https://fake.local/releases", rootPubPem, UpdateEnvironment.Production, badHandler);
        svc.Configure(true, true, "stable");
        var snap = await svc.CheckForUpdatesAsync(manual: true);
        if (snap.Status != UpdateStatus.Failed)
            throw new Exception($"Expected Failed on tampered artifact, got {snap.Status}");

        Pass("4. Tampered update package rejected before installation");
    }
    catch (Exception ex) { Fail("4. Tampered artifact rejection", ex); }

    // 5. Downgrade (build 100 <= 101) & rogue-key manifest rejected
    try
    {
        var oldZip = MakeZipBytes("2026-12-18_16-00", 100, "OLD-V1");
        var oldRel = BuildSignedRelease(rootPriv, prodPriv, prodPubPem, "2026-12-18_16-00", 100, "MSL-Windows-x64.zip", oldZip);
        string oldBundle = Path.Combine(rootTemp, "old-bundle");
        Directory.CreateDirectory(oldBundle);
        File.WriteAllBytes(Path.Combine(oldBundle, "trust.json"), oldRel.TrustRaw);
        File.WriteAllBytes(Path.Combine(oldBundle, "trust.json.sig"), oldRel.TrustSig);
        File.WriteAllBytes(Path.Combine(oldBundle, "update.json"), oldRel.ManifestRaw);
        File.WriteAllBytes(Path.Combine(oldBundle, "update.json.sig"), oldRel.ManifestSig);
        File.WriteAllBytes(Path.Combine(oldBundle, "MSL-Windows-x64.zip"), oldRel.Artifact);

        bool downgradeRejected = false;
        try
        {
            UpdaterEngine.Apply(new UpdaterOptions(installDir, oldBundle, "stable", stateFile, PinnedRootPem: rootPubPem, NoRelaunch: true));
        }
        catch (SecurityException) { downgradeRejected = true; }
        if (!downgradeRejected) throw new Exception("Downgrade build 100 was not rejected!");

        // Rogue key signed manifest
        var rogueRel = BuildSignedRelease(rootPriv, roguePriv, prodPubPem, "2026-12-18_18-00", 105, "MSL-Windows-x64.zip", oldZip);
        string rogueBundle = Path.Combine(rootTemp, "rogue-bundle");
        Directory.CreateDirectory(rogueBundle);
        File.WriteAllBytes(Path.Combine(rogueBundle, "trust.json"), rogueRel.TrustRaw);
        File.WriteAllBytes(Path.Combine(rogueBundle, "trust.json.sig"), rogueRel.TrustSig);
        File.WriteAllBytes(Path.Combine(rogueBundle, "update.json"), rogueRel.ManifestRaw);
        File.WriteAllBytes(Path.Combine(rogueBundle, "update.json.sig"), rogueRel.ManifestSig);
        File.WriteAllBytes(Path.Combine(rogueBundle, "MSL-Windows-x64.zip"), rogueRel.Artifact);

        bool rogueRejected = false;
        try
        {
            UpdaterEngine.Apply(new UpdaterOptions(installDir, rogueBundle, "stable", stateFile, PinnedRootPem: rootPubPem, NoRelaunch: true));
        }
        catch (SecurityException) { rogueRejected = true; }
        if (!rogueRejected) throw new Exception("Unauthorized rogue-key manifest was not rejected!");

        Pass("5. Downgrade (build 100 <= 101) and unauthorized rogue-key release both rejected");
    }
    catch (Exception ex) { Fail("5. Downgrade & rogue-key rejection", ex); }

    // 6. Locked target file during apply fails cleanly and preserves v2
    try
    {
        var v4Zip = MakeZipBytes("2026-12-18_18-30", 104, "V4-LOCKED");
        var v4 = BuildSignedRelease(rootPriv, prodPriv, prodPubPem, "2026-12-18_18-30", 104, "MSL-Windows-x64.zip", v4Zip);
        string v4Bundle = Path.Combine(rootTemp, "v4-bundle");
        Directory.CreateDirectory(v4Bundle);
        File.WriteAllBytes(Path.Combine(v4Bundle, "trust.json"), v4.TrustRaw);
        File.WriteAllBytes(Path.Combine(v4Bundle, "trust.json.sig"), v4.TrustSig);
        File.WriteAllBytes(Path.Combine(v4Bundle, "update.json"), v4.ManifestRaw);
        File.WriteAllBytes(Path.Combine(v4Bundle, "update.json.sig"), v4.ManifestSig);
        File.WriteAllBytes(Path.Combine(v4Bundle, "MSL-Windows-x64.zip"), v4.Artifact);

        TransactionJournal lockTx;
        using (var lockStream = new FileStream(Path.Combine(installDir, "MSL.Desktop.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            lockTx = UpdaterEngine.Apply(new UpdaterOptions(installDir, v4Bundle, "stable", stateFile, JournalPath: Path.Combine(rootTemp, "lock-j.json"), PinnedRootPem: rootPubPem, NoRelaunch: true));
        }
        if (lockTx.Phase != TransactionPhase.Restored)
            throw new Exception($"Expected Restored when target exe is locked, got {lockTx.Phase}");
        if (!File.ReadAllText(Path.Combine(installDir, "MSL.Desktop.exe")).Contains("V2-OK"))
            throw new Exception("Locked-file rollback corrupted v2 binary");

        Pass("6. Locked target binary fails cleanly and rolls back to v2 without corruption");
    }
    catch (Exception ex) { Fail("6. Locked file handling", ex); }

    // 7. Network outage handled gracefully + same-version re-check returns UpToDate (no duplicate prompt)
    try
    {
        var downHandler = new ThrowingHttpHandler();
        using var svcDown = new UpdateService(installDir, Path.Combine(rootTemp, "cache-down"), stateFile, "https://fake.local/releases", rootPubPem, UpdateEnvironment.Production, downHandler);
        svcDown.Configure(true, false, "stable");
        var sDown = await svcDown.CheckForUpdatesAsync(manual: true);
        if (sDown.Status != UpdateStatus.Failed)
            throw new Exception($"Expected Failed on network outage, got {sDown.Status}");

        // Re-check against v2 (build 101) when v2 is already installed -> UpToDate
        using var svcSame = new UpdateService(installDir, Path.Combine(rootTemp, "cache-same"), stateFile, "https://fake.local/releases", rootPubPem, UpdateEnvironment.Production, handler);
        svcSame.Configure(true, false, "stable");
        var sSame = await svcSame.CheckForUpdatesAsync(manual: true);
        if (sSame.Status != UpdateStatus.UpToDate)
            throw new Exception($"Expected UpToDate when re-checking installed build 101, got {sSame.Status}");

        Pass("7. Network outage handled gracefully & same-version re-check returns UpToDate");
    }
    catch (Exception ex) { Fail("7. Network outage & duplicate check", ex); }

    // 8. Channel isolation (stable rejects beta & production rejects dev)
    try
    {
        var betaZip = MakeZipBytes("2026-12-18_19-00", 106, "BETA-ONLY");
        var now = DateTimeOffset.UtcNow;
        var trustObj = new
        {
            schemaVersion = 1, product = "msl", trustVersion = 1L, rootKeyId = "root-v1",
            publishedAt = now.AddMinutes(-5).ToString("O"), expiresAt = now.AddDays(30).ToString("O"),
            authorizedKeys = new[] { new { keyId = "production-v1", environment = "production", publicKeyPem = prodPubPem, notBefore = now.AddDays(-1).ToString("O"), notAfter = now.AddDays(30).ToString("O") } },
            revokedKeyIds = Array.Empty<string>()
        };
        byte[] trustRaw = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(trustObj));
        byte[] trustSig = UpdateSignatureVerifier.SignRawBytes(trustRaw, rootPriv);
        var trust = UpdateSignatureVerifier.VerifyTrustMetadata(trustRaw, trustSig, UpdateSignatureVerifier.ParsePublicKeyPem(rootPubPem), 1, now);

        var betaManifest = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            schemaVersion = 1, product = "msl", channel = "beta", version = "2026-12-18_19-00", buildNumber = 106L,
            publishedAt = now.AddMinutes(-1).ToString("O"), expiresAt = now.AddDays(30).ToString("O"),
            keyId = "production-v1", platform = "windows", arch = "x64", fileName = "MSL-Windows-x64.zip",
            fileSize = betaZip.LongLength, sha256 = new string('a', 64)
        }));
        var betaSig = UpdateSignatureVerifier.SignRawBytes(betaManifest, prodPriv);

        bool betaRejectedOnStable = false;
        try { UpdateSignatureVerifier.VerifyManifestMetadataOnly(trust, betaManifest, betaSig, UpdateEnvironment.Production, "stable", "windows", "x64", 101, now); }
        catch (SecurityException) { betaRejectedOnStable = true; }
        if (!betaRejectedOnStable) throw new Exception("Beta manifest was not rejected on stable channel");

        bool devRejectedOnProd = false;
        try { UpdateSignatureVerifier.VerifyManifestMetadataOnly(trust, betaManifest, betaSig, UpdateEnvironment.Production, "dev", "windows", "x64", 101, now); }
        catch (SecurityException) { devRejectedOnProd = true; }
        if (!devRejectedOnProd) throw new Exception("Dev channel was not rejected in Production environment");

        Pass("8. Channel isolation verified (stable rejects beta; production rejects dev)");
    }
    catch (Exception ex) { Fail("8. Channel isolation", ex); }

    // 9. Broken PE executable fails real --self-check and auto-rolls back, then valid v5 upgrade succeeds
    try
    {
        // Construct a broken MZ executable that cannot run --self-check
        byte[] brokenZip;
        using (var ms = new MemoryStream())
        {
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                var e1 = zip.CreateEntry("MSL.Desktop.exe");
                using (var s = e1.Open()) s.Write(new byte[] { (byte)'M', (byte)'Z', 0x00, 0x01, 0x02, 0x03 });
            }
            brokenZip = ms.ToArray();
        }
        var vBroken = BuildSignedRelease(rootPriv, prodPriv, prodPubPem, "2026-12-18_19-30", 107, "MSL-Windows-x64.zip", brokenZip);
        string brokenBundle = Path.Combine(rootTemp, "broken-pe-bundle");
        Directory.CreateDirectory(brokenBundle);
        File.WriteAllBytes(Path.Combine(brokenBundle, "trust.json"), vBroken.TrustRaw);
        File.WriteAllBytes(Path.Combine(brokenBundle, "trust.json.sig"), vBroken.TrustSig);
        File.WriteAllBytes(Path.Combine(brokenBundle, "update.json"), vBroken.ManifestRaw);
        File.WriteAllBytes(Path.Combine(brokenBundle, "update.json.sig"), vBroken.ManifestSig);
        File.WriteAllBytes(Path.Combine(brokenBundle, "MSL-Windows-x64.zip"), vBroken.Artifact);

        var brokenTx = UpdaterEngine.Apply(new UpdaterOptions(installDir, brokenBundle, "stable", stateFile, JournalPath: Path.Combine(rootTemp, "broken-j.json"), PinnedRootPem: rootPubPem, NoRelaunch: true));
        if (brokenTx.Phase != TransactionPhase.Restored)
            throw new Exception($"Expected Restored when new PE fails --self-check, got {brokenTx.Phase}");
        if (!File.ReadAllText(Path.Combine(installDir, "MSL.Desktop.exe")).Contains("V2-OK"))
            throw new Exception("Broken PE rollback did not restore v2");

        // Now verify subsequent valid upgrade (build 108) succeeds cleanly after rollback!
        var v5Zip = MakeZipBytes("2026-12-18_20-00", 108, "V5-AFTER-ROLLBACK");
        var v5 = BuildSignedRelease(rootPriv, prodPriv, prodPubPem, "2026-12-18_20-00", 108, "MSL-Windows-x64.zip", v5Zip);
        string v5Bundle = Path.Combine(rootTemp, "v5-bundle");
        Directory.CreateDirectory(v5Bundle);
        File.WriteAllBytes(Path.Combine(v5Bundle, "trust.json"), v5.TrustRaw);
        File.WriteAllBytes(Path.Combine(v5Bundle, "trust.json.sig"), v5.TrustSig);
        File.WriteAllBytes(Path.Combine(v5Bundle, "update.json"), v5.ManifestRaw);
        File.WriteAllBytes(Path.Combine(v5Bundle, "update.json.sig"), v5.ManifestSig);
        File.WriteAllBytes(Path.Combine(v5Bundle, "MSL-Windows-x64.zip"), v5.Artifact);

        var v5Tx = UpdaterEngine.Apply(new UpdaterOptions(installDir, v5Bundle, "stable", stateFile, JournalPath: Path.Combine(rootTemp, "v5-j.json"), PinnedRootPem: rootPubPem, NoRelaunch: true));
        if (v5Tx.Phase != TransactionPhase.Commit)
            throw new Exception($"Expected Commit on post-rollback upgrade, got {v5Tx.Phase}: {v5Tx.ErrorMessage}");
        if (!File.ReadAllText(Path.Combine(installDir, "MSL.Desktop.exe")).Contains("V5-AFTER-ROLLBACK"))
            throw new Exception("Post-rollback upgrade did not install v5");

        Pass("9. Broken PE startup health-check auto-rolls back to v2, and subsequent v5 upgrade succeeds");
    }
    catch (Exception ex) { Fail("9. Startup health-check rollback & post-rollback upgrade", ex); }

    // 10. Channel switch resets ETag cache (not trapped by 304) and clears stale cross-channel pending manifest
    try
    {
        if (Directory.GetDirectories(rootTemp, ".msl-update-tx-*").Length > 0)
            throw new Exception("Rolled-back transactions left behind .msl-update-tx-* temporary directories");

        var vBetaZip = MakeZipBytes("2026-12-18_20-30", 109, "V6-BETA");
        var vBeta = BuildSignedRelease(rootPriv, prodPriv, prodPubPem, "2026-12-18_20-30", 109, "MSL-Windows-x64.zip", vBetaZip, channel: "beta");
        var chHandler = new FakeReleasesHandler { EnableEtag304 = true };
        chHandler.SetRelease("2026-12-18_20-30", "beta notes", vBeta.TrustRaw, vBeta.TrustSig, vBeta.ManifestRaw, vBeta.ManifestSig, "MSL-Windows-x64.zip", vBeta.Artifact, prerelease: true);

        using var svcCh = new UpdateService(installDir, Path.Combine(rootTemp, "cache-ch"), stateFile, "https://fake.local/releases", rootPubPem, UpdateEnvironment.Production, chHandler);
        svcCh.Configure(autoCheck: true, autoDownload: false, channel: "stable");

        var stableSnap = await svcCh.CheckForUpdatesAsync(manual: false);
        if (stableSnap.Status != UpdateStatus.UpToDate)
            throw new Exception($"Expected UpToDate on stable when only beta#109 exists, got {stableSnap.Status}");

        // Switch to beta -> ETag must be invalidated so non-manual check does not get 304 UpToDate
        svcCh.Configure(autoCheck: true, autoDownload: false, channel: "beta");
        var betaSnap = await svcCh.CheckForUpdatesAsync(manual: false);
        if (betaSnap.Status != UpdateStatus.UpdateAvailable || betaSnap.AvailableBuildNumber != 109)
            throw new Exception($"Expected UpdateAvailable#109 after switching to beta, got {betaSnap.Status} ({betaSnap.AvailableBuildNumber})");

        // Switch back to stable -> pending beta manifest must be cleared immediately
        svcCh.Configure(autoCheck: true, autoDownload: false, channel: "stable");
        var revertedSnap = svcCh.GetSnapshot();
        if (revertedSnap.Status != UpdateStatus.Idle || revertedSnap.AvailableVersion != null || svcCh.PendingManifest != null)
            throw new Exception($"Expected Idle with null pending manifest after switching back to stable, got {revertedSnap.Status} ({revertedSnap.AvailableVersion})");

        Pass("10. Channel switch invalidates ETag cache, clears cross-channel pending manifest, and rollback cleans .msl-update-tx-*");
    }
    catch (Exception ex) { Fail("10. Channel switch & rollback temp cleanup", ex); }
}
finally
{
    try { Directory.Delete(rootTemp, true); } catch { }
}

Console.WriteLine($"E2E SUMMARY: {passed} PASSED / {failed} FAILED");
return failed == 0 ? 0 : 1;

sealed class FakeReleasesHandler : HttpMessageHandler
{
    private readonly Dictionary<string, byte[]> _blobs = new(StringComparer.Ordinal);
    private string _releasesJson = "[]";
    public bool SawRangeResume { get; private set; }
    public bool EnableEtag304 { get; set; }

    public void SetRelease(string tag, string body, byte[] trust, byte[] trustSig, byte[] manifest, byte[] manifestSig, string artifactName, byte[] artifact, bool prerelease = false)
    {
        _blobs["https://fake.local/dl/trust.json"] = trust;
        _blobs["https://fake.local/dl/trust.json.sig"] = trustSig;
        _blobs["https://fake.local/dl/update.json"] = manifest;
        _blobs["https://fake.local/dl/update.json.sig"] = manifestSig;
        _blobs[$"https://fake.local/dl/{artifactName}"] = artifact;

        var rels = new[]
        {
            new
            {
                tag_name = tag,
                draft = false,
                prerelease,
                body,
                assets = new[]
                {
                    new { name = "trust.json", browser_download_url = "https://fake.local/dl/trust.json" },
                    new { name = "trust.json.sig", browser_download_url = "https://fake.local/dl/trust.json.sig" },
                    new { name = "update.json", browser_download_url = "https://fake.local/dl/update.json" },
                    new { name = "update.json.sig", browser_download_url = "https://fake.local/dl/update.json.sig" },
                    new { name = artifactName, browser_download_url = $"https://fake.local/dl/{artifactName}" }
                }
            }
        };
        _releasesJson = JsonSerializer.Serialize(rels);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string url = request.RequestUri!.ToString();
        if (url == "https://fake.local/releases")
        {
            if (EnableEtag304 && request.Headers.IfNoneMatch.Any(e => e.Tag == "\"v2-etag\""))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotModified));
            }
            var r = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_releasesJson, Encoding.UTF8, "application/json")
            };
            r.Headers.ETag = new EntityTagHeaderValue("\"v2-etag\"");
            return Task.FromResult(r);
        }

        if (_blobs.TryGetValue(url, out var data))
        {
            if (request.Headers.Range?.Ranges.FirstOrDefault() is { From: long from } && from > 0 && from < data.Length)
            {
                SawRangeResume = true;
                var slice = data[(int)from..];
                var r = new HttpResponseMessage(HttpStatusCode.PartialContent)
                {
                    Content = new ByteArrayContent(slice)
                };
                r.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, data.Length - 1, data.Length);
                return Task.FromResult(r);
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(data) });
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}

sealed class ThrowingHttpHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => throw new HttpRequestException("Simulated GitHub network outage");
}
