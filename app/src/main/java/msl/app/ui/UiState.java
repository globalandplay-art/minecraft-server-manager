package msl.app.ui;

import com.fasterxml.jackson.databind.JsonNode;
import javafx.scene.control.Label;
import javafx.scene.input.Clipboard;
import javafx.scene.input.ClipboardContent;
import java.util.*;

public final class UiState {
    public record InstanceItem(String id, String name, String provider, String version, int javaMajor,
                               int port, int memoryMiB, String state, boolean eulaAccepted,
                               String serverIp, String runningAddress, String playersText,
                               String tunnelProvider, String tunnelId, String tunnelRemote) {
        public static InstanceItem from(JsonNode node) {
            var inst = node.path("instance");
            var st = node.path("status");
            var game = st.path("game");
            String players = "";
            if (game.isObject() && game.path("players").isObject()) {
                players = game.path("players").path("online").asInt(0) + "/" + game.path("players").path("max").asInt(0);
            }
            var tunnel = node.path("tunnel");
            return new InstanceItem(
                    inst.path("id").asText(""),
                    inst.path("name").asText("Unnamed"),
                    inst.path("provider").asText("vanilla"),
                    inst.path("version").asText(""),
                    inst.path("javaMajor").asInt(21),
                    inst.path("port").asInt(25565),
                    inst.path("memoryMiB").asInt(2048),
                    st.path("state").asText("STOPPED"),
                    node.path("eula").asBoolean(false),
                    node.path("serverIp").asText("127.0.0.1"),
                    st.path("address").asText(""),
                    players,
                    tunnel.path("provider").asText(""),
                    tunnel.path("id").asText(""),
                    tunnel.path("remote").asText("")
            );
        }

        public boolean isActive() {
            return Set.of("RUNNING", "STARTING", "STOPPING").contains(state);
        }

        public String providerLabel() {
            return switch (provider) {
                case "vanilla" -> "Vanilla";
                case "fabric" -> "Fabric";
                case "paper" -> "Paper";
                case "forge" -> "Forge";
                case "neoforge" -> "NeoForge";
                default -> "自定义";
            };
        }

        public String stateLabel() {
            return switch (state) {
                case "RUNNING" -> "运行中";
                case "STARTING" -> "启动中";
                case "STOPPING" -> "停止中";
                case "STOPPED" -> "已停止";
                case "CRASHED" -> "异常退出";
                case "DEGRADED" -> "需恢复";
                case "NOT_INSTALLED" -> "未安装";
                default -> state;
            };
        }

        public String stateBadgeClass() {
            return switch (state) {
                case "RUNNING" -> "badge-running";
                case "STARTING", "STOPPING" -> "badge-starting";
                case "CRASHED", "DEGRADED" -> "badge-danger";
                case "NOT_INSTALLED" -> "badge-warning";
                default -> "badge-stopped";
            };
        }

        public String providerBadgeClass() {
            return switch (provider) {
                case "vanilla" -> "badge-vanilla";
                case "fabric" -> "badge-fabric";
                case "paper" -> "badge-paper";
                case "forge" -> "badge-forge";
                case "neoforge" -> "badge-neoforge";
                default -> "badge-custom";
            };
        }

        public String providerAccentHex() {
            return switch (provider) {
                case "vanilla" -> "#22C55E";
                case "fabric" -> "#EAB308";
                case "paper" -> "#38BDF8";
                case "forge" -> "#FB923C";
                case "neoforge" -> "#F97316";
                default -> "#A78BFA";
            };
        }

        @Override public String toString() {
            return name + " (" + providerLabel() + " " + version + ")";
        }
    }

    public static Label badge(String text, String styleClass) {
        var label = new Label(text);
        label.getStyleClass().addAll("badge", styleClass);
        return label;
    }

    public static void copyToClipboard(String text) {
        var content = new ClipboardContent();
        content.putString(text);
        Clipboard.getSystemClipboard().setContent(content);
    }

    public static String formatBytes(long bytes) {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1024 * 1024) return String.format(Locale.ROOT, "%.1f KiB", bytes / 1024.0);
        if (bytes < 1024L * 1024 * 1024) return String.format(Locale.ROOT, "%.1f MiB", bytes / (1024.0 * 1024));
        return String.format(Locale.ROOT, "%.2f GiB", bytes / (1024.0 * 1024 * 1024));
    }
}
