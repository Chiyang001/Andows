# Windows PowerShell 5.1. Run against the built Android 15 executable.
param([string]$App='bin\core\Andows.exe')
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$stage=Join-Path (Resolve-Path .cache).Path ('desktop-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item -LiteralPath $App -Destination "$stage\Andows.exe"
New-Item -ItemType File -Path "$stage\Andows.runtime" | Out-Null
# LoadFile preserves the installation path and holds the executable until exit.
$asm=[Reflection.Assembly]::LoadFile("$stage\Andows.exe")
$engine=$asm.GetType('Andows.Engine')
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$data=$engine.GetField('Data').GetValue($null)
if($data -ne "$stage\AndowsData" -or !$engine.GetField('CoreEdition',$flags).GetValue($null)){throw 'Expected an isolated Core build'}
$port=$engine.GetProperty('CoreServerPort',$flags).GetValue($null)
$check=$engine.GetMethod('CheckCoreServer',$flags)
$name=[Diagnostics.Process]::GetCurrentProcess().ProcessName
foreach($address in [Net.IPAddress]::Loopback,[Net.IPAddress]::IPv6Loopback){
    if($address.Equals([Net.IPAddress]::IPv6Loopback) -and ![Net.Sockets.Socket]::OSSupportsIPv6){continue}
    $listener=[Net.Sockets.TcpListener]::new($address,$port)
    try{
        $listener.Start()
        $err=$null
        try{$check.Invoke($null,$null)}catch{$err=$_.Exception.GetBaseException()}
        if(!$err){throw 'Occupied ADB port accepted'}
        $message=$engine.GetMethod('UserMessage',$flags).Invoke($null,@($err))
        if(!$message.Contains("TCP $port") -or !$message.Contains("PID $PID") -or !$message.Contains($name)){throw $message}
        if($engine.GetMethod('OwnListener',$flags).Invoke($null,@($port,$PID)) -ne $address.Equals([Net.IPAddress]::Loopback)){
            throw 'Device ownership must require an IPv4 loopback listener'
        }
        "Verified $address port conflict with $name PID $PID on $port"
    }finally{$listener.Stop()}
    $check.Invoke($null,$null)
}

$config="$data\android15\vms\AndowsPlayer-15.0-0\configs"
if($engine.GetProperty('RootEnabled',$flags).GetValue($null)){throw 'Root must default to off'}
foreach($enabled in $false,$true,$false){
    $engine.GetMethod('SetRoot',$flags).Invoke($null,@($enabled))
    $engine.GetMethod('ConfigureCore',$flags).Invoke($null,$null)
    $vm=(Get-Content -LiteralPath "$config\vm_config.json" -Raw -Encoding UTF8 | ConvertFrom-Json).vm
    $settings=(Get-Content -LiteralPath "$config\customer_config.json" -Raw -Encoding UTF8 | ConvertFrom-Json).setting
    if($vm.root -ne $enabled.ToString() -or $settings.other_setting.root_mode -ne [string][int]$enabled){
        throw 'Root preference did not reach both Android 15 configuration files'
    }
}
'Verified Root default and both directions on an existing device configuration'

$entryType=$asm.GetType('Andows.Entry')
foreach($key in '15+com.mumu.store','15+2+com.netease.mumu.cloner','15+com.mumu.shared.sdk','15+com.nemu.nlp','15+com.mumu.acc','15+com.nemu.oaidmanager','15+com.mumu.store.other','15+app.lawnchair','32+com.mumu.store'){
    $entry=[Activator]::CreateInstance($entryType,@($key))
    $factory=$entryType.GetProperty('FactoryEntry',[Reflection.BindingFlags]'NonPublic,Instance').GetValue($entry)
    if($factory -ne ($key -notin '15+com.mumu.store.other','15+app.lawnchair','32+com.mumu.store')){throw "Incorrect factory app filter: $key"}
}
$group=New-Item -ItemType Directory -Path "$data\android15\nx_device\15.0\shell\resources"
Set-Content -LiteralPath "$group\local.txt" -Value 'preserve'
$asm.GetType('Andows.Provision').GetMethod('RemoveLegacyShellFiles',$flags).Invoke($null,@($data))
if(!(Test-Path -LiteralPath "$group\local.txt")){throw 'Modified directory deleted'}
'Verified exact factory component filtering and preservation of unknown resources'

# Redirect shell links to the fixture before exercising real WScript shortcuts.
$desktopType=$asm.GetType('Andows.Desktop')
$testDesktop=(New-Item -ItemType Directory -Path "$stage\Desktop").FullName
$homeField=$desktopType.GetField('Home',$flags)
$homeField.SetValue($null,$testDesktop)
if($homeField.GetValue($null) -ne $testDesktop){throw 'Cannot isolate Windows shortcuts'}
$automatic=$engine.GetProperty('AutoShortcuts',$flags)
$autoLink=$entryType.GetMethod('AutoLink',[Reflection.BindingFlags]'NonPublic,Instance')
if(!$automatic.GetValue($null)){throw 'Existing installations must default to automatic links'}
foreach($key in '15+top.andows.test','15+2+top.andows.test','32+top.andows.test','top.andows.test'){
    $item=[Activator]::CreateInstance($entryType,@($key))
    $item.Hash='test'
    $item.Save()
    $automatic.SetValue($null,$false)
    $autoLink.Invoke($item,$null)
    if($item.Shortcut){throw 'Disabled automatic link was created'}
    $item.Link()
    $path=$item.Shortcut
    if((Split-Path $path) -ne $testDesktop -or !$desktopType.GetMethod('Owns').Invoke($null,@($path,$key))){throw 'Manual link failed'}
    $autoLink.Invoke($item,$null)
    if(!(Test-Path -LiteralPath $path)){throw 'Existing link was removed'}
    Remove-Item -LiteralPath $path
    $item=[Activator]::CreateInstance($entryType,@($key))
    $autoLink.Invoke($item,$null)
    if(Test-Path -LiteralPath $path){throw 'Manually deleted shortcut was recreated'}
    $automatic.SetValue($null,$true)
    $autoLink.Invoke($item,$null)
    if(!(Test-Path -LiteralPath $path)){throw 'Re-enabling automatic links failed'}
    $item.Forget()
}
'Verified shortcut defaults, opt-out, manual creation, deletion and re-enabling across profiles'

# Two off-screen native windows use the same process name in different folders.
$screenDir=New-Item -ItemType Directory -Path "$data\engine\screen"
Add-Type -OutputType WindowsApplication -OutputAssembly "$screenDir\scrcpy.exe" -ReferencedAssemblies System.Windows.Forms,System.Drawing -TypeDefinition @'
using System;
using System.Windows.Forms;
class TestWindow:Form {
    protected override bool ShowWithoutActivation {get{return true;}}
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
    [STAThread] static void Main(){
        var form=new TestWindow{Text="Andows test",StartPosition=FormStartPosition.Manual,Left=-9000,Top=-9000};
        form.Shown+=delegate{ShowWindow(form.Handle,8);};
        var timer=new Timer{Interval=15000};
        timer.Tick+=delegate{form.Close();};
        timer.Start();
        Application.Run(form);
    }
}
'@
Copy-Item -LiteralPath "$screenDir\scrcpy.exe" -Destination "$stage\scrcpy.exe"
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class WindowTest {
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr window,int msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr window,IntPtr region);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int x,int y,int right,int bottom);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
    public static int Region(IntPtr window){
        var region=CreateRectRgn(0,0,0,0);
        try{return GetWindowRgn(window,region);}finally{DeleteObject(region);}
    }
}
'@
$property=$engine.GetProperty('BossKeyEnabled',$flags)
$keyType=$asm.GetType('Andows.BossKey')
$active=$keyType.GetProperty('Active',$flags)
function Assert-TestVisibility([bool]$Expected){
    for($i=0;$i -lt 50;$i++){
        if([WindowTest]::IsWindowVisible($own) -eq $Expected){break}
        Start-Sleep -Milliseconds 20
    }
    if([WindowTest]::IsWindowVisible($own) -ne $Expected -or ![WindowTest]::IsWindowVisible($other)){throw "Window visibility expected $Expected for Andows only"}
}
$first=$second=$null
$windows=@()
try{
    foreach($exe in "$screenDir\scrcpy.exe","$stage\scrcpy.exe"){
        $p=Start-Process -FilePath $exe -PassThru -WindowStyle Hidden
        $windows+=$p
        for($i=0;$i -lt 100 -and !$p.MainWindowHandle.ToInt64();$i++){Start-Sleep -Milliseconds 30;$p.Refresh()}
        if(!$p.MainWindowHandle.ToInt64()){throw 'Missing test window'}
    }
    $own=$windows[0].MainWindowHandle
    $other=$windows[1].MainWindowHandle
    Assert-TestVisibility $true
    $shape=$asm.GetType('Andows.WindowShape')
    if($shape.GetMethod('SetWindowRgn',$flags)){throw 'Custom frame region fallback detected'}
    $before=[WindowTest]::Region($own)
    $shape.GetMethod('Enable',$flags).Invoke($null,@($own))
    if([WindowTest]::Region($own) -ne $before){throw 'Captioned window region changed'}
    'Verified the native frame has no custom rounding region'
    if($property.GetValue($null)){throw 'Unexpected default hotkey'}
    $property.SetValue($null,$true)
    $first=[Activator]::CreateInstance($keyType,$true)
    $second=[Activator]::CreateInstance($keyType,$true)
    if(!$active.GetValue($null)){throw 'Release Ctrl+Alt+H before running this test'}
    [void][WindowTest]::SendMessage($first.Handle,0x312,[IntPtr]1,[IntPtr]0)
    Assert-TestVisibility $false
    $windows[0].Refresh()
    if($engine.GetMethod('ScreenHandle',$flags).Invoke($null,@($windows[0].PSObject.BaseObject)) -ne $own){throw 'Hidden screen identity lost'}
    [void][WindowTest]::SendMessage($first.Handle,0x312,[IntPtr]1,[IntPtr]0)
    Assert-TestVisibility $true
    $first.Dispose()
    $first=$null
    $keyType.GetMethod('Refresh',[Reflection.BindingFlags]'NonPublic,Instance').Invoke($second,$null)
    [void][WindowTest]::SendMessage($second.Handle,0x312,[IntPtr]1,[IntPtr]0)
    Assert-TestVisibility $false
    $second.Dispose()
    $second=$null
    Assert-TestVisibility $true
    if($active.GetValue($null)){throw 'Hotkey still registered'}
    'Verified hotkey dispatch, registration handoff, restoration and installation isolation'
}finally{
    if($first){$first.Dispose()}
    if($second){$second.Dispose()}
    $property.SetValue($null,$false)
    foreach($p in $windows){
        if(!$p.HasExited){[void]$p.CloseMainWindow();[void]$p.WaitForExit(1500)}
        $p.Dispose()
    }
}
