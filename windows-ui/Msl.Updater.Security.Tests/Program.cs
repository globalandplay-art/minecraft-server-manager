using System.Diagnostics;
using System.Security;
using System.Text;
using System.Text.Json;
using Msl.Updater.Security;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Security;

// Non-JSON domain prefix prevents a valid proof from being an update document.
static void RequireRejected(TrustMetadata trust, byte[] proof, byte[] signature, DateTimeOffset now)
{
    foreach (var channel in new[] { "stable", "beta" })
    {
        try
        {
            UpdateSignatureVerifier.VerifyManifestWithTrust(trust, proof, signature,
                UpdateEnvironment.Production, channel, "windows", "x64", 0, "unused", now);
        }
        catch (JsonException) { continue; }
        throw new SecurityException("Signing proof was accepted as an update");
    }
}

if (args.Length > 0 && args[0] is "--check-root" or "--check-proof")
{
    var nowUtc = DateTimeOffset.UtcNow;
    var metadata = UpdateSignatureVerifier.VerifyTrustMetadata(
        File.ReadAllBytes("trust-out/trust.json"), File.ReadAllBytes("trust-out/trust.json.sig"),
        UpdateSignatureVerifier.ParsePublicKeyPem(MslPinnedKeys.RootPublicKeyPem), 1, nowUtc);
    var id = args[1];
    if (metadata.RootKeyId != MslPinnedKeys.RootKeyId || nowUtc < DateTimeOffset.Parse(metadata.PublishedAt)
        || nowUtc >= DateTimeOffset.Parse(metadata.ExpiresAt) || id != MslPinnedKeys.ProductionKeyId
        || metadata.RevokedKeyIds.Contains(id))
        throw new SecurityException("Invalid production authorization");
    var key = metadata.AuthorizedKeys.Single(k => k.KeyId == id);
    if (key.Environment != "production" || nowUtc < DateTimeOffset.Parse(key.NotBefore)
        || nowUtc >= DateTimeOffset.Parse(key.NotAfter))
        throw new SecurityException("Inactive production key");
    var pk = UpdateSignatureVerifier.ParsePublicKeyPem(key.PublicKeyPem);
    if (!pk.GetEncoded().SequenceEqual(UpdateSignatureVerifier.ParsePublicKeyPem(MslPinnedKeys.ProductionPublicKeyPem).GetEncoded()))
        throw new SecurityException("Production key mismatch");
    File.WriteAllText("authorized.pem", key.PublicKeyPem);
    Console.WriteLine("Root signature, production authorization, dates and revocation verified");
    if (args[0] == "--check-proof")
    {
        var challenge = File.ReadAllBytes("proof.bin");
        var sig = File.ReadAllBytes("proof.sig");
        if (!challenge.AsSpan().StartsWith("MSL:ED25519:KEY-POSSESSION:TEST-ONLY:v1\n"u8)
            || !UpdateSignatureVerifier.VerifyRawBytes(challenge, sig, pk))
            throw new SecurityException("Invalid signing proof");
        RequireRejected(metadata, challenge, sig, nowUtc);
        Console.WriteLine("Proof verified and rejected by production stable and beta update paths");
    }
    return 0;
}

if (args.Length >= 5 && args[0] == "--verify-bundle")
{
    string bundleDir = args[1];
    string channel = args[2];
    string platform = args[3];
    string arch = args[4];
    long minTrust = args.Length >= 6 ? long.Parse(args[5]) : 1;

    byte[] trustRaw = File.ReadAllBytes(Path.Combine(bundleDir, "trust.json"));
    byte[] trustSig = File.ReadAllBytes(Path.Combine(bundleDir, "trust.json.sig"));
    byte[] manRaw = File.ReadAllBytes(Path.Combine(bundleDir, "update.json"));
    byte[] manSig = File.ReadAllBytes(Path.Combine(bundleDir, "update.json.sig"));

    var rootPub = UpdateSignatureVerifier.ParsePublicKeyPem(MslPinnedKeys.RootPublicKeyPem);
    var trust = UpdateSignatureVerifier.VerifyTrustMetadata(trustRaw, trustSig, rootPub, minTrust, DateTimeOffset.UtcNow);
    var doc = JsonDocument.Parse(manRaw);
    string fileName = doc.RootElement.GetProperty("fileName").GetString()!;
    if (fileName is not ("MSL-Windows-x64-Setup.exe" or "MSL-Windows-x64.zip")) throw new SecurityException($"Unexpected package name: {fileName}");
    string artifactPath = Path.Combine(bundleDir, fileName);

    var verified = UpdateSignatureVerifier.VerifyManifestWithTrust(
        trust, manRaw, manSig,
        UpdateEnvironment.Production, channel, platform, arch,
        0, artifactPath, DateTimeOffset.UtcNow);

    Console.WriteLine($"BUNDLE_VERIFIED: version={verified.Version} build={verified.BuildNumber} keyId={verified.KeyId} sha256={verified.Sha256}");
    return 0;
}

