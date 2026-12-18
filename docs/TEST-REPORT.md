# 验收记录

2026-12-13 23:00（北京时间） · [MSL-DIST-002](MSL-DIST-002.md) 及 R1、R2、R3 均已完成。运行 49114734034 Attempt 2 的 build、sign、verify 全部成功，九阶段通过，Stable 与 Beta 均拒绝测试挑战。历史待审批记录已由本次结果更新。[MSL-DIST-003](MSL-DIST-003.md) 进入设计阶段，未发布。

## 2026-12-09 UTC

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

## Windows x64 基线、联机收口、异步引擎、JavaFX UI 与运维能力 · 2026-12-10

目标机为 Windows x64，Temurin JDK 21.0.13.10002-hotspot。

- Gradle `clean build --write-locks` 通过（生成 `app/build/libs/MSL.jar`，体积约 15.3 MiB，内置 OpenJFX 21.0.6 Windows/Linux 原生库与深浅主题 CSS）。
- 全部 JUnit 自动化测试通过（包含新增的 `LanTest`、`ModdedTest`、`ModpackTest`、`TaskManagerTest`、`BackupsAndConfigTest`），覆盖 IPv4/IPv6 地址分类与双栈格式化、Forge/NeoForge 版本映射与启动文件解析、`.mrpack` 校验与安全覆盖解压、异步任务状态与取消、世界备份与恢复前保护快照、`server.properties` 与运维策略保存。
- 使用含中文与空格的隔离目录（`MSL 测试目录`、`MSL 综合验收`）运行打包 `MSL.jar`：
  - 验证私有目录 Windows ACL 仅授权当前用户（`<HOST>\<USER>:(OI)(CI)(F)`）；
  - 验证 Daemon 自动拉起、LocalRpc 鉴权调用（`list`、`lan-addresses`、`network-addresses`、`tasks`、`runtimes`）及 `shutdown` 正常退出；
  - 验证 `network-addresses` 识别本机局域网私有 IPv4（`192.168.x.x`）与双栈候选项；
  - 验证无需手动设置 `MSL_PAPER_CONTACT` 即可拉取 Paper 官方版本列表，以及动态拉取 Forge 与 NeoForge 官方版本列表。
- JavaFX 桌面窗口交互点击、Windows 原生托盘唤起、真实 SakuraFrp 账号、跨设备局域网、公网 IPv4/IPv6 直连与正版客户端进服待在桌面会话中手工实测。

## Windows 原生 C# (.NET 8 WPF) 前端与统一设计语言验收 · 2026-12-10

- 后端恢复精简纯净 JAR（`.\gradlew.bat clean build --write-locks --offline --no-daemon` 通过），Windows 启动入口（`msl.bat`、`Desktop.open`、`packaging/windows/MSL.nsi`）接入 `windows-ui/publish/MSL.Desktop.exe`（.NET 8.0.428 发布）。
- 通过 `msl.bat --data ... desktop --selftest ...` 实机验收：
  1. 正常入口启动 WPF 并拉起本地 Java Daemon，读取隔离测试实例 A/B。
  2. 从列表直接打开实例 B，工作台选择框、实例 ID、控制台日志和命令目标均立即指向 B（`PASS`）。
  3. 连续切换「控制台 → 联机 → 世界与备份」，最终停留在 `backups`，顶部与左侧导航保持稳定，右侧内容从上向下入场。
  4. 联机探测：无监听端口拒绝后，连接本地 Minecraft 状态协议桩返回「本机探测成功 · 127.0.0.1:7297」；更换探测目标立即回到灰色「待探测」，延迟返回的旧请求未覆盖新状态（`PASS`）。
  5. 全部 8 种「浅色/深色 × 青空蓝/翡翠绿/暮光紫/琥珀橙」对比度核验全部 ≥ 4.5:1（全量最低 `4.69:1`，位于深色+暮光紫「选中后悬停 文字/底」；浅色最低 `5.02:1`，位于翡翠绿/琥珀橙「主按钮 白字/默认底」）。
  6. 在 1260×800（100% 缩放）与 840×560 DIPs（150% 缩放等效视口）下检查「实例工作台」「联机」「个性化」截图，无遮挡或文字截断。
