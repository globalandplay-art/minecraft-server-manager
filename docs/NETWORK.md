# 联机状态

默认绑定 127.0.0.1。用户可在停服时显式选用本机上已存在的私有 IPv4 地址。MSL 不自动创建防火墙或公网映射。

SakuraFrp 官方 API 文档与独立 frpc 手册可访问。OpenFrp API 仓库可访问。自建 FRP 官方配置文档可访问。SakuraFrp 与 OpenFrp 已接入账户查询与本地隧道绑定。自建 FRP 现有前台 CLI，待用公网 frps 验收。服务商账户授权、个人使用与第三方客户端准入条款，需在具体接口和操作上确认。公网可达性要求外部客户端或探测，不能用本机进程状态替代。

[樱花 API](https://api.natfrp.com/docs/) · [樱花 frpc](https://doc.natfrp.com/frpc/manual.html) · [OpenFrp API](https://github.com/ZGIT-Network/OPENFRP-APIDOC) · [FRP 配置](https://gofrp.org/en/docs/reference/client-configures/)

## 自建 FRP

`frp-run UUID FRPC HOST SERVER_PORT REMOTE_PORT CA_PEM` 调用用户提供的可信官方 frpc。会话只发布已就绪实例的回环游戏 TCP 端口。远端 TLS 校验使用显式提供的 CA 和主机名。MSL 从进程环境变量 `MSL_FRP_TOKEN` 注入令牌，临时配置只包含环境变量引用。建议用密码管理器从安全终端注入该变量。CLI 为前台会话，游戏停止或本地控制不可达时关闭 frpc。远端公开端口由用户自己的 frps 配置决定。当前不含 FRP 图形管理、自动下载与凭据保管。

`probe HOST PORT` 使用 Minecraft 状态协议确认指定地址响应。真实客户端登入与公网可达性有独立的验收条件。

示例（Bash，使用自己的 FRPS 主机名与 CA）：

```bash
read -rs MSL_FRP_TOKEN
export MSL_FRP_TOKEN
./msl.sh frp-run INSTANCE_UUID /path/to/frpc frps.example.org 7000 25565 /path/to/frps-ca.pem
unset MSL_FRP_TOKEN
```

请从另一网络运行真实 Minecraft 客户端或 `./msl.sh probe FRPS_HOST REMOTE_PORT`。本地转发联测不能证明外网入站可达。

## 服务商账户查询

桌面“联机与账户”入口使用 SakuraFrp v4 GET 节点及隧道接口和 OpenFrp POST 节点及隧道接口。SakuraFrp 使用 Bearer 头，OpenFrp 使用控制台第三方安全登录签发的 Authorization。可临时查询，或在查询成功后加密保存。再次使用时输入独立的凭据库口令，支持更新和清除。界面可从真实返回的现有隧道中选择一个映射到所选服务器回环游戏端口的 TCP 隧道并保存绑定，也可解除本地绑定。绑定数据不含凭据，绑定操作不创建、编辑或删除服务商资源。

OpenFrp 隧道与服务器联动、节点迁移、UPnP 和 IPv6 直连待实现。服务商返回的信息不能证明公网端口可达。

[SakuraFrp OpenAPI](https://api.natfrp.com/docs/openapi.yaml) · [OpenFrp 开放 API](https://github.com/ZGIT-Network/OPENFRP-APIDOC)


## 加密凭据库与部署要求

凭据以 AES-256-GCM 存于私有目录，独立口令通过 PBKDF2-HMAC-SHA256（600,000 次）派生密钥，保存时生成新的随机盐和 nonce。SakuraFrp 和 OpenFrp 的文件各自绑定至对应服务商。当前需手动解锁，Daemon 无法在未解锁时读取并自动启动服务商客户端。

SakuraFrp 的公开客户端目录返回平台、版本、大小及 32 位十六进制摘要。OpenFrp 的软件查询文档提供版本及镜像清单。自动下载安装需要使用核准的发布版本、可信下载主机和更强的固定摘要或签名，才能将已下载的文件交给进程托管。SakuraFrp 的隧道配置接口返回含敏感信息的官方配置，需要限制文件权限、避免写入日志并在会话结束后清理。已有隧道应在启动前重新查询，确认仍映射到选定实例的回环 TCP 游戏端口。

客户端应由 Daemon 或每实例 Supervisor 持有。实例就绪后启动，停服或解绑前关闭，启动失败有限退避重试。客户端进程存活、服务商在线状态和外网 Minecraft 状态响应分别记录。


### SakuraFrp 客户端下载

桌面按钮「下载 SakuraFrp 客户端」和 CLI `./msl.sh install-sakura-client` 使用同一安装入口。当前固定官方 SakuraFrp frpc `0.51.0-sakura-15.1` 的 Linux x64 和 Windows x64 文件。首次记录发布工件时对照官方客户端目录的大小与 MD5，再固定从官方 CDN 实际读取的 SHA-256。安装时在下载缓存和交付文件两处检查固定 SHA-256，并将客户端原子放入私有数据目录的 `clients`。此命令只部署可执行文件。Windows 实机运行、服务商授权、隧道进程启停和公网连接仍待验收。

[官方客户端目录](https://api.natfrp.com/v4/system/clients)

### SakuraFrp 本次会话联动

先在「联机与账户」验证并保存 SakuraFrp 凭据，选定并绑定 TCP 隧道。启动实例后，在「SakuraFrp 会话」选择「解锁并启用」。Supervisor 等待 Minecraft 返回回环状态响应，再用官方 API 复核隧道 ID、TCP、回环地址与游戏端口。客户端启动使用官方 `NATFRP_TOKEN` 和 `NATFRP_TARGET` 环境变量。密钥不进入命令行参数、隧道绑定文件或客户端日志。客户端进程状态不代表公网可达性。

同一次启用最多尝试启动客户端三次。停服、解绑、改绑或手动关闭会停止受管客户端。游戏实例重启后需重新解锁。桌面或 Daemon 单独重启时，仍在运行的 Supervisor 保持已有会话。Daemon 按实例锁扫描并回收已确认的孤儿进程，手动恢复也会执行相同检查。OpenFrp 进程联动仍待开发。

### OpenFrp 客户端部署

桌面「下载穿透客户端」选择 OpenFrp，或运行 `./msl.sh install-openfrp-client`。MSL 固定 OpenFrp 官方源发布版 `OF_0.72.1_e260f95c_261204`，分别验证 Linux x64 和 Windows x64 的压缩包及客户端 SHA-256。只允许解包预期名称的单个普通文件。

官方简易启动接口使用 `-u` 传递 OpenFrp 用户 Token，令牌会出现在进程参数里。面板签发的 API Authorization 与客户端 Token 是两类凭据。当前尚未核实可避免暴露令牌并安全获取既有隧道配置的官方自动启动入口。安装操作不会启动穿透或打开外部端口。

### 残留进程回收

已托管的 SakuraFrp 进程有私有身份记录，包含实例 UUID、可执行文件、PID 和启动时间。Daemon 只在取得实例锁后回收通过验证的进程，手动恢复也使用此检查。PID 已复用时只删除过期记录。若在写入完整身份前被强制结束，保留记录供人工检查。Daemon 也被强制结束时，扫描在下次运行时恢复。

### OpenFrp 面板配置校验和外部模式

可用 `verify-openfrp-config FILE` 或桌面「校验 OpenFrp 配置」检查官方面板导出的 INI/TOML。当前官方二进制的 `-c` 别名实际显示为 `--nc`，本功能使用 `verify --config FILE`。Linux 临时目录与副本分别以 0700 和 0600 创建，禁止输入符号链接，验证输出丢弃，正常执行或失败均清理副本。Windows 复用 MSL 私有数据目录作为 ACL 适配入口，尚未实机核验。校验操作不会保存配置或启动隧道。用户可继续通过外部官方客户端管理已导出的配置。

未确认可从公共 API 安全取得完整配置或采用客户端正式支持的非参数令牌接口。OpenFrp 托管联动和强杀后临时配置回收尚未交付。
