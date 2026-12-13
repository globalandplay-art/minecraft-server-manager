package msl.core;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.security.KeyPair;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.List;

import static org.junit.jupiter.api.Assertions.*;

class UpdateSigningTest {

    @TempDir
    Path temp;

    private record Fixture(
            KeyPair root,
            KeyPair prodV1,
            KeyPair prodV2,
            KeyPair devV1,
            byte[] trustBytes,
            byte[] trustSig,
            Path artifact,
            byte[] manifestBytes,
            byte[] manifestSig,
            Instant now
    ) {}

    private Fixture createFixture() throws Exception {
        KeyPair root = UpdateSigning.generateEphemeralKeyPair();
        KeyPair prodV1 = UpdateSigning.generateEphemeralKeyPair();
        KeyPair prodV2 = UpdateSigning.generateEphemeralKeyPair();
        KeyPair devV1 = UpdateSigning.generateEphemeralKeyPair();
        Instant now = Instant.parse("2026-12-13T08:00:00Z");

        var trust = new UpdateSigning.TrustMetadata(
                1, "msl", 1, "root-v1",
                now.minus(1, ChronoUnit.HOURS).toString(),
                now.plus(365, ChronoUnit.DAYS).toString(),
                List.of(
                        new UpdateSigning.AuthorizedKey("production-v1", "production",
                                UpdateSigning.toPublicKeyPem(prodV1.getPublic()),
                                now.minus(1, ChronoUnit.DAYS).toString(),
                                now.plus(180, ChronoUnit.DAYS).toString()),
                        new UpdateSigning.AuthorizedKey("development-v1", "development",
                                UpdateSigning.toPublicKeyPem(devV1.getPublic()),
                                now.minus(1, ChronoUnit.DAYS).toString(),
                                now.plus(180, ChronoUnit.DAYS).toString())
                ),
                List.of()
        );
        byte[] trustBytes = UpdateSigning.generateTrustBytes(trust);
        byte[] trustSig = UpdateSigning.signRawBytes(trustBytes, root.getPrivate());

        Path artifact = temp.resolve("MSL-Windows-x64-2026-12-13_16-00.zip");
        Files.writeString(artifact, "synthetic-msl-release-payload-v1");

        byte[] manifestBytes = UpdateSigning.generateManifestBytes(
                artifact, "stable", "2026-12-13_16-00", 10,
                "production-v1", "windows", "x64",
                now.minus(5, ChronoUnit.MINUTES),
                now.plus(7, ChronoUnit.DAYS));
        byte[] manifestSig = UpdateSigning.signRawBytes(manifestBytes, prodV1.getPrivate());

        return new Fixture(root, prodV1, prodV2, devV1, trustBytes, trustSig, artifact, manifestBytes, manifestSig, now);
    }

    @Test
    void pinnedRealPublicKeysParseCleanly() throws Exception {
        assertNotNull(UpdateSigning.parsePublicKeyPem(UpdateSigning.PINNED_ROOT_PUBLIC_KEY_PEM));
        assertNotNull(UpdateSigning.parsePublicKeyPem(UpdateSigning.PINNED_PRODUCTION_PUBLIC_KEY_PEM));
        assertNotNull(UpdateSigning.parsePublicKeyPem(UpdateSigning.PINNED_DEVELOPMENT_PUBLIC_KEY_PEM));
    }

    @Test
    void validSignatureAndArtifactPass() throws Exception {
        var f = createFixture();
        var m = UpdateSigning.verifyUpdate(
                f.trustBytes, f.trustSig, f.root.getPublic(), 1,
                f.manifestBytes, f.manifestSig,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                9, f.artifact, f.now, UpdateSigning.AuthenticodeVerifier.DISABLED);
        assertEquals("2026-12-13_16-00", m.version());
        assertEquals(10, m.buildNumber());
    }

