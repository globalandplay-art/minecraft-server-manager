package msl.app.ui;

import javafx.geometry.Insets;
import javafx.geometry.Pos;
import javafx.scene.Node;
import javafx.scene.control.*;
import javafx.scene.layout.*;
import java.util.List;
import java.util.function.Consumer;

public final class HomePage {
    public interface Actions {
        void openWizard(int modeIndex);
        void openWorkspace(UiState.InstanceItem item);
        void instanceCommand(String id, String command);
        void acceptEula(UiState.InstanceItem item);
        void refresh();
    }

    private final ScrollPane root;
    private final FlowPane grid = new FlowPane(16, 16);
    private final Label summaryLabel = new Label("正在读取本地服务器实例…");
    private final Actions actions;

    public HomePage(Actions actions) {
        this.actions = actions;
        var container = new VBox(20);
        container.setPadding(new Insets(24));

        // Hero Banner (PCL2 / Prism Launcher style)
        var hero = new HBox(18);
        hero.getStyleClass().add("hero-banner");
        hero.setAlignment(Pos.CENTER_LEFT);

        var heroText = new VBox(6);
        var title = new Label("我的 Minecraft 服务器");
        title.getStyleClass().add("section-title");
        summaryLabel.getStyleClass().add("muted");
        heroText.getChildren().addAll(title, summaryLabel);
        HBox.setHgrow(heroText, Priority.ALWAYS);

        var createBtn = new Button("新建服务器");
        createBtn.getStyleClass().add("btn-primary");
        createBtn.setOnAction(e -> actions.openWizard(0));

        var mrpackBtn = new Button("导入 .mrpack 整合包");
        mrpackBtn.getStyleClass().add("btn-info");
        mrpackBtn.setOnAction(e -> actions.openWizard(1));

        var importBtn = new Button("导入现有目录");
        importBtn.setOnAction(e -> actions.openWizard(2));

        var refreshBtn = new Button("刷新");
        refreshBtn.getStyleClass().add("btn-ghost");
        refreshBtn.setOnAction(e -> actions.refresh());

        var heroButtons = new HBox(10, createBtn, mrpackBtn, importBtn, refreshBtn);
        heroButtons.setAlignment(Pos.CENTER_RIGHT);
        hero.getChildren().addAll(heroText, heroButtons);

        grid.setPrefWrapLength(960);
        container.getChildren().addAll(hero, grid);

        root = new ScrollPane(container);
        root.setFitToWidth(true);
    }

    public Node view() { return root; }

    public void update(List<UiState.InstanceItem> items) {
        long running = items.stream().filter(i -> "RUNNING".equals(i.state())).count();
        if (items.isEmpty()) {
            summaryLabel.setText("还没有创建服务器实例 · 点击右上角开始你的第一个世界");
        } else {
            summaryLabel.setText("共 " + items.size() + " 个实例 · " + running + " 个运行中 · 局域网 / IPv4·IPv6 直连 / SakuraFrp 随时切换");
        }
        grid.getChildren().clear();
        if (items.isEmpty()) {
            grid.getChildren().add(emptyCard());
            return;
        }
        for (var item : items) {
            grid.getChildren().add(instanceCard(item));
        }
    }

    private Node emptyCard() {
        var card = new VBox(14);
        card.getStyleClass().add("card");
        card.setPrefWidth(560);
        card.setAlignment(Pos.CENTER_LEFT);
        var heading = new Label("准备好开服了吗？");
        heading.getStyleClass().add("subsection-title");
        var desc = new Label("MSL 会自动从官方源下载匹配的 Java（8 / 17 / 21）与服务端核心（Vanilla、Fabric、Paper、Forge、NeoForge），并由独立 Supervisor 保护世界存档安全。");
        desc.setWrapText(true);
        desc.getStyleClass().add("muted");
        var btn = new Button("立即启动新建向导");
        btn.getStyleClass().add("btn-primary");
        btn.setOnAction(e -> actions.openWizard(0));
        card.getChildren().addAll(heading, desc, btn);
        return card;
    }

