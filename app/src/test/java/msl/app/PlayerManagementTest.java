package msl.app;
import msl.core.Data;
import java.io.IOException;
import java.nio.file.*;
import java.util.UUID;
import org.junit.jupiter.api.*;
import org.junit.jupiter.api.io.TempDir;
import static org.junit.jupiter.api.Assertions.*;

class PlayerManagementTest {
    @TempDir Path temp;
    Data data;
    UUID id=UUID.randomUUID(), player=UUID.randomUUID();
    Path file;
    @BeforeEach void prepare() throws Exception {
        data=new Data(temp.resolve("data"));
        var dir=data.instance(id);
        file=Files.createDirectories(dir.resolve("server")).resolve("whitelist.json");
        Data.write(dir.resolve("instance.json"),new Data.Instance(id,"Example","vanilla","1.21.1",21,"java",25565,2048));
        Files.writeString(file,"[{\"name\":\"Alex\",\"uuid\":\""+player+"\"}]");
    }
    @Test void matchAndRemove() throws Exception {
        assertThrows(IOException.class,()->PlayerManagement.remove(data,id,"white","Alex",UUID.randomUUID().toString()));
        assertEquals(1, PlayerManagement.read(file.getParent(),"white").size());
        PlayerManagement.remove(data,id,"white","Alex",player.toString());
        assertEquals("[]",Files.readString(file).trim());
    }
    @Test void refuseActiveAndMalformed() throws Exception {
        var active=data.instance(id).resolve("active.json");
        Files.writeString(active,"{}");
        assertThrows(IOException.class,()->PlayerManagement.remove(data,id,"white","Alex",player.toString()));
        Files.delete(active);
        Files.writeString(file,"[{\"name\":\"Alex\",\"uuid\":\"bad\"}]");
        assertThrows(IOException.class,()->PlayerManagement.snapshot(data,id));
        assertTrue(Files.readString(file).contains("bad"));
    }
    @Test void rejectEscapes() {
        assertThrows(IOException.class,()->PlayerManagement.world(data,id,"../escape"));
        assertThrows(IOException.class,()->PlayerManagement.read(file.getParent(),"../escape"));
    }
}
