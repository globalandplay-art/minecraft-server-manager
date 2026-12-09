# 待解决事项

- Supervisor 丢失后会留下运行标记以阻止重叠启动。可运行 recover 手动验证并清理已确认过期的记录。未完整记录的启动与仍存活的原进程保持锁定。
- 下载没有断点续传或镜像回退。单 Daemon 对写操作串行化，长任务可能延后后续管理请求。
- Xbox/Mojang 用户验证通路和真实玩家登入需要用实际客户端验收。云端 Vanilla 和 Paper 日志曾出现 Yggdrasil 公钥拉取错误。
- Windows 实机托盘、Windows ACL、不同磁盘、ARM64、systemd 及 24/72 小时稳定性未验收。
- Paper 官方 API 请求需要在启动 Daemon 前配置 `MSL_PAPER_CONTACT`。SakuraFrp 与 OpenFrp 的账户、授权、凭据管理和真实公网连接尚无可用实现。

- OpenFrp 可校验官方导出的配置，托管启停仍待安全凭据路径。资源暂未实现递归依赖、更新和版本回滚。
