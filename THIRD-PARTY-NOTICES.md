# 第三方组件

Andows 的原创代码使用 MIT 许可证。以下组件保留各自的许可证和使用条款。

- [scrcpy 5.1](https://github.com/Genymobile/scrcpy/tree/v5.1) 由 Genymobile 及贡献者开发，采用 Apache License 2.0。Andows 在构建时校验源码，修改虚拟显示捕获、OpenGL 绘制、控制和视频编码逻辑，并加入最新帧调度。改动见 `src/screen/`。内嵌的 Android 端 JAR 包含上游 LICENSE，安装目录另附 [Apache License 2.0](LICENSE-scrcpy.txt)。
- Windows 端 scrcpy、ADB 和所需动态库均随离线安装包提供。各组件的许可证见安装后的 `%LOCALAPPDATA%\Andows\engine\screen` 目录及 [scrcpy 项目](https://github.com/Genymobile/scrcpy)。
- 离线包内置 Android Emulator（构建号 16970787）及 Android 14 Google APIs x86_64 系统镜像（修订版 14）。各自的 NOTICE 文件保存在运行环境的 `emulator` 和 `system-images/android-34/google_apis/x86_64` 目录。项目的 MIT 许可证不适用于这些组件，也不授予再分发 Google 专有组件的权利。使用前请阅读并遵守 [Android SDK 条款](https://developer.android.com/studio/terms) 和相关组件条款。
- 主界面截图中的第三方应用名称与图标归各自权利人所有，仅用于演示。Andows 未附带这些应用。
