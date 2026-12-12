# 整合包导入（.mrpack）

已实现 Modrinth `.mrpack` 整合包的元数据解析（`inspect-mrpack`）与事务化异步导入（`import-mrpack-async`）：

- **参数与权限校验**：端口限定 `1024–65535`、内存限定 `512–65536 MiB`、实例名 1–100 非控制字符（前后端与 RPC 入口独立校验）。
- **环境过滤与来源白名单**：依据 `modrinth.index.json` 中 `env.server` 字段排除纯客户端模组；文件下载仅允许可信官方 CDN（`cdn.modrinth.com`、`github.com`、`release-assets.githubusercontent.com`、`objects.githubusercontent.com`）并逐项校验 SHA-512 / SHA-1 与文件大小。
- **路径与原子暂存防护**：`Modpack.safeResolve` 与 `extractOverrides` 拒绝路径穿越、绝对路径、控制字符、Windows 保留设备名及保护性根目录覆盖（`eula.txt`、`server.properties`、`server.jar`、`fabric-server-launch.jar`）；下载与覆盖全部在临时暂存区完成后再原子发布实例。
- **CurseForge 整合包**：尚未直接支持在线搜索与解析，用户可本地构建目录后通过「安全复制并导入现有目录」导入。

[Modrinth 格式说明](https://docs.modrinth.com/docs/modpacks/format_definition/) · [CurseForge API](https://docs.curseforge.com/) · [参考项目](REFERENCES.md)
