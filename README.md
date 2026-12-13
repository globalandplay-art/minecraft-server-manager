# MSL · Minecraft Server Launcher

面向 Windows x64 桌面端与跨平台 CLI 的独立 Minecraft 服务器管理工具。采用 **Java 21 后端（Daemon / Supervisor / Local RPC / CLI）+ C# .NET 8 WPF 原生桌面前端** 架构（支持 PCL2 统一风格、深浅色主题切换）。

> 各项功能的实测证据与未验收项详见 [验收记录](docs/TEST-REPORT.md) 与 [已知问题](docs/KNOWN-ISSUES.md)。

## 功能状态总览

| 能力模块 | 当前状态 | 说明 |
| --- | --- | --- |
| 服务端安装（Vanilla / Paper / Fabric / Forge / NeoForge） | 已实现 · 已通过自动化测试 | 统一 `ServerProvider` 接口、SHA 校验、20 分钟统一安装 RPC 超时与任务去重 |
| 实例管理、配置编辑、Supervisor 隔离启停与崩溃恢复 | 已实现 · 已通过自动化测试 | 原子写入 JSON/properties、文件锁防重叠启动、`recover` 过期锁清理 |
| 世界备份与事务性恢复（保护快照 / 事务日志 / 回滚） | 已实现 · 已通过自动化测试 | 严格校验元数据、防非世界目录覆盖、防目录穿越/符号链接/NTFS 联接点/大小写冲突/ZIP 炸弹 |
| 多线程分段下载、断点续传、下载去重与 `.mrpack` 整合包导入 | 已实现 · 已通过自动化测试 | Range 探测与 200 回退、全局并发去重、事务化暂存提交 |
| Modrinth 模组/插件检索、安装、启停、更新与回滚 | 已实现 · 已通过自动化测试 | 停服锁互斥、依赖深度与来源主机白名单校验 |
| C# .NET 8 WPF 桌面前端（PCL2 统一风格） | 已实现 · 已通过 Windows 自动化验收 | `--selftest` 与 `--acceptance`（含真实 Java Daemon）通过；物理高 DPI / 托盘双击待人工实机复核 |
| SakuraFrp / OpenFrp 联机集成与加密凭据库 | 部分实现 · 已通过本地模拟测试 | 凭据库加密、官方客户端部署与会话联动已实现；真实公网入站与真实玩家联机待实机验收 |
| Windows x64 安装包与便携包 | 已实现 · 产物未签名 | 内置自包含 WPF 与 Temurin Java 21；尚未配置可信 Authenticode 代码签名证书（会触发 SmartScreen 提示） |

## 构建与运行

### 环境要求
- **Java 后端**：Java 21（Gradle Wrapper 8.14.3）
- **Windows 桌面前端**：.NET 8 SDK（仅开发构建需要；自包含发布包与安装包内置运行时，最终用户无需安装 Java 或 .NET）

```powershell
# Windows 构建 Java 后端与运行单元测试
.\gradlew.bat clean build

# 发布 Windows 便携包（自包含 .NET 8 WPF + jlink 裁剪 Java 21 运行时）
.\scripts\package-windows.ps1 -SelfContained
```

```sh
# Linux 构建通用后端 JAR（Daemon / Supervisor / CLI）
./gradlew clean build
java -jar app/build/libs/MSL.jar --help
```

## CLI 常用命令

用 `--review-eula` 安装可先查看 EULA 并保留未接受状态。阅读 https://www.minecraft.net/eula 并确认接受后，使用 `accept-eula` 记录。

```sh
./msl.sh install MyWorld 1.21.1 25565 2048 auto --review-eula
./msl.sh list
./msl.sh accept-eula INSTANCE_UUID
./msl.sh start INSTANCE_UUID
./msl.sh status INSTANCE_UUID
./msl.sh console INSTANCE_UUID
./msl.sh stop INSTANCE_UUID
./msl.sh shutdown
```

- 支持 `install`（Vanilla）、`install-paper`、`install-fabric`、`install-forge`、`install-neoforge`。
- 默认数据目录：Windows 为 `%LOCALAPPDATA%\MSL-Data`（可通过 `%LOCALAPPDATA%\MSL\data-dir.txt` 或 `--data` 覆盖），Linux 为 `~/MSL-Data`。
- 默认仅绑定 `127.0.0.1`、开启正版验证、关闭 RCON 与 Query。

## 相关文档

[架构](docs/ARCHITECTURE.md) · [本地开发指南](docs/LOCAL-DEVELOPMENT.md) · [Windows 打包说明](packaging/windows/README.md) · [安全说明](docs/SECURITY.md) · [已知问题](docs/KNOWN-ISSUES.md) · [验收记录](docs/TEST-REPORT.md) · [路线图](docs/ROADMAP.md) · [更新日志](CHANGELOG.md)

## ITERATION-014 · 当前规则

MSL 仅采用 PCL2 风格设计体系。MSL 现代风已永久废弃。禁止重新引入双风格架构、现代风专属样式、现代风布局、现代风动画以及界面风格切换功能。所有新增界面、控件、动画与功能必须遵循当前 PCL2 风格规范。
