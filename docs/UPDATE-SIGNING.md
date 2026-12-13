# MSL Ed25519 更新签名体系与运维指南（MSL-DIST-001）

## 1. 安全边界声明

- **Ed25519 更新签名**用于验证 MSL 更新清单（`update.json`）、信任元数据（`trust.json`）与发行包（SHA-256 + 字节大小）的来源真实性与完整性。
- **Ed25519 不是 Windows Authenticode 代码签名，不能消除 Windows SmartScreen 提示**。后续接入 Authenticode 证书（如 SignPath Foundation）时，可直接在 `IAuthenticodeVerifier` / `UpdateSigning.AuthenticodeVerifier` 扩展位启用双重验证。
- 正式环境**必须**通过离线根密钥（`root-v1`）签发的 `trust.json` + `trust.json.sig` 验证发布密钥授权状态；内置的 `production-v1` 公钥常量**不可**绕过根授权、有效期及撤销校验。

## 2. 三层密钥信任隔离

| 密钥角色 | 密钥编号 | 格式与存放位置 | 用途与权限 |
| --- | --- | --- | --- |
| 离线根密钥 | `root-v1` | OpenSSL AES-256-CBC 加密 PKCS#8 PEM，仅存用户本地离线介质（严禁上传 GitHub） | 仅用于离线签发/轮换/撤销 `trust.json` |
| 正式发布密钥 | `production-v1`（可轮换） | OpenSSL AES-256-CBC 加密 PKCS#8 PEM，存于受保护 GitHub Environment Secret | 仅用于对正式 `update.json` 原始字节签名 |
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
   - 更新 GitHub `release-signing` 环境中的 `MSL_ED25519_PROD_KEY_PEM`、`MSL_ED25519_PROD_KEY_PASSPHRASE` 和 Variable `MSL_ED25519_PROD_KEY_ID=production-v2`。

## 4. GitHub Environment Secrets 配置步骤

1. 进入仓库 `Settings -> Environments`，新建受保护环境 **`release-signing`**，勾选 **Required reviewers** 并限制仅受保护分支/标签可部署。
2. 在 `release-signing` 中添加以下 Secrets / Variables：
   - **Secret `MSL_ED25519_PROD_KEY_PEM`**：正式发布私钥（支持 OpenSSL AES-256-CBC 加密 PKCS#8 PEM）。
   - **Secret `MSL_ED25519_PROD_KEY_PASSPHRASE`**：正式发布私钥的解密密码（通过 `env:` 传递给 OpenSSL，不落盘、不打印日志）。
   - **Variable `MSL_ED25519_PROD_KEY_ID`**：当前活跃的正式发布密钥编号（默认 `production-v1`，轮换时改为 `production-v2`）。
3. **严禁**将离线根私钥或根私钥密码写入任何 GitHub Secret。

## 5. 防降级状态持久化与签名验收

- 客户端通过 `UpdateStateStore`（`update-state.json`）原子持久化 `minTrustVersion` 与 `lastAcceptedBuildNumber`，程序重启后仍拒绝任何旧版信任元数据回退或低版本更新降级。
- 签名验收命令（OpenSSL）：
  ```bash
  openssl pkeyutl -verify -pubin -inkey production-v1.pub -rawin -in update.json -sigfile update.json.sig
  ```
