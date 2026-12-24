# MSL
Use Java 21 (Gradle Wrapper) for the backend (`core`, `app`) and .NET 8 WPF (`windows-ui`) for the Windows desktop UI. Do not reintroduce Swing or JavaFX. Run `./gradlew clean build` (or `.\gradlew.bat clean build` on Windows) and WPF `--selftest` / `--acceptance` after changes. Treat `docs/TEST-REPORT.md` as the factual record of executed checks. Name iteration builds, archives, and release notes using `yyyy-MM-dd_HH-mm` (e.g., `2026-12-12_22-33`). Keep external API behavior tied to verified official documentation, run local integrations in isolated data directories, preserve user data, enforce strict backup/restore path & metadata validation, and require explicit EULA acceptance before starting Minecraft.

## ITERATION-014 · 当前规则

MSL 仅采用 PCL2 风格设计体系。MSL 现代风已永久废弃。禁止重新引入双风格架构、现代风专属样式、现代风布局、现代风动画以及界面风格切换功能。所有新增界面、控件、动画与功能必须遵循当前 PCL2 风格规范。

## UI 设计语言（强制）

所有涉及 UI 新增、修改、重构、优化与功能扩展的任务，开始前必须完整读取并遵守 `.agent/rules/ui-design-language.md` 的最新版本；该文件是全局统一视觉与交互规范的唯一权威入口。优先复用 ThemeManager、UiMotion、公共控件与主题资源。新设计、冲突或例外须经用户确认并更新规范。正式开发与版本交付遵守 `.agent/rules/patch-workflow.md`（Git 分支直接开发 + `.msl/changes/YYYYMMDD-序号.json` 结构化更新说明 + `MSL Studio` 统一提交与发布）；编译通过不等同于实际 UI 验收通过。
