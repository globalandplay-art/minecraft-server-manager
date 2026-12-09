package msl.app.ui;

import javafx.collections.FXCollections;
import javafx.collections.ObservableList;
import javafx.geometry.Insets;
import javafx.geometry.Pos;
import javafx.scene.Node;
import javafx.scene.control.*;
import javafx.scene.input.KeyCode;
import javafx.scene.layout.*;
import java.util.*;
import java.util.function.BiConsumer;

public final class ConsoleTab {
    private final VBox root = new VBox(10);
    private final ListView<String> logList = new ListView<>();
    private final ObservableList<String> displayedLines = FXCollections.observableArrayList();
    private final TextField searchField = new TextField();
    private final ComboBox<String> levelBox = new ComboBox<>(FXCollections.observableArrayList("全部日志", "仅 WARN / ERROR", "仅 ERROR"));
    private final CheckBox autoScroll = new CheckBox("自动滚底");
    private final TextField commandField = new TextField();
    private final List<String> allLines = new ArrayList<>();
    private final List<String> history = new ArrayList<>();
    private int historyIndex = -1;
    private String lastRaw = "";
    private String currentInstanceId;

    public ConsoleTab(BiConsumer<String, String> sendCommand) {
        root.setPadding(new Insets(10, 0, 0, 0));

        // Filter bar
        searchField.setPromptText("搜索日志关键字…");
        HBox.setHgrow(searchField, Priority.ALWAYS);
        searchField.textProperty().addListener((o, a, b) -> rebuildFilter());

        levelBox.getSelectionModel().selectFirst();
        levelBox.setOnAction(e -> rebuildFilter());

        autoScroll.setSelected(true);
        var clearBtn = new Button("清空视图");
        clearBtn.getStyleClass().add("btn-ghost");
        clearBtn.setOnAction(e -> {
            allLines.clear();
            displayedLines.clear();
        });

        var toolbar = new HBox(10, searchField, levelBox, autoScroll, clearBtn);
        toolbar.setAlignment(Pos.CENTER_LEFT);

        // Log list view
        logList.setItems(displayedLines);
        logList.getStyleClass().add("console-list");
        VBox.setVgrow(logList, Priority.ALWAYS);
        logList.setCellFactory(lv -> new ListCell<>() {
            @Override protected void updateItem(String item, boolean empty) {
                super.updateItem(item, empty);
                getStyleClass().removeAll("log-info", "log-warn", "log-error", "log-msl");
                if (empty || item == null) {
                    setText(null);
                    return;
                }
                setText(item);
                String upper = item.toUpperCase(Locale.ROOT);
                if (item.contains("[MSL]")) getStyleClass().add("log-msl");
                else if (upper.contains("ERROR") || upper.contains("EXCEPTION") || upper.contains("FATAL")) getStyleClass().add("log-error");
                else if (upper.contains("WARN")) getStyleClass().add("log-warn");
                else getStyleClass().add("log-info");
            }
        });

        // Quick command chips
        var chips = new HBox(8);
        chips.setAlignment(Pos.CENTER_LEFT);
        var chipLabel = new Label("快捷指令:");
        chipLabel.getStyleClass().add("muted");
        chips.getChildren().add(chipLabel);
        for (String cmd : List.of("list", "save-all", "whitelist list", "time set day", "weather clear")) {
            var chip = new Button(cmd);
            chip.getStyleClass().add("chip-btn");
            chip.setOnAction(e -> {
                if (currentInstanceId != null) sendCommand.accept(currentInstanceId, cmd);
            });
            chips.getChildren().add(chip);
        }

        // Command input row
        commandField.setPromptText("输入服务器指令（无需斜杠，如 list、op PlayerName、say 你好），回车发送，↑↓ 切换历史…");
        HBox.setHgrow(commandField, Priority.ALWAYS);
        Runnable submit = () -> {
            String cmd = commandField.getText().trim();
            if (cmd.isEmpty() || currentInstanceId == null) return;
            history.add(cmd);
            historyIndex = history.size();
            commandField.clear();
            sendCommand.accept(currentInstanceId, cmd);
        };
        commandField.setOnAction(e -> submit.run());
        commandField.setOnKeyPressed(e -> {
            if (e.getCode() == KeyCode.UP && !history.isEmpty()) {
                historyIndex = Math.max(0, historyIndex - 1);
                commandField.setText(history.get(historyIndex));
                commandField.positionCaret(commandField.getText().length());
                e.consume();
            } else if (e.getCode() == KeyCode.DOWN && !history.isEmpty()) {
                historyIndex = Math.min(history.size(), historyIndex + 1);
                commandField.setText(historyIndex < history.size() ? history.get(historyIndex) : "");
                commandField.positionCaret(commandField.getText().length());
                e.consume();
            }
        });
        var sendBtn = new Button("发送指令");
        sendBtn.getStyleClass().add("btn-primary");
        sendBtn.setOnAction(e -> submit.run());

        var inputRow = new HBox(10, commandField, sendBtn);
        inputRow.setAlignment(Pos.CENTER_LEFT);

        root.getChildren().addAll(toolbar, logList, chips, inputRow);
    }

    public Node view() { return root; }

    public void setInstance(String instanceId) {
        if (!Objects.equals(currentInstanceId, instanceId)) {
            currentInstanceId = instanceId;
            lastRaw = "";
            allLines.clear();
            displayedLines.clear();
        }
    }

    public void updateLogs(String raw) {
        if (raw == null || raw.equals(lastRaw)) return;
        lastRaw = raw;
        allLines.clear();
        if (!raw.isEmpty()) {
            allLines.addAll(Arrays.asList(raw.split("\\R")));
        }
        rebuildFilter();
    }

    private void rebuildFilter() {
        String q = searchField.getText() == null ? "" : searchField.getText().trim().toLowerCase(Locale.ROOT);
        int levelMode = levelBox.getSelectionModel().getSelectedIndex();
        var filtered = new ArrayList<String>(allLines.size());
        for (String line : allLines) {
            String upper = line.toUpperCase(Locale.ROOT);
            if (levelMode == 1 && !(upper.contains("WARN") || upper.contains("ERROR") || upper.contains("FATAL") || upper.contains("EXCEPTION"))) continue;
            if (levelMode == 2 && !(upper.contains("ERROR") || upper.contains("FATAL") || upper.contains("EXCEPTION"))) continue;
            if (!q.isEmpty() && !line.toLowerCase(Locale.ROOT).contains(q)) continue;
            filtered.add(line);
        }
        displayedLines.setAll(filtered);
        if (autoScroll.isSelected() && !displayedLines.isEmpty()) {
            logList.scrollTo(displayedLines.size() - 1);
        }
    }
}
