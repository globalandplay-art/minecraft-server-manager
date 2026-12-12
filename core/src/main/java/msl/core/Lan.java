package msl.core;

import java.io.IOException;
import java.net.*;
import java.util.*;

public final class Lan {
    private Lan() {}

    public record Candidate(String address, String family, String scope, String interfaceName) {}

    public record Snapshot(String loopback, List<String> lanIpv4, List<String> publicIpv4,
                           List<String> publicIpv6, List<Candidate> candidates) {}

    public static List<String> addresses() throws SocketException {
        return discover().lanIpv4();
    }

    public static Snapshot discover() throws SocketException {
        var lanIpv4 = new TreeSet<String>();
        var publicIpv4 = new TreeSet<String>();
        var publicIpv6 = new TreeSet<String>();
        var candidates = new ArrayList<Candidate>();
        candidates.add(new Candidate("127.0.0.1", "IPv4", "LOOPBACK", "loopback"));
        var seen = new HashSet<String>(List.of("127.0.0.1"));
        for (var network : Collections.list(NetworkInterface.getNetworkInterfaces())) {
            if (!network.isUp() || network.isLoopback()) continue;
            String iface = network.getDisplayName() != null && !network.getDisplayName().isBlank()
                    ? network.getDisplayName() : network.getName();
            for (var address : Collections.list(network.getInetAddresses())) {
                String scope = classify(address);
                if (scope == null) continue;
                String normalized = stripZone(address.getHostAddress());
                if (!seen.add(normalized)) continue;
                String family = address instanceof Inet6Address ? "IPv6" : "IPv4";
                switch (scope) {
                    case "LAN_IPV4" -> lanIpv4.add(normalized);
                    case "PUBLIC_IPV4" -> publicIpv4.add(normalized);
                    case "PUBLIC_IPV6" -> publicIpv6.add(normalized);
                    default -> { continue; }
                }
                candidates.add(new Candidate(normalized, family, scope, iface));
            }
        }
        candidates.add(new Candidate("all", "IPv4/IPv6", "DUAL_STACK", "all-interfaces"));
        return new Snapshot("127.0.0.1", List.copyOf(lanIpv4), List.copyOf(publicIpv4),
                List.copyOf(publicIpv6), List.copyOf(candidates));
    }

    public static String classify(InetAddress address) {
        if (address == null || address.isAnyLocalAddress() || address.isLoopbackAddress()
                || address.isLinkLocalAddress() || address.isMulticastAddress()) {
            return null;
        }
        if (address instanceof Inet4Address) {
            if (address.isSiteLocalAddress()) return "LAN_IPV4";
            byte[] raw = address.getAddress();
            int a = raw[0] & 0xFF;
            int b = raw[1] & 0xFF;
            int c = raw[2] & 0xFF;
            // Exclude IANA special-purpose IPv4 ranges (RFC 6890):
            // 0.0.0.0/8, 100.64.0.0/10 (CGNAT), 192.0.0.0/24, 192.0.2.0/24 (TEST-NET-1),
            // 192.88.99.0/24 (6to4 relay deprecated), 198.18.0.0/15 (Benchmarking),
            // 198.51.100.0/24 (TEST-NET-2), 203.0.113.0/24 (TEST-NET-3), 240.0.0.0/4 (Reserved)
            if (a == 0 || a >= 240
                    || (a == 100 && b >= 64 && b <= 127)
                    || (a == 192 && b == 0 && (c == 0 || c == 2))
                    || (a == 192 && b == 88 && c == 99)
                    || (a == 198 && (b == 18 || b == 19))
                    || (a == 198 && b == 51 && c == 100)
                    || (a == 203 && b == 0 && c == 113)) {
                return null;
            }
            return "PUBLIC_IPV4";
        }
        if (address instanceof Inet6Address ipv6) {
            if (ipv6.isSiteLocalAddress() || ipv6.isIPv4CompatibleAddress()) return null;
            byte[] raw = ipv6.getAddress();
            // Handle IPv4-mapped IPv6 ::ffff:0:0/96 explicitly by delegating to IPv4 classification
            boolean ipv4Mapped = true;
            for (int i = 0; i < 10; i++) {
                if (raw[i] != 0) { ipv4Mapped = false; break; }
            }
            if (ipv4Mapped && (raw[10] & 0xFF) == 0xFF && (raw[11] & 0xFF) == 0xFF) {
                try {
                    return classify(InetAddress.getByAddress(Arrays.copyOfRange(raw, 12, 16)));
                } catch (UnknownHostException e) {
                    return null;
                }
            }
            int b0 = raw[0] & 0xFF;
            int b1 = raw[1] & 0xFF;
            int b2 = raw[2] & 0xFF;
            int b3 = raw[3] & 0xFF;
            // Exclude ULA fc00::/7
            if ((b0 & 0xFE) == 0xFC) return null;
            // Exclude documentation 2001:db8::/32 and 3fff::/20 (RFC 9637)
            if (b0 == 0x20 && b1 == 0x01 && b2 == 0x0D && b3 == 0xB8) return null;
            if (b0 == 0x3F && (b1 & 0xF0) == 0xF0) return null;
            // Exclude Benchmarking 2001:2::/48 and ORCHID/Teredo special prefixes
            if (b0 == 0x20 && b1 == 0x01 && b2 == 0x00 && (b3 == 0x00 || b3 == 0x02)) return null;
            // Require Global Unicast 2000::/3
            if ((b0 & 0xE0) != 0x20) return null;
            return "PUBLIC_IPV6";
        }
        return null;
    }

    public static String normalizeBindTarget(String requested) throws IOException {
        if (requested == null) throw new IOException("Expected a bind address");
        String trimmed = stripZone(requested.trim());
        if (trimmed.isEmpty() || "all".equalsIgnoreCase(trimmed) || "::".equals(trimmed) || "0.0.0.0".equals(trimmed)) {
            return "";
        }
        return validate(trimmed);
    }

    public static String validate(String address) throws IOException {
        if (address == null) throw new IOException("Missing server-ip setting");
        String trimmed = stripZone(address.trim());
        if (trimmed.isEmpty() || "127.0.0.1".equals(trimmed)) return trimmed;
        var snapshot = discover();
        if (snapshot.lanIpv4().contains(trimmed) || snapshot.publicIpv4().contains(trimmed)
                || snapshot.publicIpv6().contains(trimmed)) {
            return trimmed;
        }
        throw new IOException("Select 127.0.0.1, a local LAN IPv4, a local public IPv4/IPv6 address, or 'all'");
    }

    public static String probeHost(String boundAddress) {
        if (boundAddress == null || boundAddress.isBlank()) return "127.0.0.1";
        return stripZone(boundAddress.trim());
    }

    public static String formatHostPort(String address, int port) {
        if (address == null || address.isBlank() || "all".equalsIgnoreCase(address)) {
            return "0.0.0.0 / [::]:" + port;
        }
        String clean = stripZone(address.trim());
        return clean.contains(":") ? "[" + clean + "]:" + port : clean + ":" + port;
    }

    static String stripZone(String host) {
        int percent = host.indexOf('%');
        return percent >= 0 ? host.substring(0, percent) : host;
    }
}
