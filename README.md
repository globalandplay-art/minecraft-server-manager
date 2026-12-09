# MSL · Minecraft Server Launcher

独立 Java 项目。当前开发版可在 Linux 上从官方源安装并管理 Vanilla 和 Fabric 测试服。Paper 适配器需要项目联系人配置。详见 [验收记录](docs/TEST-REPORT.md)。

## 构建与运行
从 GitHub 迁移到自己的电脑可参照[本地开发指南](docs/LOCAL-DEVELOPMENT.md)。

需要 Java 21。服务端 JVM 独立选择，使用 `auto` 时按 Minecraft 元数据下载 Temurin。

```sh
./gradlew clean build
java -jar app/build/libs/MSL.jar
java -jar app/build/libs/MSL.jar --help
```

Windows 构建使用 `.\gradlew.bat clean build`。同一个 JAR 提供 Swing、Daemon、Supervisor 和 CLI。Windows CI 配置已编写，实机兼容性见验收记录。

## CLI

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

`console` 中输入 `/exit` 可结束控制台会话。使用 `install-fabric` 或 `install-paper` 选择对应核心。Fabric 可用 `1.21.1@0.20.1` 指定加载器版本。Paper 可用 `1.21.11@132` 指定构建号，需要在启动 Daemon 前设置 `MSL_PAPER_CONTACT`，其值会作为 User-Agent 的联系人发送给 PaperMC。

默认数据放在个人目录下的 `MSL-Data`。用 `--data "其他目录"` 时，请选择专用私有目录。Linux 上可运行 `daemon` 保持前台，也可使用 [用户 systemd 服务模板](contrib/msl.service)。模板尚未在此云机装载。

服务器默认仅绑定 `127.0.0.1`。显式使用 `lan-addresses` 和 `bind-game UUID PRIVATE_IPV4` 可设置局域网地址，修改后需要启动实例。默认开启正版验证，RCON 与查询管理入口关闭。

[架构](docs/ARCHITECTURE.md) · [开发记录](docs/DEVELOPMENT-LOG.md) · [已知问题](docs/KNOWN-ISSUES.md) · [路线图](docs/ROADMAP.md)

恢复、导入与自建联机命令另见 [实例管理](docs/INSTANCE-MANAGEMENT.md) 和 [联机文档](docs/NETWORK.md)。Forge 与 NeoForge 当前各提供一个固定构建进行实际安装和平台参数文件验证。

桌面“联机与账户”可查询 SakuraFrp 和 OpenFrp 的现有隧道并保存本地绑定。授权状态和公网可达性独立显示。已延期的外部验收见 [后期统一验收](docs/DEFERRED-VALIDATION.md)。

```sh
./msl.sh resources-search lithium 1.21.1 fabric
./msl.sh resources-list INSTANCE_UUID mods
./msl.sh resources-import INSTANCE_UUID mods /path/to/trusted.jar --trusted-jar
./msl.sh resources-disable INSTANCE_UUID mods trusted.jar
```

本地 JAR 操作要求停服。移除时将 JAR 移入实例回收目录，保留原配置。导入人需自行确认来源和兼容性。
