# 第三方依赖与来源

版本在 Gradle 锁文件中记录。以下运行依赖已在 Java 21 的 Linux 环境中解析、构建和执行。Windows 与 ARM64 端到端验收仍待完成。Gradle 锁文件包含传递依赖版本。

| 版本与来源 | 许可证 | 用途 |
| --- | --- | --- |
| [Gradle 8.14.3](https://gradle.org/releases/) | Apache-2.0 | Wrapper 与构建，发行包 SHA-256 校验 |
| [Jackson 2.21.4](https://github.com/FasterXML/jackson) | Apache-2.0 | 本地 JSON 和官方元数据 |
| [Commons Compress 1.28.0](https://commons.apache.org/proper/commons-compress/) | Apache-2.0 | Temurin TAR / ZIP 读取，路径与扩容限制 |
| [FlatLaf 3.7.1](https://github.com/JFormDesigner/FlatLaf) | Apache-2.0 | Swing 主题 |
| [MigLayout 11.4.2](https://github.com/mikaelgrev/miglayout) | BSD-3-Clause | Swing 布局 |
| [JUnit 5.13.4](https://github.com/junit-team/junit5) | EPL-2.0 | 自动化测试 |
| [Temurin](https://adoptium.net/temurin/) | GPL-2.0 with Classpath Exception，随发行包附各组件声明 | 按需下载 JRE，不随 MSL 分发 |
| [Fabric Installer 1.1.2](https://github.com/FabricMC/fabric-installer) | Apache-2.0 | 校验后在安装暂存目录运行官方安装器 |
| [Minecraft](https://www.minecraft.net/eula) | Minecraft EULA | 自 Mojang 下载，启动前显式确认 |
| [Paper](https://github.com/PaperMC/Paper) | 仓库包含多种许可，遵守其项目许可及 Minecraft EULA | 从 Paper 官方下载服务按需获取，未随 JAR 分发 |

SQLite、OSHI、XChart、Lucide、RSyntaxTextArea、SnakeYAML、SLF4J 和 Logback 等随对应功能的实现引入。指定参考项目的仓库状态、SPDX 和部分源码核查收录于 [REFERENCES.md](REFERENCES.md)。没有复制指定参考项目源码。MSL 自身许可证待权利人确认，当前只交付私有开发构建。

- 资源查询及安装使用 Modrinth v2 官方公开 API 和 Modrinth CDN。安装保留原资源自身的许可要求。MSL 不内置下载到的 JAR。[Modrinth API](https://docs.modrinth.com/api/)