    private Node instanceCard(UiState.InstanceItem item) {
        var wrapper = new VBox(0);
        wrapper.setPrefWidth(316);
        wrapper.getStyleClass().add("card-interactive");
        wrapper.setPadding(Insets.EMPTY);

        var accentBar = new Region();
        accentBar.setPrefHeight(4);
        accentBar.setStyle("-fx-background-color: " + item.providerAccentHex() + "; -fx-background-radius: 12 12 0 0;");

        var body = new VBox(12);
        body.setPadding(new Insets(14, 16, 16, 16));

        var topRow = new HBox(8);
        topRow.setAlignment(Pos.CENTER_LEFT);
        var name = new Label(item.name());
        name.setStyle("-fx-font-size: 16px; -fx-font-weight: bold;");
        name.setMaxWidth(Double.MAX_VALUE);
        HBox.setHgrow(name, Priority.ALWAYS);
        topRow.getChildren().addAll(name, UiState.badge(item.stateLabel(), item.stateBadgeClass()));

        var badges = new FlowPane(6, 6);
        badges.getChildren().addAll(
                UiState.badge(item.providerLabel(), item.providerBadgeClass()),
                UiState.badge(item.version().isBlank() ? "unknown" : item.version(), "badge-stopped"),
                UiState.badge("Java " + item.javaMajor(), "badge-stopped")
        );
        if (!item.eulaAccepted()) {
            badges.getChildren().add(UiState.badge("待接受 EULA", "badge-warning"));
        }
        if ("SakuraFrp".equals(item.tunnelProvider())) {
            badges.getChildren().add(UiState.badge("SakuraFrp", "badge-starting"));
        }

        String netText = switch (item.serverIp()) {
            case "127.0.0.1" -> "仅本机 · :" + item.port();
            case "all" -> "双栈直连 · :" + item.port();
            default -> item.serverIp() + ":" + item.port();
        };
        if (!item.playersText().isBlank()) netText += " · 在线 " + item.playersText();
        var meta = new Label(netText + " · " + item.memoryMiB() + " MiB");
        meta.getStyleClass().add("muted");
        meta.setStyle("-fx-font-size: 12px;");

        var buttons = new HBox(8);
        buttons.setAlignment(Pos.CENTER_LEFT);
        if (!item.eulaAccepted()) {
            var eulaBtn = new Button("确认 EULA");
            eulaBtn.getStyleClass().add("btn-warning");
            eulaBtn.setOnAction(e -> actions.acceptEula(item));
            buttons.getChildren().add(eulaBtn);
        } else if (item.isActive()) {
            var stopBtn = new Button("停止");
            stopBtn.getStyleClass().add("btn-danger");
            stopBtn.setOnAction(e -> actions.instanceCommand(item.id(), "stop"));
            buttons.getChildren().add(stopBtn);
        } else if ("DEGRADED".equals(item.state())) {
            var recBtn = new Button("恢复中断");
            recBtn.getStyleClass().add("btn-warning");
            recBtn.setOnAction(e -> actions.instanceCommand(item.id(), "recover"));
            buttons.getChildren().add(recBtn);
        } else {
            var startBtn = new Button("启动");
            startBtn.getStyleClass().add("btn-primary");
            startBtn.setOnAction(e -> actions.instanceCommand(item.id(), "start"));
            buttons.getChildren().add(startBtn);
        }

        var openBtn = new Button("进入工作台");
        openBtn.setMaxWidth(Double.MAX_VALUE);
        HBox.setHgrow(openBtn, Priority.ALWAYS);
        openBtn.setOnAction(e -> actions.openWorkspace(item));
        buttons.getChildren().add(openBtn);

        body.getChildren().addAll(topRow, badges, meta, buttons);
        wrapper.getChildren().addAll(accentBar, body);
        wrapper.setOnMouseClicked(e -> {
            if (e.getClickCount() == 2) actions.openWorkspace(item);
        });
        return wrapper;
    }
}
