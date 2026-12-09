package msl.app;

import com.formdev.flatlaf.FlatDarkLaf;
import com.formdev.flatlaf.FlatLightLaf;
import com.fasterxml.jackson.databind.JsonNode;
import msl.core.*;
import net.miginfocom.swing.MigLayout;
import javax.swing.*;
import java.awt.*;
import java.awt.event.*;
import java.awt.image.BufferedImage;
import java.io.IOException;
import java.nio.channels.*;
import java.nio.file.*;
import java.util.List;
import java.util.concurrent.*;
import java.util.function.Consumer;

final class Desktop {
    private final Data data;
    private final JFrame frame = new JFrame("MSL · Minecraft Server Launcher");
    private final DefaultListModel<ServerRow> servers = new DefaultListModel<>();
    private final JList<ServerRow> list = new JList<>(servers);
    private final JTextArea console = new JTextArea();
    private final JTextField command = new JTextField();
    private final JLabel feedback = new JLabel("正在连接本地后台…");
    private final ExecutorService executor = Executors.newFixedThreadPool(2, Thread.ofPlatform().daemon().factory());
    private final Timer refresh = new Timer(1700, event -> refresh());
    private final FileChannel channel;
    private final FileLock lock;
    private final LocalRpc rpc;
    private TrayIcon tray;
    private boolean refreshing;
    private boolean dark = true;

    private record ServerRow(String id, String label) {
        @Override public String toString() { return label; }
    }

    static void open(Data data) throws Exception {
        if (GraphicsEnvironment.isHeadless()) throw new IOException("No display. Run with --help for CLI commands.");
        var channel = FileChannel.open(data.root.resolve("desktop.lock"), StandardOpenOption.CREATE, StandardOpenOption.WRITE,
                LinkOption.NOFOLLOW_LINKS);
        var lock = channel.tryLock();
        Path endpoint = data.root.resolve("desktop.control");
        if (lock == null) {
            channel.close();
            for (int attempt = 0; attempt < 20; attempt++) {
                try {
                    LocalRpc.call(endpoint, identity(data), List.of("show"), 2000);
                    return;
                } catch (IOException e) {
                    Thread.sleep(200);
                }
            }
            throw new IOException("Existing desktop could not be focused");
        }
        SwingUtilities.invokeLater(() -> {
            try {
                FlatDarkLaf.setup();
                UIManager.put("Button.arc", 10);
                UIManager.put("Component.arc", 10);
                UIManager.put("defaultFont", new Font(Font.SANS_SERIF, Font.PLAIN, 14));
                new Desktop(data, channel, lock).show();
            } catch (Exception e) {
                System.err.println(e.getMessage());
                System.exit(1);
            }
        });
    }

    private Desktop(Data data, FileChannel channel, FileLock lock) throws IOException {
        this.data = data;
        this.channel = channel;
        this.lock = lock;
        rpc = new LocalRpc(identity(data), args -> {
            if (!args.equals(List.of("show"))) throw new IOException("Unknown desktop operation");
            SwingUtilities.invokeLater(this::show);
            return "Desktop activated";
        });
        rpc.publish(data.root.resolve("desktop.control"));

        frame.setDefaultCloseOperation(WindowConstants.DO_NOTHING_ON_CLOSE);
        frame.setSize(1280, 800);
        frame.setMinimumSize(new Dimension(960, 640));
        frame.setLocationRelativeTo(null);
        frame.addWindowListener(new WindowAdapter() {
            @Override public void windowClosing(WindowEvent event) {
                if (tray != null) frame.setVisible(false);
                else exitDesktop();
            }
        });
        var content = new JPanel(new MigLayout("insets 0, fill", "[200!][grow,fill]", "[grow,fill]"));
        var navigation = new JPanel(new MigLayout("wrap, insets 18, fillx", "[grow,fill]"));
        var brand = new JLabel("MSL");
        brand.setFont(brand.getFont().deriveFont(Font.BOLD, 24f));
        navigation.add(brand, "gapbottom 18");
        navigation.add(button("安装服务器", this::chooseProvider));
        navigation.add(button("复制导入服务器", this::importServer));
        navigation.add(button("联机与账户", this::networkAccounts));
        navigation.add(button("校验 OpenFrp 配置", this::verifyOpenFrpConfig));
        navigation.add(button("插件与模组", this::resourcesDialog));
        navigation.add(button("下载穿透客户端", this::installTunnelClient));
        navigation.add(button("SakuraFrp 会话", this::sakuraSession));
        navigation.add(button("刷新服务器", this::refresh));
        navigation.add(button("切换主题", this::theme));
        navigation.add(button("安全退出", this::shutdown), "gaptop 20");
        content.add(navigation);
        var body = new JPanel(new MigLayout("wrap, insets 20, fill", "[grow,fill]", "[][][grow,fill][]"));
        var title = new JLabel("服务器");
        title.setFont(title.getFont().deriveFont(Font.BOLD, 24f));
        body.add(title);
        var actions = new JPanel(new MigLayout("insets 0"));
        actions.add(button("启动", () -> selected("start")));
        actions.add(button("停止", () -> selected("stop")));
        actions.add(button("重启", () -> selected("restart")));
        actions.add(button("恢复中断启动", () -> selected("recover")));
        actions.add(button("确认 EULA", this::acceptEula));
        body.add(actions);
        console.setEditable(false);
        console.setFont(new Font(Font.MONOSPACED, Font.PLAIN, 13));
        list.setSelectionMode(ListSelectionModel.SINGLE_SELECTION);
        var split = new JSplitPane(JSplitPane.HORIZONTAL_SPLIT, new JScrollPane(list), new JScrollPane(console));
        split.setResizeWeight(0.28);
        body.add(split);
        var entry = new JPanel(new MigLayout("insets 0, fillx", "[grow,fill][]"));
        entry.add(command);
        entry.add(button("发送命令", this::send));
        command.addActionListener(event -> send());
        body.add(entry);
        body.add(feedback);
        content.add(body);
        frame.setContentPane(content);
        setupTray();
        refresh.start();
        refresh();
    }

