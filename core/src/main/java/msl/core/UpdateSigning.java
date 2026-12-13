package msl.core;

import com.fasterxml.jackson.core.JsonParser;
import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import java.io.IOException;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.LinkOption;
import java.nio.file.Path;
import java.security.*;
import java.security.spec.PKCS8EncodedKeySpec;
import java.security.spec.X509EncodedKeySpec;
import java.time.Instant;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.*;
import java.util.regex.Pattern;

/**
 * Ed25519 software update signing, trust delegation (offline root -> release key),
 * strict update.json generation, and raw-byte signature verification using Java 21 native cryptography.
 *
 * Note: Ed25519 verifies MSL update authenticity and integrity only; it is NOT Windows Authenticode
 * and does NOT eliminate Windows SmartScreen prompts.
 */
public final class UpdateSigning {
    public static final int SCHEMA_VERSION = 1;
    public static final int SIGNATURE_LENGTH = 64;
    public static final int MAX_METADATA_BYTES = 64 * 1024;
    public static final String PRODUCT_ID = "msl";

    public static final String ROOT_KEY_ID = "root-v1";
    public static final String PRODUCTION_KEY_ID = "production-v1";
    public static final String DEVELOPMENT_KEY_ID = "development-v1";

    public static final String PINNED_ROOT_PUBLIC_KEY_PEM = """
            -----BEGIN PUBLIC KEY-----
            MCowBQYDK2VwAyEAS++TRCyQP/O0n6AM8HjonrqvHgimR87fhuB3zVN381k=
            -----END PUBLIC KEY-----
            """;

    public static final String PINNED_PRODUCTION_PUBLIC_KEY_PEM = """
            -----BEGIN PUBLIC KEY-----
            MCowBQYDK2VwAyEATtlObJRBCu6MaYHCyBx+8lr/Ts5gWPA7OOiM+IgqxHc=
            -----END PUBLIC KEY-----
            """;

    public static final String PINNED_DEVELOPMENT_PUBLIC_KEY_PEM = """
            -----BEGIN PUBLIC KEY-----
            MCowBQYDK2VwAyEA6dPco8tTVGxp8qCxrzPa34rHAw3TWxGMxiRel7ZSsys=
            -----END PUBLIC KEY-----
            """;

    private static final Pattern SAFE_KEY_ID = Pattern.compile("^[a-z0-9][a-z0-9._-]{1,63}$");
    private static final Pattern SAFE_VERSION = Pattern.compile("^(\\d{4}-\\d{2}-\\d{2}_\\d{2}-\\d{2}(-\\d{2})?|v?\\d+\\.\\d+\\.\\d+(-[A-Za-z0-9][A-Za-z0-9.-]*)?)$");
    private static final Pattern SAFE_FILENAME = Pattern.compile("^[A-Za-z0-9][A-Za-z0-9._-]{0,127}$");
    private static final Pattern HEX_SHA256 = Pattern.compile("^[0-9a-f]{64}$");
    private static final Set<String> VALID_ENVIRONMENTS = Set.of("production", "development");
    private static final Set<String> VALID_CHANNELS = Set.of("stable", "beta", "dev");
    private static final Set<String> VALID_PLATFORMS = Set.of("windows", "linux");
    private static final Set<String> VALID_ARCHS = Set.of("x64", "arm64");

    private static final ObjectMapper STRICT_JSON = new ObjectMapper()
            .enable(JsonParser.Feature.STRICT_DUPLICATE_DETECTION);

    private UpdateSigning() {}

    public enum Environment {
        PRODUCTION("production"),
        DEVELOPMENT("development");

        private final String wire;
        Environment(String wire) { this.wire = wire; }
        public String wire() { return wire; }
    }

    public record AuthorizedKey(
            String keyId,
            String environment,
            String publicKeyPem,
            String notBefore,
            String notAfter
    ) {}

    public record TrustMetadata(
            int schemaVersion,
            String product,
            long trustVersion,
            String rootKeyId,
            String publishedAt,
            String expiresAt,
            List<AuthorizedKey> authorizedKeys,
            List<String> revokedKeyIds
    ) {}

    public record UpdateManifest(
            int schemaVersion,
            String product,
            String channel,
            String version,
            long buildNumber,
            String publishedAt,
            String expiresAt,
            String keyId,
            String platform,
            String arch,
            String fileName,
            long fileSize,
            String sha256
    ) {}

    /** Reserved extension point for future Windows Authenticode verification (disabled in MSL-DIST-001). */
    public interface AuthenticodeVerifier {
        AuthenticodeVerifier DISABLED = file -> {};
        void verify(Path artifactFile) throws IOException;
    }

