package msl.core;

import org.junit.jupiter.api.Test;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.*;
import static org.junit.jupiter.api.Assertions.*;

class MinecraftStatusTest {
    @Test void parsesProtocolResponse() throws Exception {
        try (var server = new ServerSocket(0, 1, InetAddress.getByName("127.0.0.1"));
             var worker = Executors.newSingleThreadExecutor()) {
            var response = worker.submit(() -> {
                try (var client = server.accept()) {
                    client.setSoTimeout(3000);
                    var input = new DataInputStream(client.getInputStream());
                    var handshake = new DataInputStream(new ByteArrayInputStream(
                            input.readNBytes(MinecraftStatus.readVarInt(input))));
                    assertEquals(0, MinecraftStatus.readVarInt(handshake));
                    assertEquals(-1, MinecraftStatus.readVarInt(handshake));
                    assertEquals("127.0.0.1", new String(handshake.readNBytes(MinecraftStatus.readVarInt(handshake)), StandardCharsets.US_ASCII));
                    assertEquals(server.getLocalPort(), handshake.readUnsignedShort());
                    assertEquals(1, MinecraftStatus.readVarInt(handshake));
                    assertEquals(1, input.readUnsignedByte());
                    assertEquals(0, input.readUnsignedByte());
                    byte[] json = "{\"version\":{\"name\":\"test protocol\"}}".getBytes(StandardCharsets.UTF_8);
                    var output = new DataOutputStream(client.getOutputStream());
                    output.writeByte(json.length + 2);
                    output.writeByte(0);
                    output.writeByte(json.length);
                    output.write(json);
                }
                return null;
            });
            assertEquals("test protocol", MinecraftStatus.query(server.getLocalPort()).path("version").path("name").asText());
            response.get(3, TimeUnit.SECONDS);
        }
    }

    @Test void rejectsOutOfRangeVarInt() {
        byte[] bad = {(byte) 0xff, (byte) 0xff, (byte) 0xff, (byte) 0xff, 0x10};
        assertThrows(IOException.class, () -> MinecraftStatus.readVarInt(new DataInputStream(new ByteArrayInputStream(bad))));
    }
}
