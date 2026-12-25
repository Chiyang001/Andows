Unicode true
RequestExecutionLevel user
ManifestDPIAware true
!include "MUI2.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!define REGKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Andows"
!define SITE "https://github.com/Chiyang001/Andows"
!ifdef LEGACY
!define APP "..\bin\win7\Andows.exe"
!define EDITION "Win7 兼容版离线"
!define VARIANT "Win7-Offline"
!define PAYLOAD "内置 Android 13 和兼容引擎。请预留至少 20 GB 空间。"
!define MAIN_DESC "安装 Andows、安卓运行环境与开始菜单入口。已有的应用和数据会保留。"
!define REQUIREMENTS "需要 Windows 7 SP1 x64、.NET Framework 4.8、通用 CRT 和处理器虚拟化。请预先安装 Google AEHD 1.7 或适用的 Intel HAXM。安装程序不安装驱动。"
!define DATA_DIR "AndowsWin7"
!else
!define DATA_DIR "Andows"
!ifdef CORE
!define APP "..\bin\core\Andows.exe"
!define EDITION "Android 15 内置版"
!define VARIANT "Android15"
!define PAYLOAD "内置 Android 15 和 Andows 桌面，无需另装模拟器。安装 APK 或 APKs 时自动匹配环境，所需的其他组件经确认后下载。"
!define MAIN_DESC "安装 Andows、Android 15 与开始菜单入口。已有的应用和数据会保留。"
!define REQUIREMENTS "请预留至少 8 GB 空间。需要 x64 Windows 10 或 11 和处理器虚拟化。缺少系统驱动和服务时，首次启动会请求管理员权限安装共享组件。"
!else
!define REQUIREMENTS "请预留至少 16 GB 空间。需要 x64 Windows 10 或 11、处理器虚拟化及 Windows 虚拟机监控程序平台。安装向导不会更改系统功能。"
!ifdef ONLINE
!define APP "..\bin\online\Andows.exe"
!define EDITION "在线"
!define VARIANT "Online"
!define PAYLOAD "轻量版内置窗口组件。首次打开 APK 时，经你确认后从国内镜像下载约 1.88 GiB 的 Android 14 运行组件。已有完整环境可直接复用。"
!define MAIN_DESC "安装主程序与开始菜单入口。首次运行安卓应用时按需联网下载组件。"
!else
!define APP "..\bin\Andows.exe"
!define EDITION "离线"
!define VARIANT "Offline"
!define PAYLOAD "已内置 Android 14 系统、模拟器和窗口组件，可全程离线安装。"
!define MAIN_DESC "安装 Andows、安卓运行环境与开始菜单入口。已有的应用和数据会保留。"
!endif
!endif
!endif
!getdllversion "${APP}" V
!define VER "${V1}.${V2}.${V3}"
Name "Andows"
Caption "Andows ${VER} ${EDITION}安装向导"
!ifndef OUTPUT_DIR
!define OUTPUT_DIR "..\dist"
!endif
OutFile "${OUTPUT_DIR}\Andows-Setup-${VER}-x64-${VARIANT}.exe"
InstallDir "$LOCALAPPDATA\Programs\Andows"
InstallDirRegKey HKCU "${REGKEY}" "InstallLocation"
SetCompressor lzma
BrandingText "Andows   ·   炽阳001"
VIProductVersion "${VER}.0"
VIAddVersionKey "CompanyName" "炽阳001"
VIAddVersionKey "ProductName" "Andows"
VIAddVersionKey "FileDescription" "Andows 安装向导"
VIAddVersionKey "FileVersion" "${VER}"
VIAddVersionKey "ProductVersion" "${VER}"
VIAddVersionKey "LegalCopyright" "© 2026 炽阳001"
!define MUI_ICON "..\bin\Andows.ico"
!define MUI_UNICON "..\bin\Andows.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "..\.cache\branding\wizard.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "..\.cache\branding\wizard.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "..\.cache\branding\header.bmp"
!define MUI_HEADERIMAGE_UNBITMAP "..\.cache\branding\header.bmp"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "在 Windows 上打开安卓应用"
!define MUI_WELCOMEPAGE_TEXT "Andows ${VER} 将仅为当前用户安装。$\r$\n$\r$\n${PAYLOAD}$\r$\n$\r$\n${REQUIREMENTS}"
!insertmacro MUI_PAGE_WELCOME
!define MUI_COMPONENTSPAGE_TEXT_TOP "可在设置中开启静默自启动。右键系统托盘图标，选择「退出 Andows」可关闭所有 Andows 窗口和后台设备。"
!insertmacro MUI_PAGE_COMPONENTS
!define MUI_DIRECTORYPAGE_TEXT_TOP "程序、内置安卓环境、应用数据和下载缓存将一起存放在所选目录。建议选择空间充足的本地磁盘。检测到旧环境时，可选择迁移数据。"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "Andows 已安装"
!define MUI_FINISHPAGE_TEXT "把 APK 或 APKs 拖进 Andows，或点击「打开安装包」。$\r$\n$\r$\n如果双击仍由其他程序打开，请在 Windows 的「打开方式」中选择 Andows，并设为始终使用。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\Andows.exe"
!define MUI_FINISHPAGE_RUN_TEXT "立即打开 Andows"
!define MUI_FINISHPAGE_LINK "查看快速开始与兼容性说明"
!define MUI_FINISHPAGE_LINK_LOCATION "${SITE}#readme"
!insertmacro MUI_PAGE_FINISH
!ifdef CORE
!define MUI_UNCONFIRMPAGE_TEXT_TOP "请先从托盘退出 Andows。卸载会移除程序和快捷方式，保留 AndowsData 目录及共享文件。$\r$\n$\r$\n虚拟化服务和驱动可能供其他程序使用，将予以保留。"
!else
!define MUI_UNCONFIRMPAGE_TEXT_TOP "将移除 Andows 程序和快捷方式。安卓环境、应用数据及共享文件会保留。$\r$\n$\r$\n请先关闭安卓应用，在 Andows 设置中关闭环境，然后退出主窗口。"
!endif
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Function .onInit
!ifdef LEGACY
    ${IfNot} ${RunningX64}
    ${OrIfNot} ${IsWin7}
    ${OrIfNot} ${AtLeastServicePack} 1
        MessageBox MB_OK|MB_ICONSTOP "此兼容版专用于 Windows 7 SP1 x64。Windows 10/11 请使用普通版。" /SD IDOK
        Abort
    ${EndIf}
    ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
    ${If} $0 < 528040
        MessageBox MB_OK|MB_ICONSTOP "请先安装 Microsoft .NET Framework 4.8，然后重新运行安装程序。" /SD IDOK
        Abort
    ${EndIf}
    IfFileExists "$SYSDIR\ucrtbase.dll" +3
        MessageBox MB_OK|MB_ICONSTOP "请先安装 Windows 7 通用 C 运行库更新 KB2999226，然后重试。" /SD IDOK
        Abort
