using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.OpenSsl;

namespace Msl.Updater.Security;

/// <summary>
/// Reusable Ed25519 trust delegation and update manifest verifier for WPF desktop and future standalone Updater.
/// Strictly verifies raw bytes BEFORE parsing JSON, enforces duplicate-key rejection, key rotation/revocation,
/// trust rollback protection, version downgrade protection, expiry, and SHA-256 artifact integrity.
/// </summary>
public static class UpdateSignatureVerifier
{
    public const int SchemaVersion = 1;
    public const int SignatureLength = 64;
    public const int MaxMetadataBytes = 64 * 1024;
    public const string ProductId = "msl";

    private static readonly Regex SafeKeyId = new(@"^[a-z0-9][a-z0-9._-]{1,63}$", RegexOptions.Compiled);
    private static readonly Regex SafeVersion = new(@"^(\d{4}-\d{2}-\d{2}_\d{2}-\d{2}(-\d{2})?|v?\d+\.\d+\.\d+(-[A-Za-z0-9][A-Za-z0-9.-]*)?)$", RegexOptions.Compiled);
    private static readonly Regex SafeFileName = new(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,127}$", RegexOptions.Compiled);
    private static readonly Regex HexSha256 = new(@"^[0-9a-f]{64}$", RegexOptions.Compiled);

    private static readonly HashSet<string> ValidChannels = new(StringComparer.Ordinal) { "stable", "beta", "dev" };
    private static readonly HashSet<string> ValidPlatforms = new(StringComparer.Ordinal) { "windows", "linux" };
    private static readonly HashSet<string> ValidArchs = new(StringComparer.Ordinal) { "x64", "arm64" };

    public static Ed25519PublicKeyParameters ParsePublicKeyPem(string pem)
    {
        if (string.IsNullOrWhiteSpace(pem)) throw new SecurityException("Empty PEM public key");
        using var reader = new StringReader(pem);
        var pemReader = new PemReader(reader);
        var obj = pemReader.ReadObject();
        if (obj is Ed25519PublicKeyParameters pub) return pub;
        throw new SecurityException("PEM does not contain a valid Ed25519 SubjectPublicKeyInfo public key");
    }

    public static Ed25519PrivateKeyParameters ParsePrivateKeyPem(string pem)
    {
        if (string.IsNullOrWhiteSpace(pem)) throw new SecurityException("Empty PEM private key");
        using var reader = new StringReader(pem);
        var pemReader = new PemReader(reader);
        var obj = pemReader.ReadObject();
        if (obj is Ed25519PrivateKeyParameters priv) return priv;
        throw new SecurityException("PEM does not contain a valid Ed25519 PKCS#8 private key");
    }

    public static byte[] SignRawBytes(byte[] rawData, Ed25519PrivateKeyParameters privateKey)
    {
        var signer = new Ed25519Signer();
        signer.Init(true, privateKey);
        signer.BlockUpdate(rawData, 0, rawData.Length);
        byte[] sig = signer.GenerateSignature();
        if (sig.Length != SignatureLength)
            throw new SecurityException($"Unexpected Ed25519 signature length: {sig.Length}");
        return sig;
    }

    public static bool VerifyRawBytes(byte[] rawData, byte[] signature, Ed25519PublicKeyParameters publicKey)
    {
        if (rawData == null || signature == null || signature.Length != SignatureLength || publicKey == null)
            return false;
        var verifier = new Ed25519Signer();
        verifier.Init(false, publicKey);
        verifier.BlockUpdate(rawData, 0, rawData.Length);
        return verifier.VerifySignature(signature);
    }

