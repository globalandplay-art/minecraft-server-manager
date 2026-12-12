package msl.core;

import com.fasterxml.jackson.databind.*;
import java.io.*;
import java.nio.file.*;
import java.nio.file.attribute.*;
import java.util.*;

public final class Data {
    public static final ObjectMapper JSON = new ObjectMapper();
    public final Path root;

    public Data(Path root) throws IOException {
        this.root = root.toAbsolutePath().normalize();
        privateDirectory(this.root);
        privateDirectory(this.root.resolve("instances"));
    }

    public static void privateDirectory(Path path) throws IOException {
        boolean existing = Files.exists(path, LinkOption.NOFOLLOW_LINKS);
        if (existing && !Files.isDirectory(path, LinkOption.NOFOLLOW_LINKS))
            throw new IOException("Expected a directory: " + path);
        if (!existing) {
            if (path.getFileSystem().supportedFileAttributeViews().contains("posix")) {
                Files.createDirectories(path, PosixFilePermissions.asFileAttribute(
                        PosixFilePermissions.fromString("rwx------")));
            } else {
                Files.createDirectories(path);
            }
        }
        var posix = Files.getFileAttributeView(path, PosixFileAttributeView.class);
        if (posix != null) {
            var privateMode = PosixFilePermissions.fromString("rwx------");
            if (!privateMode.equals(posix.readAttributes().permissions()))
                throw new IOException("Data directory requires owner-only access (0700): " + path);
        } else {
            var acl = Files.getFileAttributeView(path, AclFileAttributeView.class);
            if (acl == null) throw new IOException("Private ACLs are unavailable: " + path);
            var entry = AclEntry.newBuilder().setType(AclEntryType.ALLOW)
                    .setPrincipal(acl.getOwner()).setPermissions(EnumSet.allOf(AclEntryPermission.class))
                    .setFlags(AclEntryFlag.DIRECTORY_INHERIT, AclEntryFlag.FILE_INHERIT).build();
            if (!existing) {
                acl.setAcl(List.of(entry));
            } else {
                boolean needsTighten = false;
                for (var rule : acl.getAcl()) {
                    String principal = rule.principal().getName();
                    boolean localSystem = principal.equalsIgnoreCase("NT AUTHORITY\\SYSTEM");
                    boolean administrators = principal.equalsIgnoreCase("BUILTIN\\Administrators");
                    if (rule.type() == AclEntryType.ALLOW && !rule.principal().equals(acl.getOwner())
                            && !localSystem && !administrators) {
                        needsTighten = true;
                        break;
                    }
                }
                if (needsTighten) {
                    // Tighten inherited Windows permissions when the directory is owned by the current user.
                    try {
                        acl.setAcl(List.of(entry));
                    } catch (IOException e) {
                        throw new IOException("Data directory must have a private Windows ACL: " + path, e);
                    }
                }
            }
        }
    }

    public Path instance(UUID id) {
        return root.resolve("instances").resolve(id.toString());
    }

    public Instance require(UUID id) throws IOException {
        Path dir = instance(id);
        if (!Files.isDirectory(dir, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Unknown instance: " + id);
        Instance instance = read(dir.resolve("instance.json"), Instance.class);
        if (!id.equals(instance.id())) throw new IOException("Instance identity mismatch");
        return instance;
    }

    public List<Instance> list() throws IOException {
        List<Instance> result = new ArrayList<>();
        try (var entries = Files.list(root.resolve("instances"))) {
            for (Path entry : entries.sorted().toList()) {
                UUID id;
                try { id = UUID.fromString(entry.getFileName().toString()); }
                catch (IllegalArgumentException ignored) { continue; }
                if (Files.isDirectory(entry, LinkOption.NOFOLLOW_LINKS)) result.add(require(id));
            }
        }
        return result;
    }

    public static <T> T read(Path path, Class<T> kind) throws IOException {
        try (var stream = Files.newInputStream(path, LinkOption.NOFOLLOW_LINKS)) {
            return JSON.readValue(stream, kind);
        }
    }

    public static void write(Path path, Object value) throws IOException {
        atomic(path, JSON.writeValueAsBytes(value));
    }

    public static void atomic(Path path, byte[] bytes) throws IOException {
        Path tmp = Files.createTempFile(path.getParent(), ".msl-", ".tmp");
        try {
            Files.write(tmp, bytes);
            Files.move(tmp, path, StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
        } finally {
            Files.deleteIfExists(tmp);
        }
    }

    public static boolean isLinkOrReparsePoint(Path path) throws IOException {
        if (!Files.exists(path, LinkOption.NOFOLLOW_LINKS)) return false;
        BasicFileAttributes attrs = Files.readAttributes(path, BasicFileAttributes.class, LinkOption.NOFOLLOW_LINKS);
        return attrs.isSymbolicLink() || attrs.isOther();
    }

    public static void assertNotLinkOrReparsePoint(Path path, String label) throws IOException {
        if (isLinkOrReparsePoint(path)) {
            throw new IOException("拒绝访问符号链接或目录联接点：" + label);
        }
    }

    public static void discardStage(Path path) throws IOException {
        if (!Files.exists(path, LinkOption.NOFOLLOW_LINKS)) return;
        if (isLinkOrReparsePoint(path)) {
            Files.deleteIfExists(path);
            return;
        }
        Files.walkFileTree(path, new SimpleFileVisitor<>() {
            @Override
            public FileVisitResult preVisitDirectory(Path dir, BasicFileAttributes attrs) throws IOException {
                if (attrs.isSymbolicLink() || attrs.isOther()) {
                    Files.deleteIfExists(dir);
                    return FileVisitResult.SKIP_SUBTREE;
                }
                return FileVisitResult.CONTINUE;
            }

            @Override
            public FileVisitResult visitFile(Path file, BasicFileAttributes attrs) throws IOException {
                Files.deleteIfExists(file);
                return FileVisitResult.CONTINUE;
            }

            @Override
            public FileVisitResult postVisitDirectory(Path dir, IOException exc) throws IOException {
                if (exc != null) throw exc;
                Files.deleteIfExists(dir);
                return FileVisitResult.CONTINUE;
            }
        });
    }

    public static void validateInstanceParams(String name, int port, int memoryMiB) {
        if (name == null || name.isBlank() || name.length() > 100 || name.codePoints().anyMatch(Character::isISOControl))
            throw new IllegalArgumentException("Invalid instance name (must be 1-100 non-control characters)");
        if (port < 1024 || port > 65535 || memoryMiB < 512 || memoryMiB > 65536)
            throw new IllegalArgumentException("Port must be 1024–65535 and memory 512–65536 MiB");
    }

    public record Instance(UUID id, String name, String provider, String version, int javaMajor,
                           String javaExecutable, int port, int memoryMiB) {
        public Instance {
            Objects.requireNonNull(id);
            validateInstanceParams(name, port, memoryMiB);
        }
    }
}
