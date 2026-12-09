package msl.app.ui;

import com.fasterxml.jackson.databind.JsonNode;
import javafx.collections.FXCollections;
import javafx.geometry.Insets;
import javafx.geometry.Pos;
import javafx.scene.Node;
import javafx.scene.control.*;
import javafx.scene.layout.*;
import msl.core.*;
import java.util.*;

public final class NetworkTab {
    public interface Callbacks {
        void notifyStatus(String message, boolean error);
        void refreshInstances();
    }

    private final DaemonClient client;
    private final Callbacks callbacks;
    private final ScrollPane root;
    private UiState.InstanceItem current;

    // Mode cards
    private final Map<String, VBox> modeCards = new LinkedHashMap<>();
    private final StackPane modeDetailHost = new StackPane();
    private String selectedMode = "LOCAL";

    // Right status & probe panel
    private final Label addressDisplay = new Label("127.0.0.1:25565");
    private final Label gamePill = UiState.badge("已停止", "badge-stopped");
    private final Label channelPill = UiState.badge("仅本机回环", "badge-stopped");
    private final Label reachPill = UiState.badge("未探测", "badge-stopped");
    private final TextField probeHost = new TextField("127.0.0.1");
    private final TextField probePort = new TextField("25565");
    private final Label probeOutput = new Label("点击探测以使用真实 Minecraft 状态协议验证连通性。");

    // LAN & Direct IPv4/IPv6 selectors
    private final ComboBox<String> lanBox = new ComboBox<>();
    private final ComboBox<String> directBox = new ComboBox<>();
    private final Label directHint = new Label();

    // SakuraFrp panel controls
    private final PasswordField sakuraKeyField = new PasswordField();
    private final PasswordField vaultPassField = new PasswordField();
    private final ListView<TunnelRow> tunnelList = new ListView<>();
    private final Label sakuraClientState = new Label("隧道状态：未启用");
    private final Label sakuraBindingLabel = new Label("当前绑定：无");
    private String unlockedSakuraKey;

    private record TunnelRow(NetworkProvider.Tunnel tunnel) {
        @Override public String toString() {
            return "#" + tunnel.id() + " " + tunnel.name() + " (" + tunnel.protocol()
                    + " " + tunnel.localHost() + ":" + tunnel.localPort() + " -> " + tunnel.remote() + ")"
                    + (tunnel.providerOnline() ? " [在线]" : " [离线]");
        }
    }

