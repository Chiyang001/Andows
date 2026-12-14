# 第三方组件

Andows 的原创代码使用 MIT 许可证。以下组件保留各自的许可证和使用条款。

- [scrcpy 5.1](https://github.com/Genymobile/scrcpy/tree/v5.1) 由 Genymobile 及贡献者开发，采用 Apache License 2.0。Andows 在构建时校验源码，修改虚拟显示捕获、OpenGL 绘制、控制和视频编码逻辑，并加入最新帧调度。改动见 `src/screen/`。内嵌的 Android 端 JAR 包含上游 LICENSE，安装目录另附 [Apache License 2.0](LICENSE-scrcpy.txt)。
- Windows 端 scrcpy、ADB 和所需动态库均随离线安装包提供。各组件的许可证见安装后的 `%LOCALAPPDATA%\Andows\engine\screen` 目录及 [scrcpy 项目](https://github.com/Genymobile/scrcpy)。
- Windows 10/11 版使用 Android Emulator 37.3.10（构建号 16970787）和 Android 14 Google APIs x86_64 镜像。轻量版从 Google、GitHub 和 SourceForge 提取相同版本的组件，校验分片和完整文件。
- Win7 兼容版使用 [Android Emulator 32.1.11](https://developer.android.com/studio/emulator_archive)（构建号 9536276）、Platform-Tools 33.0.3 和 Android 13 Google APIs x86_64 镜像（`x86_64-33_r15.zip`）。组件保存在 `%LOCALAPPDATA%\AndowsWin7\engine`。此包不附带虚拟化驱动。
- 各组件的声明文件见运行环境里的 `emulator`、`platform-tools`、`screen` 和 `system-images` 目录。项目的 MIT 许可证不适用于这些组件，也不授予再分发 Google 专有组件的权利。使用前请阅读并遵守 [Android SDK 条款](https://developer.android.com/studio/terms) 和相关组件条款。
- 主界面截图中的第三方应用名称与图标归各自权利人所有，仅用于演示。Andows 未附带这些应用。
