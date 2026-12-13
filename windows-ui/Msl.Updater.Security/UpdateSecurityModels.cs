namespace Msl.Updater.Security;

/// <summary>
/// Pinned MSL Ed25519 public keys (SPKI PEM).
/// Note: Ed25519 authenticates MSL update metadata only; it is NOT Windows Authenticode
/// and does NOT eliminate Windows SmartScreen warnings.
/// </summary>
public static class MslPinnedKeys
{
    public const string RootKeyId = "root-v1";
    public const string ProductionKeyId = "production-v1";
    public const string DevelopmentKeyId = "development-v1";

    public const string RootPublicKeyPem = """
        -----BEGIN PUBLIC KEY-----
        MCowBQYDK2VwAyEAS++TRCyQP/O0n6AM8HjonrqvHgimR87fhuB3zVN381k=
        -----END PUBLIC KEY-----
        """;

    public const string ProductionPublicKeyPem = """
        -----BEGIN PUBLIC KEY-----
        MCowBQYDK2VwAyEATtlObJRBCu6MaYHCyBx+8lr/Ts5gWPA7OOiM+IgqxHc=
        -----END PUBLIC KEY-----
        """;

    public const string DevelopmentPublicKeyPem = """
        -----BEGIN PUBLIC KEY-----
        MCowBQYDK2VwAyEA6dPco8tTVGxp8qCxrzPa34rHAw3TWxGMxiRel7ZSsys=
        -----END PUBLIC KEY-----
        """;
}

public enum UpdateEnvironment
{
    Production,
    Development
}

public sealed record AuthorizedKey(
    string KeyId,
    string Environment,
    string PublicKeyPem,
    string NotBefore,
    string NotAfter
);

public sealed record TrustMetadata(
    int SchemaVersion,
    string Product,
    long TrustVersion,
    string RootKeyId,
    string PublishedAt,
    string ExpiresAt,
    IReadOnlyList<AuthorizedKey> AuthorizedKeys,
    IReadOnlyList<string> RevokedKeyIds
);

public sealed record UpdateManifest(
    int SchemaVersion,
    string Product,
    string Channel,
    string Version,
    long BuildNumber,
    string PublishedAt,
    string ExpiresAt,
    string KeyId,
    string Platform,
    string Arch,
    string FileName,
    long FileSize,
    string Sha256
);

/// <summary>
/// Reserved extension point for future Windows Authenticode verification (disabled in MSL-DIST-001).
/// </summary>
public interface IAuthenticodeVerifier
{
    void Verify(string artifactPath);
}

public sealed class DisabledAuthenticodeVerifier : IAuthenticodeVerifier
{
    public static readonly DisabledAuthenticodeVerifier Instance = new();
    public void Verify(string artifactPath) { }
}
