# 服务端适配器

| 核心 | 数据来源与实现 | 状态 |
| --- | --- | --- |
| Vanilla | Mojang 官方版本清单和版本 JSON，获取 Java 要求、大小和 SHA-1 | Linux 真服安装、状态查询、控制台、保存和停止已验证 |
| Fabric | Fabric Meta 的游戏/加载器版本，校验来自 Fabric Maven 的固定安装器，暂存安装 `fabric-server-launch.jar` | 安装及 EULA 拦截已验证，Linux 真实启动、状态查询和停服存档已验证 |
| Paper | Fill v3 对项目、版本、构建、渠道、`server:default`、大小和 SHA-256 做解析 | Paper 1.21.11 build 132 已通过 Linux 真服下载、校验、启动、控制台和停服存档；API 请求需真实 User-Agent 联系信息 |
| Forge | 固定 1.21.1-52.1.0，校验官方安装器并执行 `--installServer`，启动使用平台参数文件 | Linux 安装、启动、协议响应、停服存档通过 |
| NeoForge | 固定 21.1.172，校验官方安装器并执行 `--installServer`，启动使用平台参数文件 | Linux 安装、启动、协议响应、停服存档通过 |
| 自定义 | 复制可信停服目录中命名为 `server.jar` 的实例 | Paper 停服目录复制通过 |

Paper 启动 Java 兼容性使用 Mojang 该版本元数据，当前适配仅接收 Mojang 要求 Java 21 以上的版本。历史核心及 Paper 版本特例需再做兼容矩阵验证。

Fabric 使用真实 Mojang JAR 和官方安装器。启动当前由 Supervisor 选择 Fabric 安装器生成的启动 JAR。Forge 和 NeoForge 执行各自的官方安装器，启动使用生成的 `unix_args.txt` 或 `win_args.txt`。MSL 提供实例内存配置，且不会执行安装器生成的 Shell 或批处理脚本。

[Paper 下载服务](https://docs.papermc.io/misc/downloads-service/) · [Fabric 服务端](https://fabricmc.net/use/server/) · [Fabric Meta](https://meta.fabricmc.net/)
