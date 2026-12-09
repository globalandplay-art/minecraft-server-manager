package msl.app.ui;

import com.fasterxml.jackson.databind.JsonNode;
import javafx.collections.FXCollections;
import javafx.geometry.Insets;
import javafx.geometry.Pos;
import javafx.scene.Node;
import javafx.scene.control.*;
import javafx.scene.layout.*;
import javafx.stage.DirectoryChooser;
import javafx.stage.FileChooser;
import javafx.stage.Window;
import msl.core.Installation;
import java.io.File;
import java.util.*;
import java.util.function.Consumer;

public final class WizardPage {
    public interface Callbacks {
        void notifyStatus(String message, boolean error);
        void onTaskSubmitted();
    }

    private final DaemonClient client;
    private final Callbacks callbacks;
    private final ScrollPane root;
    private final TabPane modeTabs = new TabPane();

    // Official install state
    private String selectedProvider = "vanilla";
    private final Map<String, VBox> providerCards = new LinkedHashMap<>();
    private final TextField versionFilter = new TextField();
    private final ListView<String> versionList = new ListView<>();
    private final List<String> allVersions = new ArrayList<>();
    private final Label versionStatus = new Label("请选择核心以加载官方版本列表");

    public WizardPage(DaemonClient client, Callbacks callbacks) {
        this.client = client;
        this.callbacks = callbacks;

        var container = new VBox(18);
        container.setPadding(new Insets(24));

        var heading = new Label("新建与导入服务器");
        heading.getStyleClass().add("section-title");
        var subtitle = new Label("所有安装均走后台异步队列，支持断点续传、官方摘要校验与自动匹配 Java（8 / 17 / 21）。");
        subtitle.getStyleClass().add("muted");

        modeTabs.setTabClosingPolicy(TabPane.TabClosingPolicy.UNAVAILABLE);
        modeTabs.getTabs().addAll(
                new Tab("官方源新建", buildOfficialTab()),
                new Tab("导入 .mrpack 整合包", buildMrpackTab()),
                new Tab("复制导入现有目录", buildCopyImportTab())
        );

        container.getChildren().addAll(heading, subtitle, modeTabs);
        root = new ScrollPane(container);
        root.setFitToWidth(true);
        selectProvider("vanilla");
    }

    public Node view() { return root; }

    public void selectMode(int index) {
        modeTabs.getSelectionModel().select(Math.max(0, Math.min(2, index)));
    }

