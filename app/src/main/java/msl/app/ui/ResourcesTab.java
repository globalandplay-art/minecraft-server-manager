package msl.app.ui;

import com.fasterxml.jackson.databind.JsonNode;
import javafx.collections.FXCollections;
import javafx.geometry.Insets;
import javafx.geometry.Pos;
import javafx.scene.Node;
import javafx.scene.control.*;
import javafx.scene.layout.*;
import javafx.stage.FileChooser;
import javafx.stage.Window;
import msl.core.Downloads;
import msl.core.Modded;
import msl.core.Modrinth;
import java.io.File;
import java.util.*;

public final class ResourcesTab {
    public interface Callbacks {
        void notifyStatus(String message, boolean error);
        void onTaskSubmitted();
    }

    private final DaemonClient client;
    private final Callbacks callbacks;
    private final VBox root = new VBox(10);
    private final TabPane subTabs = new TabPane();
    private UiState.InstanceItem current;

    // Installed list
    private final ListView<InstalledRow> installedList = new ListView<>();
    private final Label updatesBanner = new Label("点击“检查 Modrinth 更新”可核对已装模组/插件的最新兼容版本。");
    private final Map<String, JsonNode> pendingUpdates = new HashMap<>();

    // Modrinth Market
    private final TextField searchField = new TextField();
    private final ListView<HitRow> searchList = new ListView<>();
    private final ComboBox<VersionRow> releaseBox = new ComboBox<>();
    private final CheckBox withDepsCheck = new CheckBox("自动安装必选前置依赖");
    private final Label marketHint = new Label();

    private record InstalledRow(String file, boolean enabled, long size, String projectId,
                                String projectTitle, String versionNumber, boolean canRollback) {
        @Override public String toString() {
            String tag = enabled ? "[已启用] " : "[已禁用] ";
            String name = (projectTitle != null && !projectTitle.isBlank())
                    ? projectTitle + " (" + file + " · v" + versionNumber + ")"
                    : file;
            return tag + name + " · " + UiState.formatBytes(size) + (canRollback ? " [可回滚]" : "");
        }
    }

    private record HitRow(String projectId, String title, String description, long downloads, String serverSide) {
        @Override public String toString() {
            return title + " [" + serverSide + "] · 下载 " + downloads + " — " + description;
        }
    }

    private record VersionRow(String id, String number, String type) {
        @Override public String toString() { return number + " (" + type + ")"; }
    }

    public ResourcesTab(DaemonClient client, Callbacks callbacks) {
        this.client = client;
        this.callbacks = callbacks;
        root.setPadding(new Insets(10, 0, 0, 0));

        subTabs.setTabClosingPolicy(TabPane.TabClosingPolicy.UNAVAILABLE);
        subTabs.getTabs().addAll(
                new Tab("已安装管理", buildInstalledPane()),
                new Tab("Modrinth 市场", buildMarketPane())
        );
        VBox.setVgrow(subTabs, Priority.ALWAYS);
        root.getChildren().add(subTabs);
    }

    public Node view() { return root; }

    public void updateInstance(UiState.InstanceItem item) {
        boolean switched = current == null || !current.id().equals(item.id());
        this.current = item;
        if (switched) {
            pendingUpdates.clear();
            refreshInstalled();
            marketHint.setText("当前实例：" + item.providerLabel() + " " + item.version()
                    + (resourceType(item) == null ? "（Vanilla 原版不支持模组/插件）" : " · 将自动按此版本与核心筛选 Modrinth"));
        }
    }

