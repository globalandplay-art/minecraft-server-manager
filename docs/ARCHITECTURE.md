# 架构

MSL 采用前后端分离的本地进程架构：

1. **Java 21 后端（`core` + `app`，打包为单一 `MSL.jar`）**
   - `core` 模块：实例数据存储（`Data`，私有目录 POSIX 0700 / Windows ACL、原子写入、防符号链接/NTFS 联接点删除）、多线程分段下载与并发去重引擎（`Downloads`）、服务端提供者（`Vanilla` / `Paper` / `Fabric` / `Modded`）、Java 运行时管理（`JavaRuntime`）、`.mrpack` 整合包事务导入（`Modpack`）、Modrinth 客户端（`Modrinth`）、加密凭据库（`CredentialVault`）及 Minecraft 状态探测（`MinecraftStatus`）。
   - `app` 模块：本地守护进程（`Daemon`）、按实例隔离的进程监控器（`Supervisor`）、带随机令牌与进程身份校验的回环 RPC（`LocalRpc`）、异步任务管理器（`TaskManager`，支持任务去重与取消）、事务性世界备份与恢复引擎（`Backups`，含保护快照、恢复事务日志、严格白名单范围校验与崩溃回滚）、资源管理（`Resources`）及 CLI 入口（`Main`）。
2. **Windows 原生桌面前端（`windows-ui`，C# .NET 8 WPF）**
   - 零第三方 NuGet 依赖，通过 `LocalRpcClient` 经回环 TCP 与本地 Java `Daemon` 通信（支持统一命令超时管理与自动拉起守护进程）。
   - 内置 PCL2 统一布局与动效及浅色/深色 × 4 组主题配色，提供 `--selftest` 与 `--acceptance` 自动化验收入口。

## 关键安全与可靠性设计

- **进程与状态隔离**：每个服务器实例拥有独立 UUID 目录与 `supervisor.lock` 文件锁；备份、恢复、版本切换、资源安装及启动之间通过 `supervisor.lock` 与 `active.json` 互斥，防止并发损坏世界存档。
- **事务性备份恢复**：恢复前先完成不可信元数据、ZIP 条目、路径穿越、Windows 保留设备名、大小写冲突、压缩比及符号链接/目录联接点的全量校验，再生成恢复前保护快照并写入 `restore-journal.json`；任何交换失败或崩溃均可通过事务日志自动回滚。
- **安装与下载完整性**：所有官方下载受域名白名单、大小上限和 SHA-1/SHA-256/SHA-512 校验约束；长耗时安装统一采用 20 分钟 RPC 超时与异步任务去重。

## ITERATION-014 · 当前规则

MSL 仅采用 PCL2 风格设计体系。MSL 现代风已永久废弃。禁止重新引入双风格架构、现代风专属样式、现代风布局、现代风动画以及界面风格切换功能。所有新增界面、控件、动画与功能必须遵循当前 PCL2 风格规范。

工作台的 config 和 players 使用同一个 WorkspacePage 导航。控制台以 /say 编辑公告。players-get 按实例读取名单，player-change 在运行时交给 Supervisor，停服移除需获取 supervisor.lock 并匹配名称、UUID 和文件格式。世界目录由 world-check 解析，保存时再次校验。状态采样可能只有部分玩家。
