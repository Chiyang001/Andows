Unicode true
RequestExecutionLevel admin
SilentInstall silent
AutoCloseWindow true
Name "Andows 安卓虚拟化支持"
VIProductVersion "0.2.0.0"
VIAddVersionKey "ProductName" "Andows"
VIAddVersionKey "FileDescription" "Andows 安卓虚拟化支持"
VIAddVersionKey "FileVersion" "0.2.0"
VIAddVersionKey "ProductVersion" "0.2.0"
VIAddVersionKey "LegalCopyright" "© 2026 炽阳001"
OutFile "..\.cache\core-support.exe"
Icon "..\bin\Andows.ico"
SetCompressor /SOLID lzma
!include "x64.nsh"
!ifndef HV
!error "Pass the verified hypervisor staging directory as /DHV=..."
!endif
!define SERVER "Software\Classes\CLSID\{50859a2f-a5dd-4fcd-b107-ff2a37b33e4a}\LocalServer32"
!define DRIVER "SYSTEM\CurrentControlSet\Services\MuMuNxSup"

; Elevated setup uses only its own embedded files and a fixed protected location.
; Never replace/unregister a shared driver or install optional network adapters.
Section
    SetRegView 64
    StrCpy $INSTDIR "$PROGRAMFILES64\MuMuNxVbox"
    ReadRegStr $0 HKLM "${SERVER}" ""
    StrCmp $0 "" register
    StrCmp $0 '"$INSTDIR\Hypervisor\MuMuNxSVC.exe"' driver conflict
    register:
    IfFileExists "$INSTDIR\Hypervisor\*.*" conflict
    SetOutPath "$INSTDIR\Hypervisor"
    File "${HV}\*.dll"
    File "${HV}\*.r0"
    File "${HV}\*.fd"
    File "${HV}\MuMuNxVMMR0.*"
    File "${HV}\MuMuNxSVC.exe"
    File "${HV}\MuMuNxHeadless.exe"
    File "${HV}\VBoxNet*.exe"
    ExecWait '"$OUTDIR\MuMuNxSVC.exe" /RegServer' $0
    IfErrors failed
    StrCmp $0 0 0 failed
    ExecWait '"$WINDIR\Sysnative\regsvr32.exe" /s "$OUTDIR\VBoxC.dll"' $0
    IfErrors failed
    StrCmp $0 0 0 failed
    ExecWait '"$WINDIR\Sysnative\regsvr32.exe" /s "$OUTDIR\VBoxProxyStub.dll"' $0
    IfErrors failed
    StrCmp $0 0 0 failed
    driver:
    ReadRegStr $0 HKLM "${DRIVER}" "ImagePath"
    StrCmp $0 "" install done
    install:
    IfFileExists "$INSTDIR\LoadedDrivers\*.*" conflict
    SetOutPath "$INSTDIR\LoadedDrivers"
    File "${HV}\api-*.dll"
    File "${HV}\msvc*.dll"
    File "${HV}\vc*.dll"
    File "${HV}\concrt140.dll"
    File "${HV}\ucrtbase.dll"
    File "${HV}\VBoxRT.dll"
    File "${HV}\MuMuNxSup.*"
    File "${HV}\SUPInstall.exe"
    File "${HV}\SUPUninstall.exe"
    ExecWait '"$OUTDIR\SUPInstall.exe"' $0
    IfErrors failed
    StrCmp $0 0 done failed
    conflict:
    SetErrorLevel 2
    Quit
    failed:
    SetErrorLevel 1
    Quit
    done:
    SetErrorLevel 0
SectionEnd