- 仅源码/构建检查未做外部真机实测：真实公网 IPv4/IPv6 与 SakuraFrp 外网玩家入站、系统托盘物理鼠标双击与 Windows 150% 系统级 DPI 真实显示切换。

## WPF 桌面端安全退出与跨实例交互逻辑验收 · 2026-12-10

- **构建**：`dotnet publish windows-ui/Msl.Desktop.csproj -c Release --no-self-contained -o windows-ui/publish`（.NET 8 SDK 8.0.428）零警告、零错误构建通过。
- **真实 WPF + 真实 Java Daemon（`MSL.Desktop.exe --acceptance` + 隔离 A/B 目录）**（7/7 通过）：
  - `Real-01`：正常读取隔离目录中的 `实例A` 与 `实例B`。
  - `Real-02`/`Real-03`/`Real-04`/`Real-05`/`Real-06`：验证标题栏 `×`（ToolTip「安全退出 MSL」）、`Alt+F4`（`Window.Close` 经 `Closing` 拦截）、设置页「安全停止所有服务器并退出 MSL」按钮、以及隐藏窗口后托盘退出回调（`RestoreFromTray` 先恢复可见性与任务栏再弹窗）；确认仅弹出 1 个「安全退出 MSL？」确认框、默认聚焦「取消」、连点保持单弹窗、`Esc`/取消均保留当前页面状态。
  - `Real-07`：验证控制台命令草稿按实例 ID 隔离、切换到 B 时清空 B 的玩家名/公告输入且控制台/ID 指向 B，切回 A 恢复 A 草稿。
- **真实 WPF 控件 + 可控模拟 `IRpcClient`（同进程 STA 驱动，7/7 通过）**：
  - `Mock-01`/`Mock-02`：验证等待 `shutdown` 时禁用重复提交（`shutdown` 仅调用 1 次）、后台停服失败与 `TimeoutException` 均阻止退出并展示错误与重试入口、重试成功后 `_allowClose=true` 不再二次弹窗；切换数据目录在停服失败时留在当前会话并明确提示新默认目录已保存。
  - `Mock-03`：验证配置页从 A 切 B 时立即禁用「保存全部配置」、A 延迟旧响应被忽略、B 读取失败展示「重新读取」重试、`A→B→A` 竞态屏蔽以及未保存表单切换确认框。
  - `Mock-04`：验证备份页切换清空列表与禁用恢复/删除、删除确认框展示实例名与备份名、弹窗期间切换实例后取消本次提交（未发送 `backup-delete`）。
  - `Mock-05`/`Mock-06`：验证模组市场切换项目、新建向导切换核心均立即清空版本列表并禁用安装；屏蔽旧项目/旧核心延迟返回且输入筛选词不回显旧版本。
  - `Mock-07`：验证首次空实例 `[]` 渲染新建提示、断连错误卡片与「重试」恢复、轮询时实例未变保留下拉框展开状态、当前实例消失时解绑禁操作，以及后台任务取消提示「正在取消…」并在失败后恢复按钮与状态提示。
- **Windows 启动入口与外观回归（`msl.bat --data ... desktop --selftest`）**：确认 `msl.bat` 拉起 WPF 与 Java Daemon、A→B 打开、`console -> network -> backups` 连切、回环探测与防串台以及 8 组配色对比度（全量 ≥ `4.69:1`）全部通过。
- **未做真实物理输入/外网验证项**：真实操作系统原生右键托盘菜单物理点击、真实运行中的 Minecraft 服务端在安全退出时触发停服超时的长耗时等待、真实鼠标/键盘直接操作下系统级 `Win+Shift` 多缩放切换的肉眼复核。

