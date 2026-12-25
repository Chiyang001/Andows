<p align="center"><img src="docs/andows.png" width="96" height="96" alt="Andows"><img src="docs/divider.png" width="48" height="96" alt="｜"><a href="https://space.bilibili.com/404891612"><img src="docs/developer.png" width="96" height="96" alt="炽阳001 的哔哩哔哩主页"></a></p>
<h1 align="center">Andows</h1>
<p align="center"><strong>双击 APK 或 APKs，在 Windows 桌面上打开安卓应用。</strong></p>
<p align="center">
  <a href="https://github.com/Chiyang001/Andows/releases/latest"><img alt="下载最新版本" src="https://img.shields.io/github/v/release/Chiyang001/Andows?style=flat-square&amp;label=Andows&amp;color=08755D"></a>
  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-146C94?style=flat-square">
  <img alt="Android 15" src="https://img.shields.io/badge/Android-15-347751?style=flat-square">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/License-MIT-50655E?style=flat-square"></a>
</p>
<p align="center">
  <a href="https://github.com/Chiyang001/Andows/releases/download/v0.2.0/Andows-Setup-0.2.0-x64-Android15.exe"><strong>下载 v0.2.0 · Windows 10/11 x64</strong></a>
  &nbsp; · &nbsp; <a href="#快速开始">快速开始</a>
  &nbsp; · &nbsp; <a href="#从源码构建">从源码构建</a>
  &nbsp; · &nbsp; <a href="https://github.com/Chiyang001/Andows/issues">反馈问题</a>
</p>

Andows 把安卓应用放进独立的 Windows 窗口。第一次打开安装包时，它会安装并启动应用。以后可以从桌面快捷方式、任务栏或「我的应用」直接打开，再次打开相同的安装包也会复用已有安装。

**v0.2.0 内置 Android 15 和 Andows 桌面。** 可以并排打开多个应用，也可以在右侧栏点击「应用分身」，为同一个应用创建独立的登录空间和带编号的桌面快捷方式。

### Android 15 内置版（Windows 10/11 x64）

请在安装盘预留至少 8 GB 空间。选择安装目录后，设备引擎、出厂镜像和独立数据盘保存在 `AndowsData\android15`。首次使用时如缺少 Windows 共享虚拟化驱动及 COM 服务，会提示以管理员权限安装到系统盘。卸载 Andows 会保留共享组件和安卓数据。引擎运行时可能连接厂商服务，系统也会在用户目录中保留少量配置和日志。

点击主窗口的「启动 Android 桌面」或运行 `Andows.exe --desktop`，可进入随包的 Andows 桌面，搜索应用、返回主页和切换最近任务。默认窗口按工作区的实际像素缩放，单独记录横屏和竖屏的手动调整。从 Andows、Windows 快捷方式或安卓桌面打开的第三方应用各用一个窗口，重新打开会切回已有窗口。系统设置和文件管理器仍在安卓桌面中打开。首次启动或从旧版升级后，Andows 会先确认默认桌面可用，再从独立设备的当前用户中移除 7 个原厂预装组件。这些操作仅作用于 Andows 的独立设备。

内置版默认运行 x86_64、x86、ARM64 和无原生库的应用。纯 ARM32 应用自动转到 Android 11。要求 Android 16 或明确依赖 Google Maps 系统库的应用会按架构匹配 Google Play 环境。升级应用时优先沿用满足新版本要求的已有安装。首次使用 Google Play 环境时，经确认从国内镜像下载约 435 MiB 运行组件及对应系统镜像。设备和账号数据各自独立。

<p align="center"><img src="docs/home-020.png" width="640" alt="Andows 主界面，顶部可拖入 APK，下方可搜索和打开已安装的应用"></p>

## 快速开始

