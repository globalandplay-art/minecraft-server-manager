# MSL Git 驱动开发与 MSL Studio 发布规范

> 定位：MSL 项目长期强制开发规则。自基准版本建立起，MSL 所有日常功能开发、UI 修改、问题修复与版本迭代统一采用 **Git 分支直接开发 + 结构化变更记录 + MSL Studio 统一提交与发布** 模式，不再以独立 `.patch` 文件作为日常开发交付方式。

## 一、项目环境与分支架构

- **正式源码目录**：`D:\MSL\minecraft-server-manager-msl-release`
- **统一开发与发布工具**：`D:\MSL\MSL-Studio`（负责日常版本保存、隔离工作区编译测试、`msl-upload` 同步、Ed25519 签名草稿与正式发布）
- **历史归档目录（只读保留）**：`D:\MSL\Archive\Legacy-Tools\`、`D:\MSL\Archive\Legacy-Patches\`、`D:\MSL\Backups\`
- **GitHub 仓库**：`globalandplay-art/minecraft-server-manager`
- **分支职责**：
  - `develop`：日常迭代开发主分支（默认在此分支或特性分支直接修改本地源码）
  - `msl-upload`：远端发布与自动构建签名分支（由 `MSL Studio` 经快进校验后同步推送）
- **技术架构**：Java 21 后端（Gradle 构建） + .NET 8 WPF 前端 + NSIS 安装器 + GitHub Actions 自动构建 + Ed25519 更新签名

开始开发前，必须先检查 `git status` 与当前分支状态，保留用户尚未提交的有效改动，并完整读取 `.agent/rules/ui-design-language.md` 及相关模块源码。

## 二、日常 Git 驱动开发规则

1. **直接在本地开发分支修改源码**：不再强制每次小修改生成独立 `.patch` 文件，不再以补丁目录作为日常开发主流程。
2. **支持小改动累积迭代**：允许围绕同一功能在工作区连续做多次细节调整、编译与自测，确认稳定后再统一由 `MSL Studio` 保存版本提交。
3. **保护工作区现有改动**：修改前先核对 `git status` 与 `git diff`，严禁覆盖用户未提交的改动，严禁执行 `git reset --hard`、`git clean -fd` 或强制推送。
4. **结构化变更说明（强制）**：每次完成一个独立功能、界面优化或问题修复时，必须在项目根目录 `.msl/changes/` 下创建唯一命名的 UTF-8 JSON 文件：
   - **命名格式**：`.msl/changes/YYYYMMDD-序号.json`（例如 `.msl/changes/20261224-01.json`、`.msl/changes/20261224-02.json`，只新增不覆盖历史文件，确保 `git status` 能识别）
   - **JSON 结构示例**：
     ```json
     {
       "title": "任务与消息优化",
       "type": "ui",
       "changes": [
         "增加单条消息标为已读功能。",
         "清除已读时保留未读通知。"
       ]
     }
     ```
   - **字段要求**：
     - `title`：简明中文标题。
     - `type`：统一使用 `feature`（新增功能）、`improvement`（功能优化）、`ui`（界面优化）、`fix`（问题修复）、`security`（安全更新）、`performance`（性能优化）、`maintenance`（内部维护）。
     - `changes`：字符串数组（`MSL Studio` 自动提取生成版本更新日志）。必须使用简洁易懂的中文，面向普通用户描述真实功能变化；**严禁虚构未实现的功能或未经验证的修复**。
5. **严禁提交敏感与生成内容**：禁止将私钥（如 `D:\MSL-Keys`）、访问令牌、密码、个人路径、本地配置凭据、Minecraft 实例与世界存档、运行日志及 `bin` / `obj` / `build` / `dist` 编译产物纳入 Git 版本库。

## 三、本地验证与 MSL Studio 发布边界

1. **开发自检要求**：修改后端代码后执行 `.\gradlew.bat test fatJar`；修改前端或更新器代码后执行 `dotnet build`、更新器安全/事务测试及 WPF `--acceptance` 验收套件。未实际执行的测试必须明确标注为“未验证”，禁止伪造通过结果。
2. **版本管理与发布职责**：日常版本保存（Commit）、隔离工作区打包测试、推送至 `msl-upload`、触发云端签名草稿与公开发布统一由用户在 `MSL Studio` 中确认执行。
3. **授权红线**：
   - **可自动完成**：读取源码与规范、检查 Git 状态、在当前开发分支修改源码、写入 `.msl/changes/YYYYMMDD-序号.json`、执行本地编译与隔离目录自动化测试。
   - **未经用户明确授权严禁执行**：自动 `git commit`、自动 `git push`、触发 GitHub Actions 发布工作流、创建或公开 GitHub Release、修改正式签名密钥与安全策略、删除历史归档或用户数据。

## 四、更新安全与 UI 设计强制约束

1. **更新与安装器安全红线**：完整保留 Ed25519 数字签名、离线根密钥信任链、SHA-256 完整性校验、单调递增构建序号台账、防降级保护、服务器运行态安全停服确认与事务自动回滚机制。保持 `Build-Offline.ps1`、`MSL.nsi`、`Transaction` 与 `UpdaterEngine` 中 `MSL.version` 和 `MSL.files` 协议严格一致。
2. **UI 设计语言红线**：MSL 仅采用 PCL2 风格设计体系（`.agent/rules/ui-design-language.md` v1.4 及后续确认版本），禁止重新引入双风格切换或未经适配的原生默认控件样式，优先复用 `ThemeManager`、`UiMotion` 与公共控件资源。

## 五、每次开发完成后的汇报格式

每次开发完成后简明输出：

- **修改摘要与涉及文件**（附源码链接）
- **变更说明文件**（`.msl/changes/YYYYMMDD-序号.json`）
- **实际执行的编译与测试结果**
- **尚未验证的项目**（如有）
- **下一步操作提示**（提示用户在 `MSL Studio` 中刷新改动、预览编译或保存版本）
