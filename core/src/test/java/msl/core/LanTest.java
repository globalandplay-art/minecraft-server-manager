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
}