!else
    ${IfNot} ${RunningX64}
    ${OrIfNot} ${AtLeastWin10}
        MessageBox MB_OK|MB_ICONSTOP "Andows 需要 x64 Windows 10 或 Windows 11。" /SD IDOK
        Abort
    ${EndIf}
!endif
FunctionEnd

!macro CheckClosed
    IfFileExists "$INSTDIR\Andows.exe" 0 done
    check:
    ClearErrors
    FileOpen $0 "$INSTDIR\Andows.exe" a
    IfErrors busy
    FileClose $0
    Goto done
    busy:
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "请右键托盘图标选择「退出 Andows」。若使用旧版，请先关闭安卓应用，在设置中点击「关闭环境」，再退出主窗口。确认安装目录可写后重试。" /SD IDCANCEL IDRETRY check
    Abort
    done:
!macroend

Section "Andows 主程序" Main
    SectionIn RO
    ReadRegStr $0 HKCU "${REGKEY}" "InstallLocation"
    ${If} $0 != $INSTDIR
        ; Check the new destination before offering to remove an old launcher.
        IfFileExists "$INSTDIR\Andows.exe" occupied
        IfFileExists "$INSTDIR\Andows.runtime" occupied
        IfFileExists "$INSTDIR\AndowsSupport.exe" occupied
        IfFileExists "$INSTDIR\Uninstall.exe" occupied
        IfFileExists "$INSTDIR\Andows-LICENSE.txt" occupied
        IfFileExists "$INSTDIR\THIRD-PARTY-NOTICES.md" occupied
        IfFileExists "$INSTDIR\LICENSE-scrcpy.txt" occupied
        ClearErrors
        CreateDirectory "$INSTDIR"
        IfErrors failed
        GetTempFileName $R6 "$INSTDIR"
        IfErrors failed
        Delete "$R6"
    ${EndIf}
    ${If} $0 != ""
    ${AndIf} $0 != $INSTDIR
        ReadRegStr $1 HKCU "${REGKEY}" "UninstallString"
        StrCmp $1 '"$0\Uninstall.exe"' 0 changeFailed
        IfFileExists "$0\Uninstall.exe" 0 changeFailed
        MessageBox MB_YESNO|MB_DEFBUTTON2|MB_ICONQUESTION "原程序安装在 $0。更换目录需要先卸载旧程序，原有安卓数据会保留。请关闭安卓环境和 Andows。$\r$\n$\r$\n现在运行旧版卸载程序吗？完成后可选择迁移数据。" /SD IDNO IDYES changeLocation
        Abort
        changeLocation:
        StrCpy $R5 "$0"
        ClearErrors
        ExecWait '"$R5\Uninstall.exe" _?=$R5' $1
        IfErrors changeFailed
        StrCmp $1 "0" 0 changeFailed
        ReadRegStr $0 HKCU "${REGKEY}" "InstallLocation"
        StrCmp $0 "" 0 changeFailed
        Delete "$R5\Uninstall.exe"
        RMDir "$R5"
        Goto changeDone
        changeFailed:
        MessageBox MB_ICONSTOP|MB_OK "原版本仍在使用或卸载未完成。请先在 Windows 已安装的应用中确认原版本的状态，原有安卓数据会保留。" /SD IDOK
        Abort
        changeDone:
    ${EndIf}
    ${If} $0 == ""
        IfFileExists "$SMPROGRAMS\Andows\Andows.lnk" occupied free
        occupied:
        MessageBox MB_ICONSTOP|MB_OK "安装目录或开始菜单中已有同名文件。请先确认原有文件的位置。" /SD IDOK
        Abort
        free:
    ${EndIf}
    !insertmacro CheckClosed
    ; Use a unique staging folder on the selected drive, including the large ZIP files.
    CreateDirectory "$INSTDIR"
    ClearErrors
    GetTempFileName $R2 "$INSTDIR"
    IfErrors failed
    Delete "$R2"
    CreateDirectory "$R2"
    IfErrors failed
    SetOutPath "$R2"
    File "${APP}"
    StrCpy $R3 "$INSTDIR\${DATA_DIR}Data"
    StrCpy $R4 ""
    IfSilent 0 +2
        StrCpy $R4 "--silent"
    DetailPrint "正在准备环境目录 $R3"
    ClearErrors
    ExecWait '"$R2\Andows.exe" --setup-data "$R3" $R4' $0
    IfErrors failed
    StrCmp $0 "0" prepared
    SetOutPath "$INSTDIR"
    Delete "$R2\Andows.exe"
    RMDir "$R2"
    StrCmp $0 "2" busyEnv
    Abort
    prepared:
!ifndef ONLINE
    SetCompress off
    DetailPrint "正在释放窗口组件和安卓模拟器…"
    File "..\.cache\scrcpy.zip"
!ifdef CORE
    DetailPrint "正在释放 Android 15 设备引擎和出厂镜像…"
    File "..\.cache\core.zip"
!else
!ifdef LEGACY
    File "..\.cache\adb-win7.zip"
    File "..\.cache\emulator-win7.zip"
    DetailPrint "正在释放 Android 13 系统镜像…"
    File "..\.cache\android33r15.zip"
!else
    File "..\.cache\emulator.zip"
    DetailPrint "正在释放 Android 14 系统镜像…"
    File "..\.cache\android.zip"
!endif
!endif
    SetCompress auto
    DetailPrint "正在校验并解压安卓环境，请稍候…"
    ClearErrors
    ExecWait '"$R2\Andows.exe" --setup-environment "$R3"' $0
    IfErrors 0 +2
        StrCpy $0 "1"
!ifdef CORE
    Delete "$R2\core.zip"
!else
!ifdef LEGACY
    Delete "$R2\android33r15.zip"
    Delete "$R2\emulator-win7.zip"
    Delete "$R2\adb-win7.zip"
!else
    Delete "$R2\android.zip"
    Delete "$R2\emulator.zip"
!endif
!endif
    Delete "$R2\scrcpy.zip"
