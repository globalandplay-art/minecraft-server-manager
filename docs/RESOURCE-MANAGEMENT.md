# 插件与模组

CLI 可用 `resources-search QUERY GAME_VERSION LOADER`、`resources-detail PROJECT`、`resources-versions PROJECT` 查看 Modrinth 元数据。确定版本 ID 后使用 `resources-install UUID plugins|mods PROJECT VERSION_ID --confirm`，也可在桌面「插件与模组」输入项目和版本 ID。当前适配 Paper、Fabric、Forge、NeoForge，自定义实例可手动导入可信 JAR。

安装前检查项目及版本身份、Minecraft 版本、加载器和服务端兼容声明。Forge 和 NeoForge 分开匹配。未知服务端兼容性可通过 CLI 的 `--confirm-unknown` 经审核后继续，明确不兼容始终拒绝。当前仅支持无额外必需或已知冲突依赖的版本，递归依赖安装尚未实现。运行中禁止修改。

从 Modrinth CDN 下载主 JAR，并检查官方大小及 SHA-512，有缺失时使用 SHA-1。文件以项目 ID 命名，避免覆盖无关 JAR。同一项目在启用或禁用状态下均拒绝重复安装。卸载保留配置并将 JAR 放进实例回收目录。查看已安装资源与本地 JAR 导入已有桌面入口。resources-info 只读取 JAR 目录来识别元数据描述符，同时报告大小、修改时间与启用状态。NeoForge 会对描述符中可识别的常见数字区间检查加载器版本。资源市场 UI、显示安装时间和来源、JAR 描述符完整解析、自动更新和回滚待开发。

当前仅使用 [Modrinth v2 API](https://docs.modrinth.com/api/)。Hangar、CurseForge 和 SpigotMC 留待核对各平台的授权及下载条件。