    public NetworkTab(DaemonClient client, Callbacks callbacks) {
        this.client = client;
        this.callbacks = callbacks;

        var layout = new HBox(18);
        layout.setPadding(new Insets(12, 4, 16, 0));

        // Left column: Mode selector + detail card
        var left = new VBox(14);
        HBox.setHgrow(left, Priority.ALWAYS);

        var modeGrid = new FlowPane(10, 10);
        addModeCard(modeGrid, "LOCAL", "仅本机 (127.0.0.1)", "最安全默认模式，不暴露任何外部端口");
        addModeCard(modeGrid, "LAN", "局域网联机 (LAN)", "绑定本机私有 IPv4，供同网段好友直连");
        addModeCard(modeGrid, "DIRECT", "公网直连 (IPv4 / IPv6)", "显式绑定公网 IPv4 / 全局 IPv6 或双栈监听");
        addModeCard(modeGrid, "SAKURA", "SakuraFrp 公网穿透", "无需公网 IP，使用 SakuraFrp 官方隧道");

        left.getChildren().addAll(modeGrid, modeDetailHost);

        // Right column: Copyable Address + 3-state indicators + Minecraft Protocol Probe
        var right = new VBox(14);
        right.setPrefWidth(340);
        right.setMinWidth(300);

        var addrCard = new VBox(10);
        addrCard.getStyleClass().add("card");
        var addrTitle = new Label("连接地址与实时状态");
        addrTitle.getStyleClass().add("subsection-title");
        addressDisplay.setStyle("-fx-font-family: 'Cascadia Mono', Consolas, monospace; -fx-font-size: 14px; -fx-font-weight: bold;");
        addressDisplay.setWrapText(true);
        var copyBtn = new Button("一键复制地址");
        copyBtn.getStyleClass().add("btn-primary");
        copyBtn.setMaxWidth(Double.MAX_VALUE);
        copyBtn.setOnAction(e -> {
            UiState.copyToClipboard(addressDisplay.getText());
            callbacks.notifyStatus("已复制连接地址：" + addressDisplay.getText(), false);
        });
        var pills = new VBox(8,
                statusRow("游戏就绪", gamePill),
                statusRow("联机通道", channelPill),
                statusRow("外部可达", reachPill));
        addrCard.getChildren().addAll(addrTitle, addressDisplay, copyBtn, new Separator(), pills);

        var probeCard = new VBox(10);
        probeCard.getStyleClass().add("card");
        var probeTitle = new Label("Minecraft 连通性探测");
        probeTitle.getStyleClass().add("subsection-title");
        probeHost.setPromptText("主机 / IPv4 / IPv6 / 域名");
        probePort.setPromptText("端口");
        probePort.setPrefWidth(90);
        HBox.setHgrow(probeHost, Priority.ALWAYS);
        var probeBtn = new Button("立即探测");
        probeBtn.getStyleClass().add("btn-info");
        probeBtn.setMaxWidth(Double.MAX_VALUE);
        probeBtn.setOnAction(e -> runProbe());
        probeOutput.setWrapText(true);
        probeOutput.getStyleClass().add("muted");
        probeCard.getChildren().addAll(probeTitle, new HBox(8, probeHost, probePort), probeBtn, probeOutput);

        right.getChildren().addAll(addrCard, probeCard);
        layout.getChildren().addAll(left, right);

        root = new ScrollPane(layout);
        root.setFitToWidth(true);
        selectMode("LOCAL");
    }

    public Node view() { return root; }

    public void updateInstance(UiState.InstanceItem item) {
        boolean switched = current == null || !current.id().equals(item.id());
        this.current = item;
        gamePill.setText(item.stateLabel());
        gamePill.getStyleClass().setAll("badge", item.stateBadgeClass());

        String effectiveAddr;
        if ("SakuraFrp".equals(item.tunnelProvider()) && !item.tunnelRemote().isBlank()) {
            effectiveAddr = item.tunnelRemote();
            sakuraBindingLabel.setText("当前已绑定隧道：#" + item.tunnelId() + " (" + item.tunnelRemote() + ")");
        } else {
            effectiveAddr = Lan.formatHostPort(item.serverIp(), item.port());
            sakuraBindingLabel.setText("当前绑定：无");
        }
        addressDisplay.setText(effectiveAddr);

        if (switched) {
            refreshNetworkAddresses();
            probePort.setText(Integer.toString(item.port()));
            if ("SakuraFrp".equals(item.tunnelProvider())) {
                selectMode("SAKURA");
            } else if ("127.0.0.1".equals(item.serverIp())) {
                selectMode("LOCAL");
            } else if ("all".equals(item.serverIp()) || item.serverIp().contains(":")) {
                selectMode("DIRECT");
            } else {
                selectMode("LAN");
            }
        }
        refreshSakuraStatus();
    }

    private void addModeCard(FlowPane grid, String key, String title, String desc) {
        var card = new VBox(5);
        card.setPrefWidth(210);
        card.getStyleClass().add("card-interactive");
        var t = new Label(title);
        t.setStyle("-fx-font-weight: bold;");
        var d = new Label(desc);
        d.getStyleClass().add("muted");
        d.setWrapText(true);
        d.setStyle("-fx-font-size: 12px;");
        card.getChildren().addAll(t, d);
        card.setOnMouseClicked(e -> selectMode(key));
        modeCards.put(key, card);
        grid.getChildren().add(card);
    }

