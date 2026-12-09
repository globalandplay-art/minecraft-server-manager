# 本地开发

Java 版 MSL 位于 GitHub 的 `msl-release` 分支。克隆该分支并安装 Git 与 JDK 21。Gradle Wrapper 会获取所需的 Gradle 版本。

```sh
git clone --branch msl-release https://github.com/globalandplay-art/minecraft-server-manager.git MSL
cd MSL
java -version
```

Windows PowerShell：

```powershell
.\gradlew.bat clean build
java -jar app/build/libs/MSL.jar
```

Linux：

```sh
./gradlew clean build
java -jar app/build/libs/MSL.jar
```

开发测试可以用 `--data DIRECTORY` 指定新的专用数据目录。安装版默认数据目录是个人目录下的 `MSL-Data`，其中的存档和凭据由各设备单独保管。通过 Gradle 构建的 JAR 与安装版可以在同一台电脑上使用独立的数据目录。

源码、自动化测试、Windows 安装包脚本和历史 Debian 云环境配置脚本均随仓库提供。日常构建只需要 JDK 21 和 Wrapper。Debian 脚本用于复现早期 Linux 开发环境，Windows 安装包构建说明见 [打包目录](../packaging/windows/README.md)。

正式产物由 [GitHub Actions 发布流程](../.github/workflows/release.yml) 从 `msl-release` 构建。可在该分支的提交上打版本标签或在 GitHub 手动运行 Publish MSL。
