package msl.core;

import com.fasterxml.jackson.databind.JsonNode;
import java.net.URI;
import java.net.http.*;
import java.io.IOException;
import java.time.Duration;
import java.util.*;

/** Fixed endpoints only. Writes are never retried by the application. */
public final class SakuraManager {
    private static final String API = "https://api.natfrp.com/v4";
    private SakuraManager() {}
    private static void check(boolean condition) throws IOException {
        if (!condition) throw new IOException("请刷新隧道并检查节点和端口");
    }
    static boolean available(int flag, String name, boolean pub) {
        return (flag & 4) != 0 && (flag & 512) == 0
            && (!pub || (flag & 2048) != 0 || name.contains("多线"));
    }
    public static Object run(char[] token, int port, JsonNode form) throws Exception {
        check(token.length > 0);
        for (char c : token) check(c > 32 && c < 127);
        String auth = "Bearer " + new String(token);
        String op = form.path("op").asText();
        if ("nodes".equals(op)) {
            var nodes = HostedNetwork.request(API+"/nodes","GET",auth);
            var loads = new HashMap<String,Double>();
            try {
                for (var n : HostedNetwork.request(API+"/node/stats","GET",auth).path("nodes")) {
                    if (n.path("load").isNumber()) loads.put(n.path("id").asText(), n.path("load").asDouble());
                }
            } catch (IOException ignored) { /* load is optional */ }
            var list = new ArrayList<Object>();
            for (var e : nodes.properties()) {
                var n = e.getValue();
                int flag = n.path("flag").asInt();
                String name = n.path("name").asText();
                list.add(Map.of("id",e.getKey(),"name",name,"host",n.path("host").asText(),
                    "vip",n.path("vip").asInt(-1),"load",loads.getOrDefault(e.getKey(),-1.0),
                    "available",available(flag,name,false),"publicGame",available(flag,name,true)));
            }
            return list;
        }
        check(Set.of("create","edit","move","delete").contains(op));
        check(port == form.path("port").asInt());
        String id = form.path("id").asText("");
        var body = Data.JSON.createObjectNode();
        String path;
        int status = 200;
        if (!op.equals("create")) {
            check(id.matches("[1-9][0-9]{0,17}"));
            boolean found = false;
            for (var row : HostedNetwork.request(API+"/tunnels","GET",auth)) {
                if (id.equals(row.path("id").asText())) {
                    check("tcp".equals(row.path("type").asText()) && !row.path("online").asBoolean(true)
                        && row.path("name").asText().equals(form.path("name").asText())
                        && row.path("remote").asText().equals(form.path("remote").asText())
                        && row.path("node").asText().equals(form.path("oldNode").asText())
                        && row.path("local_port").asInt() == form.path("oldPort").asInt()
                        && row.path("local_ip").asText().equals(form.path("oldHost").asText()));
                    found = true;
                }
            }
            check(found);
            if (!op.equals("delete")) body.put("id",Long.parseLong(id));
        }
        if (op.equals("create") || op.equals("move")) {
            String node = form.path("node").asText();
            check(node.matches("[1-9][0-9]{0,8}") && form.path("public").isBoolean());
            var n = HostedNetwork.request(API+"/nodes","GET",auth).path(node);
            check(available(n.path("flag").asInt(),n.path("name").asText(),form.path("public").asBoolean()));
            body.put("node",Integer.parseInt(node));
        }
        if (op.equals("create") || op.equals("edit")) {
            body.put("local_ip","127.0.0.1");
            body.put("local_port",port);
        }
        switch(op) {
            case "create" -> {
                path = "/tunnels"; status = 201;
                String name = form.path("name").asText("").strip();
                check(!name.isBlank() && name.length() <= 64 && name.codePoints().noneMatch(Character::isISOControl));
                body.put("name",name);
                body.put("type","tcp");
                String remote = form.path("remote").asText("");
                if (!remote.isEmpty()) {
                    check(remote.matches("[1-9][0-9]{0,4}") && Integer.parseInt(remote) <= 65535);
                    body.put("remote",remote);
                }
            }
            case "edit" -> path = "/tunnel/edit";
            case "move" -> { path = "/tunnel/migrate"; status = 204; }
            case "delete" -> { path = "/tunnel/delete"; body.put("ids",id); }
            default -> throw new IOException("未知操作");
        }
        var req = HttpRequest.newBuilder(URI.create(API+path)).timeout(Duration.ofSeconds(20))
            .header("Authorization",auth).header("Content-Type","application/json")
            .header("User-Agent","MSL-Desktop/1.0")
            .POST(HttpRequest.BodyPublishers.ofByteArray(Data.JSON.writeValueAsBytes(body))).build();
        var res = Downloads.httpClient().send(req,HttpResponse.BodyHandlers.ofInputStream());
        try (var stream = res.body()) {
            if (res.statusCode()!=status) return Map.of("code",res.statusCode());
            if (status == 204) return Map.of("id",id);
            byte[] bytes = stream.readNBytes(262145);
            check(bytes.length <= 262144);
            JsonNode json;
            try { json = Data.JSON.readTree(bytes); }
            catch (IOException ex) { throw new IOException("请刷新并核对操作结果"); }
            check(json != null && json.isObject());
            if (op.equals("create")) {
                id = json.path("id").asText();
                check(id.matches("[1-9][0-9]*"));
            }
            if (op.equals("delete")) {
                for (var row : json.path("failed")) if (id.equals(row.asText())) return Map.of("partial",true);
                for (var row : json.path("deleted")) if (id.equals(row.asText())) return Map.of("id",id);
                throw new IOException("请刷新并核对删除结果");
            }
            return Map.of("id",id);
        }
    }
}
