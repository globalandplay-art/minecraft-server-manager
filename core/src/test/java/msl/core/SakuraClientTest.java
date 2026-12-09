package msl.core;

import org.junit.jupiter.api.Test;
import static org.junit.jupiter.api.Assertions.*;

class SakuraClientTest {
    @Test void selectsOnlyVerifiedPlatformPackages() throws Exception {
        var linux = SakuraClient.release("Linux", "x86_64");
        var windows = SakuraClient.release("Windows 11", "amd64");
        assertEquals("frpc_linux_amd64", linux.filename());
        assertEquals("frpc_windows_amd64.exe", windows.filename());
        assertEquals("nya.globalslb.net", linux.artifact().uri().getHost());
        assertNotEquals(linux.artifact().hash(), windows.artifact().hash());
        assertThrows(java.io.IOException.class, () -> SakuraClient.release("Linux", "aarch64"));
        assertThrows(java.io.IOException.class, () -> SakuraClient.release("Mac OS X", "amd64"));
    }
}
