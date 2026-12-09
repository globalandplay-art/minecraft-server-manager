package msl.core;

import java.io.IOException;
import java.net.*;
import java.util.*;

public final class Lan {
    private Lan() {}

    public static List<String> addresses() throws SocketException {
        var addresses = new TreeSet<String>();
        for (var network : Collections.list(NetworkInterface.getNetworkInterfaces())) {
            if (network.isUp() && !network.isLoopback()) {
                for (var address : Collections.list(network.getInetAddresses())) {
                    if (address instanceof Inet4Address && address.isSiteLocalAddress()) {
                        addresses.add(address.getHostAddress());
                    }
                }
            }
        }
        return List.copyOf(addresses);
    }

    public static String validate(String address) throws IOException {
        if ("127.0.0.1".equals(address) || (address != null && addresses().contains(address))) return address;
        throw new IOException("Select a local private IPv4 address from lan-addresses, or use 127.0.0.1");
    }
}
