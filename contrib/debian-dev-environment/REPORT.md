# minecraft-server-manager 云端开发环境报告

验证日期为 2026-12-09（UTC）。当前实例运行 Debian 13 x86_64。工作区没有项目检出或现成的 Gradle Wrapper。本次交付包含环境安装和验证脚本，测试源码与测试项目由脚本在临时目录生成，运行结束后清理。

## 已配置并验证

| 项目 | 实际结果 |
| --- | --- |
| OpenJDK 21 LTS | 安装 Eclipse Temurin 21.0.13.1+2。激活脚本将 `JAVA_HOME` 指向 `.local/jdks/21`，将其 `bin` 放到 `PATH` 前部。`javac` 编译通过，Gradle 构建和测试均使用该 JDK。 |
| 多版本 Java | 安装并运行 Temurin 8u514-b01、17.0.21.1+2、21.0.13.1+2、25.0.5.1+2。同一个以 `--release 8` 编译的程序在四个版本上均通过。 |
| Gradle | 安装并校验 Gradle 8.14.3。临时项目生成带 SHA-256 的 Wrapper，Wrapper 下载并验证发行包后成功执行 `check`。已接入仓库时优先使用其 `./gradlew`，Windows 使用仓库的 `gradlew.bat`。 |
| JavaFX Linux 依赖 | 基础镜像已有 GTK 3、GDK Pixbuf、X11/XTest、OpenGL、ALSA、XKB 和 DejaVu 字体。安装脚本通过签名 Debian 仓库解析缺失的系统包，并在工作区解包。实际运行了 OpenJFX 21.0.8 的 Linux 原生组件。 |
| Xvfb | 从 Debian 仓库安装 2:21.1.16-1.3+deb13u4。使用 `xvfb-run -a`、1280×800×24 虚拟显示和 `-nolisten tcp` 运行 GUI 测试。 |
| JUnit 5 与 TestFX | JUnit Jupiter 5.13.4 单元测试通过。独立 `integrationTest` 使用 TestFX 4.0.18，在 Xvfb 中打开 JavaFX 窗口、点击按钮并断言文本变化。Gradle `check` 通过。 |
| 开发工具 | 复用 Git 2.56.1、curl 8.14.1、wget 1.25.0、unzip 6.00、zip 3.0。现场验证 GitHub `git ls-remote`、wget 下载和 ZIP 创建与完整性测试。 |

## 网络验证

平台报告出站网络策略为 `unrestricted` 且已生效，因此沿用现有策略。默认命令沙箱无法连接代理，联网验证和安装使用经批准的命令执行路径，并保留了平台代理及 TLS 校验。Gradle 通过脚本继承代理和 Linux CA 证书库。

- Maven Central 实际解析并下载 JUnit、TestFX、Hamcrest 和 JavaFX Linux 依赖。Gradle Wrapper 实际下载发行包。Gradle Plugin Portal 的 OpenJFX 插件 POM 返回 HTTP 200。
- GitHub API 返回 HTTP 200，Git 读取公开仓库的 HEAD 成功，Adoptium API 和 JDK 下载成功。
- Mojang 版本清单、1.21.1 资源索引、资源文件和 Minecraft 库文件均可读取。官方服务端 JAR 的 HEAD 请求返回 HTTP 200。
- Paper API 和 Paper Maven 快照版本元数据、Fabric Meta 和 Maven、Forge Maven、NeoForge Maven 的代表性端点均返回 HTTP 200。第三方服务端安装器及其完整传递下载链待验证。

## 复现方式

在以下目录运行命令。首次安装需要能够访问脚本使用的公开 HTTPS 下载源。JDK 版本由 Adoptium 在首次安装时解析并按发布方 SHA-256 校验，复跑复用已安装版本。Gradle 发行版固定为 8.14.3。GUI 包按 Debian 13 仓库和基础镜像上已安装的包解析。

```bash
cd contrib/debian-dev-environment
./setup.sh
source ./activate.sh
java -version
msm_java 17 -version
./verify-network.sh
./verify.sh
```

使用 Gradle 访问下载源时，可在 Bash 中执行 `source contrib/debian-dev-environment/gradle-network.sh`，再运行项目的 Wrapper。环境变量按 shell 会话激活。

首次 APT 下载因全局锁权限失败，安装脚本改用私有 APT 缓存和无锁的只下载模式。TestFX 首次编译缺少 Hamcrest，验证脚本补齐依赖后通过。Minecraft 资源探测改为从官方索引解析真实资源哈希。

## 私有发布状态与未验证范围

运行时和缓存保存在权限为 `0700` 的 `.local/`，并由 `.gitignore` 排除。未添加密钥、令牌或凭据，也未新增入站连接或公开预览。脚本可作为私有云环境的初始化材料。当前实例没有已关联的可发布环境配置，未执行平台发布，也未在从已发布配置启动的新任务中复验。

Windows 兼容性、项目本身的编译和测试、实际 Minecraft 服务端进程及各服务端发行版的安装和启动均未验证。