    private void selectMode(String key) {
        selectedMode = key;
        modeCards.forEach((k, node) -> {
            node.getStyleClass().remove("card-selected");
            if (k.equals(key)) node.getStyleClass().add("card-selected");
        });
        Node detail = switch (key) {
            case "LAN" -> buildLanPanel();
            case "DIRECT" -> buildDirectPanel();
            case "SAKURA" -> buildSakuraPanel();
            default -> buildLocalPanel();
        };
        modeDetailHost.getChildren().setAll(detail);
        updateChannelBadge();
    }

    private Node buildLocalPanel() {
        var card = new VBox(12);
        card.getStyleClass().add("card");
        var h = new Label("仅本机回环（127.0.0.1）");
        h.getStyleClass().add("subsection-title");
        var p = new Label("服务端只监听 127.0.0.1，不会响应来自局域网或公网的直接连接。这是最安全的默认配置，也是启用 SakuraFrp 穿透的前提。");
        p.setWrapText(true);
        p.getStyleClass().add("muted");
        var btn = new Button("应用：切换回 127.0.0.1（需停服）");
        btn.getStyleClass().add("btn-primary");
        btn.setOnAction(e -> applyBind("127.0.0.1"));
        card.getChildren().addAll(h, p, btn);
        return card;
    }

    private Node buildLanPanel() {
        var card = new VBox(12);
        card.getStyleClass().add("card");
        var h = new Label("局域网联机（LAN 私有 IPv4）");
        h.getStyleClass().add("subsection-title");
        var p = new Label("选择本机的局域网私有 IPv4 地址（如 192.168.x.x）。同一路由器/Wi-Fi 下的设备即可直接输入 IP:端口 加入。");
        p.setWrapText(true);
        p.getStyleClass().add("muted");
        lanBox.setMaxWidth(Double.MAX_VALUE);
        var refreshBtn = new Button("刷新网卡地址");
        refreshBtn.setOnAction(e -> refreshNetworkAddresses());
        var applyBtn = new Button("保存局域网绑定（需停服）");
        applyBtn.getStyleClass().add("btn-primary");
        applyBtn.setOnAction(e -> {
            if (lanBox.getValue() != null) applyBind(lanBox.getValue());
        });
        card.getChildren().addAll(h, p, new HBox(10, lanBox, refreshBtn), applyBtn);
        HBox.setHgrow(lanBox, Priority.ALWAYS);
        return card;
    }

    private Node buildDirectPanel() {
        var card = new VBox(12);
        card.getStyleClass().add("card");
        var h = new Label("公网直连（IPv4 / IPv6 或双栈监听）");
        h.getStyleClass().add("subsection-title");
        var p = new Label("MSL 已自动过滤内网、链路本地（fe80::）和 ULA（fc00::/7）地址，仅列出公网 IPv4、全局单播 IPv6 与双栈监听（all）。\n使用 IPv6 直连时，玩家请在客户端输入 [IPv6地址]:端口，并在 Windows Defender 防火墙及路由器放行对应 TCP 游戏端口。");
        p.setWrapText(true);
        p.getStyleClass().add("muted");
        directBox.setMaxWidth(Double.MAX_VALUE);
        directHint.getStyleClass().add("muted");
        directHint.setWrapText(true);
        var refreshBtn = new Button("重新扫描公网 IP");
        refreshBtn.setOnAction(e -> refreshNetworkAddresses());
        var applyBtn = new Button("应用公网直连绑定（需停服）");
        applyBtn.getStyleClass().add("btn-primary");
        applyBtn.setOnAction(e -> {
            String sel = directBox.getValue();
            if (sel != null) {
                String target = sel.startsWith("all") ? "all" : sel.split(" ")[0];
                applyBind(target);
            }
        });
        var row = new HBox(10, directBox, refreshBtn);
        HBox.setHgrow(directBox, Priority.ALWAYS);
        card.getChildren().addAll(h, p, row, directHint, applyBtn);
        return card;
    }