    private void setupTray() {
        if (!SystemTray.isSupported()) return;
        var icon = new BufferedImage(24, 24, BufferedImage.TYPE_INT_ARGB);
        var graphics = icon.createGraphics();
        graphics.setColor(new Color(0x5689EF));
        graphics.fillRoundRect(0, 0, 24, 24, 8, 8);
        graphics.setColor(Color.WHITE);
        graphics.drawString("M", 7, 17);
        graphics.dispose();
        var menu = new PopupMenu();
        var open = new MenuItem("打开服务器列表");
        open.addActionListener(event -> EventQueue.invokeLater(this::show));
        menu.add(open);
        var startAll = new MenuItem("启动全部服务器");
        startAll.addActionListener(event -> EventQueue.invokeLater(() -> batch("start-all", "启动全部服务器？")));
        menu.add(startAll);
        var stopAll = new MenuItem("停止全部服务器");
        stopAll.addActionListener(event -> EventQueue.invokeLater(() -> batch("stop-all", "停止全部服务器？")));
        menu.add(stopAll);
        var online = new MenuItem("联机状态");
        online.addActionListener(event -> EventQueue.invokeLater(() -> {
            show();
            perform(List.of("list"), result -> {
                var endpoints = new StringBuilder();
                for (var row : result) {
                    var state = row.path("status");
                    if (state.has("address")) {
                        endpoints.append(row.path("instance").path("name").asText()).append("：")
                                .append(state.path("address").asText()).append('\n');
                    }
                }
                JOptionPane.showMessageDialog(frame, endpoints.length() == 0 ? "没有就绪的游戏端口" : endpoints.toString());
            });
        }));
        menu.add(online);
        var close = new MenuItem("安全退出 MSL");
        close.addActionListener(event -> EventQueue.invokeLater(this::shutdown));
        menu.add(close);
        var iconItem = new TrayIcon(icon, "MSL", menu);
        iconItem.setImageAutoSize(true);
        iconItem.addActionListener(event -> EventQueue.invokeLater(this::show));
        try {
            SystemTray.getSystemTray().add(iconItem);
            tray = iconItem;
        } catch (AWTException e) {
            feedback.setText("系统托盘不可用");
        }
    }

    private void show() {
        frame.setVisible(true);
        frame.setExtendedState(frame.getExtendedState() & ~Frame.ICONIFIED);
        frame.toFront();
    }

    private void theme() {
        dark = !dark;
        if (dark) FlatDarkLaf.setup();
        else FlatLightLaf.setup();
        FlatDarkLaf.updateUI();
    }

