package msl.core;

import org.junit.jupiter.api.Test;
import java.net.InetAddress;
import static org.junit.jupiter.api.Assertions.*;

class LanTest {
    @Test void classifiesIpv4AndIpv6Scopes() throws Exception {
        assertEquals("LAN_IPV4", Lan.classify(InetAddress.getByName("192.168.1.10")));
        assertEquals("LAN_IPV4", Lan.classify(InetAddress.getByName("10.0.0.5")));
        assertEquals("PUBLIC_IPV4", Lan.classify(InetAddress.getByName("8.8.8.8")));
        assertNull(Lan.classify(InetAddress.getByName("127.0.0.1")));
        assertNull(Lan.classify(InetAddress.getByName("169.254.1.1")));
        assertNull(Lan.classify(InetAddress.getByName("100.64.0.1")));

        assertEquals("PUBLIC_IPV6", Lan.classify(InetAddress.getByName("240e:390:1234::1")));
        assertNull(Lan.classify(InetAddress.getByName("fe80::1")));
        assertNull(Lan.classify(InetAddress.getByName("fc00::1")));
        assertNull(Lan.classify(InetAddress.getByName("fd12:3456::1")));
        assertNull(Lan.classify(InetAddress.getByName("2001:db8::1")));
        assertNull(Lan.classify(InetAddress.getByName("::1")));
    }

    @Test void formatsHostAndPortForIpv4Ipv6AndWildcard() {
        assertEquals("192.168.1.10:25565", Lan.formatHostPort("192.168.1.10", 25565));
        assertEquals("[240e:390::1]:25565", Lan.formatHostPort("240e:390::1%eth0", 25565));
        assertEquals("0.0.0.0 / [::]:25565", Lan.formatHostPort("", 25565));
        assertEquals("127.0.0.1", Lan.probeHost(""));
        assertEquals("240e:390::1", Lan.probeHost("240e:390::1%eth0"));
    }

    @Test void normalizesLoopbackAndDualStack() throws Exception {
        assertEquals("127.0.0.1", Lan.normalizeBindTarget("127.0.0.1"));
        assertEquals("", Lan.normalizeBindTarget("all"));
        assertEquals("", Lan.normalizeBindTarget("::"));
        assertEquals("", Lan.validate(""));
        assertThrows(java.io.IOException.class, () -> Lan.validate("203.0.113.99"));
    }

    @Test void excludesDocumentationBenchmarkingAndSpecialPurposeRanges() throws Exception {
        // TEST-NET-1: 192.0.2.0/24 (boundaries & neighbors)
        assertNull(Lan.classify(InetAddress.getByName("192.0.2.0")));
        assertNull(Lan.classify(InetAddress.getByName("192.0.2.1")));
        assertNull(Lan.classify(InetAddress.getByName("192.0.2.255")));
        assertEquals("PUBLIC_IPV4", Lan.classify(InetAddress.getByName("192.0.3.1")));

        // TEST-NET-2: 198.51.100.0/24 (boundaries & neighbors)
        assertNull(Lan.classify(InetAddress.getByName("198.51.100.0")));
        assertNull(Lan.classify(InetAddress.getByName("198.51.100.1")));
        assertNull(Lan.classify(InetAddress.getByName("198.51.100.255")));
        assertEquals("PUBLIC_IPV4", Lan.classify(InetAddress.getByName("198.51.101.1")));

        // TEST-NET-3: 203.0.113.0/24 (boundaries & neighbors)
        assertNull(Lan.classify(InetAddress.getByName("203.0.113.0")));
        assertNull(Lan.classify(InetAddress.getByName("203.0.113.1")));
        assertNull(Lan.classify(InetAddress.getByName("203.0.113.255")));
        assertEquals("PUBLIC_IPV4", Lan.classify(InetAddress.getByName("203.0.114.1")));

        // Other IANA special-purpose ranges
        assertNull(Lan.classify(InetAddress.getByName("192.0.0.1")));
        assertNull(Lan.classify(InetAddress.getByName("192.88.99.1")));
        assertNull(Lan.classify(InetAddress.getByName("198.18.0.1")));
        assertNull(Lan.classify(InetAddress.getByName("198.19.255.254")));
        assertNull(Lan.classify(InetAddress.getByName("224.0.0.1")));
        assertNull(Lan.classify(InetAddress.getByName("240.0.0.1")));
        assertNull(Lan.classify(InetAddress.getByName("255.255.255.255")));

        // IPv6 documentation / benchmarking / special prefixes & IPv4-mapped IPv6
        assertNull(Lan.classify(InetAddress.getByName("2001:db8:ffff::1")));
        assertNull(Lan.classify(InetAddress.getByName("2001:2::1")));
        assertNull(Lan.classify(InetAddress.getByName("3fff::1")));
        assertNull(Lan.classify(InetAddress.getByName("::ffff:127.0.0.1")));
        assertNull(Lan.classify(InetAddress.getByName("::ffff:192.0.2.1")));
        assertEquals("LAN_IPV4", Lan.classify(InetAddress.getByName("::ffff:192.168.1.5")));
    }
}
