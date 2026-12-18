# MSL-DIST-002 云端签名最终验收报告

2026-12-13 · 结论：MSL-DIST-002、R1、R2、R3 全部完成。验收范围为生产密钥持有证明和更新验证隔离。正式 Release、Windows 代码签名和离线安装另行验收。

## 证据链

- 仓库 globalandplay-art/minecraft-server-manager，分支 msl-upload，[提交 3dda04e144c265993d9daa46b728131ab4903a90](https://github.com/globalandplay-art/minecraft-server-manager/commit/3dda04e144c265993d9daa46b728131ab4903a90)。
- [运行 49114734034 · Attempt 2](https://github.com/globalandplay-art/minecraft-server-manager/actions/runs/49114734034/attempts/2)，Verify Cloud Ed25519 Signing (Dry Run)。下列时间均为北京时间。
- trust.json 原始文件 SHA256 为 CE03DC5695F3C9151766C8DC35EBA5980D2B7E218A52B71F2EA459446FABFF34。未修改信任文件，未读取本机私钥。

| 迭代 | 状态 | 证据与范围 |
|---|---|---|
| R1 | 完成 | f8e5f45 · [双平台 CI](https://github.com/globalandplay-art/minecraft-server-manager/actions/runs/49108372081) 通过。中文路径跨代码页覆盖另行跟进。 |
| R2 | 完成 | 3a1aeff · [双平台 CI](https://github.com/globalandplay-art/minecraft-server-manager/actions/runs/49109708122) 通过。隔离签名域、审批、最小秘密暴露与拒绝测试由 R3 联合验收。旧运行 49109986281 退出码 1，无法追溯唯一根因。 |
| R3 | 完成 | [隔离验证](https://github.com/globalandplay-art/minecraft-server-manager/actions/runs/49114225453) 与 [正式分支 CI](https://github.com/globalandplay-art/minecraft-server-manager/actions/runs/49114270998) 通过。Ubuntu 临时密钥 12 场景通过。Linux 首轮 TunnelProcessTest.java:35 失败，同一提交重跑通过。 |

## 最终运行记录

| 作业 | 结果 | 已核验事实 |
|---|---|---|
| [build](https://github.com/globalandplay-art/minecraft-server-manager/actions/runs/49114734034/job/151113405260) | 通过 | 22:57:45 根授权验证成功，Gradle 构建通过，22:58:05 C# 安全测试 11/11。 |
| [sign](https://github.com/globalandplay-art/minecraft-server-manager/actions/runs/49114734034/job/151113704848) | 通过 | release-signing 人工审批记录检查成功。22:59:53 九阶段通过，随后无密钥 OpenSSL 独立验签成功。 |
| [verify](https://github.com/globalandplay-art/minecraft-server-manager/actions/runs/49114734034/job/151114225611) | 通过 | 23:00:14 C# 验证根签名、生产授权、有效期、撤销状态及挑战签名。Stable、Beta 正式更新路径均拒绝该挑战。 |

| 阶段 | 结果 | 检查内容 |
|---|---|---|
| 01 | PASS | 正式加密密钥与密码均已注入 |
| 02 | PASS | PEM 文本兼容处理与密码输入检查 |
| 03 | PASS | 单份加密 PKCS#8 PEM 结构、Base64 校验 |
| 04 | PASS | /dev/shm 匿名文件，当前用户所有、0600、链接数 0 |
| 05 | PASS | OpenSSL 解密与密钥检查 |
| 06 | PASS | 导出 44 字节 Ed25519 SPKI DER |
| 07 | PASS | 与根授权生产公钥逐字节匹配 |
| 08 | PASS | 对已校验挑战签名，结果 64 字节 |
| 09 | PASS | 关闭匿名文件，未保留命名私钥文件 |

挑战域为 MSL:ED25519:KEY-POSSESSION:TEST-ONLY:v1，绑定提交、运行编号、尝试编号和随机数。签名有效与更新拒绝同时成立才算通过。未生成正式更新清单，未创建 GitHub Release。运行制品 API 返回 0 项。检查可见日志未见明文私钥或密码，未读取秘密值做逐字比对。仅归档核验事实与作业链接，不复制原始日志或签名材料。

五项后续工作列于[路线图](ROADMAP.md)。[下一阶段设计](MSL-DIST-003.md)不授予发布权限。
