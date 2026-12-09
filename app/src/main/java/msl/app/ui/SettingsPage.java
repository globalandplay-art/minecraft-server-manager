package msl.app.ui;

import com.fasterxml.jackson.databind.JsonNode;
import javafx.geometry.Insets;
import javafx.geometry.Pos;
import javafx.scene.Node;
import javafx.scene.control.*;
import javafx.scene.layout.*;
import msl.core.Installation;
import java.awt.Desktop;
import java.util.List;

public final class SettingsPage {
    public interface Callbacks {
        boolean isDark();
        void toggleTheme();
        void notifyStatus(String message, boolean error);
        void safeExit();
    }

    private final DaemonClient client;
    private final Callbacks callbacks;
    private final ScrollPane root;
    private final VBox runtimesBox = new VBox(8);

    public SettingsPage(DaemonClient client, Callbacks callbacks) {
        this.client = client;
        this.callbacks = callbacks;

        var container = new VBox(18);
        container.setPadding(new Insets(24));

        var title = new Label("全局设置与运行环境");
        title.getStyleClass().add("section-title");

        // Appearance card
        var themeCard = new VBox(10);
        themeCard.getStyleClass().add("card");
        var tHead = new Label("界面外观");
        tHead.getStyleClass().add("subsection-title");
        var themeBtn = new Button("切换深色 / 浅色主题");
        themeBtn.setOnAction(e -> callbacks.toggleTheme());
        var themeInfo = new Label("采用游戏启动器视觉风格（JavaFX 21 + 矢量图标 + 原生流畅动效）。");
        themeInfo.getStyleClass().add("muted");
        themeCard.getChildren().addAll(tHead, themeInfo, themeBtn);

        // Data directory card
        var dataCard = new VBox(10);
        dataCard.getStyleClass().add("card");
        var dHead = new Label("数据目录与安全边界");
        dHead.getStyleClass().add("subsection-title");
        var pathField = new TextField(client.data().root.toString());
        pathField.setEditable(false);
        HBox.setHgrow(pathField, Priority.ALWAYS);
        var openDirBtn = new Button("在资源管理器中打开");
        openDirBtn.setOnAction(e -> {
            try {
                if (Desktop.isDesktopSupported()) Desktop.getDesktop().open(client.data().root.toFile());
            } catch (Exception ex) {
                callbacks.notifyStatus("无法打开目录：" + ex.getMessage(), true);
            }
        });
        var aclNote = new Label("数据目录启用 Windows 私有 ACL 权限隔离；所有实例存档、加密凭据库与独立 Java 运行时均保存在此目录中。");
        aclNote.setWrapText(true);
        aclNote.getStyleClass().add("muted");
        dataCard.getChildren().addAll(dHead, new HBox(10, pathField, openDirBtn), aclNote);

        // Java runtimes card
        var javaCard = new VBox(10);
        javaCard.getStyleClass().add("card");
        var jRow = new HBox(10);
        jRow.setAlignment(Pos.CENTER_LEFT);
        var jHead = new Label("已缓存的独立 Java 运行时（Temurin）");
        jHead.getStyleClass().add("subsection-title");
        HBox.setHgrow(jHead, Priority.ALWAYS);
        var refreshJava = new Button("刷新列表");
        refreshJava.getStyleClass().add("btn-ghost");
        refreshJava.setOnAction(e -> refreshRuntimes());
        jRow.getChildren().addAll(jHead, refreshJava);
        var jHint = new Label("安装对应 Minecraft 版本时会自动按需下载 Temurin Java 8 / 17 / 21，无需手动配置系统环境变量。");
        jHint.getStyleClass().add("muted");
        jHint.setWrapText(true);
        javaCard.getChildren().addAll(jRow, jHint, runtimesBox);

        // About & Safe exit card
        var aboutCard = new VBox(10);
        aboutCard.getStyleClass().add("card");
        var aHead = new Label("关于 MSL · Minecraft Server Launcher");
        aHead.getStyleClass().add("subsection-title");
        var aText = new Label("独立跨平台 Java 21 个人服务端管理器。关闭主窗口将最小化到系统托盘保持服务器后台运行；如需完全停止全部服务器并退出，请点击下方安全退出。\nMinecraft EULA：" + Installation.EULA);
        aText.setWrapText(true);
        aText.getStyleClass().add("muted");
        var exitBtn = new Button("安全停止所有服务器并退出 MSL");
        exitBtn.getStyleClass().add("btn-danger");
        exitBtn.setOnAction(e -> callbacks.safeExit());
        aboutCard.getChildren().addAll(aHead, aText, exitBtn);

        container.getChildren().addAll(title, themeCard, dataCard, javaCard, aboutCard);
        root = new ScrollPane(container);
        root.setFitToWidth(true);
        refreshRuntimes();
    }

    public Node view() { return root; }

    public void refreshRuntimes() {
        runtimesBox.getChildren().setAll(new Label("正在扫描本地运行时缓存…"));
        client.call(List.of("runtimes"), res -> {
            runtimesBox.getChildren().clear();
            if (!res.isArray() || res.isEmpty()) {
                var empty = new Label("当前尚未下载独立 Temurin 运行时（创建第一个服务器时会自动下载）。");
                empty.getStyleClass().add("muted");
                runtimesBox.getChildren().add(empty);
                return;
            }
            for (JsonNode item : res) {
                var row = new HBox(10);
                row.setAlignment(Pos.CENTER_LEFT);
                row.getChildren().addAll(
                        UiState.badge("Java " + item.path("major").asInt(), "badge-running"),
                        new Label(item.path("platform").asText() + " / " + item.path("arch").asText()),
                        new Label(item.path("executable").asText())
                );
                runtimesBox.getChildren().add(row);
            }
        }, err -> {
            runtimesBox.getChildren().setAll(new Label("读取运行时失败：" + err));
        });
    }
}