    private void refresh() {
        if (refreshing || !frame.isVisible() && servers.size() > 0) return;
        refreshing = true;
        var selected = list.getSelectedValue();
        executor.submit(() -> {
            try {
                var status = Main.request(data, List.of("list"));
                String latest = selected == null ? "" : Main.request(data, List.of("logs", selected.id())).asText();
                SwingUtilities.invokeLater(() -> {
                    var current = list.getSelectedValue();
                    String keep = current == null ? null : current.id();
                    servers.clear();
                    for (var row : status) {
                        var item = row.path("instance");
                        var itemStatus = row.path("status");
                        String id = item.path("id").asText();
                        String label = "%s · %s · %s".formatted(item.path("name").asText(),
                                item.path("version").asText(), itemStatus.path("state").asText());
                        servers.addElement(new ServerRow(id, label));
                        if (id.equals(keep)) list.setSelectedIndex(servers.size() - 1);
                    }
                    if (servers.size() > 0 && keep == null) list.setSelectedIndex(0);
                    if (selected != null && selected.id().equals(keep) && !latest.equals(console.getText())) {
                        console.setText(latest);
                        console.setCaretPosition(console.getDocument().getLength());
                    } else if (selected == null || !selected.id().equals(keep)) {
                        console.setText("");
                    }
                });
            } catch (Exception e) {
                SwingUtilities.invokeLater(() -> feedback.setText(e.getMessage()));
            } finally {
                SwingUtilities.invokeLater(() -> refreshing = false);
            }
        });
    }

    private void selected(String action) {
        var row = list.getSelectedValue();
        if (row == null) return;
        perform(List.of(action, row.id()), value -> {
            feedback.setText(value.isTextual() ? value.asText() : value.path("state").asText());
            refresh();
        });
    }

    private void send() {
        var row = list.getSelectedValue();
        String text = command.getText();
        if (row == null || text.isBlank()) return;
        perform(List.of("command", row.id(), text), value -> {
            command.setText("");
            feedback.setText(value.asText());
        });
    }

    private void acceptEula() {
        if (list.getSelectedValue() != null && JOptionPane.showConfirmDialog(frame,
                "我已阅读并接受 " + Installation.EULA, "确认 Minecraft EULA",
                JOptionPane.YES_NO_OPTION) == JOptionPane.YES_OPTION) {
            selected("accept-eula");
        }
    }

    private void sakuraSession() {
        var row = list.getSelectedValue();
        if (row == null) {
            feedback.setText("请先选择实例");
            return;
        }
        String[] options = {"解锁并启用", "查看状态", "关闭隧道", "取消"};
        int action = JOptionPane.showOptionDialog(frame, row.label(), "SakuraFrp 会话",
                JOptionPane.DEFAULT_OPTION, JOptionPane.PLAIN_MESSAGE, null, options, options[0]);
        if (action == 1) {
            perform(List.of("sakura-status", row.id()), result ->
                    feedback.setText("客户端 " + result.path("client").asText() + " · 公网可达性待验证"));
        } else if (action == 2) {
            perform(List.of("sakura-stop", row.id()), result -> feedback.setText(result.asText()));
        } else if (action == 0) {
            var field = new JPasswordField(24);
            if (JOptionPane.showConfirmDialog(frame, field, "输入凭据库口令并启用已绑定隧道",
                    JOptionPane.OK_CANCEL_OPTION) != JOptionPane.OK_OPTION) {
                field.setText("");
                return;
            }
            char[] password = field.getPassword();
            field.setText("");
            executor.submit(() -> {
                char[] key = null;
                try {
                    key = new msl.core.CredentialVault(data).load("SakuraFrp", password);
                    var result = Main.request(data, List.of("sakura-arm", row.id(), new String(key)));
                    SwingUtilities.invokeLater(() -> feedback.setText(result.asText() + " · 公网可达性待验证"));
                } catch (Exception e) {
                    SwingUtilities.invokeLater(() -> feedback.setText(e.getMessage()));
                } finally {
                    java.util.Arrays.fill(password, '\0');
                    if (key != null) java.util.Arrays.fill(key, '\0');
                }
            });
        }
    }

    private void installTunnelClient() {
        String provider = (String) JOptionPane.showInputDialog(frame, "选择服务商", "下载穿透客户端",
                JOptionPane.QUESTION_MESSAGE, null, new String[]{"SakuraFrp", "OpenFrp"}, "SakuraFrp");
        if (provider == null) return;
        boolean open = provider.equals("OpenFrp");
        feedback.setText("正在下载并校验 " + provider + "…");
        executor.submit(() -> {
            try {
                var client = open ? msl.core.OpenFrpClient.install(data) : msl.core.SakuraClient.install(data);
                SwingUtilities.invokeLater(() -> feedback.setText("客户端已校验：" + client));
            } catch (Exception e) {
                SwingUtilities.invokeLater(() -> feedback.setText("客户端下载失败：" + e.getMessage()));
            }
        });
    }

