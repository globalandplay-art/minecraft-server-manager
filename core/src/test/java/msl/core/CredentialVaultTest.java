package msl.core;

import java.io.IOException;
import java.nio.file.*;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import static org.junit.jupiter.api.Assertions.*;

class CredentialVaultTest {
    @TempDir Path temporary;

    @Test void persistsWithoutPlaintextAndRejectsWrongPasswordAndTampering() throws Exception {
        var data = new Data(temporary.resolve("data"));
        char[] password = "separate password for fixture".toCharArray();
        char[] credential = "fixture-only-token".toCharArray();
        new CredentialVault(data).save("SakuraFrp", credential, password);
        var vault = new CredentialVault(data);
        assertArrayEquals(credential, vault.load("SakuraFrp", password));
        assertThrows(IOException.class, () -> vault.load("SakuraFrp", "different password".toCharArray()));
        Path file = data.root.resolve("credentials/sakurafrp.vault");
        byte[] bytes = Files.readAllBytes(file);
        assertFalse(new String(bytes, java.nio.charset.StandardCharsets.ISO_8859_1).contains(new String(credential)));
        Files.copy(file, file.resolveSibling("openfrp.vault"));
        assertThrows(IOException.class, () -> vault.load("OpenFrp", password));
        bytes[bytes.length - 1] ^= 1;
        Files.write(file, bytes);
        assertThrows(IOException.class, () -> vault.load("SakuraFrp", password));
        vault.clear("SakuraFrp");
        assertThrows(IOException.class, () -> vault.load("SakuraFrp", password));
    }
}
