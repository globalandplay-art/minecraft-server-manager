# 待解决事项与已知限制

以下内容以当前代码与实际执行的测试结果为准：

- **Windows 代码签名尚未配置**：当前 Windows 安装包（`MSL-Windows-x64-Setup.exe`）与可执行文件（`MSL.Desktop.exe`）未进行 Authenticode 代码签名，在未配置可信证书（如 SignPath Foundation 开源签名）前，Windows SmartScreen 会弹出未知发布者警告。
- **公网联机与真实客户端未做外网实机验收**：SakuraFrp / OpenFrp 账号真实授权、公网穿透可达性、跨设备局域网、Xbox/Mojang 正版玩家登入以及 24/72 小时稳定性测试尚未在外部真机环境执行（详见 `docs/DEFERRED-VALIDATION.md`）。
- **OpenFrp 托管启动受上游 CLI 限制**：官方快速启动依赖进程命令行传入 Token，存在本机进程参数暴露风险，因此当前仅保留离线配置语法校验，未启用托管自动启动。
- **桌面物理交互与系统级 DPI 仍待人工复核**：WPF `--selftest` 与 `--acceptance` 已覆盖真实守护进程与核心交互，但系统托盘右键菜单物理点击、125%/150% 系统级 DPI 显示器观感以及关闭 Windows 系统动画后的手感仍需人工实机复核。
- **Windows 安装器编译与实机安装待在含 NSIS / Linux Runner 环境执行**：本地开发机未安装 `makensis.exe` 与 Linux Runner，因此尚未生成并实机点击测试 `MSL-Windows-x64-Setup.exe`；`packaging/windows/build.sh` 的清单生成逻辑及反向缺失校验已在 Git Bash 通过验证。
- **Supervisor 丢失后的保守锁定**：当 Supervisor 异常消失且残留 `active.json` 时，为防止重叠启动损坏世界，启动会被保守阻止，需执行 `recover` 验证并清理过期记录。
