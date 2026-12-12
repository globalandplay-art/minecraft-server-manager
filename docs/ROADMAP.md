# 当前进展

| 阶段 | 状态 |
| --- | --- |
| 0 工程 | 多模块工程、Gradle Wrapper、依赖锁（含 OpenJFX 21）、文档与 CI 配置均已就绪，Windows x64 + JDK 21 构建通过。 |
| 1 守护与管理 | Linux 核心链与 Windows x64 中文/空格路径、Owner-only ACL、Daemon/LocalRpc/Shutdown 已通过；Windows 托盘与长时间稳定性待桌面实测。 |
| 2 安装 | Vanilla、Fabric、Paper（内置默认合规联系人且支持 Java 8/17/21）、动态 Forge / NeoForge 官方版本、可信目录导入、断点续传下载与多版本 Temurin 自动匹配均已实现。 |
| 3 UI | 已全面迁移至 JavaFX 21 游戏启动器风桌面端（Prism / PCL2 质感），含实例卡片主页、三合一新建/导入向导、五大页签工作台、全局异步任务抽屉、深浅主题与系统托盘联动。 |
| 4 联机 | UI 收口为局域网（私有 IPv4）、公网直连（公网 IPv4 / 全局单播 IPv6 / 双栈 `all`）与 SakuraFrp 三大方案，内置 Minecraft 协议连通性探测；OpenFrp 与自建 FRP 保留底层 CLI 兼容。真实公网与 SakuraFrp 账号连通待手工验收。 |
| 5–7 | 已实现异步任务队列、Modrinth 依赖连装/检查更新/快照回滚、`.mrpack` 整合包安全导入、停服世界备份与恢复前自动快照、可视化 `server.properties` 与玩家快捷操作、崩溃自动重启。 |
| 8 发布 | 通用 Fat JAR（约 15.3 MiB）已生成；Windows NSIS 安装包打包与 24/72 小时稳定性验收待执行。 |
