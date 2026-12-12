# Windows x64 安装包与便携包说明

## 安装与数据路径

- **安装目录**：`%LOCALAPPDATA%\Programs\MSL`（当前用户级安装，无需管理员权限），并在开始菜单创建 `MSL` 与 `卸载 MSL` 快捷方式。
- **内置运行环境**：包含自包含 `.NET 8` WPF 桌面端（`MSL.Desktop.exe`）、Java 21 后端（`MSL.jar`）以及内置 Temurin Java 21 运行时（`runtime/`），最终用户无需单独安装 Java 或 .NET。
- **用户数据保留**：默认实例数据位于 `%LOCALAPPDATA%\MSL-Data`（可通过 `%LOCALAPPDATA%\MSL\data-dir.txt` 自定义）。升级安装会自动清理旧 `runtime/` 并保留用户数据；卸载默认**不会删除**用户的服务器实例、世界存档、备份和凭据。升级或卸载前请先安全退出 MSL。

## 本地构建便携包（Windows）

```powershell
.\scripts\package-windows.ps1 -SelfContained
```

## 构建 NSIS 安装包（Linux / CI）

在 Linux 上使用 Java 21、.NET 8 SDK、NSIS 与 unzip 构建安装包：

```sh
./gradlew clean build
APP_VERSION=0.2.0 packaging/windows/build.sh /path/to/OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip /path/to/MSL-Windows-x64-Setup.exe
```

脚本固定校验 Temurin JRE 归档的 SHA-256 摘要，并可通过 `MAKENSIS` 指定编译器路径。

## 代码签名状态（Authenticode）

- **当前状态**：**未签名（UNSIGNED）**。在获取受信任的代码签名证书之前，Windows SmartScreen 提示属于预期行为；请勿使用自签名或伪造证书，也不要要求用户关闭 Windows 安全功能。
- **后续正式签名路线**：项目符合开源项目申请 [SignPath Foundation](https://signpath.org/) 免费代码签名服务的评估方向（要求公开源码仓库、可重复构建、CI 产物溯源及安全策略）。`.github/workflows/release.yml` 已预留非阻塞的签名集成钩子，在未配置凭据时自动标记产物为未签名且不影响正常 CI/构建。
