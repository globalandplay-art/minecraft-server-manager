package msl.core;

import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.security.GeneralSecurityException;
import java.security.SecureRandom;
import java.util.Arrays;
import javax.crypto.Cipher;
import javax.crypto.SecretKeyFactory;
import javax.crypto.spec.GCMParameterSpec;
import javax.crypto.spec.PBEKeySpec;
import javax.crypto.spec.SecretKeySpec;

public final class CredentialVault {
    private static final byte VERSION = 1;
    private static final int SALT_BYTES = 16;
    private static final int NONCE_BYTES = 12;
    private static final int MAX_SECRET = 4096;
    private static final int HEADER = 1 + SALT_BYTES + NONCE_BYTES;
    private static final SecureRandom RANDOM = new SecureRandom();
    private final Path directory;

    public CredentialVault(Data data) throws IOException {
        directory = data.root.resolve("credentials");
        Data.privateDirectory(directory);
    }

    public void save(String provider, char[] secret, char[] password) throws IOException {
        Path file = entry(provider);
        if (secret.length == 0 || secret.length > MAX_SECRET || password.length < 12)
            throw new IOException("需要有效凭据和至少 12 字符的解锁口令");
        byte[] plaintext = new byte[secret.length];
        byte[] salt = new byte[SALT_BYTES];
        byte[] nonce = new byte[NONCE_BYTES];
        RANDOM.nextBytes(salt);
        RANDOM.nextBytes(nonce);
        try {
            for (int i = 0; i < secret.length; i++) {
                if (secret[i] < 33 || secret[i] >= 127) throw new IOException("凭据包含无效字符");
                plaintext[i] = (byte) secret[i];
            }
            var encrypted = cipher(Cipher.ENCRYPT_MODE, provider, password, salt, nonce).doFinal(plaintext);
            Data.atomic(file, ByteBuffer.allocate(HEADER + encrypted.length)
                    .put(VERSION).put(salt).put(nonce).put(encrypted).array());
        } catch (GeneralSecurityException e) {
            throw new IOException("无法加密凭据", e);
        } finally {
            Arrays.fill(plaintext, (byte) 0);
        }
    }

    public char[] load(String provider, char[] password) throws IOException {
        byte[] contents;
        try (var input = Files.newInputStream(entry(provider), LinkOption.NOFOLLOW_LINKS)) {
            contents = input.readNBytes(HEADER + MAX_SECRET + 17);
        } catch (NoSuchFileException e) {
            throw new IOException("该服务商尚未保存凭据");
        }
        if (contents.length <= HEADER + 16 || contents.length > HEADER + MAX_SECRET + 16 || contents[0] != VERSION)
            throw new IOException("凭据文件损坏或版本不受支持");
        byte[] salt = Arrays.copyOfRange(contents, 1, 1 + SALT_BYTES);
        byte[] nonce = Arrays.copyOfRange(contents, 1 + SALT_BYTES, HEADER);
        try {
            var plaintext = cipher(Cipher.DECRYPT_MODE, provider, password, salt, nonce)
                    .doFinal(contents, HEADER, contents.length - HEADER);
            try {
                char[] secret = new char[plaintext.length];
                for (int i = 0; i < plaintext.length; i++) secret[i] = (char) (plaintext[i] & 255);
                return secret;
            } finally {
                Arrays.fill(plaintext, (byte) 0);
            }
        } catch (GeneralSecurityException e) {
            throw new IOException("口令错误或凭据文件无法验证");
        }
    }

    public void clear(String provider) throws IOException {
        Files.deleteIfExists(entry(provider));
    }

    private Path entry(String provider) throws IOException {
        return switch (provider) {
            case "SakuraFrp" -> directory.resolve("sakurafrp.vault");
            case "OpenFrp" -> directory.resolve("openfrp.vault");
            default -> throw new IOException("未知服务商");
        };
    }

    private static Cipher cipher(int mode, String provider, char[] password, byte[] salt, byte[] nonce)
            throws GeneralSecurityException {
        var keySpec = new PBEKeySpec(password, salt, 600_000, 256);
        try {
            var key = SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256").generateSecret(keySpec).getEncoded();
            try {
                var cipher = Cipher.getInstance("AES/GCM/NoPadding");
                cipher.init(mode, new SecretKeySpec(key, "AES"), new GCMParameterSpec(128, nonce));
                cipher.updateAAD(("MSL:" + VERSION + ":" + provider).getBytes(StandardCharsets.US_ASCII));
                return cipher;
            } finally {
                Arrays.fill(key, (byte) 0);
            }
        } finally {
            keySpec.clearPassword();
        }
    }
}