## PCL2 逐模块退场/入场与侧栏宽度缓动改造 · 2026-12-10

- **构建**：`dotnet publish windows-ui/Msl.Desktop.csproj -c Release --no-self-contained -o ...` 零警告、零错误通过（注：因本地用户尚有 `MSL.Desktop.exe` 在运行，已先发布至独立验证目录完成全部实机与模拟验收；退出运行中的程序后可同步覆盖 `windows-ui/publish/`）。
- **验证结果（`--acceptance`：15/15 通过；`--selftest`：全项通过）**：
  - 新增 `Mock-08` 覆盖三大典型场景：
    1. 设置页两分组（个性化 → Java 与数据目录）确认模块顺序与动效结束后 `Opacity = 1`、`TranslateTransform.Y = 0` 且释放全部时钟；
    2. 15 个实例视口裁剪（`CollectVisibleRows` 仅入队视口内 `9/16` 个模块，视口外卡片不排队）及侧栏 `0 <-> 188 DIP` 平滑展开/收起（`Settings -> Wizard` 保持 `188 DIP` 不重收缩，`-> Instances` 收至 `Collapsed`）；
    3. 控制台持续流式输出日志时连点「设置 → 新建与导入 → 实例」，旧页退场期间立即 `IsHitTestVisible = false` 防误触、最后点击目标生效、退场中断后正常恢复点击状态。
  - 真实系统 125% / 150% DPI 物理显示器肉眼观感与关闭 Windows 系统动画开关后的手工点击仍待在桌面会话中直接复核。

## 全面安全加固、超时/并发修复、WPF CI 与发布打包验收 · 2026-12-12

- **Java 21 后端全量清理构建与单元测试（`.\gradlew.bat clean build --offline --no-daemon`）**：
  - 总计 **64** 项测试：**63 通过**、**0 失败**、**0 错误**、**1 跳过**（`TunnelProcessTest` 为 POSIX 专用测试，在 Windows 跳过）。
  - 较基线（58 项）新增 **6** 项 P0/P1 回归测试：覆盖被篡改元数据与非世界目录覆盖拦截、目录穿越/绝对路径/UNC/Windows 保留设备名/大小写冲突/ZIP 炸弹拦截、真实 Windows NTFS 目录联接点拦截与安全删除、任务取消回滚清理、Forge/NeoForge 20 分钟统一 RPC 超时及异步任务去重清理。
- **纯净度与中文/空格路径冒烟**：
  - 验证 `app/build/libs/MSL.jar`（5.09 MiB）不含任何旧版 `javafx/` 或 `msl/app/ui/` 类。
  - 验证中文与空格隔离数据目录下 `MSL.jar --help`、`list`、`shutdown` 正常执行。
- **C# .NET 8 WPF 自包含 Release 构建与自动化验收（.NET 8 SDK 8.0.428）**：
  - `dotnet publish windows-ui/Msl.Desktop.csproj -c Release -r win-x64 --self-contained true` 零警告、零错误构建通过。
  - `MSL.Desktop.exe --selftest` 通过（退出码 0）。
  - `MSL.Desktop.exe --acceptance`（含真实 Java Daemon + 隔离实例 A/B + 20 项 Mock 交互验收）：**27/27 全部通过**（0 失败）。
- **Windows x64 便携包构建（`scripts/package-windows.ps1 -SelfContained -SkipJavaBuild -Offline`）**：
  - 成功生成 `dist/MSL-Windows-x64.zip`（101.45 MB，内置自包含 WPF + `jlink` 裁剪 Java 21 运行时 + `MSL.jar`，未签名）。
  - 本机未安装 `makensis`，NSIS 安装包 `MSL-Windows-x64-Setup.exe` 需在 Linux CI（`release.yml`）中生成。