    public static KeyPair generateEphemeralKeyPair() throws GeneralSecurityException {
        return KeyPairGenerator.getInstance("Ed25519").generateKeyPair();
    }

    public static String toPublicKeyPem(PublicKey key) {
        String b64 = Base64.getMimeEncoder(64, "\n".getBytes(StandardCharsets.US_ASCII))
                .encodeToString(key.getEncoded());
        return "-----BEGIN PUBLIC KEY-----\n" + b64 + "\n-----END PUBLIC KEY-----\n";
    }

    public static String toPrivateKeyPem(PrivateKey key) {
        String b64 = Base64.getMimeEncoder(64, "\n".getBytes(StandardCharsets.US_ASCII))
                .encodeToString(key.getEncoded());
        return "-----BEGIN PRIVATE KEY-----\n" + b64 + "\n-----END PRIVATE KEY-----\n";
    }

    public static PublicKey parsePublicKeyPem(String pem) throws GeneralSecurityException {
        byte[] der = decodePem(pem, "PUBLIC KEY");
        return KeyFactory.getInstance("Ed25519").generatePublic(new X509EncodedKeySpec(der));
    }

    public static PrivateKey parsePrivateKeyPem(String pem) throws GeneralSecurityException {
        byte[] der = decodePem(pem, "PRIVATE KEY");
        return KeyFactory.getInstance("Ed25519").generatePrivate(new PKCS8EncodedKeySpec(der));
    }

    private static byte[] decodePem(String pem, String expectedType) throws GeneralSecurityException {
        if (pem == null || pem.isBlank()) throw new GeneralSecurityException("Empty PEM input");
        String begin = "-----BEGIN " + expectedType + "-----";
        String end = "-----END " + expectedType + "-----";
        int start = pem.indexOf(begin);
        int stop = pem.indexOf(end);
        if (start < 0 || stop <= start) {
            throw new GeneralSecurityException("Invalid PEM block: expected " + expectedType);
        }
        String body = pem.substring(start + begin.length(), stop).replaceAll("\\s+", "");
        try {
            return Base64.getDecoder().decode(body);
        } catch (IllegalArgumentException e) {
            throw new GeneralSecurityException("Invalid Base64 in PEM", e);
        }
    }

    public static byte[] signRawBytes(byte[] rawData, PrivateKey privateKey) throws GeneralSecurityException {
        Signature sig = Signature.getInstance("Ed25519");
        sig.initSign(privateKey);
        sig.update(rawData);
        byte[] out = sig.sign();
        if (out.length != SIGNATURE_LENGTH) {
            throw new GeneralSecurityException("Unexpected Ed25519 signature length: " + out.length);
        }
        return out;
    }

    public static boolean verifyRawBytes(byte[] rawData, byte[] signature, PublicKey publicKey) throws GeneralSecurityException {
        if (rawData == null || signature == null || signature.length != SIGNATURE_LENGTH || publicKey == null) {
            return false;
        }
        Signature sig = Signature.getInstance("Ed25519");
        sig.initVerify(publicKey);
        sig.update(rawData);
        return sig.verify(signature);
    }

    public static String sha256File(Path file) throws IOException {
        try {
            MessageDigest md = MessageDigest.getInstance("SHA-256");
            byte[] buf = new byte[64 * 1024];
            try (InputStream in = Files.newInputStream(file, LinkOption.NOFOLLOW_LINKS)) {
                for (int n; (n = in.read(buf)) != -1;) {
                    md.update(buf, 0, n);
                }
            }
            return HexFormat.of().formatHex(md.digest());
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException("SHA-256 unavailable", e);
        }
    }

    public static byte[] generateManifestBytes(
            Path artifactFile,
            String channel,
            String version,
            long buildNumber,
            String keyId,
            String platform,
            String arch,
            Instant publishedAt,
            Instant expiresAt
    ) throws IOException {
        if (!Files.isRegularFile(artifactFile, LinkOption.NOFOLLOW_LINKS)) {
            throw new IOException("Artifact file not found: " + artifactFile);
        }
        String fileName = artifactFile.getFileName().toString();
        long size = Files.size(artifactFile);
        String sha256 = sha256File(artifactFile);
        var manifest = new UpdateManifest(
                SCHEMA_VERSION,
                PRODUCT_ID,
                channel,
                version,
                buildNumber,
                DateTimeFormatter.ISO_INSTANT.format(publishedAt.atOffset(ZoneOffset.UTC)),
                DateTimeFormatter.ISO_INSTANT.format(expiresAt.atOffset(ZoneOffset.UTC)),
                keyId,
                platform,
                arch,
                fileName,
                size,
                sha256
        );
        validateManifestFields(manifest);
        return STRICT_JSON.writerWithDefaultPrettyPrinter().writeValueAsBytes(manifest);
    }

