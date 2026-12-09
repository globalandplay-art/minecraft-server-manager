# 验收记录 · 2026-12-09 UTC

目标机为 Debian 13 x64，Temurin JDK 21。测试使用独立临时目录，目录名含中文及空格。真实游戏端口仅绑定 127.0.0.1。

| 验收 | 结果 |
| --- | --- |
| Gradle Wrapper `clean build` 和 Fat JAR | 通过。6 个 JUnit 测试全通过。两次干净构建生成一致的 SHA-256。JUnit 覆盖控制接口认证、Minecraft 状态包解析和损坏 VarInt、受限解包与路径逃逸。 |
| 自动下载并校验 JRE 与 Vanilla | 通过。官方 Mojang 1.21.1 JAR，独立 Temurin JRE 21。首次遇到合法许可证链接后修复并复验。 |
| Vanilla 实际运行 | 通过。Minecraft 协议版本响应、控制台命令、拒绝重复启动和占用端口、Daemon 被终止后重连、重启、安全停止、世界 `level.dat` 和保存日志。 |
| Fabric 实际运行 | 通过。官方 Installer 1.1.2 和 Fabric Loader 0.20.1。生成启动 JAR，先验证 EULA 拦截，在用户同意后启动，收到 Minecraft 1.21.1 状态响应并确认停服后世界存档。 |
| 多实例联测 | 通过。Vanilla 和 Fabric 同时在两个独立回环端口就绪，批量正常停止后两者为 STOPPED。首次联测与重新构建共用产物路径，clean 临时移除 JAR 导致 CLI 中断。改用独立 JAR 副本复测通过。 |
| Swing Linux | 通过。Xvfb 观察到 1280×800 窗口，第二次启动唤醒同一窗口。原生托盘和批量功能的桌面点击测试未执行。 |
| Paper | 通过。Paper 1.21.11 build 132 经 Fill v3 下载，大小与 SHA-256 符合官方元数据。Temurin 21 上完成首次补丁，在 127.0.0.1:25580 返回协议状态 774。控制台命令生效，正常停止后检查到 world/level.dat。运行日志有 Yggdrasil 公钥拉取失败，真实玩家登录未验证。 |
| 本地地址限制 | 默认回环启动验证通过。非私有地址的配置拒绝；真实 LAN 客户端连接未执行。 |
| systemd | 已提供用户服务模板。云机缺少可用的 systemd 用户实例，未装载或验证恢复。 |
| Windows 与 ARM64 | 尚未执行。GitHub Actions 已配置但仓库未关联远程，未产生 CI 运行记录。 |
| 玩家与公网联机 | 尚未执行。Minecraft 协议状态查询通过，真实 Minecraft 客户端登录仍待验证。云端日志出现 Yggdrasil 公钥拉取错误，公网服务商未接入。 |
| 压力与长期稳定性 | 文件缺失、堆内存不足、Supervisor 崩溃后的孤儿世界恢复、下载断网、整合包、备份和 24/72 小时测试未执行。 |

当前为私有开发构建，未发布到 GitHub 或附件下载站。

首轮开发构建 SHA-256 为 `cc07fda511399cbe95ac4b0e56d772fc712e51018550a7e4fb5fb44b7fff7ba7`。

## 第二轮 · 后台、安装、联机

- Linux `clean build` 通过，7 个 JUnit 测试通过。新恢复测试覆盖未完成启动标记、仍存活的原进程和 PID 被复用的情形。另用实际 Forge 中断后的残留僵尸记录验证了恢复命令。
- Xvfb 检查更新后的 Swing 窗口、第二次启动唤醒同一窗口。Windows 验收步骤和 GitHub Actions CLI/Daemon 烟测已写入，当前没有 Windows 执行结果。
- 以真实 Paper 停服目录测试复制导入。世界 `level.dat` 与源相同，原配置哈希保持一致。新实例采用新端口且 EULA 保持未接受。
- Forge 1.21.1-52.1.0 和 NeoForge 21.1.172 的官方安装器在独立 Linux 目录成功运行，均生成 `unix_args.txt` 和 `win_args.txt`。首轮 Forge 在就绪前出现进程异常中断，原因未确认。
- Forge 清理真实残留标记后成功重启。Forge 与 NeoForge 均返回协议版本 767，正常停止并检查到 `world/level.dat`。
- 使用官方 FRP v0.72.0 原生 Linux 二进制开展回环联测。首次 frpc 将回环连接发往云 HTTP 代理而收到 403。回环路径修正后，TLS 与令牌认证成功，转发端口返回 NeoForge 的 Minecraft 协议状态，停服后端口关闭。该联测没有公网入站或玩家登入结果。
- Windows 原生托盘、真实客户端正版登录、跨设备局域网、公网 FRPS、SakuraFrp 和 OpenFrp 尚未验收。后两项服务商集成仍未实现。

