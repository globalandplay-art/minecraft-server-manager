package msl.app;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.node.ArrayNode;
import msl.core.Data;
import java.io.*;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.util.*;

final class PlayerManagement {
    private static final Map<String,String> FILES = Map.of("white","whitelist.json","ops","ops.json","ban","banned-players.json");
    static Path server(Data data, UUID id) throws IOException {
        data.require(id);
        Path dir = data.instance(id);
        Data.assertNotLinkOrReparsePoint(dir.getParent(),"instances");
        Data.assertNotLinkOrReparsePoint(dir,"instance");
        Path root = dir.resolve("server");
        Data.assertNotLinkOrReparsePoint(root,"server");
        if (!Files.isDirectory(root, LinkOption.NOFOLLOW_LINKS)) throw new IOException("服务器目录不可用");
        return root;
    }
    static Path world(Data data, UUID id, String name) throws IOException {
        Backups.validateWorldDirName(name,"世界文件夹");
        Path root = server(data,id);
        Path path = root.resolve(name).normalize();
        if (!root.equals(path.getParent())) throw new IOException("请使用单层世界目录名");
        Data.assertNotLinkOrReparsePoint(path,"世界目录");
        if (Files.exists(path,LinkOption.NOFOLLOW_LINKS) && !Files.isDirectory(path,LinkOption.NOFOLLOW_LINKS))
            throw new IOException("目标不是目录");
        return path;
    }
    static ArrayNode read(Path root, String kind) throws IOException {
        if (!FILES.containsKey(kind)) throw new IOException("未知名单");
        Path file = root.resolve(FILES.get(kind));
        Data.assertNotLinkOrReparsePoint(file,kind);
        if (Files.notExists(file,LinkOption.NOFOLLOW_LINKS)) return Data.JSON.createArrayNode();
        if (!Files.isRegularFile(file,LinkOption.NOFOLLOW_LINKS) || Files.size(file)>4194304) throw new IOException("名单无法安全读取");
        JsonNode tree;
        try (var in=Files.newInputStream(file,LinkOption.NOFOLLOW_LINKS)) {
            tree=Data.JSON.readerFor(JsonNode.class).with(com.fasterxml.jackson.databind.DeserializationFeature.FAIL_ON_TRAILING_TOKENS)
                .with(com.fasterxml.jackson.core.JsonParser.Feature.STRICT_DUPLICATE_DETECTION).readValue(in);
        }
        if (!(tree instanceof ArrayNode rows)) throw new IOException("名单格式不支持");
        Set<String> names=new HashSet<>(), ids=new HashSet<>();
        for (var row:rows) {
            String n=row.path("name").asText(""), u=row.path("uuid").asText("");
            if (!row.path("name").isTextual() || !n.matches("[A-Za-z0-9_]{1,16}") ||
                !u.matches("(?i)[a-f0-9]{8}(-[a-f0-9]{4}){3}-[a-f0-9]{12}") ||
                !names.add(n.toLowerCase(Locale.ROOT)) || !ids.add(u.toLowerCase(Locale.ROOT)) ||
                kind.equals("ops") && (!row.path("level").isInt() || !row.path("bypassesPlayerLimit").isBoolean()) ||
                kind.equals("ban") && !row.path("reason").isTextual()) throw new IOException("名单格式或身份无法确认");
        }
        return rows;
    }
    static Map<String,Object> snapshot(Data data, UUID id) throws IOException {
        Path root=server(data,id);
        Map<String,Object> result=new HashMap<>();
        for (String kind:FILES.keySet()) {
            var entries=Data.JSON.createArrayNode();
            for (var row:read(root,kind)) {
                var entry=entries.addObject();
                for(String k:List.of("name","uuid","level","reason","expires","created")) if(row.has(k)) entry.set(k,row.get(k));
            }
            result.put(kind,entries);
        }
        return result;
    }
    // Offline editing is limited to existing, unambiguous identities. Never synthesize a UUID.
    static void remove(Data data, UUID id, String kind, String name, String uuid) throws IOException {
        Path root=server(data,id), dir=root.getParent();
        Data.assertNotLinkOrReparsePoint(dir.resolve("supervisor.lock"),"实例锁");
        try(var ch=FileChannel.open(dir.resolve("supervisor.lock"),StandardOpenOption.CREATE,StandardOpenOption.WRITE,LinkOption.NOFOLLOW_LINKS);
            var lock=ch.tryLock()) {
            if(lock==null || !Files.notExists(dir.resolve("active.json"),LinkOption.NOFOLLOW_LINKS) || Backups.hasPendingRestore(dir))
                throw new IOException("服务器未安全停止");
            var rows=read(root,kind);
            for(int i=0;i<rows.size();i++){
                var row=rows.get(i);
                if(row.get("name").asText().equalsIgnoreCase(name) && row.get("uuid").asText().equalsIgnoreCase(uuid)){
                    var after=rows.deepCopy();
                    after.remove(i);
                    Path file=root.resolve(FILES.get(kind));
                    if(!rows.equals(read(root,kind))) throw new IOException("名单已变化，请刷新");
                    Data.write(file,after);
                    return;
                }
            }
            throw new IOException("玩家身份已变化，请刷新");
        }
    }
}