    private Node buildOfficialTab() {
        var box = new VBox(16);
        box.setPadding(new Insets(12, 0, 0, 0));

        // Step 1: Core selection cards
        var step1 = new VBox(10);
        step1.getStyleClass().add("card");
        var s1Title = new Label("1. 选择服务端核心");
        s1Title.getStyleClass().add("subsection-title");
        var cards = new FlowPane(12, 12);
        addCoreCard(cards, "vanilla", "Vanilla 原版", "Mojang 官方原版服务端，稳定纯净", "#22C55E");
        addCoreCard(cards, "paper", "Paper 插件服", "高性能 Spigot/Bukkit 插件生态", "#38BDF8");
        addCoreCard(cards, "fabric", "Fabric 模组服", "轻量快速，适配现代优化与生电模组", "#EAB308");
        addCoreCard(cards, "forge", "Forge 模组服", "经典模组生态，支持动态官方版本", "#FB923C");
        addCoreCard(cards, "neoforge", "NeoForge 模组服", "新一代现代模组核心，支持动态官方版本", "#F97316");
        step1.getChildren().addAll(s1Title, cards);

        // Step 2: Version selector
        var step2 = new VBox(10);
        step2.getStyleClass().add("card");
        var s2Header = new HBox(10);
        s2Header.setAlignment(Pos.CENTER_LEFT);
        var s2Title = new Label("2. 选择版本");
        s2Title.getStyleClass().add("subsection-title");
        HBox.setHgrow(s2Title, Priority.ALWAYS);
        var reloadBtn = new Button("重新拉取版本");
        reloadBtn.getStyleClass().add("btn-ghost");
        reloadBtn.setOnAction(e -> loadVersions(selectedProvider));
        s2Header.getChildren().addAll(s2Title, reloadBtn);

        versionFilter.setPromptText("搜索版本号（如 1.21.1、1.20.1、1.16.5）…");
        versionFilter.textProperty().addListener((o, a, b) -> applyVersionFilter());
        versionList.setPrefHeight(165);
        versionStatus.getStyleClass().add("muted");
        step2.getChildren().addAll(s2Header, versionFilter, versionStatus, versionList);

        // Step 3: Parameters & EULA
        var step3 = new VBox(12);
        step3.getStyleClass().add("card");
        var s3Title = new Label("3. 基础配置与 Minecraft EULA");
        s3Title.getStyleClass().add("subsection-title");

        var form = new GridPane();
        form.setHgap(14);
        form.setVgap(10);
        var nameField = new TextField("MyWorld");
        var portField = new TextField("25565");
        var javaField = new TextField("auto");
        javaField.setPromptText("auto 表示按版本自动下载对应 Temurin Java");

        var memSlider = new Slider(1024, 16384, 2048);
        memSlider.setBlockIncrement(512);
        memSlider.setMajorTickUnit(2048);
        var memLabel = new Label("2048 MiB (2.0 GiB)");
        memSlider.valueProperty().addListener((o, a, b) -> {
            int val = (b.intValue() / 256) * 256;
            memLabel.setText(val + " MiB (" + String.format(Locale.ROOT, "%.1f GiB", val / 1024.0) + ")");
        });
        var memBox = new HBox(12, memSlider, memLabel);
        HBox.setHgrow(memSlider, Priority.ALWAYS);
        memBox.setAlignment(Pos.CENTER_LEFT);

        form.add(new Label("实例名称"), 0, 0);
        form.add(nameField, 1, 0);
        form.add(new Label("游戏端口"), 0, 1);
        form.add(portField, 1, 1);
        form.add(new Label("最大内存"), 0, 2);
        form.add(memBox, 1, 2);
        form.add(new Label("Java 运行时"), 0, 3);
        form.add(javaField, 1, 3);
        var col1 = new ColumnConstraints(110);
        var col2 = new ColumnConstraints();
        col2.setHgrow(Priority.ALWAYS);
        form.getColumnConstraints().addAll(col1, col2);

        var eulaCheck = new CheckBox("我已阅读并接受 Minecraft EULA (" + Installation.EULA + ")");
        var eulaHint = new Label("不勾选也可先安装，稍后在工作台查看并确认 EULA 后再启动。");
        eulaHint.getStyleClass().add("muted");

        var submitBtn = new Button("加入后台安装队列");
        submitBtn.getStyleClass().add("btn-primary");
        submitBtn.setOnAction(e -> {
            String ver = versionList.getSelectionModel().getSelectedItem();
            if (ver == null || ver.isBlank()) {
                callbacks.notifyStatus("请先在列表中选择一个服务端版本", true);
                return;
            }
            int mem = Math.max(512, (((int) memSlider.getValue()) / 256) * 256);
            String eulaFlag = eulaCheck.isSelected() ? "--accept-eula" : "--review-eula";
            String javaVal = javaField.getText().isBlank() ? "auto" : javaField.getText().trim();
            client.call(List.of("install-async", selectedProvider, nameField.getText().trim(), ver,
                    portField.getText().trim(), Integer.toString(mem), javaVal, eulaFlag),
                    res -> {
                        callbacks.notifyStatus("已提交后台安装：" + res.path("title").asText(""), false);
                        callbacks.onTaskSubmitted();
                    },
                    err -> callbacks.notifyStatus("提交安装失败：" + err, true));
        });

        step3.getChildren().addAll(s3Title, form, eulaCheck, eulaHint, submitBtn);
        box.getChildren().addAll(step1, step2, step3);
        return box;
    }

