package msl.core;

import java.io.IOException;
import org.junit.jupiter.api.Test;
import static org.junit.jupiter.api.Assertions.*;

class HostedNetworkTest {
    @Test void sakuraUsesBearerAndV4Get() throws Exception {
        var provider = new HostedNetwork(false, (url, method, authorization) -> {
            assertEquals("GET", method);
            assertEquals("Bearer fixture", authorization);
            return Data.JSON.readTree(switch (url) {
                case "https://api.natfrp.com/v4/nodes" -> "{\"5\":{\"name\":\"n\"}}";
                case "https://api.natfrp.com/v4/tunnels" -> "[{\"id\":9,\"node\":5,\"type\":\"tcp\",\"local_port\":25565}]";
                default -> throw new AssertionError(url);
            });
        });
        var inventory = provider.inventory("fixture".toCharArray());
        assertEquals("5", inventory.nodes().getFirst().id());
        assertEquals(25565, inventory.tunnels().getFirst().localPort());
    }

    @Test void openFrpMapsNodesAndPublishedAddressSeparatelyFromReachability() throws Exception {
        var provider = new HostedNetwork(true, (url, method, authorization) -> {
            assertEquals("POST", method);
            assertEquals("fixture", authorization);
            return Data.JSON.readTree(switch (url) {
                case "https://api.openfrp.net/frp/api/getNodeList" ->
                        "{\"flag\":true,\"data\":{\"list\":[{\"id\":6,\"name\":\"n\"}]}}";
                case "https://api.openfrp.net/frp/api/getUserProxies" ->
                        "{\"flag\":true,\"data\":{\"list\":[{\"id\":8,\"nid\":6,\"proxyType\":\"tcp\",\"connectAddress\":\"relay.example:1234\",\"online\":false}]}}";
                default -> throw new AssertionError(url);
            });
        });
        var inventory = provider.inventory("fixture".toCharArray());
        assertEquals("6", inventory.nodes().getFirst().id());
        assertEquals("relay.example:1234", inventory.tunnels().getFirst().remote());
        assertFalse(inventory.tunnels().getFirst().providerOnline());
    }

    @Test void openFrpUsesRawAuthorizationAndChecksFlag() {
        var provider = new HostedNetwork(true, (url, method, authorization) -> {
            assertEquals("https://api.openfrp.net/frp/api/getNodeList", url);
            assertEquals("POST", method);
            assertEquals("fixture", authorization);
            return Data.JSON.readTree("{\"flag\":false,\"msg\":\"fixture\"}");
        });
        assertThrows(IOException.class, () -> provider.inventory("fixture".toCharArray()));
        assertThrows(IOException.class, () -> provider.inventory(new char[0]));
    }
}
