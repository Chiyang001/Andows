# 第三方组件

Andows 的原创代码使用 MIT 许可证。以下组件保留各自的许可证和使用条款。

- [scrcpy 5.1](https://github.com/Genymobile/scrcpy/tree/v5.1) 由 Genymobile 及贡献者开发，采用 Apache License 2.0。Andows 在构建时校验源码，修改虚拟显示捕获、OpenGL 绘制、控制和视频编码逻辑，并加入最新帧调度和电脑输入法支持。改动见 `src/screen/`。内嵌的 Android 端 JAR 包含上游 LICENSE，安装目录另附 [Apache License 2.0](LICENSE-scrcpy.txt)。
- Windows 端 scrcpy、ADB 和所需动态库均随离线安装包提供。各组件的许可证见安装目录下的 `AndowsData\engine\screen` 目录及 [scrcpy 项目](https://github.com/Genymobile/scrcpy)。
- Android 15 内置版使用网易授权的设备引擎、渲染组件、虚拟化组件和出厂镜像。相关组件及商标权利归各自权利人所有，适用单独的授权条款。Andows 安卓桌面源码位于 `src/home/`。
- Windows 10/11 兼容环境使用 Android Emulator 37.3.10（构建号 16970787）和 Android 14 Google APIs x86_64 镜像。轻量版从 Google、GitHub 和 SourceForge 提取相同版本的组件，校验分片和完整文件。
- 可选的 [Google Play 系统镜像](https://developer.android.com/studio/run/managing-avds) 来自 Google Android SDK 仓库。Android 11 使用 API 30 revision 10，Android 16 使用 API 36 revision 7。两者均在用户确认后按需下载，安装包只包含校验信息。Google 服务框架、Google Play 服务和 Play 商店归 Google 所有。
- Win7 兼容版使用 [Android Emulator 32.1.11](https://developer.android.com/studio/emulator_archive)（构建号 9536276）、Platform-Tools 33.0.3 和 Android 13 Google APIs x86_64 镜像（`x86_64-33_r15.zip`）。组件保存在安装目录下的 `AndowsWin7Data\engine`。此包不附带虚拟化驱动。
- 各组件的声明文件见运行环境里的 `emulator`、`platform-tools`、`screen` 和 `system-images` 目录。项目的 MIT 许可证不适用于这些组件，也不授予再分发 Google 专有组件的权利。使用前请阅读并遵守 [Android SDK 条款](https://developer.android.com/studio/terms) 和相关组件条款。
- 主界面截图中的第三方应用名称与图标归各自权利人所有，仅用于演示。Andows 未附带这些应用。