    public static byte[] generateTrustBytes(TrustMetadata trust) throws IOException {
        return STRICT_JSON.writerWithDefaultPrettyPrinter().writeValueAsBytes(trust);
    }

    public static TrustMetadata verifyTrustMetadata(
            byte[] trustRawBytes,
            byte[] trustSigBytes,
            PublicKey pinnedRootPublicKey,
            long minTrustVersion,
            Instant now
    ) throws IOException, GeneralSecurityException {
        if (trustRawBytes == null || trustRawBytes.length == 0 || trustRawBytes.length > MAX_METADATA_BYTES) {
            throw new IOException("Trust metadata size out of bounds");
        }
        if (trustSigBytes == null || trustSigBytes.length != SIGNATURE_LENGTH) {
            throw new SecurityException("Trust metadata signature missing or invalid length");
        }
        // Verify-before-parse on exact raw bytes
        if (!verifyRawBytes(trustRawBytes, trustSigBytes, pinnedRootPublicKey)) {
            throw new SecurityException("Trust metadata Ed25519 signature verification failed");
        }
        JsonNode root = STRICT_JSON.readTree(trustRawBytes);
        if (!root.isObject()) throw new IOException("Trust metadata must be a JSON object");
        TrustMetadata trust = STRICT_JSON.treeToValue(root, TrustMetadata.class);

        if (trust.schemaVersion() != SCHEMA_VERSION) {
            throw new IOException("Unsupported trust schemaVersion: " + trust.schemaVersion());
        }
        if (!PRODUCT_ID.equals(trust.product())) {
            throw new IOException("Unexpected product in trust metadata: " + trust.product());
        }
        if (trust.trustVersion() < minTrustVersion || trust.trustVersion() < 1) {
            throw new SecurityException("Trust metadata rollback detected: " + trust.trustVersion() + " < " + minTrustVersion);
        }
        Instant pub = Instant.parse(trust.publishedAt());
        Instant exp = Instant.parse(trust.expiresAt());
        if (!exp.isAfter(pub) || now.isAfter(exp)) {
            throw new SecurityException("Trust metadata expired or invalid validity window");
        }
        if (trust.authorizedKeys() == null || trust.authorizedKeys().isEmpty()) {
            throw new IOException("Trust metadata contains no authorized keys");
        }
        return trust;
    }

    public static UpdateManifest verifyUpdate(
            byte[] trustRawBytes,
            byte[] trustSigBytes,
            PublicKey pinnedRootPublicKey,
            long minTrustVersion,
            byte[] manifestRawBytes,
            byte[] manifestSigBytes,
            Environment expectedEnv,
            String expectedChannel,
            String expectedPlatform,
            String expectedArch,
            long currentBuildNumber,
            Path artifactFile,
            Instant now,
            AuthenticodeVerifier authenticodeVerifier
    ) throws IOException, GeneralSecurityException {
        TrustMetadata trust = verifyTrustMetadata(trustRawBytes, trustSigBytes, pinnedRootPublicKey, minTrustVersion, now);
        return verifyManifestWithTrust(
                trust, manifestRawBytes, manifestSigBytes,
                expectedEnv, expectedChannel, expectedPlatform, expectedArch,
                currentBuildNumber, artifactFile, now, authenticodeVerifier);
    }

