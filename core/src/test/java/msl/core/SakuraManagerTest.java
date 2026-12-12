package msl.core;

import java.io.IOException;
import org.junit.jupiter.api.Test;
import static org.junit.jupiter.api.Assertions.*;

class SakuraManagerTest {
    @Test void serverScopeAndAvailability() {
        assertTrue(SakuraManager.available(4, "普通", false));
        assertFalse(SakuraManager.available(4, "三线", true));
        assertTrue(SakuraManager.available(4, "多线", true));
        assertTrue(SakuraManager.available(2052, "游戏", true));
        assertFalse(SakuraManager.available(2048, "满载", true));
        assertFalse(SakuraManager.available(2052 | 512, "离线", false));
    }
    @Test void rejectBeforeNetwork() {
        var form = Data.JSON.createObjectNode().put("op","delete").put("id","123,456").put("port",25546);
        assertThrows(IOException.class, () -> SakuraManager.run("fixture".toCharArray(),25546,form));
        form.put("op","create");
        assertThrows(IOException.class, () -> SakuraManager.run("fixture".toCharArray(),25565,form));
        assertThrows(IOException.class, () -> SakuraManager.run(new char[0],25546,form));
    }
}