- **未执行项（受环境限制，未标记通过）**：
  - 真实公网 SakuraFrp/OpenFrp 穿透与正版客户端玩家进服、24/72 小时稳定性、GitHub Actions 远端 Runner 实际执行、NSIS 实机安装/升级/卸载交互以及物理高 DPI/托盘右键手工复核。

## Hardened 版本专项缺陷修复验收 · 2026-12-12

- **Java JUnit 全量回归（`.\gradlew.bat :core:test :app:test :app:fatJar --rerun-tasks --offline --no-daemon`）**：
  - `:core:test`：**28 通过**，0 失败，0 错误，0 跳过（含新增 `LanTest#excludesDocumentationBenchmarkingAndSpecialPurposeRanges`）。
  - `:app:test`：**41 通过**，0 失败，0 错误，**2 跳过**（`TunnelProcessTest` 仅 Linux；`BackupsAndConfigTest#p0_rejectsSymlinkOrJunctionTargetAndPreservesOutsideFiles` 因沙箱禁止 `mklink /J` 与符号链接创建由 `Assumptions` 跳过）。
- **独立测试工具（`Probe` 3 轮并发重复测试）**：
  - 基线运行：TOTAL=24 PASS=17 FAIL=7；BackupProbe：TOTAL=14 PASS=10 FAIL=4。
  - 修复后 `Probe` 3 轮：**23/24 通过**；仅 `close waits for rollback` 因测试夹具将 `m.close()` 与 `release.countDown()` 顺序写在同一主线程而触发 10s 等待超时（已在 `TaskManagerTest#hardened_gracefulShutdownWaitsForRollbackCleansQueuedAndHandlesTimeout` 使用独立线程验证阻塞等待回滚完成并处理超时）。
- **WPF 桌面端验收与故障注入**：
  - `MSL.Desktop.exe --selftest`：**14/14 通过**，退出码 `0`。
  - `MSL_SELFTEST_INJECT_FAIL=1` 故障注入：`14 PASSED / 1 FAILED`，确认返回非零退出码 **`1`**。
  - `MSL.Desktop.exe --acceptance`：**27/27 全部通过**（`Real-01..07` + `Mock-01..20`），退出码 `0`。
- **发布构建产物校验（`dist/SHA256SUMS.txt`）**：
  - `app/build/libs/MSL.jar`：`ceeb48e11d54b4b668ad409b2900017447008e0407854bdbdbc43e70bc965ad2`
  - `dist/MSL-Windows-x64/MSL.Desktop.exe`：`f02efeecae209d6da2b15a397179c6d4afe7d5025128afb41a022d1c0a467455`
  - `dist/MSL-Windows-x64.zip`：`64157f2c6920f563b2f5ef81c8fb5293e5ed545a209815774ed06d35b6ddac22`（101.46 MB，未签名）

### 2026-12-12 世界管理修复复测
- Windows x64 WPF Release 编译 0 警告 0 错误。dist/MSL-WorldFix 使用原发行版 Java 后端与运行时，自检 14/14。
- 独立测试目录、真实 Java RPC 和 WPF 控件，960×640 创建第二份测试备份后未点击刷新已显示两条，历史时间与本地时间一致。保留份数 100 回读成功，切换另一实例为空列表。
- 完整验收仅确认 Real-01 至 Real-07 通过。自动审批因外部遥测请求的内容不明中止验收及隔离 Gradle 构建。未执行实际恢复、删除及长时间定时任务。

## 2026-12-13_04-27 · LOGIC-009 / 010

