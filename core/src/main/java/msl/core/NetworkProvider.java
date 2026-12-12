package msl.core;

import com.fasterxml.jackson.databind.JsonNode;
import java.io.IOException;
import java.net.URI;
import java.net.http.*;
import java.time.Duration;
import java.util.*;

public interface NetworkProvider {
    record Node(String id, String name, String host) {}
    record Tunnel(String id, String name, String node, String protocol, String localHost, int localPort,
                  String remote, boolean providerOnline, boolean blocked) {
        public Tunnel(String id, String name, String node, String protocol, String localHost, int localPort,
                      String remote, boolean providerOnline) {
            this(id,name,node,protocol,localHost,localPort,remote,providerOnline,false);
        }
    }
    record Inventory(List<Node> nodes, List<Tunnel> tunnels) {}

    Inventory inventory(char[] credential) throws IOException, InterruptedException;

    static NetworkProvider sakura() { return new HostedNetwork(false, HostedNetwork::request); }
    static NetworkProvider openFrp() { return new HostedNetwork(true, HostedNetwork::request); }
}

final class HostedNetwork implements NetworkProvider {

    private static final String SAKURA = "https://api.natfrp.com/v4";
    private static final String OPEN = "https://api.openfrp.net/frp/api";
    private final boolean open;
    private final Transport transport;

    interface Transport {
        JsonNode send(String url, String method, String credential) throws IOException, InterruptedException;
    }

    HostedNetwork(boolean open, Transport transport) {
        this.open = open;
        this.transport = transport;
    }

    @Override public Inventory inventory(char[] credential) throws IOException, InterruptedException {
        if (credential.length == 0) throw new IOException("待授权");
        for (char c : credential) if (c <= 32 || c >= 127) throw new IOException("凭据包含无效字符");
        String header = (open ? "" : "Bearer ") + new String(credential);
        var nodes = fetch(open ? "/getNodeList" : "/nodes", header);
        var tunnels = fetch(open ? "/getUserProxies" : "/tunnels", header);
        if (open) {
            nodes = nodes.path("list");
            tunnels = tunnels.path("list");
        }
        if (!(open ? nodes.isArray() : nodes.isObject()) || !tunnels.isArray())
            throw new IOException("服务商返回了无法识别的节点或隧道列表");
        var nodeList = new ArrayList<Node>();
        for (var item : nodes.properties()) {
            if (!open) nodeList.add(node(item.getKey(), item.getValue()));
        }
        if (open) for (var item : nodes) nodeList.add(node(item.path("id").asText(), item));
        var tunnelList = new ArrayList<Tunnel>();
        for (var item : tunnels) {
            String id = item.path("id").asText();
            if (id.isBlank()) throw new IOException("服务商隧道缺少标识");
            tunnelList.add(new Tunnel(id, item.path(open ? "proxyName" : "name").asText(),
                    item.path(open ? "nid" : "node").asText(), item.path(open ? "proxyType" : "type").asText(),
                    item.path(open ? "localIp" : "local_ip").asText(), item.path(open ? "localPort" : "local_port").asInt(),
                    item.path(open ? "connectAddress" : "remote").asText(), item.path("online").asBoolean(), !open && item.path("status").asInt() == 2));
        }
        return new Inventory(List.copyOf(nodeList), List.copyOf(tunnelList));
    }

    private Node node(String id, JsonNode item) {
        return new Node(id, item.path("name").asText(), item.path(open ? "hostname" : "host").asText());
    }

    private JsonNode fetch(String path, String header) throws IOException, InterruptedException {
        var result = transport.send((open ? OPEN : SAKURA) + path, open ? "POST" : "GET", header);
        if (result == null) throw new IOException("服务商返回空响应");
        if (!open) return result;
        if (!result.path("flag").isBoolean() || !result.path("flag").booleanValue())
            throw new IOException("OpenFrp 拒绝请求，请检查授权或账户权限");
        return result.path("data");
    }

    static JsonNode request(String url, String method, String credential) throws IOException, InterruptedException {
        var request = HttpRequest.newBuilder(URI.create(url)).timeout(Duration.ofSeconds(20))
                .header("User-Agent", "MSL-Development/0.1").header("Authorization", credential)
                .header("Accept", "application/json").method(method, HttpRequest.BodyPublishers.noBody()).build();
        var response = Downloads.httpClient().send(request, HttpResponse.BodyHandlers.ofInputStream());
        try (var input = response.body()) {
            if (response.statusCode() != 200) throw new IOException("服务商请求失败 (HTTP " + response.statusCode() + ")");
            var bytes = input.readNBytes(2 * 1024 * 1024 + 1);
            if (bytes.length > 2 * 1024 * 1024) throw new IOException("服务商响应超出大小限制");
            try {
                return Data.JSON.readTree(bytes);
            } catch (com.fasterxml.jackson.core.JsonProcessingException e) {
                throw new IOException("服务商返回非预期 JSON");
            }
        }
    }
}
