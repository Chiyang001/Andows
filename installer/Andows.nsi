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
!define REQUIREMENTS "请预留至少 16 GB 空间。需要 x64 Windows 10 或 11、处理器虚拟化及 Windows 虚拟机监控程序平台。安装向导不会更改系统功能。"
!define DATA_DIR "Andows"
!ifdef ONLINE
!define APP "..\bin\online\Andows.exe"
!define EDITION "在线"
!define VARIANT "Online"
!define PAYLOAD "轻量版仅安装主程序。首次打开 APK 时，经你确认后下载约 1.89 GiB 的 Android 14 运行组件。已有完整环境可直接复用。"
!define MAIN_DESC "安装主程序与开始菜单入口。首次运行安卓应用时按需联网下载组件。"
!else
!define APP "..\bin\Andows.exe"
!define EDITION "离线"
!define VARIANT "Offline"
!define PAYLOAD "已内置 Android 14 系统、模拟器和窗口组件，可全程离线安装。"
!define MAIN_DESC "安装 Andows、安卓运行环境与开始菜单入口。已有的应用和数据会保留。"
!endif
!endif
!getdllversion "${APP}" V
!define VER "${V1}.${V2}.${V3}"
Name "Andows"
Caption "Andows ${VER} ${EDITION}安装向导"
OutFile "..\dist\Andows-Setup-${VER}-x64-${VARIANT}.exe"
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
!define MUI_WELCOMEFINISHPAGE_BITMAP "..\dist\wizard.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "..\dist\wizard.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "..\dist\header.bmp"
!define MUI_HEADERIMAGE_UNBITMAP "..\dist\header.bmp"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "在 Windows 上打开安卓应用"
!define MUI_WELCOMEPAGE_TEXT "Andows ${VER} 将仅为当前用户安装。$\r$\n$\r$\n${PAYLOAD}$\r$\n$\r$\n${REQUIREMENTS}"
!insertmacro MUI_PAGE_WELCOME
!define MUI_COMPONENTSPAGE_TEXT_TOP "选择日常使用方式。开机静默启动可在 Andows 设置中开启。"
!insertmacro MUI_PAGE_COMPONENTS
!define MUI_DIRECTORYPAGE_TEXT_TOP "选择 Andows 程序目录。安卓环境和应用数据将单独保存在 $LOCALAPPDATA\${DATA_DIR} 中。"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "Andows 已安装"
!define MUI_FINISHPAGE_TEXT "把 APK 拖进 Andows，或点击「打开 APK」。$\r$\n$\r$\n如果双击仍由其他程序打开，请在 Windows 的「打开方式」中选择 Andows，并设为始终使用。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\Andows.exe"
!define MUI_FINISHPAGE_RUN_TEXT "立即打开 Andows"
!define MUI_FINISHPAGE_LINK "查看快速开始与兼容性说明"
!define MUI_FINISHPAGE_LINK_LOCATION "${SITE}#readme"
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "将移除 Andows 程序和快捷方式。安卓环境、应用数据及共享文件会保留。$\r$\n$\r$\n请先关闭安卓应用，在 Andows 设置中关闭环境，然后退出主窗口。"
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
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "请关闭安卓应用，在 Andows 设置中点击「关闭环境」，再退出主窗口。确认安装目录可写后重试。" /SD IDCANCEL IDRETRY check
    Abort
    done:
!macroend

Section "Andows 主程序" Main
    SectionIn RO
    ReadRegStr $0 HKCU "${REGKEY}" "InstallLocation"
    ${If} $0 != ""
    ${AndIf} $0 != $INSTDIR
        MessageBox MB_ICONSTOP|MB_OK "请先卸载原有版本，再更换安装位置。应用数据会保留。" /SD IDOK
        Abort
    ${EndIf}
    ${If} $0 == ""
        IfFileExists "$SMPROGRAMS\Andows\Andows.lnk" occupied
        IfFileExists "$INSTDIR\Andows.exe" occupied
        IfFileExists "$INSTDIR\Uninstall.exe" occupied
        IfFileExists "$INSTDIR\Andows-LICENSE.txt" occupied
        IfFileExists "$INSTDIR\THIRD-PARTY-NOTICES.md" occupied
        IfFileExists "$INSTDIR\LICENSE-scrcpy.txt" occupied free
        occupied:
        MessageBox MB_ICONSTOP|MB_OK "安装目录或开始菜单中已有同名文件。请先确认原有文件的位置。" /SD IDOK
        Abort
        free:
    ${EndIf}
    !insertmacro CheckClosed
!ifndef ONLINE
    InitPluginsDir
    SetOutPath "$PLUGINSDIR"
    File "${APP}"
    SetCompress off
    DetailPrint "正在释放窗口组件和安卓模拟器…"
    File "..\.cache\scrcpy.zip"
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
    SetCompress auto
    DetailPrint "正在校验并解压安卓环境，请稍候…"
    ClearErrors
    ExecWait '"$PLUGINSDIR\Andows.exe" --setup-environment' $0
    IfErrors failed
    StrCmp $0 "0" ready
    StrCmp $0 "2" busyEnv failed
    busyEnv:
    MessageBox MB_ICONSTOP|MB_OK "请先在 Andows 设置中关闭安卓环境，再重新安装。" /SD IDOK
    Abort
    failed:
    MessageBox MB_ICONSTOP|MB_OK "无法安装离线组件。请确认系统盘空间充足、安装包完整，并查看 $LOCALAPPDATA\${DATA_DIR}\Andows.log。" /SD IDOK
    Abort
    ready:
!ifdef LEGACY
    Delete "$PLUGINSDIR\android33r15.zip"
    Delete "$PLUGINSDIR\emulator-win7.zip"
    Delete "$PLUGINSDIR\adb-win7.zip"
!else
    Delete "$PLUGINSDIR\android.zip"
    Delete "$PLUGINSDIR\emulator.zip"
!endif
    Delete "$PLUGINSDIR\scrcpy.zip"
!endif
    SetOutPath "$INSTDIR"
    File "${APP}"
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

Section /o "用 Andows 双击打开 APK" Apk
    ExecWait '"$INSTDIR\Andows.exe" --setup-apk' $0
    ${If} $0 != 0
        MessageBox MB_ICONEXCLAMATION|MB_OK "可在主界面点击「启用双击打开」重新关联。" /SD IDOK
    ${EndIf}
SectionEnd
!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
    !insertmacro MUI_DESCRIPTION_TEXT ${Main} "${MAIN_DESC}"
    !insertmacro MUI_DESCRIPTION_TEXT ${Desktop} "在桌面添加 Andows 入口。已有同名快捷方式时使用其他名称。"
    !insertmacro MUI_DESCRIPTION_TEXT ${Apk} "尝试将 APK 的打开方式改为 Andows。Windows 可能需要你手动确认。"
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
    Delete "$INSTDIR\Andows-LICENSE.txt"
    Delete "$INSTDIR\THIRD-PARTY-NOTICES.md"
    Delete "$INSTDIR\LICENSE-scrcpy.txt"
    Delete "$INSTDIR\Uninstall.exe"
    DeleteRegKey HKCU "${REGKEY}"
    RMDir "$INSTDIR"
SectionEnd