    private void verifyOpenFrpConfig() {
        var chooser = new JFileChooser();
        if (chooser.showOpenDialog(frame) != JFileChooser.APPROVE_OPTION) return;
        var path = chooser.getSelectedFile().toPath();
        executor.submit(() -> {
            try {
                OpenFrpConfig.verify(data, path);
                SwingUtilities.invokeLater(() -> feedback.setText("OpenFrp 配置语法通过 · 未启动隧道"));
            } catch (Exception e) {
                SwingUtilities.invokeLater(() -> feedback.setText("OpenFrp 配置校验失败"));
            }
        });
    }

    private void resourcesDialog() {
        var selected = list.getSelectedValue();
        if (selected == null) {
            feedback.setText("请先选择实例");
            return;
        }
        String[] options = {"已安装 JAR", "本地导入", "指定 Modrinth 版本", "取消"};
        int action = JOptionPane.showOptionDialog(frame, selected.label(), "插件与模组",
                JOptionPane.DEFAULT_OPTION, JOptionPane.PLAIN_MESSAGE, null, options, options[0]);
        if (action < 0 || action == 3) return;
        var type = (String) JOptionPane.showInputDialog(frame, "资源类型", "插件与模组",
                JOptionPane.QUESTION_MESSAGE, null, new String[]{"plugins", "mods"}, "mods");
        if (type == null) return;
        if (action == 0) {
            perform(List.of("resources-info", selected.id(), type), result ->
                    JOptionPane.showMessageDialog(frame, result.toPrettyString(), "已安装 JAR", JOptionPane.PLAIN_MESSAGE));
        } else if (action == 1) {
            var chooser = new JFileChooser();
            if (chooser.showOpenDialog(frame) != JFileChooser.APPROVE_OPTION) return;
            if (JOptionPane.showConfirmDialog(frame, "确认信任此 JAR 并已核对兼容性？", "导入",
                    JOptionPane.YES_NO_OPTION) == JOptionPane.YES_OPTION)
                perform(List.of("resources-import", selected.id(), type, chooser.getSelectedFile().getAbsolutePath(),
                        "--trusted-jar"), result -> feedback.setText(result.asText()));
        } else {
            var project = new JTextField(20);
            var version = new JTextField(20);
            var form = new JPanel(new MigLayout("wrap 2"));
            form.add(new JLabel("Modrinth 项目 ID 或 slug")); form.add(project);
            form.add(new JLabel("版本 ID")); form.add(version);
            if (JOptionPane.showConfirmDialog(frame, form, "确认安装指定版本", JOptionPane.OK_CANCEL_OPTION)
                    == JOptionPane.OK_OPTION)
                perform(List.of("resources-install", selected.id(), type, project.getText().trim(),
                        version.getText().trim(), "--confirm"), result -> feedback.setText(result.path("file").asText()));
        }
    }