    private Node buildInstalledPane() {
        var box = new VBox(12);
        box.setPadding(new Insets(10, 0, 0, 0));

        var refreshBtn = new Button("刷新");
        refreshBtn.setOnAction(e -> refreshInstalled());

        var toggleBtn = new Button("启用 / 禁用");
        toggleBtn.setOnAction(e -> toggleSelected());

        var checkUpdBtn = new Button("检查 Modrinth 更新");
        checkUpdBtn.getStyleClass().add("btn-info");
        checkUpdBtn.setOnAction(e -> checkUpdates());

        var updateBtn = new Button("更新所选（保留回滚快照）");
        updateBtn.getStyleClass().add("btn-primary");
        updateBtn.setOnAction(e -> updateSelected());

        var rollbackBtn = new Button("一键回滚");
        rollbackBtn.getStyleClass().add("btn-warning");
        rollbackBtn.setOnAction(e -> rollbackSelected());

        var importBtn = new Button("导入本地可信 JAR");
        importBtn.setOnAction(e -> importLocalJar());

        var removeBtn = new Button("移入回收区");
        removeBtn.getStyleClass().add("btn-danger");
        removeBtn.setOnAction(e -> removeSelected());

        var actions = new FlowPane(8, 8, refreshBtn, toggleBtn, checkUpdBtn, updateBtn, rollbackBtn, importBtn, removeBtn);
        updatesBanner.getStyleClass().add("muted");
        updatesBanner.setWrapText(true);
        VBox.setVgrow(installedList, Priority.ALWAYS);
        box.getChildren().addAll(actions, updatesBanner, installedList);
        return box;
    }

    private Node buildMarketPane() {
        var box = new VBox(12);
        box.setPadding(new Insets(10, 0, 0, 0));

        searchField.setPromptText("输入模组或插件名称（如 lithium、spark、ViaVersion）…");
        HBox.setHgrow(searchField, Priority.ALWAYS);
        var searchBtn = new Button("搜索 Modrinth");
        searchBtn.getStyleClass().add("btn-primary");
        searchBtn.setOnAction(e -> searchModrinth());
        searchField.setOnAction(e -> searchModrinth());

        marketHint.getStyleClass().add("muted");
        VBox.setVgrow(searchList, Priority.ALWAYS);
        searchList.getSelectionModel().selectedItemProperty().addListener((o, a, hit) -> {
            if (hit != null) loadProjectVersions(hit);
        });

        releaseBox.setPromptText("选择兼容版本");
        HBox.setHgrow(releaseBox, Priority.ALWAYS);
        withDepsCheck.setSelected(true);
        var installBtn = new Button("异步安装所选版本");
        installBtn.getStyleClass().add("btn-primary");
        installBtn.setOnAction(e -> installSelectedFromMarket());

        var bottom = new HBox(10, releaseBox, withDepsCheck, installBtn);
        bottom.setAlignment(Pos.CENTER_LEFT);

        box.getChildren().addAll(new HBox(10, searchField, searchBtn), marketHint, searchList, bottom);
        return box;
    }

    public void refreshInstalled() {
        if (current == null) return;
        String type = resourceType(current);
        if (type == null) {
            installedList.getItems().clear();
            updatesBanner.setText("Vanilla 原版实例不加载 plugins/mods。如需模组或插件，请创建 Paper / Fabric / Forge / NeoForge 实例。");
            return;
        }
        client.call(List.of("resources-info", current.id(), type), res -> {
            var rows = new ArrayList<InstalledRow>();
            if (res.isArray()) {
                for (JsonNode n : res) {
                    rows.add(new InstalledRow(
                            n.path("file").asText(),
                            n.path("enabled").asBoolean(true),
                            n.path("size").asLong(0),
                            n.path("projectId").asText(""),
                            n.path("projectTitle").asText(""),
                            n.path("versionNumber").asText(""),
                            n.path("canRollback").asBoolean(false)
                    ));
                }
            }
            installedList.setItems(FXCollections.observableArrayList(rows));
        }, err -> updatesBanner.setText("读取资源列表需要实例处于停服状态：" + err));
    }