    private Node buildSakuraPanel() {
        var card = new VBox(12);
        card.getStyleClass().add("card");
        var h = new Label("SakuraFrp 公网穿透");
        h.getStyleClass().add("subsection-title");
        var p = new Label("凭据使用 AES-256-GCM 独立口令加密保存在私有目录；客户端以官方环境变量传参，不写入日志和命令行。请确保实例绑定在 127.0.0.1 且已启动。");
        p.setWrapText(true);
        p.getStyleClass().add("muted");

        sakuraKeyField.setPromptText("SakuraFrp 访问密钥（仅在查询/保存时填写）");
        vaultPassField.setPromptText("本地凭据库解锁口令（至少 12 位）");

        var querySaveBtn = new Button("查询隧道并加密保存凭据");
        querySaveBtn.getStyleClass().add("btn-info");
        querySaveBtn.setOnAction(e -> querySakura(true));

        var unlockBtn = new Button("用口令解锁并查询隧道");
        unlockBtn.setOnAction(e -> unlockSakura());

        var installClientBtn = new Button("下载/更新 SakuraFrp 官方客户端");
        installClientBtn.setOnAction(e -> client.runAsync(() -> SakuraClient.install(client.data()).toString(),
                path -> callbacks.notifyStatus("SakuraFrp 客户端已就绪：" + path, false),
                err -> callbacks.notifyStatus("客户端部署失败：" + err, true)));

        var clearVaultBtn = new Button("清除已存凭据");
        clearVaultBtn.getStyleClass().add("btn-danger");
        clearVaultBtn.setOnAction(e -> client.runAsync(() -> {
            new CredentialVault(client.data()).clear("SakuraFrp");
            return "ok";
        }, ok -> {
            unlockedSakuraKey = null;
            tunnelList.getItems().clear();
            callbacks.notifyStatus("已清除本地 SakuraFrp 加密凭据", false);
        }, err -> callbacks.notifyStatus("清除失败：" + err, true)));

        tunnelList.setPrefHeight(130);

        var bindBtn = new Button("绑定所选 TCP 隧道");
        bindBtn.setOnAction(e -> bindSelectedTunnel());

        var unbindBtn = new Button("解除绑定");
        unbindBtn.setOnAction(e -> {
            if (current == null) return;
            client.call(List.of("tunnel-unbind", current.id()), res -> {
                callbacks.notifyStatus(res.asText(), false);
                callbacks.refreshInstances();
            }, err -> callbacks.notifyStatus(err, true));
        });

        var armBtn = new Button("启用 SakuraFrp 穿透会话");
        armBtn.getStyleClass().add("btn-primary");
        armBtn.setOnAction(e -> armSakura());

        var stopBtn = new Button("停止穿透");
        stopBtn.getStyleClass().add("btn-danger");
        stopBtn.setOnAction(e -> {
            if (current == null) return;
            client.call(List.of("sakura-stop", current.id()), res -> {
                callbacks.notifyStatus("SakuraFrp 穿透已停止", false);
                refreshSakuraStatus();
            }, err -> callbacks.notifyStatus(err, true));
        });

        card.getChildren().addAll(
                h, p,
                sakuraKeyField, vaultPassField,
                new FlowPane(8, 8, querySaveBtn, unlockBtn, installClientBtn, clearVaultBtn),
                sakuraBindingLabel, tunnelList,
                new FlowPane(8, 8, bindBtn, unbindBtn, armBtn, stopBtn),
                sakuraClientState
        );
        return card;
    }