[下载 Android 15 内置版（约 1.35 GiB）](https://github.com/Chiyang001/Andows/releases/download/v0.2.0/Andows-Setup-0.2.0-x64-Android15.exe) · [SHA-256 校验清单](https://github.com/Chiyang001/Andows/releases/download/v0.2.0/SHA256SUMS.txt) · [v0.2.0 更新说明](https://github.com/Chiyang001/Andows/releases/tag/v0.2.0)

升级前请先保存应用内的工作，右键托盘图标选择「退出 Andows」。如果旧版没有托盘图标，请在设置中关闭安卓环境，再退出主窗口。Android 15 和旧版 Android 14 使用不同的虚拟设备，应用和登录状态各自独立。

<details>
<summary>旧版下载 · v0.1.1 的 Android 14 版和 Windows 7 实验版</summary>

以下安装包可在 [v0.1.1 发布页](https://github.com/Chiyang001/Andows/releases/tag/v0.1.1) 下载。Android 14 的离线版和轻量版共用环境，请预留至少 16 GB 空间。

| Windows x64 安装包 | 大小 | 如何准备安卓环境 |
| --- | ---: | --- |
| Windows 10/11 · Offline | 1.89 GiB | 内置 Android 14、模拟器、ADB 和窗口组件，可断网安装并打开本地 APK。 |
| Windows 10/11 · Online | 约 0.5 MiB | 仅安装主程序。已有完整环境可直接使用，首次缺少组件时经确认下载，合计约 1.89 GiB。 |
| Windows 7 SP1 · Win7-Offline | 约 1.77 GiB | 实验性兼容版，内置 Android 13 和旧版引擎，使用软件渲染，需单独准备虚拟化驱动。 |

v0.1.1 使用旧版下载器。如果本机下载旧版组件遇到网络错误，建议改用本页顶部的 v0.2.0 更新包。

</details>

1. **准备电脑。** 使用 Windows 10/11 x64，在安装盘预留至少 **8 GB**，大型游戏和多个分身需要更多空间。请在 UEFI / BIOS 中开启处理器虚拟化。安装后可通过「设置 → 检测与修复」检查硬件加速。
2. **安装 Andows。** 运行下载的 EXE，按中文向导安装。需要双击启动时，在安装向导中勾选文件关联，或在主窗口点击「启用双击打开」。
3. **打开第一个应用。** 将来源可信的 APK 或 APKs 拖到 Andows 窗口，也可以点击「打开安装包」。首次打开会在本机创建虚拟设备并初始化简体中文环境，等待时间取决于电脑性能。
4. **固定到任务栏。** 应用打开后，右键任务栏上的应用图标，选择「固定到任务栏」。在安卓窗口内，鼠标右键用于返回。

> 如果双击仍打开其他程序，请分别右键对应类型的文件，选择「打开方式」→「选择其他应用」→ Andows →「始终」。

### 下载 Google Play 和模拟器组件

首次使用 Android 11 或 Android 16 时，Andows 会显示所需空间和下载进度。下载器只连接[内置清单](installer/cn-nodes.txt)中的中国大陆 CDN 节点，将文件分成 4 MiB 的分段，最多同时传输 24 段。节点按实测速度和负载分配任务。每段和完整安装文件都经过 SHA-256 校验。

下载中断后重新打开原应用即可续传。已经校验通过的分段保存在安装目录下的 `AndowsData\downloads`。遇到全部节点不可用时，程序会保留进度并提示稍后重试，不会切到境外下载源。

下载器直接连接清单内的 IP，禁用代理和重定向，保留 HTTPS 证书校验。Android 11 的 Windows 镜像在这些节点使用 `dl.google.com` 虚拟主机，其余在线组件使用 `googledownloads.cn`。两者都不通过域名解析选择连接地址。此设置只覆盖 Andows 的组件下载，Google 账号登录、Play 商店和其他安卓应用的联网取决于各自的服务与用户网络。

### 内置版的运行组件和卸载范围

源码版已移除原厂消息中心、网页助手、脚本编辑器、调试入口及独立维护工具的界面资源。使用重新构建的安装包覆盖安装时，会核对旧资源的文件名和内容，只清理与旧版原包一致的资源。原厂应用不再显示在安卓桌面、最近任务和「我的应用」中。

关闭应用窗口后，虚拟设备会保留在后台。若要停止设备，请右键托盘图标选择「退出 Andows」。卸载会保留 `AndowsData` 中的安卓环境、应用和数据。虚拟化服务和驱动可能由其他程序共用，也会保留。Windows 可以显示运行组件原有的文件名和数字签名。

### 共享组件安装中断后如何恢复

如果 v0.2.0 提示「已存在其他版本的虚拟化组件」，请退出托盘中的 Andows，重新下载上方更新后的安装包，选择原安装目录覆盖安装。已有应用和数据会保留。

点击「启动 Android 桌面」，或打开「设置 → 模拟器设置 → 检测与修复」。确认管理员授权后，Andows 会核对共享组件，补齐缺失文件，继续注册服务和安装驱动。与本版一致的残留文件可直接复用，无需另下 B 类修复工具。

检测到不同版本、未知文件或其他注册路径时，程序会停止并保留原文件。请勿手动删除共享驱动。若仍无法启动，请在「设置 → 软件设置 → 环境与日志目录」查看 Andows.log 中的虚拟化支持组件退出码，反馈时附上错误代码和系统架构。

### 桌面快捷方式

源码版默认在打开应用和创建分身时添加桌面快捷方式。若不希望删除的图标再次出现，请在「设置 → 软件设置」中关闭「自动创建桌面快捷方式」。立即生效，保留已有图标。之后仍可从「我的应用」旁的菜单手动创建，或固定到任务栏。安装向导中的桌面快捷方式选项只管 Andows 主程序。

### 应用分身

在 Android 15 内置版的原应用或分身窗口右侧，每点一次「应用分身」（双窗口加号），Andows 都会新建并打开一个独立窗口，在「我的应用」中添加带编号的图标，并按快捷方式设置决定是否添加桌面图标。各应用独立编号，原应用算 1 号，分身从 2 号开始。卸载后空出的编号可以再次使用，其他分身不会因此改号。

双击已有快捷方式会回到对应分身。升级前创建的分身仍用原来的快捷方式，编号为 2。实际能同时运行多少个分身取决于 Android 用户上限、可用内存和磁盘空间。

原应用和分身共用安装包版本，登录状态和应用私有数据各自保存。首次使用分身需要单独登录。可在「我的应用」中单独卸载任一项。部分应用限制在虚拟屏幕或分身资料中运行。Google Play 环境和系统应用不提供分身按钮。

### 播放视频与关闭窗口

Android 15 内置版在安装时为 H.264（AVC）选择软件解码。原有的硬件解码器声明会让部分播放器出现绿屏和数秒一次的画面更新。此设置对这台安卓设备内的所有应用生效，播放高清视频时可能增加 CPU 占用。窗口编码与其他视频格式保持原样。

- **播放视频**　普通应用独立窗口按可用内存选择传输分辨率，Android 15 下使用 24 毫秒的显示缓冲。安卓设备分辨率和应用内的视频清晰度设置保持原值。直接启动游戏时保留低延迟模式。
- **最小化**　应用继续运行。需要后台播放时请最小化，能否持续播放还取决于应用本身。
- **关闭窗口**　点 × 或按 Alt+F4 会停止对应的第三方应用和它的后台服务，未保存的内容可能丢失。原应用和分身可以独立关闭。桌面和系统服务保留运行，退出整个环境请使用托盘菜单。

### 安装位置与数据迁移

新版安装器把运行组件、虚拟设备、应用记录、下载分片、APKs 临时文件和日志都放在安装目录下。例如安装到 `D:\Andows` 时，数据位于 `D:\Andows\AndowsData`。离线安装所用的压缩包也在所选盘临时展开。可通过「设置 → 软件设置 → 环境与日志目录」查看实际路径。Windows 自身的临时文件、快捷方式和用户单独选择的共享目录仍由各自的位置管理。

换盘时先在设置中关闭环境并退出主窗口。向导会询问是否运行旧版卸载程序，再询问是否迁移已识别的旧环境。选择迁移时，同盘直接移动，跨盘先逐文件校验再清理原文件。请为迁移预留足够空间。选择保留时会在新位置建立独立环境。已存在的两套环境不会合并。静默安装不会自动搬走旧数据。未通过安装器部署的开发版仍兼容旧目录 `%LOCALAPPDATA%\Andows`。

### 窗口与运行环境

**老板键（源码版）**　在「设置 → 软件设置」开启老板键后，按 **Ctrl + Alt + H** 隐藏当前安装的 Andows 主窗口、安卓桌面和应用窗口，再按一次恢复。应用仍在运行，声音也可能继续播放。该快捷键默认关闭。安卓环境运行时，也可以右键托盘图标选择「隐藏 / 恢复所有窗口」。

- 独立应用底部有返回、主页和最近任务键。主页和最近任务在对应安卓设备的主屏显示，已有系统导航的主屏只保留原生导航。最大化时，侧栏默认停靠在右侧中间。长按约三分之一秒即可拖动，双击顶部短横条复位。收起后点击右侧边缘的箭头展开。
- 在 Android 15 的侧栏调整媒体音量或亮度时，安卓会显示原生滑条。连续点击音量键会合并调整，静音后再次点击可恢复原音量。悬停在相应按钮上可查看读数。
- **模拟器设置**排在第一位。内置版支持自定义 CPU 核数、内存、分辨率、屏幕密度、帧率上限和垂直同步。调整会自动保存，下次启动 Android 15 时生效。「恢复推荐值」仅重置性能与显示选项。
- **Root 权限**（Android 15 内置版）默认关闭。在「设置 → 模拟器设置」中打开「Root 权限」。如果安卓环境正在运行，请保存工作、关闭所有安卓窗口，再点同一页顶部的「关闭环境」。点击「启动 Android 桌面」，打开 **KernelSU → 超级用户**，只向信任的应用授权。关闭 Root 也需要重启安卓环境。此开关不影响 Google Play 设备。
- **ADB 调试**默认关闭。开启后可用本机的 adb devices 查看设备。关闭会断开默认 ADB 服务器上这台设备的连接并关闭安卓调试设置。安装、投屏和侧栏仍使用内部回环连接，本机直连端口仍可用。
- **软件设置**包含开机自启动、侧栏自动吸附、记住桌面窗口大小、共享目录及快捷操作。
- **中文输入**　点击安卓应用的输入框，用 Windows 中文输入法打拼音并选词。也可用 Ctrl+V 粘贴电脑上的文字。首次启动时，Andows 会在使用出厂键盘的环境里启用「Andows 电脑输入法」。原键盘仍保留，在安卓系统的输入法设置中可随时切换。正常退出后，Android 15 会记住你是否使用电脑输入法。
- 加速检测优先采用模拟器实测结果。检测失败时，向导会提示固件设置，或在确认并获得管理员权限后启用 Windows 虚拟机监控程序平台、修复已禁用的 Hypervisor 启动项。电脑需要手动重启。不会自动修改固件或关闭系统安全功能。

### 架构选择与 Google Play

以下是 Android 14 离线版、轻量版的架构选择规则。两种 Google Play 环境使用独立的数据盘，首次使用对应环境时询问是否从国内镜像下载 Google 官方系统镜像。轻量版和离线版都需要单独准备这些可选镜像。

| 打开的安装包 | 默认使用的环境 | 额外下载 |
| --- | --- | --- |
| 包含 x86_64 或没有原生库 | Android 14 标准环境 | 无 |
| 含 arm64-v8a 且不含 x86_64 | Android 16 Google Play，使用新版 ARM64 转译 | 约 1.79 GiB |
| 仅支持 32 位的 x86、armeabi-v7a 或 armeabi | Android 11 Google Play | 约 1.31 GiB |

- **使用谷歌三件套**。点击「设置 → 模拟器设置 → Google Play → 打开商店」。对应系统包含 Google 服务框架、Google Play 服务和 Play 商店。商店窗口显示该环境的安卓主屏，便于切换登录页面。通过商店安装应用后，在环境运行时点击「刷新应用」。
- **应用与账号**。打开安装包时自动匹配架构和系统版本。各设备需分别登录，账号和数据互相独立，「我的应用」会标注 Play 环境。
- **安装 APKs**。直接打开整个文件，保留原始签名。支持单一基础 APK 加配置或功能分包，以及单一通用 APK。Andows 根据设备支持的架构选择原生库，并一次提交其余资源分包。缺少基础包、混合应用、不同版本或重复分包会报错。含多套设备变体、特殊资源交付规则的归档请先用 [bundletool](https://developer.android.com/tools/bundletool) 导出设备专用包。
- **系统与资源限制**。32 位环境最高为 Android 11。多个环境同时运行会增加内存占用，资源不足时可在「设置」中关闭环境再打开目标应用。部分应用仍受 ARM 转译、设备认证、网络或图形要求影响。Google Play 的登录、下载及支付需要相应的账号与服务支持。

### Windows 7 SP1 兼容版

Win7 版的标准环境是 Android 13，商店选项只提供 Android 11 兼容环境。新增功能已通过编译，尚未在真实 Windows 7 设备验证。

仅面向 64 位 Windows 7 SP1，安装盘建议预留至少 20 GB。先安装 [.NET Framework 4.8](https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48) 和 [通用 C 运行库更新](https://support.microsoft.com/en-us/servicing/os/windows/2020/04/update-for-universal-c-runtime-in-windows)，开启 BIOS 虚拟化。按硬件选择 [Google AEHD 1.7](https://github.com/google/android-emulator-hypervisor-driver/releases/tag/v1.7) 或适用的 [Intel HAXM](https://github.com/intel/haxm/wiki/Installation-Instructions-on-Windows)，安装包不会修改系统驱动。Win7 无需开启 Windows 虚拟机监控程序平台。

旧版系统和引擎已停止维护。兼容版在 Win11 主机上通过了 Android 13 引导、中文初始化、测试 APK 安装及独立窗口测试，尚未在真实 Win7 设备上验收。需要 Android 14 或更新版本的应用无法在兼容版运行。兼容版数据独立存放在安装目录下的 AndowsWin7Data 文件夹。

## 日常使用

| 想做什么 | 在哪里操作 |
| --- | --- |
| 快速找到应用 | 在「我的应用」中搜索名称或包名，通过应用旁的菜单管理快捷方式或卸载。 |
| 登录后直接使用 | 打开「设置 → 软件设置 → 开机自启动」。下次登录时会静默启动本机的安卓环境，不显示主窗口，系统托盘会显示 Andows 图标。 |
| 在两端传文件 | 打开「设置 → 软件设置 → 共享目录」。默认连接 Windows 文档下的 `Andows 共享` 与安卓内部存储的 `Download/Andows`。 |
| 释放后台资源 | 右键系统托盘图标，选择「退出 Andows」关闭本次安装的窗口和后台设备。平时关闭窗口后，安卓环境会保持在线并在空闲时降低功耗。 |
| 打开后台窗口 | 双击托盘图标打开 Andows。也可以右键选择「启动 Android 桌面」。 |

共享目录会双向同步新增和修改的文件，删除只在操作的一端生效。更换电脑端目录后，请以设置里显示的安卓端路径为准。建议选择专用文件夹，也可以随时停止共享。

## 兼容性与反馈

Andows 使用 x86_64 虚拟环境和独立虚拟显示器。程序根据主机资源分配处理器和内存，首次创建设备时根据磁盘剩余空间设置数据分区，已有数据盘不会自动缩小。

启动时遇到图形错误或无法识别的提前退出，普通版会尝试软件渲染、关闭 Vulkan 与快照并限制资源用量，成功后记住设置。磁盘空间、运行库、虚拟化或端口问题会单独提示。仍无法启动时，在「设置 → 软件设置 → 环境与日志目录」查找 `Andows.log` 中本次的「引擎诊断」和「虚拟化检测」。单独的退出码 1 无法确定故障原因。

- 有多个版本可选时优先使用 **x86_64**。缺少必要分包时，请打开完整的 APKs 文件。
- ARM 转译、应用自身的设备检查和图形要求都可能影响运行。部分大型游戏、视频和音乐应用仍可能卡顿或退出。
- [提交问题](https://github.com/Chiyang001/Andows/issues/new) 时请附上应用版本、Windows 版本、处理器、显卡和复现步骤。可从设置打开日志文件夹，分享前请隐去个人路径和账号信息。

<details>
<summary><strong>更新与卸载</strong></summary>

右键托盘图标选择「退出 Andows」，再运行新版安装程序。旧版本请先关闭安卓应用，在设置中关闭环境并退出主窗口。卸载可从 Windows「已安装的应用」进入。卸载会保留安装目录下的运行环境和应用数据，也会保留共享文件。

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

使用 NSIS 3 构建中文安装包，每次成功构建后，`dist\` 仅保留本次的 Andows 安装包和 `SHA256SUMS.txt`，安装向导图片保存在 `.cache\branding`。离线版根据 `installer/archives.txt` 或 `installer/archives-win7.txt` 获取并校验组件，可复用 `.cache\` 中的压缩包。轻量版嵌入分片校验清单，使用 .NET 的 HTTPS 连接池下载。公开分发前，请确认具备[第三方组件](THIRD-PARTY-NOTICES.md)的分发权限。如果编译器不在 PATH 或默认安装位置，通过 `-MakeNSIS` 指定 `makensis.exe` 的完整路径。

```powershell
.\installer\build.ps1 -Core -CoreSource 'D:\Android15Engine'  # 替换为本机已授权的引擎目录
.\installer\build.ps1          # 离线版
.\installer\build.ps1 -Online  # 轻量版
.\installer\build.ps1 -Win7    # Win7 专用离线版
```

<details>
<summary><strong>运行本地测试</strong></summary>

```powershell
.\build.ps1 -Tests
.\tests\verify.ps1
.\tests\core.ps1             # 构建 Android 15 内置版后，检查归档、安装助手和桌面启动声明
.\tests\domestic-downloads.ps1      # 检查实际下载请求的目标、证书校验和重定向设置
.\tests\domestic-downloads.ps1 -Full  # 额外实测两种 Play 镜像和模拟器的下载、解压和复用，约 3.53 GiB
.\tests\host-support.ps1     # 在临时目录复现服务和驱动安装中断，模拟系统注册操作
.\tests\input.ps1 -Serial $serial -Adb $adb  # 在已安装测试应用 1 的本地测试设备上验证中文输入和粘贴
.\tests\video-apk.ps1 -FFmpeg $ffmpeg  # 生成含 1080p60 本地视频的测试 APK，启动时传入 --ez wide true 可测横屏
.\tests\apks.ps1             # 生成带签名的测试分包，检查架构选择和异常包处理
.\tests\apks.ps1 -Native     # 额外使用本地 Android NDK 编译四种架构的原生库
.\tests\ui.ps1
.\tests\recovery.ps1
.\tests\sharing.ps1
.\tests\offline.ps1 -App bin\win7\Andows.exe
.\tests\ui.ps1 -App bin\online\Andows.exe
.\tests\standby.ps1 -App 'D:\AndowsTest\Andows.exe' -CheckExit  # 仅在闲置的独立测试安装中验证静默启动、托盘和退出
```

这些脚本会生成测试 APK，检查应用元数据、窗口布局、启动恢复和目录同步。打包后可用 `.\tests\offline.ps1` 在独立虚拟设备中验证解压、首次引导和飞行模式下的 APK 安装与启动。轻量版可用 `.\tests\online.ps1` 验证分段续传、解压及环境复用，添加 `-Full` 可从零下载全部组件。连接运行中安卓环境的性能测试见 [tests/frames.ps1](tests/frames.ps1)。

</details>

### Android 15 打包说明

`-Core` 使用本地授权的 15.8.8.5893 设备组件及 152.0.50.004 镜像。仅收集指定程序文件和出厂磁盘，排除管理器、用户实例、运行配置与日志。构建时校验设备程序和驱动签名，安装时校验归档 SHA-256。安装器只在独立设备离线时更新系统盘内已知版本的 AVC 配置，先核对配置的 SHA-256，再校验写入结果。升级时保留系统盘的设备标识，应用数据盘不参与解码配置更新。更换镜像版本时应先运行 `tests/core.ps1` 核对解码器列表。安卓桌面和电脑输入法使用同一份本机签名密钥。首次构建时自动生成，后续更新请保留 `.cache\home\home.jks` 及对应的 Windows 用户密钥文件 `.cache\home\home.dpapi`。不要将密钥或引擎文件提交到源码仓库。

## 许可证与致谢

Andows 的原创代码采用 [MIT 许可证](LICENSE)。感谢 [scrcpy](https://github.com/Genymobile/scrcpy) 和 [Android Emulator](https://developer.android.com/studio/run/emulator) 项目。相关组件及许可证见[第三方声明](THIRD-PARTY-NOTICES.md)。

<p align="center"><a href="https://space.bilibili.com/404891612">炽阳001 · 哔哩哔哩</a> &nbsp; · &nbsp; <a href="https://github.com/Chiyang001?tab=repositories">GitHub</a></p>