- Windows Java 21 Gradle Wrapper clean build :app:fatJar --offline --no-daemon 成功。JUnit 共 74 项，72 通过，2 跳过。上次备份保护并发用例超时，本轮通过，未改变备份代码，不能据此断定竞态已消除。
- .NET 8 win-x64 Release 单文件发布成功。隔离目录 check010-042835 的 --selftest 14/14 和 --acceptance 30/30 均退出 0。新增目录互斥和失败保护、两版本命令索引测试。配置重试先检查重新加载且未编辑时禁用保存，再实际编辑并检查启用。修复浅色选中悬停对比度和草稿状态文案。
- 官方目录实测 932 项，正式 104，预览 758。WPF 侧栏点击实测 28 DIP 热区、16 DIP 图标、右间距 6 DIP，旋转期间禁用，响应后回正。导入整合包页面未跳转，未变化的正式版首行对象保留。亮暗主题图标均可见。
- 独立 WPF 事件检查覆盖列表与日志高度、前缀、方向选择、双向 Tab 逻辑、鼠标行选择、草稿、跨实例、离线、参数中间替换、中文自定义命令、关闭动画及组合输入保护。使用合成事件及测试玩家，未实际操作中文输入法，未逐项验收多显示器 DPI、全部第三方核心与真人在线样本。
- 真实服务端仅使用已接受 EULA 的 Vanilla 26.3 实例的隔离副本，独立新世界，回环地址，禁用 RCON。初次启动环境中断后留下隔离目录 logic010-live 的过期状态，未接管不明进程。后续独立副本成功执行 list 和 time query gametime。最终 logic010-live3 经 WPF 键盘事件、LocalRpcClient、Java 命令 RPC 实测补全并发送，日志返回 660 tick，随后正常停服和关闭守护进程。无外部玩家连接测试。
- 版本管理器已校验归档 EXE、JAR 和 ZIP 的 SHA-256。详见同目录 2026-12-13_04-27.md。

## 2026-12-13_04-34 菜单说明清理

- 隔离工程 MenuClean 使用 Gradle Wrapper clean build :app:fatJar --offline --no-daemon 构建通过，74 项中 72 通过、2 跳过。WPF .NET 8 win-x64 自包含发布通过。
- --selftest 14/14、--acceptance 30/30，均退出 0。已核看 08-wizard-mrpack-light.png，标题下无副标题或空行。未逐页人工检查全部菜单。
- Git 二进制格式增量补丁正反向检查通过。经用户批准应用到本机，10 个源文件与测试目录逐一比对通过。最新版指针、EXE、JAR 和 ZIP SHA-256 已验证。

## MSL 2026-12-13_04-51 回归记录

- 隔离工程 D:\MSL\reviewtemp\BugFix0434。Java clean build 和 fatJar 成功，74 项中 72 通过，2 跳过。WPF Release win-x64 自包含发布成功。
- D:\MSL\reviewtemp\BugFix0434\audit-045131 下 --selftest 14/14。--acceptance 的 trace.log 记录 Real-01 至 Real-07 通过。完整运行及单独模拟套件均因自动审批阻止未知载荷的 Visual Studio 遥测请求而中断，未生成完整验收结果。
- 独立 WPF 探针使用可控 RPC 和合成按键，验证并发共用请求、旧状态保护、超时提示、取消回执、卡片复用、异常目录保留、20 次切换、Tab 循环及参数推进、两类 execute 分支、草稿保留和实例隔离。真实目录专项在本轮首构建返回 932 项，刷新后保留整合包页面，深浅色图标正常。
- 未完成核心查询乱序专项、真实多人服务器指令和长时间负载测试。指令树仍以本地版本数据为基础。
- 正反向补丁检查和正式工程 7 文件内容比对通过。归档指针、EXE、JAR 和 ZIP SHA-256 校验通过。

## 2026-12-13_12-23 动画专项结果