    private void refreshNetworkAddresses() {
        client.call(List.of("network-addresses"), res -> {
            var lans = new ArrayList<String>();
            for (JsonNode n : res.path("lanIpv4")) lans.add(n.asText());
            lanBox.setItems(FXCollections.observableArrayList(lans));
            if (!lans.isEmpty()) lanBox.getSelectionModel().selectFirst();

            var directs = new ArrayList<String>();
            for (JsonNode n : res.path("publicIpv6")) directs.add(n.asText() + " (公网 IPv6)");
            for (JsonNode n : res.path("publicIpv4")) directs.add(n.asText() + " (公网 IPv4)");
            directs.add("all (监听所有网卡 IPv4 + IPv6 双栈)");
            directBox.setItems(FXCollections.observableArrayList(directs));
            directBox.getSelectionModel().selectFirst();
            directHint.setText("已探测到本机公网 IPv4：" + res.path("publicIpv4").size()
                    + " 个 · 全局单播 IPv6：" + res.path("publicIpv6").size() + " 个");
        }, err -> callbacks.notifyStatus("扫描本机网卡失败：" + err, true));
    }

    private void applyBind(String target) {
        if (current == null) return;
        client.call(List.of("bind-game", current.id(), target), res -> {
            callbacks.notifyStatus("游戏监听地址已更新为：" + res.asText() + "（下次启动生效）", false);
            callbacks.refreshInstances();
        }, err -> callbacks.notifyStatus("更新监听地址失败：" + err, true));
    }

    private void querySakura(boolean save) {
        char[] key = sakuraKeyField.getText().trim().toCharArray();
        char[] pass = vaultPassField.getText().toCharArray();
        if (key.length == 0) {
            callbacks.notifyStatus("请先输入 SakuraFrp 访问密钥", true);
            return;
        }
        client.runAsync(() -> {
            var inv = NetworkProvider.sakura().inventory(key);
            if (save && pass.length > 0) {
                new CredentialVault(client.data()).save("SakuraFrp", key, pass);
            }
            return inv;
        }, inv -> {
            unlockedSakuraKey = new String(key);
            populateTunnels(inv);
            callbacks.notifyStatus("已获取 " + inv.tunnels().size() + " 条 SakuraFrp 隧道" + (save && pass.length > 0 ? "并加密保存凭据" : ""), false);
        }, err -> callbacks.notifyStatus("SakuraFrp 查询失败：" + err, true));
    }

    private void unlockSakura() {
        char[] pass = vaultPassField.getText().toCharArray();
        if (pass.length == 0) {
            callbacks.notifyStatus("请输入凭据库解锁口令", true);
            return;
        }
        client.runAsync(() -> {
            char[] key = new CredentialVault(client.data()).load("SakuraFrp", pass);
            var inv = NetworkProvider.sakura().inventory(key);
            return Map.entry(new String(key), inv);
        }, res -> {
            unlockedSakuraKey = res.getKey();
            populateTunnels(res.getValue());
            callbacks.notifyStatus("凭据已解锁，共发现 " + res.getValue().tunnels().size() + " 条隧道", false);
        }, err -> callbacks.notifyStatus("解锁或查询失败：" + err, true));
    }

    private void populateTunnels(NetworkProvider.Inventory inv) {
        var rows = new ArrayList<TunnelRow>();
        for (var t : inv.tunnels()) rows.add(new TunnelRow(t));
        tunnelList.setItems(FXCollections.observableArrayList(rows));
    }

    private void bindSelectedTunnel() {
        if (current == null) return;
        var sel = tunnelList.getSelectionModel().getSelectedItem();
        if (sel == null) {
            callbacks.notifyStatus("请先在隧道列表中选择一条映射到 127.0.0.1:" + current.port() + " 的 TCP 隧道", true);
            return;
        }
        var t = sel.tunnel();
        client.call(List.of("tunnel-bind", current.id(), "SakuraFrp", t.id(), t.protocol(),
                t.localHost(), Integer.toString(t.localPort()), t.remote()), res -> {
            callbacks.notifyStatus(res.asText(), false);
            callbacks.refreshInstances();
        }, err -> callbacks.notifyStatus(err, true));
    }