本轮 MSL.jar 的 SHA-256 为 `add47a0f833be2ca48ae0844a5076cd54cf3420ba740d2637ff01800e58ffc5b`。

## 联机查询与资源管理

- Linux Gradle `clean build` 通过，11 项 JUnit 测试通过。模拟 HTTP 传输覆盖 SakuraFrp Bearer GET、OpenFrp Authorization POST、有效响应、拒绝响应和缺少凭据。
- 打包 JAR 与本地 Daemon 在隔离目录完成隧道绑定、拒绝游戏端口不匹配、解绑及正常退出。使用测试数据，无真实服务商账户或公网连接。
- 使用真实 Modrinth API 搜索 Minecraft 1.21.1 / Fabric 的 Lithium，共返回 17 条，首条为 lithium。
- 本地 JAR 测试覆盖未确认导入拦截、导入、列表、禁用、启用、运行中拒绝修改、移入回收目录与保留配置。未进行实际插件加载。
- 服务商客户端部署和进程生命周期、持久凭据库、完整联机模式、资源在线安装与更新、整合包、性能监控和运维仍未完成。Windows、真实账户与真实玩家联机按 DEFERRED-VALIDATION.md 后移。

## 加密凭据库

Linux `clean build` 通过，12 项 JUnit 测试通过。新增测试使用测试凭据验证加密落盘、重建凭据库后解锁、错误口令拒绝、跨服务商复制拒绝、篡改拒绝及清除。未使用真实服务商账号。

## SakuraFrp 客户端部署

- Linux Gradle `clean build` 通过，13 项 JUnit 测试通过。新增测试覆盖 Linux/Windows x64 选择与未审核平台拒绝。
- Linux 通过打包 JAR 从官方 CDN 部署 frpc，固定 SHA-256 匹配，文件权限为 0700，`--version` 返回 `0.51.0-sakura-15.1`。主动破坏私有测试目录中的已部署文件后，再次运行部署命令，正确恢复。
- Windows x64 工件已从官方 CDN 实际下载并对照目录中的大小与 MD5，已固定其 SHA-256。Windows 实际部署运行、真实授权与公网连接仍待验收。

## SakuraFrp 会话联动

Linux `clean build` 通过，16 项 JUnit 测试通过。新增测试以隔离的进程替身验证等待 Minecraft 就绪、失去就绪后关闭进程、准备中取消后不启动，以及隧道 ID 或本地端口改变时拒绝。真实 SakuraFrp 授权、连接和公网可达性未执行。强制杀死 Supervisor 后的孤儿处理未实现。

## OpenFrp 部署与孤儿进程回收

- Linux `clean build` 通过，18 项 JUnit 测试通过。新增覆盖 OpenFrp 平台选择及越界压缩包拒绝，以及已确认的孤儿回收和拒绝向无关进程发送信号。
- 打包 JAR 从 OpenFrp 官方 CDN 部署 Linux x64 客户端，压缩包与可执行文件 SHA-256 校验通过，`--version` 返回 `OF_0.72.1_e260f95c_261204`。Windows x64 官方 ZIP 在 Linux 上用 MSL 的解包逻辑成功提取，文件摘要匹配。Windows 实机未执行。
- 打包 Daemon 在隔离目录自动关闭真实的本地测试进程并清除身份记录。测试不打开公网入口。
- OpenFrp 托管启动仍未接通。官方快速启动通过进程参数传入客户端 Token，文档未核实到能避免暴露令牌的等效启动方式。没有使用真实账号、授权或公网连接。

## OpenFrp 配置与 Modrinth 安装

- 修改前运行既有 Linux 自动化测试。官方 OpenFrp 客户端的 INI 和 TOML 通过打包 CLI 离线校验。带假凭据的损坏配置被拒绝，测试日志无该假凭据，临时配置目录已清理。实际隧道进程未启动。
- Modrinth 官方公开 API 查询命中 Paper 的 ViaVersion。最终安装链对照官方 SHA-512 校验了真实插件，并用已安装资源扫描识别出 plugin.yml。
- 在隔离的真实服务器上，Paper 加载 ViaVersion 5.12.3，Fabric 加载 Lithium 0.15.4，Forge 加载 spark 1.10.109。三组均返回就绪并正常停服，测试没有玩家登录。
- NeoForge 首次安装的 FerriteCore 7.0.3 需要 21.1.218，测试机为 21.1.172，导致启动失败。随后补充 JAR 描述符的加载器范围预检。
- NeoForge 复测：安装前拒绝 FerriteCore 7.0.3；改用 7.0.2 后加载成功，服务器进入就绪并正常停服存档。
- 最终 Linux 干净构建及 20 项 JUnit 测试通过。一次并行构建发生编译结果写入冲突，停止并行后干净构建通过。
