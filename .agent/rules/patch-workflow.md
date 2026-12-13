# MSL 增量补丁开发与交付规范（兼容 Codex / Update.cmd）

1. **复用现有补丁机制**：
   - 沿用 `D:\MSL\MSL-Update\Update.cmd` 与 `D:\MSL\MSL-Versions\MSL-Versions.jar` 的现有补丁与归档流程。
   - 禁止新建重复的补丁生成器或更新脚本，禁止擅自修改 `Update.cmd` 协议或补丁格式。

2. **开发环境隔离**：
   - 使用独立 Git Worktree 或隔离测试目录进行修改，未经用户批准不得直接覆写正式工程 `D:\MSL\minecraft-server-manager-msl-release`，且必须保留正式工程中已有的未提交修改。

3. **补丁生成与内容边界**：
   - 必须使用 `git diff --binary` 生成标准 Git 增量补丁（`.patch`），禁止手工拼接 diff。
   - 严禁将个人配置、Minecraft 世界存档、RCON 密码、API Key、私钥/令牌、日志与编译产物纳入补丁。

4. **兼容性与交付物**：
   - 补丁须通过 `git apply --check --ignore-space-change` 与 `git apply --reverse --check --ignore-space-change` 验证。
   - 每次交付仅提供：兼容现有机制的增量 `.patch` 文件、更新说明及编译/测试报告；如发现现有机制缺陷，先提交问题报告，不得擅自重构。
