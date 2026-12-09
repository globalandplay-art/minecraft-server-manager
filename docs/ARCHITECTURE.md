# 架构

Java 21 的 `core` 模块管理实例数据、官方下载、Java 运行时和 Minecraft 状态查询。`app` 模块提供 Desktop、Daemon、CLI 和每个实例一个 Supervisor。它们共用同一 JAR。Desktop 和 CLI 通过带认证的回环接口访问 Daemon。Supervisor 独立运行并持有 Minecraft 的 stdin 和日志。

实例 UUID 对应独立目录，实例配置以原子写入的 JSON 为事实来源。SQLite 索引将在任务、备份和历史查询引入时加入。Daemon 重启时从实例目录查找 Supervisor，经专属控制端点验证实例身份。启动事务先写入运行标记，再启动子进程。Supervisor 遗失时保守阻止重启，防止重复使用世界存档。

安装通过统一 ServerProvider 接口解析可信工件和 Java 要求。首个实现使用 Mojang 官方清单，下载后先验证大小及摘要，再提交实例。Java 安装于独立运行时缓存。后续加载器可返回安装步骤及启动描述，无需以统一的 JAR 启动方式假设 Forge/NeoForge。

公网入口、配包格式和游戏管理协议先研究并独立验证，在具备可用实现后接入。
