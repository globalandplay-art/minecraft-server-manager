# 当前进展

## 2026-12-13 · 分发与签名

[MSL-DIST-002 最终验收](MSL-DIST-002.md)已完成。R1 双平台基线、R2 签名隔离、R3 云端九阶段诊断全部完成。[MSL-DIST-003](MSL-DIST-003.md) 及 R1、R2 已完成 Windows x64 验收及归档。Linux 暂缓。[MSL-DIST-004](MSL-DIST-004.md) 进入设计，尚未发布。

### 独立待办

- [ ] Windows 中文路径跨代码页兼容性。按 936、1252、UTF-8 重测安装和管理全链路。
- [ ] Linux 隧道进程偶发测试失败。复现 TunnelProcessTest.java:35 并验证稳定性。
- [ ] GitHub Actions 已弃用依赖升级。处理 Node 20 警告，重新核查并固定完整 SHA。
- [ ] 根私钥加密离线备份确认。由持有人离线确认可恢复性，不上传密钥、密码或备份。
- [ ] 正式 Release 发布工作流端到端验收。另行授权后验证发布、下载、哈希与更新链路。

| 阶段 | 状态 |
| --- | --- |
| 0 工程 | 多模块工程、Gradle Wrapper、依赖锁（含 OpenJFX 21）、文档与 CI 配置均已就绪，Windows x64 + JDK 21 构建通过。 |
| 1 守护与管理 | Linux 核心链与 Windows x64 中文/空格路径、Owner-only ACL、Daemon/LocalRpc/Shutdown 已通过；Windows 托盘与长时间稳定性待桌面实测。 |
| 2 安装 | Vanilla、Fabric、Paper（内置默认合规联系人且支持 Java 8/17/21）、动态 Forge / NeoForge 官方版本、可信目录导入、断点续传下载与多版本 Temurin 自动匹配均已实现。 |
| 3 UI | 已全面迁移至 JavaFX 21 游戏启动器风桌面端（Prism / PCL2 质感），含实例卡片主页、三合一新建/导入向导、五大页签工作台、全局异步任务抽屉、深浅主题与系统托盘联动。 |
| 4 联机 | UI 收口为局域网（私有 IPv4）、公网直连（公网 IPv4 / 全局单播 IPv6 / 双栈 `all`）与 SakuraFrp 三大方案，内置 Minecraft 协议连通性探测；OpenFrp 与自建 FRP 保留底层 CLI 兼容。真实公网与 SakuraFrp 账号连通待手工验收。 |
| 5–7 | 已实现异步任务队列、Modrinth 依赖连装/检查更新/快照回滚、`.mrpack` 整合包安全导入、停服世界备份与恢复前自动快照、可视化 `server.properties` 与玩家快捷操作、崩溃自动重启。 |
| 8 发布 | 通用 Fat JAR（约 15.3 MiB）已生成；Windows NSIS 安装包打包与 24/72 小时稳定性验收待执行。 |

## 分发进度 · 2026-12-15

MSL-DIST-004-001 已完成（2026-12-15）。Windows Dev 五阶段模拟分发通过，Actions 49330759265，源码 d9897605027e3b4d777ba7c78068d57e12970f5b。制品与报告归档在 dist/simulations/2026-12-15_00-11-dev-6，ZIP 和 9 项摘要、测试根及更新签名复核通过。仅用于测试，未正式发布。004-002 隔离开发中，Linux 暂缓。

MSL-DIST-004-002 已完成 Dev 版本台账和六阶段模拟验收，Actions 49334605538，构建 101，源码 6472f57e52c9e6e43e3ed28f65714e8be4aaaca1。制品、台账与报告见 dist/simulations/2026-12-15_00-25-dev-101。004-003-A 进入隔离验证，生产发布未启用，Linux 暂缓。


### 2026-12-15_01-17 · MSL-DIST-004-003-A 台账原型完成

Actions 49341848744（d8efa9519b20476b0d44dd43fb0c3a8c8cc0078c）模拟核验通过。已授权写回，补丁正反向检查通过。归档 dist/simulations/2026-12-15_01-17-MSL-DIST-004-003-A。生产台账未完成，003-B 权限隔离和独立灾备待验。Linux 暂缓。
