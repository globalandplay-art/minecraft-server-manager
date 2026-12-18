# MSL Ed25519 更新签名体系与运维指南（MSL-DIST-001 / 002）

## 1. 安全边界声明

- **Ed25519 更新签名**用于验证 MSL 更新清单（`update.json`）、信任元数据（`trust.json`）与发行包（SHA-256 + 字节大小）的来源真实性与完整性。
- **Ed25519 不是 Windows Authenticode 代码签名，不能消除 Windows SmartScreen 提示**。后续接入 Authenticode 证书（如 SignPath Foundation）时，可直接在 `IAuthenticodeVerifier` / `UpdateSigning.AuthenticodeVerifier` 扩展位启用双重验证。
- 正式环境**必须**通过离线根密钥（`root-v1`）签发的 `trust.json` + `trust.json.sig` 验证发布密钥授权状态；内置的 `production-v1` 公钥常量**不可**绕过根授权、有效期及撤销校验。

## 2. 三层密钥信任隔离

| 密钥角色 | 密钥编号 | 格式与存放位置 | 用途与权限 |
| --- | --- | --- | --- |
| 离线根密钥 | `root-v1` | OpenSSL AES-256-CBC 加密 PKCS#8 PEM，仅存用户本地离线介质（严禁上传 GitHub） | 仅用于离线签发/轮换/撤销 `trust.json` |
| 正式发布密钥 | `production-v1`（可轮换） | OpenSSL AES-256-CBC 加密 PKCS#8 PEM，存于受保护 GitHub Environment Secret | 仅签正式更新清单或审批后的独立持钥挑战 |
| 开发测试密钥 | `development-v1` | 本地开发/测试环境 | 仅用于开发测试；正式客户端硬编码拒绝开发密钥 |

## 3. 离线根密钥授权、轮换与撤销步骤

1. 在离线终端执行（OpenSSL 会在终端交互提示输入根私钥解密密码，不通过命令行传参）：
   ```powershell
   .\scripts\Sign-MslTrust.ps1 -RootPrivateKeyPath "<离线根私钥路径>" -TrustVersion 1 -ProductionKeyId "production-v1" -OutputDir ".\trust-out"
   ```
2. **密钥轮换 / 泄露应急**：
   - 使用 OpenSSL 3.x 生成新密钥对（如 `production-v2`）：
     `openssl genpkey -algorithm ED25519 -aes-256-cbc -out production-v2.key`
     `openssl pkey -in production-v2.key -pubout -out production-v2.pub`
   - 递增 `-TrustVersion`（防止旧版 `trust.json` 回退），将旧密钥加入 `-RevokedKeyIds "production-v1"`，重新签发 `trust.json` 与 64 字节 `trust.json.sig`。
   - 先验证新授权及新版验证器的兼容性，再更新 GitHub `release-signing` 环境中的 `MSL_ED25519_PROD_KEY_PEM`、`MSL_ED25519_PROD_KEY_PASSPHRASE` 和 Variable `MSL_ED25519_PROD_KEY_ID=production-v2`。

## 4. GitHub Environment Secrets 配置步骤

1. 进入仓库 `Settings -> Environments`，新建受保护环境 **`release-signing`**，勾选 **Required reviewers** 并限制仅受保护分支/标签可部署。
2. 在 `release-signing` 中添加以下 Secrets / Variables：
   - **Secret `MSL_ED25519_PROD_KEY_PEM`**：正式发布私钥（支持 OpenSSL AES-256-CBC 加密 PKCS#8 PEM）。
   - **Secret `MSL_ED25519_PROD_KEY_PASSPHRASE`**：正式发布私钥的解密密码（仅在签名步骤注入，经标准输入交给 OpenSSL，不打印密码）。
   - **Variable `MSL_ED25519_PROD_KEY_ID`**：当前使用 production-v1。轮换前须同步更新客户端固定公钥、编号及工作流校验，单改变量不会生效。
3. **严禁**将离线根私钥或根私钥密码写入任何 GitHub Secret。

## 5. 防降级状态持久化与签名验收

- 客户端通过 `UpdateStateStore`（`update-state.json`）原子持久化 `minTrustVersion` 与 `lastAcceptedBuildNumber`，程序重启后仍拒绝任何旧版信任元数据回退或低版本更新降级。
- 签名验收命令（OpenSSL）：
  ```bash
  openssl pkeyutl -verify -pubin -inkey production-v1.pub -rawin -in update.json -sigfile update.json.sig
  ```

## 6. 云端持钥挑战 · 已验收

[正式记录](MSL-DIST-002.md)。仅对已审核提交运行 verify-signing.yml，核对 SHA、运行编号与尝试次数，人工批准 release-signing。独立非 JSON 域绑定提交、运行编号、尝试编号和随机数。构建、恢复与验证不携带私钥。只有签名步骤接收加密 PEM 与口令，使用匿名 0600 文件，子进程不继承秘密环境变量。签名后关闭文件，独立 OpenSSL 验签，再由 C# 重验根授权与挑战，并断言两个正式更新渠道均拒绝。

若失败只记录阶段号及固定原因。01–03 检查注入、换行和 PEM 格式，04 检查匿名文件，05–07 核对解密、算法与根授权，08–09 检查签名和清理。禁止打印秘密或放宽公钥比对。任何阶段失败均停止。审批不得代办。根密钥备份确认和正式 Release 端到端验收见[独立待办](ROADMAP.md)。
