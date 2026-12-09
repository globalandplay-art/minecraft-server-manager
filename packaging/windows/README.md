# Windows x64 安装包

MSL 安装到当前用户的 `%LOCALAPPDATA%\Programs\MSL`，并创建开始菜单入口。内置运行时为 Temurin 21.0.13.1+2，默认实例数据仍位于 `%USERPROFILE%\MSL-Data`。升级或卸载前请从托盘安全退出 MSL。卸载保留实例数据。

在 Linux 上用 Java 21、NSIS 3.11 和 unzip 构建安装包。

```sh
./gradlew clean build
packaging/windows/build.sh /path/to/OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip /path/to/MSL-Windows-x64-Setup.exe
```

脚本固定检查 Temurin 归档摘要。可用 `MAKENSIS` 指定编译器路径。

[Temurin 官方归档](https://github.com/adoptium/temurin21-binaries/releases/download/jdk-21.0.13.1%2B2/OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip)