    private Node buildMrpackTab() {
        var card = new VBox(14);
        card.getStyleClass().add("card");
        var title = new Label("导入 Modrinth .mrpack 整合包");
        title.getStyleClass().add("subsection-title");
        var desc = new Label("MSL 会解析 modrinth.index.json，自动匹配核心与加载器，跳过纯客户端模组，并严格校验所有文件哈希与解压路径安全。");
        desc.setWrapText(true);
        desc.getStyleClass().add("muted");

        var fileField = new TextField();
        fileField.setPromptText("选择本地 .mrpack 文件…");
        HBox.setHgrow(fileField, Priority.ALWAYS);
        var previewLabel = new Label("尚未选择整合包文件");
        previewLabel.getStyleClass().add("muted");
        previewLabel.setWrapText(true);

        var nameField = new TextField();
        nameField.setPromptText("实例名称（留空则使用整合包名称）");
        var portField = new TextField("25565");
        var memField = new TextField("4096");
        var eulaCheck = new CheckBox("我已阅读并接受 Minecraft EULA (" + Installation.EULA + ")");

        var browseBtn = new Button("选择 .mrpack");
        browseBtn.setOnAction(e -> {
            var chooser = new FileChooser();
            chooser.setTitle("选择 Modrinth 整合包 (.mrpack)");
            chooser.getExtensionFilters().add(new FileChooser.ExtensionFilter("Modrinth Modpack (*.mrpack)", "*.mrpack"));
            Window win = root.getScene() != null ? root.getScene().getWindow() : null;
            File chosen = chooser.showOpenDialog(win);
            if (chosen == null) return;
            fileField.setText(chosen.getAbsolutePath());
            previewLabel.setText("正在解析整合包元数据…");
            client.call(List.of("inspect-mrpack", chosen.getAbsolutePath()), res -> {
                String packName = res.path("name").asText("Imported Pack");
                if (nameField.getText().isBlank()) nameField.setText(packName);
                previewLabel.setText("整合包：" + packName + " | MC " + res.path("minecraftVersion").asText()
                        + " | 核心：" + res.path("provider").asText() + " " + res.path("providerVersion").asText()
                        + " | 服务端文件：" + res.path("serverFiles").asInt()
                        + "（自动排除纯客户端 " + res.path("clientOnlySkipped").asInt() + " 项）");
            }, err -> {
                previewLabel.setText("解析失败：" + err);
                callbacks.notifyStatus("整合包解析失败：" + err, true);
            });
        });

        var fileRow = new HBox(10, fileField, browseBtn);
        var grid = new GridPane();
        grid.setHgap(12);
        grid.setVgap(10);
        grid.add(new Label("实例名称"), 0, 0);
        grid.add(nameField, 1, 0);
        grid.add(new Label("游戏端口"), 0, 1);
        grid.add(portField, 1, 1);
        grid.add(new Label("最大内存 (MiB)"), 0, 2);
        grid.add(memField, 1, 2);
        var c1 = new ColumnConstraints(120);
        var c2 = new ColumnConstraints();
        c2.setHgrow(Priority.ALWAYS);
        grid.getColumnConstraints().addAll(c1, c2);

        var importBtn = new Button("开始导入整合包");
        importBtn.getStyleClass().add("btn-primary");
        importBtn.setOnAction(e -> {
            if (fileField.getText().isBlank()) {
                callbacks.notifyStatus("请先选择 .mrpack 文件", true);
                return;
            }
            String eulaFlag = eulaCheck.isSelected() ? "--accept-eula" : "--review-eula";
            client.call(List.of("import-mrpack-async", fileField.getText().trim(), nameField.getText().trim(),
                    portField.getText().trim(), memField.getText().trim(), "auto", eulaFlag),
                    res -> {
                        callbacks.notifyStatus("已提交整合包导入任务：" + res.path("title").asText(""), false);
                        callbacks.onTaskSubmitted();
                    },
                    err -> callbacks.notifyStatus("导入失败：" + err, true));
        });

        card.getChildren().addAll(title, desc, fileRow, previewLabel, grid, eulaCheck, importBtn);
        var wrap = new VBox(card);
        wrap.setPadding(new Insets(12, 0, 0, 0));
        return wrap;
    }