    public static string ComputeSha256Hex(string filePath)
    {
        using var fs = File.OpenRead(filePath);
        byte[] hash = SHA256.HashData(fs);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static TrustMetadata VerifyTrustMetadata(
        byte[] trustRawBytes,
        byte[] trustSigBytes,
        Ed25519PublicKeyParameters pinnedRootKey,
        long minTrustVersion,
        DateTimeOffset nowUtc)
    {
        if (trustRawBytes == null || trustRawBytes.Length == 0 || trustRawBytes.Length > MaxMetadataBytes)
            throw new SecurityException("Trust metadata size out of bounds");
        if (trustSigBytes == null || trustSigBytes.Length != SignatureLength)
            throw new SecurityException("Trust metadata signature missing or invalid length");

        if (!VerifyRawBytes(trustRawBytes, trustSigBytes, pinnedRootKey))
            throw new SecurityException("Trust metadata Ed25519 signature verification failed");

        AssertNoDuplicateJsonKeys(trustRawBytes);
        var trust = JsonSerializer.Deserialize<TrustMetadata>(trustRawBytes, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new SecurityException("Invalid trust metadata JSON");

        if (trust.SchemaVersion != SchemaVersion)
            throw new SecurityException($"Unsupported trust schemaVersion: {trust.SchemaVersion}");
        if (!string.Equals(trust.Product, ProductId, StringComparison.Ordinal))
            throw new SecurityException($"Invalid product in trust metadata: {trust.Product}");
        if (trust.TrustVersion < minTrustVersion || trust.TrustVersion < 1)
            throw new SecurityException($"Trust metadata rollback detected: {trust.TrustVersion} < {minTrustVersion}");

        var pub = DateTimeOffset.Parse(trust.PublishedAt);
        var exp = DateTimeOffset.Parse(trust.ExpiresAt);
        if (exp <= pub || nowUtc > exp)
            throw new SecurityException("Trust metadata expired or invalid validity window");
        if (trust.AuthorizedKeys == null || trust.AuthorizedKeys.Count == 0)
            throw new SecurityException("Trust metadata contains no authorized keys");

        return trust;
    }

    public static UpdateManifest VerifyUpdate(
        byte[] trustRawBytes,
        byte[] trustSigBytes,
        Ed25519PublicKeyParameters pinnedRootKey,
        long minTrustVersion,
        byte[] manifestRawBytes,
        byte[] manifestSigBytes,
        UpdateEnvironment expectedEnvironment,
        string expectedChannel,
        string expectedPlatform,
        string expectedArch,
        long currentBuildNumber,
        string artifactPath,
        DateTimeOffset nowUtc,
        IAuthenticodeVerifier? authenticodeVerifier = null)
    {
        var trust = VerifyTrustMetadata(trustRawBytes, trustSigBytes, pinnedRootKey, minTrustVersion, nowUtc);
        return VerifyManifestWithTrust(
            trust, manifestRawBytes, manifestSigBytes,
            expectedEnvironment, expectedChannel, expectedPlatform, expectedArch,
            currentBuildNumber, artifactPath, nowUtc, authenticodeVerifier);
    }

    /// <summary>
    /// Verifies trust chain, Ed25519 signature over raw manifest bytes, fields, channel, platform/arch,
    /// anti-downgrade buildNumber, and expiry BEFORE downloading the artifact.
    /// </summary>
    public static UpdateManifest VerifyManifestMetadataOnly(
        TrustMetadata trust,
        byte[] manifestRawBytes,
        byte[] manifestSigBytes,
        UpdateEnvironment expectedEnvironment,
        string expectedChannel,
        string expectedPlatform,
        string expectedArch,
        long currentBuildNumber,
        DateTimeOffset nowUtc)
    {
        if (manifestRawBytes == null || manifestRawBytes.Length == 0 || manifestRawBytes.Length > MaxMetadataBytes)
            throw new SecurityException("Update manifest size out of bounds");
        if (manifestSigBytes == null || manifestSigBytes.Length != SignatureLength)
            throw new SecurityException("Update manifest signature missing or invalid length");
        if (expectedEnvironment == UpdateEnvironment.Production && expectedChannel == "dev")
            throw new SecurityException("Production environment cannot accept dev channel");

        string envWire = expectedEnvironment == UpdateEnvironment.Production ? "production" : "development";
        var revoked = new HashSet<string>(trust.RevokedKeyIds ?? Array.Empty<string>(), StringComparer.Ordinal);
        string? verifiedKeyId = null;

        // Verify-before-parse on exact raw bytes against authorized non-revoked keys in expectedEnvironment
        foreach (var ak in trust.AuthorizedKeys)
        {
            if (ak == null || !string.Equals(ak.Environment, envWire, StringComparison.Ordinal)) continue;
            if (revoked.Contains(ak.KeyId)) continue;
            var nb = DateTimeOffset.Parse(ak.NotBefore);
            var na = DateTimeOffset.Parse(ak.NotAfter);
            if (nowUtc < nb || nowUtc > na) continue;

            var pubKey = ParsePublicKeyPem(ak.PublicKeyPem);
            if (VerifyRawBytes(manifestRawBytes, manifestSigBytes, pubKey))
            {
                verifiedKeyId = ak.KeyId;
                break;
            }
        }
        if (verifiedKeyId == null)
            throw new SecurityException("Update manifest signature rejected (untrusted, revoked, expired, or wrong-environment key)");

        AssertNoDuplicateJsonKeys(manifestRawBytes);
        var manifest = JsonSerializer.Deserialize<UpdateManifest>(manifestRawBytes, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new SecurityException("Invalid update manifest JSON");

        ValidateManifestFields(manifest);

        if (!string.Equals(verifiedKeyId, manifest.KeyId, StringComparison.Ordinal))
            throw new SecurityException($"Manifest keyId mismatch: signed by {verifiedKeyId}, declared {manifest.KeyId}");
        if (!string.Equals(expectedChannel, manifest.Channel, StringComparison.Ordinal))
            throw new SecurityException($"Channel mismatch: expected {expectedChannel}, got {manifest.Channel}");
        if (expectedEnvironment == UpdateEnvironment.Production && manifest.Channel == "dev")
            throw new SecurityException("Production environment rejects dev channel manifest");
        if (!string.Equals(expectedPlatform, manifest.Platform, StringComparison.Ordinal)
            || !string.Equals(expectedArch, manifest.Arch, StringComparison.Ordinal))
            throw new SecurityException("Platform/arch mismatch");
        if (manifest.BuildNumber <= currentBuildNumber)
            throw new SecurityException($"Version downgrade rejected: buildNumber {manifest.BuildNumber} <= {currentBuildNumber}");

        var pubAt = DateTimeOffset.Parse(manifest.PublishedAt);
        var expAt = DateTimeOffset.Parse(manifest.ExpiresAt);
        if (expAt <= pubAt || nowUtc > expAt)
            throw new SecurityException("Update manifest expired");

        return manifest;
    }

    public static UpdateManifest VerifyManifestWithTrust(
        TrustMetadata trust,
        byte[] manifestRawBytes,
        byte[] manifestSigBytes,
        UpdateEnvironment expectedEnvironment,
        string expectedChannel,
        string expectedPlatform,
        string expectedArch,
        long currentBuildNumber,
        string artifactPath,
        DateTimeOffset nowUtc,
        IAuthenticodeVerifier? authenticodeVerifier = null)
    {
        var manifest = VerifyManifestMetadataOnly(
            trust,
            manifestRawBytes,
            manifestSigBytes,
            expectedEnvironment,
            expectedChannel,
            expectedPlatform,
            expectedArch,
            currentBuildNumber,
            nowUtc);

        if (string.IsNullOrWhiteSpace(artifactPath) || !File.Exists(artifactPath))
            throw new FileNotFoundException("Artifact file missing", artifactPath);
        if (!string.Equals(manifest.FileName, Path.GetFileName(artifactPath), StringComparison.Ordinal))
            throw new SecurityException("Artifact filename mismatch");

        long actualSize = new FileInfo(artifactPath).Length;
        if (actualSize != manifest.FileSize)
            throw new SecurityException($"Artifact size mismatch: expected {manifest.FileSize}, got {actualSize}");

        string actualHash = ComputeSha256Hex(artifactPath);
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(actualHash),
                Encoding.ASCII.GetBytes(manifest.Sha256)))
            throw new SecurityException("Artifact SHA-256 mismatch");

        (authenticodeVerifier ?? DisabledAuthenticodeVerifier.Instance).Verify(artifactPath);
        return manifest;
    }

    public static void ValidateManifestFields(UpdateManifest m)
    {
        if (m.SchemaVersion != SchemaVersion) throw new SecurityException($"Unsupported schemaVersion: {m.SchemaVersion}");
        if (!string.Equals(m.Product, ProductId, StringComparison.Ordinal)) throw new SecurityException($"Invalid product: {m.Product}");
        if (string.IsNullOrEmpty(m.Channel) || !ValidChannels.Contains(m.Channel)) throw new SecurityException($"Invalid channel: {m.Channel}");
        if (string.IsNullOrEmpty(m.Version) || !SafeVersion.IsMatch(m.Version)) throw new SecurityException($"Invalid version: {m.Version}");
        if (m.BuildNumber <= 0) throw new SecurityException("buildNumber must be positive");
        if (string.IsNullOrEmpty(m.KeyId) || !SafeKeyId.IsMatch(m.KeyId)) throw new SecurityException($"Invalid keyId: {m.KeyId}");
        if (string.IsNullOrEmpty(m.Platform) || !ValidPlatforms.Contains(m.Platform)) throw new SecurityException($"Invalid platform: {m.Platform}");
        if (string.IsNullOrEmpty(m.Arch) || !ValidArchs.Contains(m.Arch)) throw new SecurityException($"Invalid arch: {m.Arch}");
        if (string.IsNullOrEmpty(m.FileName) || !SafeFileName.IsMatch(m.FileName) || m.FileName.Contains(".."))
            throw new SecurityException($"Unsafe fileName: {m.FileName}");
        if (m.FileSize <= 0) throw new SecurityException("fileSize must be positive");
        if (string.IsNullOrEmpty(m.Sha256) || !HexSha256.IsMatch(m.Sha256)) throw new SecurityException("Invalid sha256");
    }

    private static void AssertNoDuplicateJsonKeys(byte[] utf8Json)
    {
        var reader = new Utf8JsonReader(utf8Json, new JsonReaderOptions
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow
        });
        var stack = new Stack<HashSet<string>>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.StartObject)
            {
                stack.Push(new HashSet<string>(StringComparer.Ordinal));
            }
            else if (reader.TokenType == JsonTokenType.EndObject)
            {
                if (stack.Count > 0) stack.Pop();
            }
            else if (reader.TokenType == JsonTokenType.PropertyName)
            {
                string prop = reader.GetString() ?? "";
                if (stack.Count > 0 && !stack.Peek().Add(prop))
                {
                    throw new SecurityException($"Duplicate JSON property rejected: {prop}");
                }
            }
        }
    }
}
