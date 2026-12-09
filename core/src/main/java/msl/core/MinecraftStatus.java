package msl.core;

import com.fasterxml.jackson.databind.JsonNode;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;

public final class MinecraftStatus {
    private MinecraftStatus() {}

    public static JsonNode query(int port) throws IOException {
        return query("127.0.0.1", port);
    }

    public static JsonNode query(String address, int port) throws IOException {
        try (var socket = new Socket()) {
            socket.connect(new InetSocketAddress(address, port), 1000);
            socket.setSoTimeout(1000);
            var output = new DataOutputStream(socket.getOutputStream());
            var bytes = new ByteArrayOutputStream();
            var handshake = new DataOutputStream(bytes);
            writeVarInt(handshake, 0);
            writeVarInt(handshake, -1);
            byte[] host = address.getBytes(StandardCharsets.US_ASCII);
            writeVarInt(handshake, host.length);
            handshake.write(host);
            handshake.writeShort(port);
            writeVarInt(handshake, 1);
            writeVarInt(output, bytes.size());
            bytes.writeTo(output);
            output.writeByte(1);
            output.writeByte(0);
            output.flush();
            var input = new DataInputStream(socket.getInputStream());
            int size = readVarInt(input);
            if (size < 2 || size > 1024 * 1024) throw new IOException("Invalid Minecraft status packet");
            byte[] packet = input.readNBytes(size);
            if (packet.length != size) throw new EOFException();
            var fields = new DataInputStream(new ByteArrayInputStream(packet));
            if (readVarInt(fields) != 0) throw new IOException("Invalid Minecraft status packet ID");
            int length = readVarInt(fields);
            if (length <= 0 || length != fields.available()) throw new IOException("Invalid Minecraft status JSON length");
            var status = Data.JSON.readTree(fields.readNBytes(length));
            if (!status.path("version").isObject()) throw new IOException("Minecraft response lacks version data");
            return status;
        }
    }

    static int readVarInt(DataInput input) throws IOException {
        int value = 0;
        for (int shift = 0; shift < 32; shift += 7) {
            int b = input.readUnsignedByte();
            if (shift == 28 && (b & 0xf0) != 0) throw new IOException("VarInt exceeds 32 bits");
            value |= (b & 127) << shift;
            if ((b & 128) == 0) return value;
        }
        throw new IOException("Invalid VarInt");
    }

    private static void writeVarInt(DataOutput output, int value) throws IOException {
        while ((value & ~127) != 0) {
            output.writeByte((value & 127) | 128);
            value >>>= 7;
        }
        output.writeByte(value);
    }
}