    private Node buildCopyImportTab() {
        var card = new VBox(14);
        card.getStyleClass().add("card");
        var title = new Label("从已有服务端目录复制导入");
        title.getStyleClass().add("subsection-title");
        var desc = new Label("适用于已经停服且来源可信的本地服务端文件夹（需包含 server.jar）。导入过程不会修改源目录，且会自动重置为安全默认配置并要求重新确认 EULA。");
        desc.setWrapText(true);
        desc.getStyleClass().add("muted");

        var dirField = new TextField();
        dirField.setPromptText("选择含 server.jar 的停服目录…");
        HBox.setHgrow(dirField, Priority.ALWAYS);
        var browseBtn = new Button("选择目录");
        browseBtn.setOnAction(e -> {
            var chooser = new DirectoryChooser();
            chooser.setTitle("选择已有服务端目录");
            Window win = root.getScene() != null ? root.getScene().getWindow() : null;
            File chosen = chooser.showDialog(win);
            if (chosen != null) dirField.setText(chosen.getAbsolutePath());
        });

        var nameField = new TextField("ImportedWorld");
        var portField = new TextField("25565");
        var memField = new TextField("2048");
        var javaBox = new ComboBox<>(FXCollections.observableArrayList("21", "17", "8"));
        javaBox.getSelectionModel().select("21");
        var trustCheck = new CheckBox("我确认该源目录已完全停服且来源可信");

        var grid = new GridPane();
        grid.setHgap(12);
        grid.setVgap(10);
        grid.add(new Label("实例名称"), 0, 0);
        grid.add(nameField, 1, 0);
        grid.add(new Label("游戏端口"), 0, 1);
        grid.add(portField, 1, 1);
        grid.add(new Label("最大内存 (MiB)"), 0, 2);
        grid.add(memField, 1, 2);
        grid.add(new Label("Java 主版本"), 0, 3);
        grid.add(javaBox, 1, 3);
        var c1 = new ColumnConstraints(120);
        var c2 = new ColumnConstraints();
        c2.setHgrow(Priority.ALWAYS);
        grid.getColumnConstraints().addAll(c1, c2);

        var submitBtn = new Button("复制并导入实例");
        submitBtn.getStyleClass().add("btn-primary");
        submitBtn.setOnAction(e -> {
            if (!trustCheck.isSelected() || dirField.getText().isBlank()) {
                callbacks.notifyStatus("请选择目录并勾选停服与来源可信确认", true);
                return;
            }
            client.call(List.of("import-copy-async", dirField.getText().trim(), nameField.getText().trim(),
                    portField.getText().trim(), memField.getText().trim(), javaBox.getValue(), "--trusted-stopped"),
                    res -> {
                        callbacks.notifyStatus("已提交导入任务：" + res.path("title").asText(""), false);
                        callbacks.onTaskSubmitted();
                    },
                    err -> callbacks.notifyStatus("导入失败：" + err, true));
        });

        card.getChildren().addAll(title, desc, new HBox(10, dirField, browseBtn), grid, trustCheck, submitBtn);
        var wrap = new VBox(card);
        wrap.setPadding(new Insets(12, 0, 0, 0));
        return wrap;
    }

    private void addCoreCard(FlowPane parent, String key, String name, String desc, String color) {
        var card = new VBox(6);
        card.setPrefWidth(190);
        card.getStyleClass().add("card-interactive");
        var dot = new Region();
        dot.setPrefSize(28, 5);
        dot.setMaxWidth(28);
        dot.setStyle("-fx-background-color: " + color + "; -fx-background-radius: 3;");
        var title = new Label(name);
        title.setStyle("-fx-font-weight: bold; -fx-font-size: 14px;");
        var info = new Label(desc);
        info.getStyleClass().add("muted");
        info.setWrapText(true);
        info.setStyle("-fx-font-size: 12px;");
        card.getChildren().addAll(dot, title, info);
        card.setOnMouseClicked(e -> selectProvider(key));
        providerCards.put(key, card);
        parent.getChildren().add(card);
    }

    private void selectProvider(String provider) {
        selectedProvider = provider;
        providerCards.forEach((k, node) -> {
            node.getStyleClass().remove("card-selected");
            if (k.equals(provider)) node.getStyleClass().add("card-selected");
        });
        loadVersions(provider);
    }

    private void loadVersions(String provider) {
        versionStatus.setText("正在从官方源拉取 " + provider + " 版本列表…");
        allVersions.clear();
        versionList.getItems().clear();
        client.call(List.of("versions", provider), res -> {
            if (!provider.equals(selectedProvider)) return;
            allVersions.clear();
            if (res.isArray()) {
                for (JsonNode n : res) allVersions.add(n.asText());
            }
            applyVersionFilter();
            versionStatus.setText("已获取 " + allVersions.size() + " 个官方可用版本");
        }, err -> {
            if (!provider.equals(selectedProvider)) return;
            versionStatus.setText("加载版本失败：" + err);
            callbacks.notifyStatus("加载版本列表失败：" + err, true);
        });
    }

    private void applyVersionFilter() {
        String q = versionFilter.getText() == null ? "" : versionFilter.getText().trim().toLowerCase(Locale.ROOT);
        var filtered = allVersions.stream().filter(v -> q.isEmpty() || v.toLowerCase(Locale.ROOT).contains(q)).toList();
        versionList.setItems(FXCollections.observableArrayList(filtered));
        if (!filtered.isEmpty()) versionList.getSelectionModel().selectFirst();
    }
}
