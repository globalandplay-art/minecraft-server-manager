package msl.app.ui;

import javafx.scene.Node;
import javafx.scene.layout.StackPane;
import javafx.scene.paint.Color;
import javafx.scene.shape.SVGPath;

public final class Icons {
    private Icons() {}

    public static Node cube(double size, Color color) {
        return icon("M12 2L3 7v10l9 5 9-5V7l-9-5zm0 2.2l6.8 3.8L12 11.8 5.2 8 12 4.2zM5 9.8l6 3.3v6.6l-6-3.3V9.8zm8 9.9v-6.6l6-3.3v6.6l-6 3.3z", size, color);
    }

    public static Node home(double size) {
        return icon("M12 3L2 12h3v8h5v-6h4v6h5v-8h3L12 3z", size, null);
    }

    public static Node terminal(double size) {
        return icon("M4 4h16a2 2 0 012 2v12a2 2 0 01-2 2H4a2 2 0 01-2-2V6a2 2 0 012-2zm2.5 5.5L10 13l-3.5 3.5 1.4 1.4L12.8 13 7.9 8.1 6.5 9.5zM13 16h5v-2h-5v2z", size, null);
    }

    public static Node plus(double size) {
        return icon("M11 4h2v7h7v2h-7v7h-2v-7H4v-2h7V4z", size, null);
    }

    public static Node settings(double size) {
        return icon("M19.4 13a7.9 7.9 0 000-2l2-1.5-2-3.4-2.3.9a7.7 7.7 0 00-1.7-1L15 3.5h-4l-.4 2.5a7.7 7.7 0 00-1.7 1l-2.3-.9-2 3.4 2 1.5a7.9 7.9 0 000 2l-2 1.5 2 3.4 2.3-.9c.5.4 1.1.7 1.7 1l.4 2.5h4l.4-2.5c.6-.3 1.2-.6 1.7-1l2.3.9 2-3.4-2-1.5zM13 15.5A3.5 3.5 0 1113 8.5a3.5 3.5 0 010 7z", size, null);
    }

    public static Node globe(double size) {
        return icon("M12 2a10 10 0 100 20 10 10 0 000-20zm7.9 9h-3.1a15.3 15.3 0 00-1.3-5 8 8 0 014.4 5zM12 4.1c.9 1.3 1.7 3.8 2 6.9h-4c.3-3.1 1.1-5.6 2-6.9zM4.1 13h3.1c.2 1.8.6 3.6 1.3 5a8 8 0 01-4.4-5zm3.1-2H4.1a8 8 0 014.4-5 15.3 15.3 0 00-1.3 5zm4.8 8.9c-.9-1.3-1.7-3.8-2-6.9h4c-.3 3.1-1.1 5.6-2 6.9zm3.5-1.9c.7-1.4 1.1-3.2 1.3-5h3.1a8 8 0 01-4.4 5z", size, null);
    }

    public static Node play(double size) {
        return icon("M8 5v14l11-7z", size, null);
    }

    public static Node stop(double size) {
        return icon("M6 6h12v12H6z", size, null);
    }

    public static Node refresh(double size) {
        return icon("M17.65 6.35A7.95 7.95 0 0012 4a8 8 0 108 8h-2a6 6 0 11-1.76-4.24L13 11h7V4l-2.35 2.35z", size, null);
    }

    public static Node theme(double size) {
        return icon("M12 3a9 9 0 109 9c0-.46-.04-.92-.1-1.36a5.39 5.39 0 01-4.4 2.26 5.4 5.4 0 01-3.14-9.8c-.44-.06-.9-.1-1.36-.1z", size, null);
    }

    public static Node power(double size) {
        return icon("M13 3h-2v10h2V3zm4.83 2.17l-1.42 1.42A6.92 6.92 0 0119 12c0 3.87-3.13 7-7 7s-7-3.13-7-7c0-2.05.88-3.89 2.29-5.18L5.87 5.4A8.93 8.93 0 003 12a9 9 0 0018 0c0-2.74-1.23-5.18-3.17-6.83z", size, null);
    }

    private static Node icon(String pathData, double size, Color color) {
        var svg = new SVGPath();
        svg.setContent(pathData);
        svg.setFill(color != null ? color : Color.web("#9FB0C8"));
        double scale = size / 24.0;
        svg.setScaleX(scale);
        svg.setScaleY(scale);
        var box = new StackPane(svg);
        box.setMinSize(size, size);
        box.setPrefSize(size, size);
        box.setMaxSize(size, size);
        return box;
    }
}
