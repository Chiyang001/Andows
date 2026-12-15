param([switch]$CheckStartupToggle,[string]$App='bin\Andows.exe',[switch]$CheckExit)
$ErrorActionPreference='Stop'
# The bundled device reads its NAT map with .NET Framework's System.Web.Extensions.
if($PSVersionTable.PSEdition -eq 'Core'){
    $options=@('-NoProfile','-ExecutionPolicy','Bypass','-File',$PSCommandPath,'-App',$App)
    if($CheckStartupToggle){$options+='-CheckStartupToggle'}
    if($CheckExit){$options+='-CheckExit'}
    & powershell.exe @options
    if($LASTEXITCODE){throw 'Background integration test failed'}
    return
}
Set-Location (Split-Path $PSScriptRoot)
$app=(Resolve-Path $App).Path
$assembly=[Reflection.Assembly]::LoadFile($app)
$desktop=$assembly.GetType('Andows.Desktop')
$prop=$desktop.GetProperty('AutoStart')
if($CheckStartupToggle){
    $run='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    $original=(Get-Item -Path $run).GetValue('Andows')
    if($null -ne $original){throw 'Refusing to change an existing startup entry'}
    try{
        $prop.SetValue($null,$true)
        if(!$prop.GetValue($null) -or (Get-ItemPropertyValue -Path $run -Name Andows) -cne ('"'+$app+'" --startup')){throw 'Startup command incorrect'}
    }finally{
        $prop.SetValue($null,$false)
    }
    if($prop.GetValue($null) -or $null -ne ((Get-Item -Path $run).GetValue('Andows'))){throw 'Startup command not removed'}
    'Verified startup command and restored prior state'
}
$engine=$assembly.GetType('Andows.Engine')
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$ready=if($engine.GetField('CoreEdition',$flags).GetValue($null)){
    $assembly.GetType('Andows.Provision').GetProperty('CoreReady',$flags)
}else{$assembly.GetType('Andows.Provision').GetProperty('Ready')}
if(!$ready.GetValue($null)){throw 'Finish initial setup before testing'}
$folder=Split-Path $app
function Get-InstallProcesses {
    Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($folder+'\',[StringComparison]::OrdinalIgnoreCase) }
}
if($CheckExit -and (!(Test-Path -LiteralPath "$folder\Andows.runtime") -or (Get-InstallProcesses))){
    throw 'CheckExit requires an idle, isolated installation'
}
$watch=[Diagnostics.Stopwatch]::StartNew()
$p=Start-Process -FilePath $app -ArgumentList '--startup' -WindowStyle Hidden -PassThru
while(!$p.WaitForExit(25)){
    $p.Refresh()
    if($p.MainWindowHandle -ne [IntPtr]::Zero){throw 'Unexpected startup window'}
    if($watch.Elapsed.TotalSeconds -gt 100){throw 'Startup timed out'}
}
"Background startup $($watch.ElapsedMilliseconds) ms"
if($p.ExitCode -ne 0 -or !$assembly.GetType('Andows.Engine').GetMethod('Available').Invoke($null,@())){throw 'Android offline'}
Start-Sleep -Milliseconds 1300
$guards=@(Get-CimInstance Win32_Process -Filter "Name='Andows.exe'" | Where-Object { $_.ExecutablePath -eq $app -and $_.CommandLine -match ' --guard$' })
if($guards.Count -ne 1 -or (Get-Process -Id $guards[0].ProcessId).MainWindowHandle -ne [IntPtr]::Zero){throw 'Expected one background guard'}
if(!('AndowsTests.TrayIcon' -as [type])){
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace AndowsTests {
    public static class TrayIcon {
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left,Top,Right,Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct IconId { public uint Size; public IntPtr Window; public uint Id; public Guid Guid; }
        delegate bool Callback(IntPtr window, IntPtr state);
        [DllImport("user32.dll")] static extern bool EnumWindows(Callback c,IntPtr state);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window,out int pid);
        [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref IconId id,out Rect rect);
        public static bool Exists(int pid){
            bool found=false;
            EnumWindows((h,unused)=>{
                int owner; GetWindowThreadProcessId(h,out owner);
                if(owner!=pid)return true;
                var key=new IconId{Size=(uint)Marshal.SizeOf(typeof(IconId)),Window=h,Id=1};
                Rect rect;
                found=Shell_NotifyIconGetRect(ref key,out rect)>=0;
                return !found;
            },IntPtr.Zero);
            return found;
        }
    }
}
'@
}
if(![AndowsTests.TrayIcon]::Exists($guards[0].ProcessId)){throw 'No notification icon for the guard'}
'Verified online state, silent background guard and tray icon'
if($CheckExit){
    $exit=Start-Process -FilePath $app -ArgumentList '--quit' -WindowStyle Hidden -PassThru -Wait
    if($exit.ExitCode){throw 'Exit request failed'}
    $watch.Restart()
    while(Get-InstallProcesses){
        if($watch.Elapsed.TotalSeconds -gt 60){throw 'Background processes survived tray exit'}
        Start-Sleep -Milliseconds 500
    }
    'Verified complete background shutdown'
}
