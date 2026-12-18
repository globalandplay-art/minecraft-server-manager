# Windows x64 安装包与便携包说明

## 安装与数据路径

- **安装目录**：`%LOCALAPPDATA%\Programs\MSL`（当前用户级安装，无需管理员权限），并在开始菜单创建 `MSL` 与 `卸载 MSL` 快捷方式。
- **内置运行环境**：包含自包含 `.NET 8` WPF 桌面端（`MSL.Desktop.exe`）、Java 21 后端（`MSL.jar`）以及内置 Temurin Java 21 运行时（`runtime/`），最终用户无需单独安装 Java 或 .NET。
- **用户数据保留**：默认实例数据位于 `%LOCALAPPDATA%\MSL-Data`（可通过 `%LOCALAPPDATA%\MSL\data-dir.txt` 自定义）。升级时只替换安装清单中校验一致的托管文件，未知文件保留；卸载默认**不会删除**用户的服务器实例、世界存档、备份和凭据。升级或卸载前请先安全退出 MSL。

## 本地构建便携包（Windows）

```powershell
.\scripts\package-windows.ps1 -SelfContained
```

## 构建 NSIS 安装包（Linux / CI）

在 Linux 上使用 Java 21、.NET 8 SDK、NSIS、pwsh 7 与已校验的 Temurin JRE ZIP 构建安装包：

```sh
./gradlew clean build
APP_VERSION=2026-12-13_23-32 packaging/windows/build.sh /path/to/OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip /path/to/MSL-Windows-x64-Setup.exe
```

脚本固定校验 Temurin JRE 归档的 SHA-256 摘要，并可通过 `MAKENSIS` 指定编译器路径。

## 代码签名状态（Authenticode）

- **当前状态**：**未签名（UNSIGNED）**。在获取受信任的代码签名证书之前，Windows SmartScreen 提示属于预期行为；请勿使用自签名或伪造证书，也不要要求用户关闭 Windows 安全功能。
- **后续正式签名路线**：项目符合开源项目申请 [SignPath Foundation](https://signpath.org/) 免费代码签名服务的评估方向（要求公开源码仓库、可重复构建、CI 产物溯源及安全策略）。`.github/workflows/release.yml` 已预留非阻塞的签名集成钩子，在未配置凭据时自动标记产物为未签名且不影响正常 CI/构建。

## DIST-003 · 本地离线候选

Windows 构建机需要 Java 21、.NET 8 SDK、PowerShell 7 和 NSIS。终端用户只需 EXE。下载指定 Temurin 归档后，在仓库根目录执行下列命令，路径按本机调整。

```powershell
./scripts/package-windows.ps1 -InstallerRuntimeZip 'D:\cache\OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip' -MakeNsis 'C:\Program Files (x86)\NSIS\makensis.exe'
```

Windows 和 Linux 构建入口共用 Build-Offline.ps1。候选放在 dist/candidates/分钟版本/。旁边的 .sha256 校验最终 EXE，.files.tsv 各列为 SHA-256、字节数、包内相对路径。NSIS 运行时生成 Uninstall.exe 并将摘要追加到安装目录内的 MSL.files；安装清单摘要单独登记。Java 依赖声明保留在 JAR 的 META-INF/msl-notices，Temurin 法律文件保留在 runtime/legal。构建目录必须为空或使用新版本名。

安装前退出 MSL 并停服。默认当前用户安装，目录页可选独立空文件夹。支持同目录升级 DIST-003 清单版本。旧便携版和缺少可信清单的旧安装目录不做自动接管，请保留原目录，备份数据并另行迁移。目录包含重解析点、数据重叠、未知文件冲突、运行中任务或托管文件被修改时停止安装。未移除的 active.json 需先由 MSL 确认状态，不建议手工清除。

安装过程依次解包、验证清单、暂存、备份原文件、切换、运行隔离启动探针、提交。相邻 .msl-transaction 目录内的 plan/owner、state、committed 分别表示已规划、切换中和探针已通过。失败会尝试原路恢复；发生中断请关闭占用程序后重跑同目录安装，不要删除事务目录。清单与用户级注册记录用于文件归属和损坏检查，无法防御拥有相同用户权限的恶意改写。

仅在独立测试分支 ci/dist-003-* 的临时 Windows Runner 上执行 Test-OfflineCI.ps1。Test-Transaction.ps1 使用真实载荷及卸载程序占位文件，仅验证事务层。隔离模式不登记系统入口。签名、发布、在线更新与服务器资源下载均不属于本阶段。
