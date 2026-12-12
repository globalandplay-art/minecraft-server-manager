package msl.app;

import msl.core.Data;
import java.io.IOException;
import java.nio.file.*;
import java.util.*;

final class Desktop {
    private Desktop() {}

    static void open(Data data) throws Exception {
        if (!System.getProperty("os.name", "").toLowerCase(Locale.ROOT).startsWith("windows")) {
            throw new IOException("Desktop UI targets Windows (WPF). Use --help for CLI commands.");
        }
        Path exe = locateWpfExecutable();
        Path jar = Path.of(Main.class.getProtectionDomain().getCodeSource().getLocation().toURI());
        Path java = Path.of(System.getProperty("java.home"), "bin", "java.exe");
        var cmd = new ArrayList<String>();
        cmd.add(exe.toString());
        cmd.add("--data");
        cmd.add(data.root.toString());
        if (Files.isRegularFile(jar)) {
            cmd.add("--jar");
            cmd.add(jar.toAbsolutePath().normalize().toString());
        }
        if (Files.isRegularFile(java)) {
            cmd.add("--java");
            cmd.add(java.toAbsolutePath().normalize().toString());
        }
        new ProcessBuilder(cmd).directory(exe.getParent().toFile()).start();
    }

    private static Path locateWpfExecutable() throws IOException {
        var candidates = new ArrayList<Path>();
        try {
            Path codeSource = Path.of(Main.class.getProtectionDomain().getCodeSource().getLocation().toURI())
                    .toAbsolutePath().normalize();
            Path baseDir = Files.isDirectory(codeSource) ? codeSource : codeSource.getParent();
            if (baseDir != null) {
                candidates.add(baseDir.resolve("MSL.Desktop.exe"));
                candidates.add(baseDir.resolve("desktop/MSL.Desktop.exe"));
                // Development tree: app/build/libs -> ../../../windows-ui/...
                Path root = baseDir.resolve("../../..").normalize();
                candidates.add(root.resolve("windows-ui/publish/MSL.Desktop.exe"));
                candidates.add(root.resolve("windows-ui/bin/Release/net8.0-windows/MSL.Desktop.exe"));
                candidates.add(root.resolve("windows-ui/bin/Debug/net8.0-windows/MSL.Desktop.exe"));
            }
        } catch (Exception ignored) {}
        Path cwd = Path.of("").toAbsolutePath().normalize();
        candidates.add(cwd.resolve("MSL.Desktop.exe"));
        candidates.add(cwd.resolve("app/build/libs/MSL.Desktop.exe"));
        candidates.add(cwd.resolve("windows-ui/publish/MSL.Desktop.exe"));
        candidates.add(cwd.resolve("windows-ui/bin/Release/net8.0-windows/MSL.Desktop.exe"));

        for (Path candidate : candidates) {
            if (Files.isRegularFile(candidate)) return candidate.toAbsolutePath().normalize();
        }
        throw new IOException("MSL.Desktop.exe was not found. Build windows-ui first or run with --help for CLI.");
    }
}