    @Test
    void rejectsWrongPublicKeyTamperedManifestTamperedArtifactAndMissingSig() throws Exception {
        var f = createFixture();
        KeyPair wrongRoot = UpdateSigning.generateEphemeralKeyPair();

        // Wrong root public key
        assertThrows(SecurityException.class, () -> UpdateSigning.verifyUpdate(
                f.trustBytes, f.trustSig, wrongRoot.getPublic(), 1,
                f.manifestBytes, f.manifestSig,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                9, f.artifact, f.now, null));

        // Tampered manifest raw bytes (even whitespace)
        byte[] tamperedManifest = (new String(f.manifestBytes, StandardCharsets.UTF_8) + " ").getBytes(StandardCharsets.UTF_8);
        assertThrows(SecurityException.class, () -> UpdateSigning.verifyUpdate(
                f.trustBytes, f.trustSig, f.root.getPublic(), 1,
                tamperedManifest, f.manifestSig,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                9, f.artifact, f.now, null));

        // Missing signature
        assertThrows(SecurityException.class, () -> UpdateSigning.verifyUpdate(
                f.trustBytes, f.trustSig, f.root.getPublic(), 1,
                f.manifestBytes, new byte[0],
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                9, f.artifact, f.now, null));

        // Tampered artifact
        Path tamperedArtifact = temp.resolve("MSL-Windows-x64-2026-12-13_16-00.zip");
        Files.writeString(tamperedArtifact, "tampered-msl-release-payload-v1!");
        assertThrows(SecurityException.class, () -> UpdateSigning.verifyUpdate(
                f.trustBytes, f.trustSig, f.root.getPublic(), 1,
                f.manifestBytes, f.manifestSig,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                9, tamperedArtifact, f.now, null));
    }

    @Test
    void enforcesProductionVsDevelopmentIsolationAndUnauthorizedKeyRejection() throws Exception {
        var f = createFixture();
        byte[] devManifest = UpdateSigning.generateManifestBytes(
                f.artifact, "stable", "2026-12-13_16-00", 10,
                "development-v1", "windows", "x64",
                f.now.minus(5, ChronoUnit.MINUTES), f.now.plus(7, ChronoUnit.DAYS));
        byte[] devSig = UpdateSigning.signRawBytes(devManifest, f.devV1.getPrivate());

        // Production MUST reject development key
        assertThrows(SecurityException.class, () -> UpdateSigning.verifyUpdate(
                f.trustBytes, f.trustSig, f.root.getPublic(), 1,
                devManifest, devSig,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                9, f.artifact, f.now, null));

        // Unauthorized key (prodV2 not in trust.json) MUST be rejected
        byte[] unauthManifest = UpdateSigning.generateManifestBytes(
                f.artifact, "stable", "2026-12-13_16-00", 10,
                "production-v2", "windows", "x64",
                f.now.minus(5, ChronoUnit.MINUTES), f.now.plus(7, ChronoUnit.DAYS));
        byte[] unauthSig = UpdateSigning.signRawBytes(unauthManifest, f.prodV2.getPrivate());
        assertThrows(SecurityException.class, () -> UpdateSigning.verifyUpdate(
                f.trustBytes, f.trustSig, f.root.getPublic(), 1,
                unauthManifest, unauthSig,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                9, f.artifact, f.now, null));
    }