    private void toggleSelected() {
        var sel = installedList.getSelectionModel().getSelectedItem();
        if (sel == null || current == null) return;
        String type = resourceType(current);
        String baseName = sel.enabled() ? sel.file() : sel.file().substring(0, sel.file().length() - ".disabled".length());
        String cmd = sel.enabled() ? "resources-disable" : "resources-enable";
        client.call(List.of(cmd, current.id(), type, baseName), res -> {
            callbacks.notifyStatus("已更新：" + res.asText(), false);
            refreshInstalled();
        }, err -> callbacks.notifyStatus(err, true));
    }

    private void checkUpdates() {
        if (current == null) return;
        String type = resourceType(current);
        if (type == null) return;
        updatesBanner.setText("正在向 Modrinth 查询可用更新…");
        client.call(List.of("resources-updates", current.id(), type), res -> {
            pendingUpdates.clear();
            if (res.isArray()) {
                for (JsonNode u : res) pendingUpdates.put(u.path("projectId").asText(), u);
            }
            if (pendingUpdates.isEmpty()) {
                updatesBanner.setText("所有通过 Modrinth 安装的资源均已是最新兼容版本。");
            } else {
                updatesBanner.setText("发现 " + pendingUpdates.size() + " 项可更新资源！选中对应行后点击「更新所选」。");
            }
        }, err -> {
            updatesBanner.setText("检查更新失败：" + err);
            callbacks.notifyStatus("检查更新失败：" + err, true);
        });
    }

    private void updateSelected() {
        var sel = installedList.getSelectionModel().getSelectedItem();
        if (sel == null || current == null || sel.projectId().isBlank()) {
            callbacks.notifyStatus("请选择一个通过 Modrinth 安装的资源行", true);
            return;
        }
        var upd = pendingUpdates.get(sel.projectId());
        if (upd == null) {
            callbacks.notifyStatus("请先点击「检查 Modrinth 更新」，或该资源已是最新", true);
            return;
        }
        client.call(List.of("resources-update", current.id(), resourceType(current),
                sel.projectId(), upd.path("latestVersionId").asText(), "--confirm"), res -> {
            callbacks.notifyStatus("已更新到 v" + res.path("versionNumber").asText() + "（旧版本已存入回滚快照）", false);
            pendingUpdates.remove(sel.projectId());
            refreshInstalled();
        }, err -> callbacks.notifyStatus("更新失败：" + err, true));
    }

    private void rollbackSelected() {
        var sel = installedList.getSelectionModel().getSelectedItem();
        if (sel == null || current == null || !sel.canRollback()) {
            callbacks.notifyStatus("请选择带有 [可回滚] 标记的资源", true);
            return;
        }
        client.call(List.of("resources-rollback", current.id(), resourceType(current), sel.projectId()), res -> {
            callbacks.notifyStatus("已回滚 " + sel.projectTitle() + " 至上一快照版本", false);
            refreshInstalled();
        }, err -> callbacks.notifyStatus("回滚失败：" + err, true));
    }

    private void removeSelected() {
        var sel = installedList.getSelectionModel().getSelectedItem();
        if (sel == null || current == null) return;
        String baseName = sel.enabled() ? sel.file() : sel.file().substring(0, sel.file().length() - ".disabled".length());
        client.call(List.of("resources-remove", current.id(), resourceType(current), baseName), res -> {
            callbacks.notifyStatus("已移入实例回收区（保留配置）：" + res.asText(), false);
            refreshInstalled();
        }, err -> callbacks.notifyStatus(err, true));
    }

    private void importLocalJar() {
        if (current == null || resourceType(current) == null) return;
        var chooser = new FileChooser();
        chooser.setTitle("选择可信本地模组 / 插件 JAR");
        chooser.getExtensionFilters().add(new FileChooser.ExtensionFilter("JAR 文件 (*.jar)", "*.jar"));
        Window win = root.getScene() != null ? root.getScene().getWindow() : null;
        File chosen = chooser.showOpenDialog(win);
        if (chosen == null) return;
        client.call(List.of("resources-import", current.id(), resourceType(current), chosen.getAbsolutePath(), "--trusted-jar"),
                res -> {
                    callbacks.notifyStatus("已导入本地 JAR：" + res.asText(), false);
                    refreshInstalled();
                },
                err -> callbacks.notifyStatus("导入失败：" + err, true));
    }