    public static UpdateManifest verifyManifestWithTrust(
            TrustMetadata trust,
            byte[] manifestRawBytes,
            byte[] manifestSigBytes,
            Environment expectedEnv,
            String expectedChannel,
            String expectedPlatform,
            String expectedArch,
            long currentBuildNumber,
            Path artifactFile,
            Instant now,
            AuthenticodeVerifier authenticodeVerifier
    ) throws IOException, GeneralSecurityException {
        if (manifestRawBytes == null || manifestRawBytes.length == 0 || manifestRawBytes.length > MAX_METADATA_BYTES) {
            throw new IOException("Update manifest size out of bounds");
        }
        if (manifestSigBytes == null || manifestSigBytes.length != SIGNATURE_LENGTH) {
            throw new SecurityException("Update manifest signature missing or invalid length");
        }
        if (expectedEnv == Environment.PRODUCTION && "dev".equals(expectedChannel)) {
            throw new SecurityException("Production environment cannot accept dev channel");
        }

        // Verify raw bytes against every authorized, non-revoked, valid-window key for expectedEnv BEFORE parsing manifest
        Set<String> revoked = trust.revokedKeyIds() == null ? Set.of() : Set.copyOf(trust.revokedKeyIds());
        String verifiedKeyId = null;
        for (AuthorizedKey ak : trust.authorizedKeys()) {
            if (ak == null || !expectedEnv.wire().equals(ak.environment())) continue;
            if (revoked.contains(ak.keyId())) continue;
            Instant nb = Instant.parse(ak.notBefore());
            Instant na = Instant.parse(ak.notAfter());
            if (now.isBefore(nb) || now.isAfter(na)) continue;
            PublicKey pub = parsePublicKeyPem(ak.publicKeyPem());
            if (verifyRawBytes(manifestRawBytes, manifestSigBytes, pub)) {
                verifiedKeyId = ak.keyId();
                break;
            }
        }
        if (verifiedKeyId == null) {
            throw new SecurityException("Update manifest signature rejected (untrusted, revoked, expired, or wrong-environment key)");
        }

        // Only parse after cryptographic verification of raw bytes succeeds
        JsonNode node = STRICT_JSON.readTree(manifestRawBytes);
        if (!node.isObject()) throw new IOException("Update manifest must be a JSON object");
        UpdateManifest manifest = STRICT_JSON.treeToValue(node, UpdateManifest.class);
        validateManifestFields(manifest);

        if (!verifiedKeyId.equals(manifest.keyId())) {
            throw new SecurityException("Manifest keyId mismatch: signed by " + verifiedKeyId + ", declared " + manifest.keyId());
        }
        if (!expectedChannel.equals(manifest.channel())) {
            throw new SecurityException("Channel mismatch: expected " + expectedChannel + ", got " + manifest.channel());
        }
        if (expectedEnv == Environment.PRODUCTION && "dev".equals(manifest.channel())) {
            throw new SecurityException("Production environment rejects dev channel manifest");
        }
        if (!expectedPlatform.equals(manifest.platform()) || !expectedArch.equals(manifest.arch())) {
            throw new SecurityException("Platform/arch mismatch");
        }
        if (manifest.buildNumber() <= currentBuildNumber) {
            throw new SecurityException("Version downgrade rejected: buildNumber " + manifest.buildNumber() + " <= " + currentBuildNumber);
        }
        Instant pub = Instant.parse(manifest.publishedAt());
        Instant exp = Instant.parse(manifest.expiresAt());
        if (!exp.isAfter(pub) || now.isAfter(exp)) {
            throw new SecurityException("Update manifest expired");
        }

        // Verify downloaded artifact
        if (artifactFile == null || !Files.isRegularFile(artifactFile, LinkOption.NOFOLLOW_LINKS)) {
            throw new IOException("Artifact file missing: " + artifactFile);
        }
        if (!manifest.fileName().equals(artifactFile.getFileName().toString())) {
            throw new SecurityException("Artifact filename mismatch");
        }
        long actualSize = Files.size(artifactFile);
        if (actualSize != manifest.fileSize()) {
            throw new SecurityException("Artifact size mismatch: expected " + manifest.fileSize() + ", got " + actualSize);
        }
        String actualHash = sha256File(artifactFile);
        if (!MessageDigest.isEqual(
                actualHash.getBytes(StandardCharsets.US_ASCII),
                manifest.sha256().getBytes(StandardCharsets.US_ASCII))) {
            throw new SecurityException("Artifact SHA-256 mismatch");
        }
        if (authenticodeVerifier != null) {
            authenticodeVerifier.verify(artifactFile);
        }
        return manifest;
    }

    public static void validateManifestFields(UpdateManifest m) throws IOException {
        if (m.schemaVersion() != SCHEMA_VERSION) throw new IOException("Unsupported schemaVersion: " + m.schemaVersion());
        if (!PRODUCT_ID.equals(m.product())) throw new IOException("Invalid product: " + m.product());
        if (m.channel() == null || !VALID_CHANNELS.contains(m.channel())) throw new IOException("Invalid channel: " + m.channel());
        if (m.version() == null || !SAFE_VERSION.matcher(m.version()).matches()) throw new IOException("Invalid version: " + m.version());
        if (m.buildNumber() <= 0) throw new IOException("buildNumber must be positive");
        if (m.keyId() == null || !SAFE_KEY_ID.matcher(m.keyId()).matches()) throw new IOException("Invalid keyId: " + m.keyId());
        if (m.platform() == null || !VALID_PLATFORMS.contains(m.platform())) throw new IOException("Invalid platform: " + m.platform());
        if (m.arch() == null || !VALID_ARCHS.contains(m.arch())) throw new IOException("Invalid arch: " + m.arch());
        if (m.fileName() == null || !SAFE_FILENAME.matcher(m.fileName()).matches() || m.fileName().contains("..")) {
            throw new IOException("Unsafe fileName: " + m.fileName());
        }
        if (m.fileSize() <= 0) throw new IOException("fileSize must be positive");
        if (m.sha256() == null || !HEX_SHA256.matcher(m.sha256()).matches()) throw new IOException("Invalid sha256");
    }
}