    private void armSakura() {
        if (current == null) return;
        if (unlockedSakuraKey != null && !unlockedSakuraKey.isBlank()) {
            sendArm(unlockedSakuraKey);
            return;
        }
        char[] pass = vaultPassField.getText().toCharArray();
        if (pass.length == 0) {
            callbacks.notifyStatus("请先输入口令解锁 SakuraFrp 凭据", true);
            return;
        }
        client.runAsync(() -> new String(new CredentialVault(client.data()).load("SakuraFrp", pass)),
                key -> {
                    unlockedSakuraKey = key;
                    sendArm(key);
                },
                err -> callbacks.notifyStatus("无法解锁凭据：" + err, true));
    }

    private void sendArm(String key) {
        client.call(List.of("sakura-arm", current.id(), key), res -> {
            callbacks.notifyStatus("SakuraFrp 会话已启动，正在等待隧道连接…", false);
            refreshSakuraStatus();
        }, err -> callbacks.notifyStatus("启用 SakuraFrp 失败：" + err, true));
    }

    private void refreshSakuraStatus() {
        if (current == null) return;
        client.call(List.of("sakura-status", current.id()), res -> {
            String state = res.path("client").asText("STOPPED");
            sakuraClientState.setText("SakuraFrp 客户端状态：" + state + "（公网可达性请用右侧探测验证）");
            if ("CLIENT_RUNNING".equals(state)) {
                channelPill.setText("SakuraFrp 运行中");
                channelPill.getStyleClass().setAll("badge", "badge-running");
            } else if ("STARTING_CLIENT".equals(state) || "WAITING_FOR_GAME".equals(state)) {
                channelPill.setText("SakuraFrp 启动中");
                channelPill.getStyleClass().setAll("badge", "badge-starting");
            } else {
                updateChannelBadge();
            }
        }, err -> {});
    }

    private void updateChannelBadge() {
        if (current == null) return;
        if ("127.0.0.1".equals(current.serverIp())) {
            channelPill.setText("SakuraFrp".equals(current.tunnelProvider()) ? "SakuraFrp 待启用" : "仅本机回环");
            channelPill.getStyleClass().setAll("badge", "badge-stopped");
        } else if ("all".equals(current.serverIp())) {
            channelPill.setText("IPv4 / IPv6 双栈直连");
            channelPill.getStyleClass().setAll("badge", "badge-starting");
        } else if (current.serverIp().contains(":")) {
            channelPill.setText("公网 IPv6 直连");
            channelPill.getStyleClass().setAll("badge", "badge-starting");
        } else {
            channelPill.setText("局域网 / IPv4 监听");
            channelPill.getStyleClass().setAll("badge", "badge-starting");
        }
    }

    private void runProbe() {
        String host = probeHost.getText().trim();
        String port = probePort.getText().trim();
        if (host.startsWith("[") && host.endsWith("]")) host = host.substring(1, host.length() - 1);
        probeOutput.setText("正在探测 " + host + ":" + port + " …");
        reachPill.setText("探测中…");
        reachPill.getStyleClass().setAll("badge", "badge-starting");
        client.call(List.of("probe", host, port), res -> {
            String ver = res.path("version").path("name").asText("Minecraft");
            int online = res.path("players").path("online").asInt(0);
            int max = res.path("players").path("max").asInt(0);
            probeOutput.setText("可达！版本：" + ver + " · 在线：" + online + "/" + max);
            reachPill.setText("外部可达");
            reachPill.getStyleClass().setAll("badge", "badge-running");
        }, err -> {
            probeOutput.setText("探测未通过：" + err);
            reachPill.setText("暂不可达");
            reachPill.getStyleClass().setAll("badge", "badge-danger");
        });
    }

    private static HBox statusRow(String label, Label pill) {
        var l = new Label(label);
        l.getStyleClass().add("muted");
        var spacer = new Region();
        HBox.setHgrow(spacer, Priority.ALWAYS);
        var row = new HBox(8, l, spacer, pill);
        row.setAlignment(Pos.CENTER_LEFT);
        return row;
    }
}
