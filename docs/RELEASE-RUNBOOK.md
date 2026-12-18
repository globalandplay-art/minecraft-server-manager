# MSL 正式发布操作手册与简化发布流程

> 适用范围：MSL Windows x64 完整离线安装包发布（GitHub Free + GitHub Actions + GitHub Releases + Ed25519 更新签名）。

## 一、每次发布新版本的简化流程（7 步）

1. **提交并推送源码**：将通过本地测试的改动合并并推送至 `msl-upload` 分支，确认 `Build and test` 双平台 CI 全部通过。
2. **手动触发发布工作流**：进入 GitHub → **Actions → Publish MSL → Run workflow**：
   - `Use workflow from`：选择 `msl-upload`。
   - `version`：留空自动生成北京时间 `yyyy-MM-dd_HH-mm`（或填写语义化标签如 `v0.2.0`）。
   - `channel`：正式版选 `stable`，公测版选 `beta`。
   - `publish_mode`：保持默认 `draft`（先生成草稿复核，确认后再公开）。
   - `build_number`：留空自动使用单调递增的 `github.run_number`（如需手动指定，必须 `>= github.run_number`）。
3. **自动构建、测试与打包**：`build` 任务无密钥执行 Java 21 构建与单测、`Msl.Updater.Security.Tests`、自包含 `MSL.Desktop.exe` + `MSL.Updater.exe` 发布、NSIS 离线安装器封装（内嵌 Temurin Java 21 JRE），并生成 `SHA256SUMS.txt` 与 `update.json`。
4. **人工审批 Ed25519 签名**：`sign` 任务停在受保护环境 `release-signing`，核对 `build` 阶段摘要（提交 SHA、版本号、`buildNumber`、`MSL-Windows-x64-Setup.exe` SHA-256）后点击 **Approve and deploy**。
5. **自动独立验签与草稿上传**：`verify` 无密钥独立验签 `trust.json(.sig)` + `update.json(.sig)` + EXE 摘要；`publish` 创建（或幂等续传）GitHub Release 草稿并回读校验全部上传资产。
6. **开发者确认公开**：在 GitHub Releases 页面检查草稿说明与资产列表（`MSL-Windows-x64-Setup.exe`、`update.json`、`update.json.sig`、`trust.json`、`trust.json.sig`、`SHA256SUMS.txt`、`MSL.jar`、`MSL-Windows-x64.zip`），点击 **Publish release** 正式公开。
7. **客户端自动发现并更新**：已安装 MSL 客户端在启动或每 60 分钟轮询时自动发现新版本，校验 Ed25519 签名与递增 `buildNumber` 后后台断点续传下载，校验通过后提示用户确认安全停服并由 `MSL.Updater.exe` 完成事务式升级。

## 二、常见异常处理

| 场景 | 处理方式 |
|---|---|
| 构建或测试失败 | 该次 `run_number` 自动作废并永久跳过，修复代码后重新触发即可，绝不复用失败序号。 |
| 签名审批被拒绝或超时 | 不产生草稿，不公开任何资产；排查原因后重新触发。 |
| 草稿上传中途网络中断 | 使用相同 `version` 重新触发 `Publish MSL`（`publish_mode: draft`），流水线会自动检测已有草稿并幂等补传资产（`--clobber`）。 |
| 误触已公开版本 | 流水线检测到目标 `tag` 已非草稿（`isDraft == false`）时直接阻断退出，禁止覆盖已公开版本；如需修正请递增版本号发布新版。 |
| 正式发布私钥需轮换或撤销 | 在离线环境使用离线根私钥重新签发 `trust.json` + `trust.json.sig`（递增 `trustVersion`，将旧 `keyId` 加入 `revokedKeyIds`），替换仓库 `trust-out/` 后更新 `release-signing` 环境 Secrets 与 `MSL_ED25519_PROD_KEY_ID`。 |

## 三、安全红线

- 严禁将正式发布私钥或离线根私钥提交至仓库、写入日志或放入构建产物。
- 严禁在 `Production` 正式渠道接受 `dev` 渠道或未经离线根密钥授权的签名。
- 客户端仅在 Ed25519 验签和 SHA-256 校验全部通过后才允许执行更新，且更新前必须由用户确认安全停服，绝不触碰 `MSL-Data` / 自定义数据目录中的世界、模组、插件与备份。
