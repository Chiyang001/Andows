<p align="center"><img src="docs/andows.png" width="96" height="96" alt="Andows"><img src="docs/divider.png" width="48" height="96" alt="｜"><a href="https://space.bilibili.com/404891612"><img src="docs/developer.png" width="96" height="96" alt="炽阳001 的哔哩哔哩主页"></a></p>
<h1 align="center">Andows</h1>
<p align="center"><strong>双击 APK，在 Windows 桌面上打开安卓应用。</strong></p>
<p align="center">
  <a href="https://github.com/Chiyang001/Andows/releases/latest"><img alt="下载最新版本" src="https://img.shields.io/github/v/release/Chiyang001/Andows?style=flat-square&amp;label=Andows&amp;color=08755D"></a>
  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-146C94?style=flat-square">
  <img alt="Android 14" src="https://img.shields.io/badge/Android-14-347751?style=flat-square">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/License-MIT-50655E?style=flat-square"></a>
</p>
<p align="center">
  <a href="https://github.com/Chiyang001/Andows/releases/download/v0.1.0/Andows-Setup-0.1.0-x64-Offline.exe"><strong>下载离线版</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/Chiyang001/Andows/releases/download/v0.1.0/Andows-Setup-0.1.0-x64-Online.exe"><strong>下载轻量版</strong></a>
  &nbsp; · &nbsp; <a href="#快速开始">快速开始</a>
  &nbsp; · &nbsp; <a href="#从源码构建">从源码构建</a>
  &nbsp; · &nbsp; <a href="https://github.com/Chiyang001/Andows/issues">反馈问题</a>
</p>

Andows 把安卓应用放进独立的 Windows 窗口。第一次打开 APK 时，它会安装并启动应用。以后可以从桌面快捷方式、任务栏或「我的应用」直接打开，再次打开相同的 APK 也会复用已有安装。

<p align="center"><img src="docs/home.png" width="640" alt="Andows 主界面，顶部可拖入 APK，下方可搜索和打开已安装的应用"></p>

## 快速开始

**两个版本任选其一。** 两者使用同一套 Android 14 环境，已安装的应用和数据可沿用。