    @Test
    void supportsKeyRotationRevocationAndBlocksDowngradeAndExpiry() throws Exception {
        var f = createFixture();
        // Rotate to production-v2 and revoke production-v1 in trustVersion 2
        var trustV2 = new UpdateSigning.TrustMetadata(
                1, "msl", 2, "root-v1",
                f.now.minus(1, ChronoUnit.MINUTES).toString(),
                f.now.plus(365, ChronoUnit.DAYS).toString(),
                List.of(
                        new UpdateSigning.AuthorizedKey("production-v1", "production",
                                UpdateSigning.toPublicKeyPem(f.prodV1.getPublic()),
                                f.now.minus(1, ChronoUnit.DAYS).toString(),
                                f.now.plus(180, ChronoUnit.DAYS).toString()),
                        new UpdateSigning.AuthorizedKey("production-v2", "production",
                                UpdateSigning.toPublicKeyPem(f.prodV2.getPublic()),
                                f.now.minus(1, ChronoUnit.DAYS).toString(),
                                f.now.plus(180, ChronoUnit.DAYS).toString())
                ),
                List.of("production-v1")
        );
        byte[] trustV2Bytes = UpdateSigning.generateTrustBytes(trustV2);
        byte[] trustV2Sig = UpdateSigning.signRawBytes(trustV2Bytes, f.root.getPrivate());

        // Old prodV1 manifest MUST be rejected under trustV2
        assertThrows(SecurityException.class, () -> UpdateSigning.verifyUpdate(
                trustV2Bytes, trustV2Sig, f.root.getPublic(), 2,
                f.manifestBytes, f.manifestSig,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                9, f.artifact, f.now, null));

        // New prodV2 manifest MUST pass under trustV2
        byte[] m2 = UpdateSigning.generateManifestBytes(
                f.artifact, "stable", "2026-12-13_16-05", 11,
                "production-v2", "windows", "x64",
                f.now.minus(1, ChronoUnit.MINUTES), f.now.plus(7, ChronoUnit.DAYS));
        byte[] s2 = UpdateSigning.signRawBytes(m2, f.prodV2.getPrivate());
        assertEquals(11, UpdateSigning.verifyUpdate(
                trustV2Bytes, trustV2Sig, f.root.getPublic(), 2,
                m2, s2,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                10, f.artifact, f.now, null).buildNumber());

        // Trust rollback (trustV1 when minTrustVersion=2) MUST fail
        assertThrows(SecurityException.class, () -> UpdateSigning.verifyUpdate(
                f.trustBytes, f.trustSig, f.root.getPublic(), 2,
                f.manifestBytes, f.manifestSig,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                9, f.artifact, f.now, null));

        // Version downgrade (buildNumber 11 <= current 11) MUST fail
        assertThrows(SecurityException.class, () -> UpdateSigning.verifyUpdate(
                trustV2Bytes, trustV2Sig, f.root.getPublic(), 2,
                m2, s2,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                11, f.artifact, f.now, null));

        // Expired manifest MUST fail
        assertThrows(SecurityException.class, () -> UpdateSigning.verifyUpdate(
                trustV2Bytes, trustV2Sig, f.root.getPublic(), 2,
                m2, s2,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                10, f.artifact, f.now.plus(8, ChronoUnit.DAYS), null));
    }

    @Test
    void rejectsUnsafePathsAndDuplicateJsonKeys() throws Exception {
        var f = createFixture();
        String dupJson = """
                {
                  "schemaVersion": 1,
                  "product": "msl",
                  "channel": "stable",
                  "version": "2026-12-13_16-00",
                  "buildNumber": 10,
                  "buildNumber": 99,
                  "publishedAt": "2026-12-13T07:55:00Z",
                  "expiresAt": "2026-12-20T08:00:00Z",
                  "keyId": "production-v1",
                  "platform": "windows",
                  "arch": "x64",
                  "fileName": "MSL-Windows-x64-2026-12-13_16-00.zip",
                  "fileSize": 32,
                  "sha256": "0000000000000000000000000000000000000000000000000000000000000000"
                }
                """;
        byte[] dupBytes = dupJson.getBytes(StandardCharsets.UTF_8);
        byte[] dupSig = UpdateSigning.signRawBytes(dupBytes, f.prodV1.getPrivate());
        assertThrows(IOException.class, () -> UpdateSigning.verifyUpdate(
                f.trustBytes, f.trustSig, f.root.getPublic(), 1,
                dupBytes, dupSig,
                UpdateSigning.Environment.PRODUCTION, "stable", "windows", "x64",
                9, f.artifact, f.now, null));

        assertThrows(IOException.class, () -> UpdateSigning.validateManifestFields(
                new UpdateSigning.UpdateManifest(
                        1, "msl", "stable", "2026-12-13_16-00", 10,
                        f.now.toString(), f.now.plus(1, ChronoUnit.DAYS).toString(),
                        "production-v1", "windows", "x64", "../evil.exe", 10,
                        "0".repeat(64))));
    }
}