    private void networkAccounts() {
        var provider = new JComboBox<>(new String[]{"SakuraFrp", "OpenFrp"});
        var credential = new JPasswordField(24);
        var password = new JPasswordField(24);
        var form = new JPanel(new MigLayout("wrap 2", "[][grow,fill]"));
        form.add(new JLabel("服务商")); form.add(provider);
        form.add(new JLabel("访问密钥 / Authorization")); form.add(credential);
        form.add(new JLabel("凭据库口令")); form.add(password);
        form.add(new JLabel("待授权 · 临时查询无需口令；保存需至少 12 字符"), "span 2");
        String[] choices = {"临时查询", "验证并加密保存", "解锁并查询", "清除已保存凭据", "取消"};
        int action = JOptionPane.showOptionDialog(frame, form, "联机与账户", JOptionPane.DEFAULT_OPTION,
                JOptionPane.PLAIN_MESSAGE, null, choices, choices[0]);
        if (action < 0 || action == 4) {
            credential.setText("");
            password.setText("");
            return;
        }
        String name = (String) provider.getSelectedItem();
        if (action == 3 && JOptionPane.showConfirmDialog(frame, "清除 " + name + " 的本地凭据？",
                "清除凭据", JOptionPane.YES_NO_OPTION) != JOptionPane.YES_OPTION) {
            credential.setText("");
            password.setText("");
            return;
        }
        char[] supplied = credential.getPassword();
        char[] unlock = password.getPassword();
        credential.setText("");
        password.setText("");
        var service = provider.getSelectedIndex() == 0 ? msl.core.NetworkProvider.sakura() : msl.core.NetworkProvider.openFrp();
        var selected = list.getSelectedValue();
        executor.submit(() -> {
            char[] active = supplied;
            try {
                var vault = action == 0 ? null : new msl.core.CredentialVault(data);
                if (action == 3) {
                    vault.clear(name);
                    SwingUtilities.invokeLater(() -> feedback.setText("本地凭据已清除 · 待授权"));
                    return;
                }
                if (action == 1 && unlock.length < 12) throw new IOException("解锁口令至少需要 12 字符");
                if (action == 2) active = vault.load(name, unlock);
                var inventory = service.inventory(active);
                if (action == 1) vault.save(name, active, unlock);
                SwingUtilities.invokeLater(() -> showInventory(name, selected, inventory));
            } catch (Exception e) {
                SwingUtilities.invokeLater(() -> feedback.setText("账户操作失败：" + e.getMessage()));
            } finally {
                java.util.Arrays.fill(active, '\0');
                java.util.Arrays.fill(supplied, '\0');
                java.util.Arrays.fill(unlock, '\0');
            }
        });
    }

    private void showInventory(String provider, ServerRow selected, msl.core.NetworkProvider.Inventory inventory) {
        var lines = new JTextArea(14, 50);
        lines.setEditable(false);
        for (var node : inventory.nodes()) lines.append("节点 " + node.id() + "  " + node.name() + "\n");
        var tunnels = new JComboBox<String>();
        for (var tunnel : inventory.tunnels()) tunnels.addItem(tunnel.id() + "  " + tunnel.name() + "  " + tunnel.remote());
        var form = new JPanel(new MigLayout("wrap, fill"));
        form.add(new JLabel("账户查询成功 · 客户端未由 MSL 启动 · 公网可达性待验证"));
        form.add(new JScrollPane(lines), "grow");
        form.add(tunnels, "growx");
        if (selected == null || inventory.tunnels().isEmpty()) {
            JOptionPane.showMessageDialog(frame, form, provider, JOptionPane.INFORMATION_MESSAGE);
            return;
        }
        String[] actions = {"绑定到 " + selected.label(), "解除绑定", "关闭"};
        int decision = JOptionPane.showOptionDialog(frame, form, provider, JOptionPane.DEFAULT_OPTION,
                JOptionPane.PLAIN_MESSAGE, null, actions, actions[2]);
        if (decision == 0) {
            var tunnel = inventory.tunnels().get(tunnels.getSelectedIndex());
            perform(List.of("tunnel-bind", selected.id(), provider, tunnel.id(), tunnel.protocol(), tunnel.localHost(),
                    Integer.toString(tunnel.localPort()), tunnel.remote()), result -> feedback.setText(result.asText()));
        } else if (decision == 1) {
            perform(List.of("tunnel-unbind", selected.id()), result -> feedback.setText(result.asText()));
        }
    }

    private void importServer() {
        var chooser = new JFileChooser();
        chooser.setFileSelectionMode(JFileChooser.DIRECTORIES_ONLY);
        if (chooser.showOpenDialog(frame) != JFileChooser.APPROVE_OPTION) return;
        var source = chooser.getSelectedFile();
        var name = new JTextField(source.getName(), 18);
        var port = new JTextField("25565");
        var memory = new JTextField("2048");
        var java = new JTextField("21");
        var trusted = new JCheckBox("原服务器已停止，我信任其中的 JAR、插件和模组");
        var form = new JPanel(new MigLayout("wrap 2", "[][grow,fill]"));
        form.add(new JLabel("名称")); form.add(name);
        form.add(new JLabel("端口")); form.add(port);
        form.add(new JLabel("最大堆内存 (MiB)")); form.add(memory);
        form.add(new JLabel("Java 主版本")); form.add(java);
        form.add(trusted, "span 2");
        if (JOptionPane.showConfirmDialog(frame, form, "复制导入", JOptionPane.OK_CANCEL_OPTION)
                != JOptionPane.OK_OPTION || !trusted.isSelected()) return;
        perform(List.of("import-copy", source.getAbsolutePath(), name.getText(), port.getText(),
                memory.getText(), java.getText(), "--trusted-stopped"), imported -> {
            feedback.setText("已导入 " + imported.path("name").asText() + "，请确认 EULA 后启动");
            refresh();
        });
    }