| Windows x64 安装包 | 大小 | 如何准备安卓环境 |
| --- | ---: | --- |
| [离线版 · Offline](https://github.com/Chiyang001/Andows/releases/download/v0.1.0/Andows-Setup-0.1.0-x64-Offline.exe) | 1.89 GiB | 内置系统镜像、模拟器、ADB 和窗口组件，下载后可断网安装并打开本地 APK。 |
| [轻量版 · Online](https://github.com/Chiyang001/Andows/releases/download/v0.1.0/Andows-Setup-0.1.0-x64-Online.exe) | 约 442 KiB | 仅安装主程序。已有完整环境可直接使用，首次缺少组件时经确认从 GitHub 和 Google 下载，合计约 1.89 GiB。 |

轻量版支持分段续传和 SHA-256 校验。下载中断后，重新打开应用即可继续。如果无法访问下载源，可直接覆盖安装离线版。应用自身的登录、播放等在线功能仍需网络。

1. **准备电脑。** 使用 x64 版 Windows 10 或 11，开启处理器虚拟化和「Windows 虚拟机监控程序平台」。首次准备请在系统盘预留至少 **13 GB**，大型游戏需要更多空间。
2. **安装 Andows。** 下载上表任一安装包，按中文向导安装。需要双击启动时，勾选「用 Andows 双击打开 APK」。
3. **打开第一个应用。** 双击来源可信的 APK，或将它拖到 Andows 窗口。首次打开会在本机创建虚拟设备并初始化简体中文环境，等待时间取决于电脑性能。
4. **固定到任务栏。** 应用打开后，右键任务栏上的应用图标，选择「固定到任务栏」。在安卓窗口内，鼠标右键用于返回。

> 如果双击仍打开其他程序，请右键 APK，选择「打开方式」→「选择其他应用」→ Andows →「始终」。也可以在主窗口右下角点击「启用双击打开」。

## 日常使用

| 想做什么 | 在哪里操作 |
| --- | --- |
| 快速找到应用 | 在「我的应用」中搜索名称或包名，通过应用旁的菜单管理快捷方式或卸载。 |
| 登录后直接使用 | 打开「设置 → 开机自启动」。下次登录时会静默启动本机的安卓环境，不显示主窗口或托盘图标。 |
| 在两端传文件 | 打开「设置 → 共享目录」。默认连接 Windows 文档下的 `Andows 共享` 与安卓内部存储的 `Download/Andows`。 |
| 释放后台资源 | 关闭所有安卓应用窗口，在「设置」中点击「关闭环境」。平时关闭窗口后，安卓环境会保持在线并在空闲时降低功耗。 |

共享目录会双向同步新增和修改的文件，删除只在操作的一端生效。更换电脑端目录后，请以设置里显示的安卓端路径为准。建议选择专用文件夹，也可以随时停止共享。

## 兼容性与反馈

Andows 使用 Android 14 x86_64 虚拟环境和独立虚拟显示器。程序会根据主机资源分配处理器和内存，优先传输最近的画面，并降低后台窗口的编码频率。

- 优先使用完整的 **x86_64** 或 **arm64-v8a** APK。仅含 32 位原生库的应用、缺少必要分包的 APK 可能无法安装。
- ARM 转译、应用自身的设备检查和图形要求都可能影响运行。部分大型游戏、视频和音乐应用仍可能卡顿或退出。
- [提交问题](https://github.com/Chiyang001/Andows/issues/new) 时请附上应用版本、Windows 版本、处理器、显卡和复现步骤。可从设置打开日志文件夹，分享前请隐去个人路径和账号信息。

<details>
<summary><strong>更新与卸载</strong></summary>

先关闭安卓应用，在设置中关闭环境并退出主窗口，再运行新版安装程序。卸载可从 Windows「已安装的应用」进入。卸载会保留 `%LOCALAPPDATA%\Andows` 中的运行环境和应用数据，也会保留共享文件。

</details>

## 从源码构建

在 Windows x64 上使用 PowerShell 7 和 .NET Framework 4.8。将 JDK 21 的 `java`、`javac`、`jar` 和 `keytool` 加入 PATH。

需要 Android SDK Platform 35 和 36.1、Build-Tools 35.0.0 与 37.0.0。SDK 默认路径为 `%LOCALAPPDATA%\Android\Sdk`，也可以通过 `ANDROID_HOME` 指定。首次构建会从 GitHub 下载并校验 scrcpy 5.1 的源码。

```powershell
git clone https://github.com/Chiyang001/Andows.git
Set-Location Andows
.\build.ps1 -Bridge
```

上面的命令只生成主程序。如果电脑上已经装有 Andows 运行环境，可以直接运行 `bin\Andows.exe`。首次使用请通过以下任一安装包准备环境。

使用 NSIS 3 构建中文安装包，输出目录为 `dist\`。构建离线版时会获取三个原始组件，后续复用 `.cache\` 下通过 SHA-256 校验的压缩包。轻量版跳过这一步，安装后按需调用 Windows 自带的 `curl.exe` 下载。构建脚本不会读取已安装应用和虚拟机的用户数据。公开分发前，请确认具备[第三方组件](THIRD-PARTY-NOTICES.md)的分发权限。如果编译器不在 PATH 或默认安装位置，通过 `-MakeNSIS` 指定 `makensis.exe` 的完整路径。

```powershell
.\installer\build.ps1          # 离线版
.\installer\build.ps1 -Online  # 轻量版
```

<details>
<summary><strong>运行本地测试</strong></summary>

```powershell
.\build.ps1 -Tests
.\tests\verify.ps1
.\tests\ui.ps1
.\tests\recovery.ps1
.\tests\sharing.ps1
```

这些脚本会生成测试 APK，检查应用元数据、窗口布局、启动恢复和目录同步。打包后可用 `.\tests\offline.ps1` 在独立虚拟设备中验证解压、首次引导和飞行模式下的 APK 安装与启动。轻量版可用 `.\tests\online.ps1` 验证分段续传、解压及环境复用，添加 `-Full` 可从零下载全部组件。连接运行中安卓环境的性能测试见 [tests/frames.ps1](tests/frames.ps1)。

</details>

## 许可证与致谢

Andows 的原创代码采用 [MIT 许可证](LICENSE)。感谢 [scrcpy](https://github.com/Genymobile/scrcpy) 和 [Android Emulator](https://developer.android.com/studio/run/emulator) 项目。相关组件及许可证见[第三方声明](THIRD-PARTY-NOTICES.md)。

<p align="center"><a href="https://space.bilibili.com/404891612">炽阳001 · 哔哩哔哩</a> &nbsp; · &nbsp; <a href="https://github.com/Chiyang001?tab=repositories">GitHub</a></p>