- 参考用户视频 2240×806、30 FPS。14.2 秒可见旧版重叠，10.97 秒可见 PCL2 多行淡出。GitHub 未取得可匹配版本的源码，参数采用需求和本地调校结果。对照视频左为实际 WPF 窗口离屏渲染、模拟目录和合成操作，右为用户视频 10.72–12.42、16.03–17.55 秒裁切和停帧。输出 30 FPS，左右未逐帧同步，不能据此测量屏幕刷新率。
- 独立于录制，在 96 DPI 下用 CompositionTarget.Rendering 的 RenderingTime 观测。两次使用同一交互序列，104 正式版、828 预览版，十行双向扫过、重新进入、两轮进退及三轮快速反转。旧版 617 个间隔，均值 15.80 ms，P95 25.00，P99 33.33，超过 33.3 ms 有 7 个。新版 489 个间隔，均值 15.86 ms，P95 20.03，P99 33.33，超过 33.3 ms 有 6 个。重叠采样从 46 降到 0。样本数不同，单轮数据无法证明整体帧率提升。统计窗口不包含随后展开和滚动操作。
- 首批预览行从 828 降为 24，最终 828 行均加载。按压/释放为 0.98/1，悬停结束 0.085。切换深色、滚动、关闭动画返回均执行，最终列表可见且能交互。未做物理鼠标全路径、长期内存、跨屏 DPI、指定刷新率、所有页面卸载和 60 FPS 实机对照。未证明完全复现 PCL2。
- Java 21 离线 clean build 和 fatJar 成功，72 通过、2 跳过。WPF 自包含发布成功。--selftest 14/14。--acceptance 日志 Real-01 至 Real-07 通过，自动审批拦截 Visual Studio 遥测，完整套件未完成。证据目录 D:\MSL\reviewtemp\Anim009\run-122412，性能日志 D:\MSL\reviewtemp\Anim009\old.log 和 verified.log。
- 正反向检查、正式工程 4 文件内容、最新版指针和 EXE/JAR/ZIP 哈希通过。

## ITERATION-014 · 2026-12-13_13-19

- 正式工程 D:\MSL\minecraft-server-manager-msl-release，补丁 D:\MSL\patches\2026-12-13_13-19.patch，33 个文件通过补丁正向、反向和源文件比对。已包含先前未打包的紧凑列表源码。
- 隔离 clean build、fatJar 和 WPF Release 自包含发布成功。Java 77 项中 75 通过、2 跳过。新增测试覆盖 UUID 不匹配、名单移除、活动标记保护、无效格式和路径越界。正式工程 package-windows.ps1 再构建成功。
- 首次验收 29/31。更新旧菜单数量断言为六项名称和顺序，图标断言校验原始 128 像素和裁边后的有效尺寸。复测 selftest 14/14，acceptance 31/31，退出码均为 0。日志 D:\MSL\reviewtemp\Iter014\run-131640。
- WPF 控件专项验证五组配置、恢复原值取消脏状态、内存联动、撤销、白名单跳转和搜索、公告预填。截图使用可控 RPC 示例数据。实际 Java Daemon 隔离测试读取世界和白名单，拒绝越界路径。
- 界面复用已有页面进退、列表悬停与按压。重启次数使用条件显示，未实现独立收起动画。未逐项完成全部 45 个场景。未启用真实玩家服务器，未验证在线踢出、权限及封禁的真实执行结果，未做跨屏 DPI、长期负载、全部下载/安装/备份/穿透回归和断电恢复。未重新实现旧任务系统，不能推断所有历史要求均完成。
- 正式归档 D:\MSL\minecraft-server-manager-msl-release\dist\versions\2026-12-13_13-19\MSL.Desktop.exe。最新版指针、EXE、JAR、java.exe 与 ZIP SHA-256 对照通过。未迁移或修改正式服务器数据。回退时正常退出后启动 D:\MSL\minecraft-server-manager-msl-release\dist\versions\2026-12-13_12-23\MSL.Desktop.exe。未推送 GitHub 或发布 Release。

## 2026-12-13_13-32 MSL-UI-ICON-004

windows-ui/MainWindow.xaml 和 windows-ui/Themes/SharedStyles.xaml 新增三个共用前景色的导航矢量图标，按钮 100×27 DIP，图标框 16×16 DIP，间距 6 DIP。保留导航与动画逻辑。