!endif
    SetOutPath "$INSTDIR"
    Delete "$R2\Andows.exe"
    RMDir "$R2"
    StrCmp $0 "0" ready
    StrCmp $0 "2" busyEnv failed
    busyEnv:
    MessageBox MB_ICONSTOP|MB_OK "请先在 Andows 设置中关闭安卓环境，再重新安装。" /SD IDOK
    Abort
    failed:
    MessageBox MB_ICONSTOP|MB_OK "无法准备安卓环境。请确认安装目录可写、安装盘空间充足、安装包完整，并查看 $INSTDIR\${DATA_DIR}Data\Andows.log。" /SD IDOK
    Abort
    ready:
    File "${APP}"
!ifdef CORE
    File /oname=AndowsSupport.exe "..\.cache\core-support.exe"
!endif
    File /oname=Andows.runtime "..\installer\Andows.runtime"
    File /oname=Andows-LICENSE.txt "..\LICENSE"
    File "..\THIRD-PARTY-NOTICES.md"
    File "..\LICENSE-scrcpy.txt"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateDirectory "$SMPROGRAMS\Andows"
    CreateShortcut "$SMPROGRAMS\Andows\Andows.lnk" "$INSTDIR\Andows.exe"
    WriteRegStr HKCU "${REGKEY}" "DisplayName" "Andows"
    WriteRegStr HKCU "${REGKEY}" "DisplayVersion" "${VER}"
    WriteRegStr HKCU "${REGKEY}" "Publisher" "炽阳001"
    WriteRegStr HKCU "${REGKEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "Software\Andows" "${DATA_DIR}Data" "$R3"
    WriteRegStr HKCU "${REGKEY}" "DisplayIcon" "$INSTDIR\Andows.exe,0"
    WriteRegStr HKCU "${REGKEY}" "URLInfoAbout" "${SITE}"
    WriteRegStr HKCU "${REGKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "${REGKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    WriteRegDWORD HKCU "${REGKEY}" "NoModify" 1
    WriteRegDWORD HKCU "${REGKEY}" "NoRepair" 1
SectionEnd

Section "创建桌面快捷方式" Desktop
    ExecWait '"$INSTDIR\Andows.exe" --setup-desktop' $0
    ${If} $0 != 0
        MessageBox MB_ICONEXCLAMATION|MB_OK "无法创建桌面快捷方式，可从开始菜单打开 Andows。" /SD IDOK
    ${EndIf}
SectionEnd

Section /o "用 Andows 双击打开 APK 和 APKs" Apk
    ExecWait '"$INSTDIR\Andows.exe" --setup-apk' $0
    ${If} $0 != 0
        MessageBox MB_ICONEXCLAMATION|MB_OK "可在主界面点击「启用双击打开」重新关联。" /SD IDOK
    ${EndIf}
SectionEnd
!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
    !insertmacro MUI_DESCRIPTION_TEXT ${Main} "${MAIN_DESC}"
    !insertmacro MUI_DESCRIPTION_TEXT ${Desktop} "在桌面添加 Andows 入口。已有同名快捷方式时使用其他名称。"
    !insertmacro MUI_DESCRIPTION_TEXT ${Apk} "尝试将 APK 和 APKs 的打开方式改为 Andows。Windows 可能需要你手动确认。"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
    ReadRegStr $0 HKCU "${REGKEY}" "InstallLocation"
    ${If} $0 != $INSTDIR
        Abort
    ${EndIf}
    !insertmacro CheckClosed
    IfFileExists "$INSTDIR\Andows.exe" 0 removed
    ExecWait '"$INSTDIR\Andows.exe" --setup-clean' $0
    ${If} $0 != 0
        MessageBox MB_ICONSTOP|MB_OK "无法清理快捷方式或 APK 关联。请关闭应用后重试。" /SD IDOK
        Abort
    ${EndIf}
    removed:
    Delete "$SMPROGRAMS\Andows\Andows.lnk"
    RMDir "$SMPROGRAMS\Andows"
    Delete "$INSTDIR\Andows.exe"
!ifdef CORE
    Delete "$INSTDIR\AndowsSupport.exe"
!endif
    Delete "$INSTDIR\Andows.runtime"
    Delete "$INSTDIR\Andows-LICENSE.txt"
    Delete "$INSTDIR\THIRD-PARTY-NOTICES.md"
    Delete "$INSTDIR\LICENSE-scrcpy.txt"
    Delete "$INSTDIR\Uninstall.exe"
    DeleteRegKey HKCU "${REGKEY}"
    RMDir "$INSTDIR"
SectionEnd