int passed = 0, failed = 0;

void Run(string name, Action test)
{
    try
    {
        test();
        Console.WriteLine($"[PASS] {name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        failed++;
    }
}

void ExpectThrows<TEx>(Action act, string msg) where TEx : Exception
{
    try { act(); }
    catch (TEx) { return; }
    throw new Exception($"Expected {typeof(TEx).Name}: {msg}");
}

(Ed25519PrivateKeyParameters Priv, Ed25519PublicKeyParameters Pub, string PubPem) GenKey()
{
    var gen = new Ed25519KeyPairGenerator();
    gen.Init(new Ed25519KeyGenerationParameters(new SecureRandom()));
    var kp = gen.GenerateKeyPair();
    var priv = (Ed25519PrivateKeyParameters)kp.Private;
    var pub = (Ed25519PublicKeyParameters)kp.Public;
    using var sw = new StringWriter();
    var pw = new PemWriter(sw);
    pw.WriteObject(pub);
    pw.Writer.Flush();
    return (priv, pub, sw.ToString());
}

string tempDir = Path.Combine(Path.GetTempPath(), "msl-updater-sec-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempDir);
try
{
    var root = GenKey();
    var prodV1 = GenKey();
    var prodV2 = GenKey();
    var devV1 = GenKey();
    var now = DateTimeOffset.Parse("2026-12-13T08:00:00Z");

    string artifactPath = Path.Combine(tempDir, "MSL-Windows-x64-2026-12-13_16-00.zip");
    File.WriteAllText(artifactPath, "synthetic-msl-release-payload-v1");
    string artifactSha = UpdateSignatureVerifier.ComputeSha256Hex(artifactPath);
    long artifactSize = new FileInfo(artifactPath).Length;

    var trustV1 = new TrustMetadata(
        1, "msl", 1, "root-v1",
        now.AddHours(-1).ToString("O"),
        now.AddDays(365).ToString("O"),
        new[]
        {
            new AuthorizedKey("production-v1", "production", prodV1.PubPem, now.AddDays(-1).ToString("O"), now.AddDays(180).ToString("O")),
            new AuthorizedKey("development-v1", "development", devV1.PubPem, now.AddDays(-1).ToString("O"), now.AddDays(180).ToString("O"))
        },
        Array.Empty<string>());
    byte[] trustV1Bytes = JsonSerializer.SerializeToUtf8Bytes(trustV1);
    byte[] trustV1Sig = UpdateSignatureVerifier.SignRawBytes(trustV1Bytes, root.Priv);

    var manifestObj = new UpdateManifest(
        1, "msl", "stable", "2026-12-13_16-00", 10,
        now.AddMinutes(-5).ToString("O"), now.AddDays(7).ToString("O"),
        "production-v1", "windows", "x64",
        Path.GetFileName(artifactPath), artifactSize, artifactSha);
    byte[] manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifestObj);
    byte[] manifestSig = UpdateSignatureVerifier.SignRawBytes(manifestBytes, prodV1.Priv);

    Run("Valid Ed25519 key-possession proof is never an update", () =>
    {
        var proof = "MSL:ED25519:KEY-POSSESSION:TEST-ONLY:v1\nlocal-fixture"u8.ToArray();
        var signature = UpdateSignatureVerifier.SignRawBytes(proof, prodV1.Priv);
        if (!UpdateSignatureVerifier.VerifyRawBytes(proof, signature, prodV1.Pub))
            throw new Exception("Invalid test signature");
        RequireRejected(trustV1, proof, signature, now);
    });

    Run("1. Pinned real Ed25519 SPKI public keys parse cleanly", () =>
    {
        _ = UpdateSignatureVerifier.ParsePublicKeyPem(MslPinnedKeys.RootPublicKeyPem);
        _ = UpdateSignatureVerifier.ParsePublicKeyPem(MslPinnedKeys.ProductionPublicKeyPem);
        _ = UpdateSignatureVerifier.ParsePublicKeyPem(MslPinnedKeys.DevelopmentPublicKeyPem);
    });

    Run("2. Valid production signature & artifact pass", () =>
    {
        var m = UpdateSignatureVerifier.VerifyUpdate(
            trustV1Bytes, trustV1Sig, root.Pub, 1,
            manifestBytes, manifestSig,
            UpdateEnvironment.Production, "stable", "windows", "x64",
            9, artifactPath, now);
        if (m.BuildNumber != 10) throw new Exception("Unexpected buildNumber");
    });

    Run("3. Wrong root public key rejected", () =>
    {
        var wrongRoot = GenKey();
        ExpectThrows<SecurityException>(() => UpdateSignatureVerifier.VerifyUpdate(
            trustV1Bytes, trustV1Sig, wrongRoot.Pub, 1,
            manifestBytes, manifestSig,
            UpdateEnvironment.Production, "stable", "windows", "x64",
            9, artifactPath, now), "wrong root key");
    });

    Run("4. Tampered manifest raw bytes rejected", () =>
    {
        byte[] tampered = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(manifestBytes) + " ");
        ExpectThrows<SecurityException>(() => UpdateSignatureVerifier.VerifyUpdate(
            trustV1Bytes, trustV1Sig, root.Pub, 1,
            tampered, manifestSig,
            UpdateEnvironment.Production, "stable", "windows", "x64",
            9, artifactPath, now), "tampered manifest");
    });

    Run("5. Tampered artifact rejected", () =>
    {
        string badPath = Path.Combine(tempDir, "MSL-Windows-x64-2026-12-13_16-00.zip");
        string orig = File.ReadAllText(badPath);
        try
        {
            File.WriteAllText(badPath, "tampered-msl-release-payload-v1!");
            ExpectThrows<SecurityException>(() => UpdateSignatureVerifier.VerifyUpdate(
                trustV1Bytes, trustV1Sig, root.Pub, 1,
                manifestBytes, manifestSig,
                UpdateEnvironment.Production, "stable", "windows", "x64",
                9, badPath, now), "tampered artifact");
        }
        finally { File.WriteAllText(badPath, orig); }
    });

    Run("6. Missing signature rejected", () =>
    {
        ExpectThrows<SecurityException>(() => UpdateSignatureVerifier.VerifyUpdate(
            trustV1Bytes, trustV1Sig, root.Pub, 1,
            manifestBytes, Array.Empty<byte>(),
            UpdateEnvironment.Production, "stable", "windows", "x64",
            9, artifactPath, now), "missing sig");
    });

    Run("7. Production rejects development key & unauthorized key", () =>
    {
        var devM = manifestObj with { KeyId = "development-v1" };
        byte[] devBytes = JsonSerializer.SerializeToUtf8Bytes(devM);
        byte[] devSig = UpdateSignatureVerifier.SignRawBytes(devBytes, devV1.Priv);
        ExpectThrows<SecurityException>(() => UpdateSignatureVerifier.VerifyUpdate(
            trustV1Bytes, trustV1Sig, root.Pub, 1,
            devBytes, devSig,
            UpdateEnvironment.Production, "stable", "windows", "x64",
            9, artifactPath, now), "dev key in prod");

        var unauthM = manifestObj with { KeyId = "production-v2" };
        byte[] unauthBytes = JsonSerializer.SerializeToUtf8Bytes(unauthM);
        byte[] unauthSig = UpdateSignatureVerifier.SignRawBytes(unauthBytes, prodV2.Priv);
        ExpectThrows<SecurityException>(() => UpdateSignatureVerifier.VerifyUpdate(
            trustV1Bytes, trustV1Sig, root.Pub, 1,
            unauthBytes, unauthSig,
            UpdateEnvironment.Production, "stable", "windows", "x64",
            9, artifactPath, now), "unauthorized key");
    });

    Run("8. Key rotation, revocation, trust rollback, downgrade & expiry", () =>
    {
        var trustV2 = new TrustMetadata(
            1, "msl", 2, "root-v1",
            now.AddMinutes(-1).ToString("O"),
            now.AddDays(365).ToString("O"),
            new[]
            {
                new AuthorizedKey("production-v1", "production", prodV1.PubPem, now.AddDays(-1).ToString("O"), now.AddDays(180).ToString("O")),
                new AuthorizedKey("production-v2", "production", prodV2.PubPem, now.AddDays(-1).ToString("O"), now.AddDays(180).ToString("O"))
            },
            new[] { "production-v1" });
        byte[] t2Bytes = JsonSerializer.SerializeToUtf8Bytes(trustV2);
        byte[] t2Sig = UpdateSignatureVerifier.SignRawBytes(t2Bytes, root.Priv);

        // Revoked v1 rejected
        ExpectThrows<SecurityException>(() => UpdateSignatureVerifier.VerifyUpdate(
            t2Bytes, t2Sig, root.Pub, 2,
            manifestBytes, manifestSig,
            UpdateEnvironment.Production, "stable", "windows", "x64",
            9, artifactPath, now), "revoked key");

        // Rotated v2 accepted
        var m2 = manifestObj with { KeyId = "production-v2", BuildNumber = 11, Version = "2026-12-13_16-05" };
        byte[] m2Bytes = JsonSerializer.SerializeToUtf8Bytes(m2);
        byte[] m2Sig = UpdateSignatureVerifier.SignRawBytes(m2Bytes, prodV2.Priv);
        UpdateSignatureVerifier.VerifyUpdate(
            t2Bytes, t2Sig, root.Pub, 2,
            m2Bytes, m2Sig,
            UpdateEnvironment.Production, "stable", "windows", "x64",
            10, artifactPath, now);

        // Trust rollback rejected
        ExpectThrows<SecurityException>(() => UpdateSignatureVerifier.VerifyUpdate(
            trustV1Bytes, trustV1Sig, root.Pub, 2,
            manifestBytes, manifestSig,
            UpdateEnvironment.Production, "stable", "windows", "x64",
            9, artifactPath, now), "trust rollback");

        // Version downgrade rejected
        ExpectThrows<SecurityException>(() => UpdateSignatureVerifier.VerifyUpdate(
            t2Bytes, t2Sig, root.Pub, 2,
            m2Bytes, m2Sig,
            UpdateEnvironment.Production, "stable", "windows", "x64",
            11, artifactPath, now), "version downgrade");

        // Expired manifest rejected
        ExpectThrows<SecurityException>(() => UpdateSignatureVerifier.VerifyUpdate(
            t2Bytes, t2Sig, root.Pub, 2,
            m2Bytes, m2Sig,
            UpdateEnvironment.Production, "stable", "windows", "x64",
            10, artifactPath, now.AddDays(8)), "expired manifest");
    });

    Run("9. OpenSSL 3.5.6 (AES-256-CBC encrypted PKCS#8) <-> C# .NET 8 interop", () =>
    {
        string osslPriv = Path.Combine(tempDir, "ossl-ed25519-enc.key");
        string osslPub = Path.Combine(tempDir, "ossl-ed25519-enc.pub");
        string msgFile = Path.Combine(tempDir, "ossl-msg.json");
        string sigFile = Path.Combine(tempDir, "ossl-msg.json.sig");
        File.WriteAllText(msgFile, "{\"test\":\"openssl-aes256cbc-interop\",\"build\":42}");

        void ExecOssl(string args, string? pass = null)
        {
            var psi = new ProcessStartInfo("openssl", args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            if (pass != null) psi.Environment["TEST_OSSL_PASS"] = pass;
            using var p = Process.Start(psi)!;
            string err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) throw new Exception($"openssl {args} failed: {err}");
        }

        const string testPass = "ephemeral-test-passphrase-2026";
        ExecOssl($"genpkey -algorithm ED25519 -aes-256-cbc -pass env:TEST_OSSL_PASS -out \"{osslPriv}\"", testPass);
        ExecOssl($"pkey -in \"{osslPriv}\" -passin env:TEST_OSSL_PASS -pubout -out \"{osslPub}\"", testPass);
        ExecOssl($"pkeyutl -sign -inkey \"{osslPriv}\" -passin env:TEST_OSSL_PASS -rawin -in \"{msgFile}\" -out \"{sigFile}\"", testPass);

        byte[] sig = File.ReadAllBytes(sigFile);
        if (sig.Length != 64) throw new Exception($"Expected 64-byte OpenSSL sig, got {sig.Length}");
        var pubKey = UpdateSignatureVerifier.ParsePublicKeyPem(File.ReadAllText(osslPub));
        if (!UpdateSignatureVerifier.VerifyRawBytes(File.ReadAllBytes(msgFile), sig, pubKey))
            throw new Exception("C# BouncyCastle failed to verify OpenSSL AES-256-CBC Ed25519 signature");
    });

    Run("10. Persistent UpdateStateStore enforces anti-rollback across restarts", () =>
    {
        string stateFile = Path.Combine(tempDir, "update-state.json");
        var store1 = new UpdateStateStore(stateFile);
        var s0 = store1.Load();
        if (s0.MinTrustVersion != 1 || s0.LastAcceptedBuildNumber != 0)
            throw new Exception("Unexpected initial state");

        store1.RecordAccepted(trustVersion: 2, buildNumber: 15, version: "2026-12-13_16-00");

        // Simulate restart with a new UpdateStateStore instance
        var store2 = new UpdateStateStore(stateFile);
        var s1 = store2.Load();
        if (s1.MinTrustVersion != 2 || s1.LastAcceptedBuildNumber != 15)
            throw new Exception("Persisted state did not survive restart");

        // Attempt to roll back trustVersion or buildNumber must fail
        ExpectThrows<SecurityException>(() => store2.RecordAccepted(1, 16, "2026-12-13_16-05"), "trust rollback in store");
        ExpectThrows<SecurityException>(() => store2.RecordAccepted(2, 14, "2026-12-13_15-00"), "build downgrade in store");
    });
}
finally
{
    try { Directory.Delete(tempDir, true); } catch { }
}

Console.WriteLine($"SUMMARY: {passed} PASSED / {failed} FAILED");
return failed == 0 ? 0 : 1;