WPF Release win-x64 发布成功，沿用 13-19 后端。自测 14/14。验收 30/31（Real-03 焦点）、30/31（Mock-08 disExit）、31/31。未修改测试或动画，前两次失败原因未确认。四主题深浅组合快速切换通过，实机多 DPI 未验。补丁正反检查及归档哈希通过。

## 2026-12-13_20-29 · MSL-DIST-002-R2

- 提交 3a1aeff619e891f2ea67eac6b5949b52adf796c8。补丁正反检查、actionlint 1.7.9、Java 21 clean build（84 个测试用例）、原生 OpenSSL 3.5.6 与 .NET 8 安全测试 11/11、正式根信任验证、WPF win-x64 发布、自测 14/14、验收 31/31 通过。首次本机 MSYS OpenSSL 启动失败，改用原生版后全套通过。
- trust.json SHA256 CE03DC5695F3C9151766C8DC35EBA5980D2B7E218A52B71F2EA459446FABFF34，原始字节未变。增量补丁 SHA256 27C3F93D767F723F756D670ACD8DB1F3175FCE0EBA45DE8CC3DB3E744C3F50AA。
- GitHub CI 49109708122 Windows / Linux 成功。Dry Run 49109986281 已触发，审批及正式密钥挑战尚未验收。未执行发布。

## MSL-DIST-002-R3 · 2026-12-13_21-15
提交 3dda04e144c265993d9daa46b728131ab4903a90。补丁 SHA256 86669368BBA70CE742D04F91D4BDF5BDFD1EA2ED6FD812BC32EBB81B53943162。actionlint、补丁正反检查通过。trust.json 哈希未变。
隔离分支 49114225453 双平台通过。写回前 Ubuntu 临时密钥 12 场景通过。正式分支 49114270998 Windows 通过，Linux 首次 TunnelProcessTest.java:35 失败，原提交原测试重跑成功，签名场景 12/12。未修改业务代码。
Dry Run 49114734034 build 成功，sign 待审批，verify 未执行。旧运行 49109986281 只有退出码，根因尚未确定。未访问本机正式私钥，未正式发布。

## Windows 分发归档 · 2026-12-14_23-25

MSL-DIST-003、R1、R2 的 Windows x64 自动化及人工验收全部完成。版本 2026-12-14_23-25，源码 ade62fbb1572f83297abca90251aaea3a2b2ba71。Linux 暂缓，隧道进程偶发失败与 CI 稳定性待处理，保留原测试和失败记录。 详见 [验收记录](MSL-DIST-003.md)。


## 分发进度 · 2026-12-15

MSL-DIST-004-001 已完成（2026-12-15）。Windows Dev 五阶段模拟分发通过，Actions 49330759265，源码 d9897605027e3b4d777ba7c78068d57e12970f5b。制品与报告归档在 dist/simulations/2026-12-15_00-11-dev-6，ZIP 和 9 项摘要、测试根及更新签名复核通过。仅用于测试，未正式发布。004-002 隔离开发中，Linux 暂缓。

MSL-DIST-004-002 已完成 Dev 版本台账和六阶段模拟验收，Actions 49334605538，构建 101，源码 6472f57e52c9e6e43e3ed28f65714e8be4aaaca1。制品、台账与报告见 dist/simulations/2026-12-15_00-25-dev-101。004-003-A 进入隔离验证，生产发布未启用，Linux 暂缓。


### 2026-12-15_01-17 · MSL-DIST-004-003-A 台账原型完成

Actions 49341848744（d8efa9519b20476b0d44dd43fb0c3a8c8cc0078c）模拟核验通过。已授权写回，补丁正反向检查通过。归档 dist/simulations/2026-12-15_01-17-MSL-DIST-004-003-A。生产台账未完成，003-B 权限隔离和独立灾备待验。Linux 暂缓。