    private void searchModrinth() {
        if (current == null || resourceType(current) == null) {
            callbacks.notifyStatus("当前实例类型不支持 Modrinth 搜索", true);
            return;
        }
        String q = searchField.getText().trim();
        client.runAsync(() -> {
            String mc = minecraftVersion(current);
            String loader = current.provider();
            return new Modrinth(new Downloads(client.data().root.resolve("cache"))).search(q, mc, loader);
        }, hits -> {
            var rows = new ArrayList<HitRow>();
            if (hits.isArray()) {
                for (JsonNode h : hits) {
                    rows.add(new HitRow(h.path("project_id").asText(), h.path("title").asText(),
                            h.path("description").asText(), h.path("downloads").asLong(),
                            h.path("server_side").asText("unknown")));
                }
            }
            searchList.setItems(FXCollections.observableArrayList(rows));
            marketHint.setText("找到 " + rows.size() + " 条兼容结果，点击项目加载版本。");
        }, err -> callbacks.notifyStatus("Modrinth 搜索失败：" + err, true));
    }

    private void loadProjectVersions(HitRow hit) {
        if (current == null) return;
        releaseBox.getItems().clear();
        client.runAsync(() -> {
            String mc = minecraftVersion(current);
            Set<String> loaders = current.provider().equals("paper")
                    ? Set.of("paper", "spigot", "bukkit") : Set.of(current.provider());
            return new Modrinth(new Downloads(client.data().root.resolve("cache"))).versions(hit.projectId(), mc, loaders);
        }, list -> {
            var items = new ArrayList<VersionRow>();
            if (list.isArray()) {
                for (JsonNode v : list) {
                    items.add(new VersionRow(v.path("id").asText(), v.path("version_number").asText(),
                            v.path("version_type").asText("release")));
                }
            }
            releaseBox.setItems(FXCollections.observableArrayList(items));
            if (!items.isEmpty()) releaseBox.getSelectionModel().selectFirst();
        }, err -> callbacks.notifyStatus("加载项目版本失败：" + err, true));
    }

    private void installSelectedFromMarket() {
        var hit = searchList.getSelectionModel().getSelectedItem();
        var ver = releaseBox.getValue();
        if (current == null || hit == null || ver == null) {
            callbacks.notifyStatus("请先选择 Modrinth 项目和具体版本", true);
            return;
        }
        String confirm = Set.of("required", "optional").contains(hit.serverSide()) ? "--confirm" : "--confirm-unknown";
        var args = new ArrayList<>(List.of("resources-install-async", current.id(), resourceType(current),
                hit.projectId(), ver.id(), confirm));
        if (withDepsCheck.isSelected()) args.add("--with-deps");
        client.call(args, res -> {
            callbacks.notifyStatus("已加入后台安装队列：" + hit.title(), false);
            callbacks.onTaskSubmitted();
        }, err -> callbacks.notifyStatus("提交安装失败：" + err, true));
    }

    private static String resourceType(UiState.InstanceItem item) {
        return switch (item.provider()) {
            case "paper" -> "plugins";
            case "fabric", "forge", "neoforge" -> "mods";
            case "custom" -> "mods";
            default -> null;
        };
    }

    private static String minecraftVersion(UiState.InstanceItem item) throws Exception {
        return switch (item.provider()) {
            case "paper", "fabric" -> item.version().split("@")[0];
            case "forge" -> item.version().split("-")[0];
            case "neoforge" -> Modded.neoForgeMinecraftVersion(item.version());
            default -> item.version();
        };
    }
}