    private void chooseProvider() {
        var kind = (String) JOptionPane.showInputDialog(frame, "选择服务端类型", "安装服务器",
                JOptionPane.QUESTION_MESSAGE, null, new String[]{"vanilla", "paper", "fabric", "forge", "neoforge"}, "vanilla");
        if (kind != null) installDialog(kind);
    }

    private void installDialog(String kind) {
        perform(List.of("versions", kind), versions -> {
            var version = new JComboBox<String>();
            for (var item : versions) version.addItem(item.asText());
            var name = new JTextField(kind, 18);
            var port = new JTextField("25565");
            var memory = new JTextField("2048");
            var eula = new JCheckBox("我已阅读并接受 Minecraft EULA");
            var autoStart = new JCheckBox("安装完成后启动");
            var form = new JPanel(new MigLayout("wrap 2", "[][grow,fill]"));
            form.add(new JLabel("名称")); form.add(name);
            form.add(new JLabel("版本")); form.add(version);
            form.add(new JLabel("端口")); form.add(port);
            form.add(new JLabel("最大堆内存 (MiB)")); form.add(memory);
            form.add(new JLabel(Installation.EULA), "span 2");
            form.add(eula, "span 2");
            form.add(autoStart, "span 2");
            if (JOptionPane.showConfirmDialog(frame, form, "安装 " + kind, JOptionPane.OK_CANCEL_OPTION)
                    != JOptionPane.OK_OPTION) return;
            if (autoStart.isSelected() && !eula.isSelected()) {
                feedback.setText("自动启动需要确认 Minecraft EULA");
                return;
            }
            perform(List.of(kind.equals("vanilla") ? "install" : "install-" + kind, name.getText(), (String) version.getSelectedItem(),
                    port.getText(), memory.getText(), "", eula.isSelected() ? "--accept-eula" : "--review-eula"), installed -> {
                feedback.setText("已安装 " + installed.path("name").asText());
                if (autoStart.isSelected()) {
                    perform(List.of("start", installed.path("id").asText()), started -> {
                        feedback.setText(started.path("state").asText());
                        refresh();
                    });
                } else {
                    refresh();
                }
            });
        });
    }

    private void batch(String action, String prompt) {
        show();
        if (JOptionPane.showConfirmDialog(frame, prompt, "服务器", JOptionPane.OK_CANCEL_OPTION) == JOptionPane.OK_OPTION) {
            perform(List.of(action), result -> {
                feedback.setText(result.asText());
                refresh();
            });
        }
    }

    private void shutdown() {
        if (JOptionPane.showConfirmDialog(frame, "停止所有服务器并退出 MSL？", "安全退出",
                JOptionPane.OK_CANCEL_OPTION) == JOptionPane.OK_OPTION) {
            refresh.stop();
            perform(List.of("shutdown"), value -> exitDesktop(), refresh::start);
        }
    }

    private void exitDesktop() {
        refresh.stop();
        frame.dispose();
        if (tray != null) SystemTray.getSystemTray().remove(tray);
        executor.shutdownNow();
        try {
            rpc.close();
            Files.deleteIfExists(data.root.resolve("desktop.control"));
            lock.close();
            channel.close();
        } catch (IOException e) {
            System.err.println(e.getMessage());
        }
        System.exit(0);
    }

    private void perform(List<String> args, Consumer<JsonNode> onSuccess) {
        perform(args, onSuccess, () -> {});
    }

    private void perform(List<String> args, Consumer<JsonNode> onSuccess, Runnable onFailure) {
        feedback.setText("处理中…");
        executor.submit(() -> {
            try {
                var result = Main.request(data, args);
                SwingUtilities.invokeLater(() -> onSuccess.accept(result));
            } catch (Exception e) {
                SwingUtilities.invokeLater(() -> {
                    feedback.setText(e.getMessage());
                    onFailure.run();
                });
            }
        });
    }

    private static JButton button(String label, Runnable action) {
        var button = new JButton(label);
        button.addActionListener(event -> action.run());
        return button;
    }

    private static String identity(Data data) { return "desktop:" + data.root; }
}
