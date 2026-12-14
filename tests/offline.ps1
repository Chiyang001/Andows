# Standalone hardware smoke test. Uses a fresh AVD on a dedicated port.
param([string]$App='bin\Andows.exe',[int]$Port=5592)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$apk=(Resolve-Path '.cache\测试 应用1.apk').Path
if($Port -lt 5554 -or $Port -gt 5680 -or $Port%2 -or $Port -in 5582,5586){throw 'Invalid test port'}
if([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port | Where-Object {$_ -in $Port,($Port+1)}){throw 'Busy port'}
$id='AndowsTest'+[Guid]::NewGuid().ToString('N').Substring(0,12)
$dest=Join-Path ([IO.Path]::GetTempPath()) $id
if(Test-Path $dest){throw 'Existing folder'}
$serial="emulator-$Port"
$root="$dest\engine"
$adb="$root\screen\adb.exe"
$vm=$null
$envNames='ANDROID_HOME','ANDROID_SDK_ROOT','ANDROID_AVD_HOME','ANDROID_SERIAL','ADB_SERVER_SOCKET','ANDROID_ADB_SERVER_PORT'
$previous=@{}
foreach($name in $envNames){$previous[$name]=[Environment]::GetEnvironmentVariable($name);Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue}
try {
    # Exercise the same ZIP reader as the installed application, even from pwsh 7.
    & "$env:windir\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -File "$PSScriptRoot\framework-install.ps1" -App $App -Destination $dest
    if($LASTEXITCODE){throw 'Framework extraction failed'}
    'Verified and extracted offline archives'
    $env:ANDROID_HOME=$env:ANDROID_SDK_ROOT=$root
    $env:ANDROID_AVD_HOME="$dest\avd"
    $dir="$dest\avd\$id.avd"
    New-Item -ItemType Directory -Force $dir|Out-Null
    $legacy=Test-Path "$root\system-images\android-33"
    $api=if($legacy){'33'}else{'34'}
    $graphics=if($legacy){'-gpu swiftshader_indirect -feature -Vulkan'}else{'-no-metrics -gpu host'}
    $bios=if($legacy){'-sysdir ../system-images/android-33/google_apis/x86_64 -qemu -L lib/pc-bios'}else{''}
    [IO.File]::WriteAllText("$dir\config.ini",[IO.File]::ReadAllText("$dest\config.ini").Replace('=Andows',"=$id").Replace('android-34',"android-$api").Replace('48G','10G'))
    [IO.File]::WriteAllText("$dest\avd\$id.ini","avd.ini.encoding=UTF-8`npath=$dir`ntarget=android-$api`n")
    & $adb start-server
    if($LASTEXITCODE){throw 'ADB unavailable'}
    $start=[Diagnostics.Stopwatch]::StartNew()
    $vm=Start-Process "$root\emulator\emulator.exe" -WorkingDirectory "$root\emulator" -WindowStyle Hidden -ArgumentList "-avd $id -port $Port -no-window -no-boot-anim $graphics -no-snapshot -memory 3072 -cores 4 -no-audio -dns-server 127.0.0.1 $bios" -PassThru -RedirectStandardOutput '.cache\offline-test.log' -RedirectStandardError '.cache\offline-test.err'
    $ready=$false
    for($i=0;$i -lt 300;$i++){
        Start-Sleep -Seconds 1
        if($vm.HasExited){throw "Emulator exit $($vm.ExitCode)"}
        if(!((& $adb devices) -match "^$serial\s+device")){continue}
        if((& $adb -s $serial emu avd name |Select-Object -First 1) -ne $id){throw 'Device mismatch'}
        if((& $adb -s $serial shell getprop sys.boot_completed) -eq '1'){$ready=$true;break}
    }
    if(!$ready){throw 'Boot timeout'}
    "Booted in $([int]$start.Elapsed.TotalSeconds) s"
    & $adb -s $serial shell 'cmd connectivity airplane-mode enable; wm dismiss-keyguard'
    if((& $adb -s $serial shell settings get global airplane_mode_on) -ne '1'){throw 'Offline switch failed'}
    & $adb -s $serial push "$dest\bridge.jar" /data/local/tmp/andows-fast1.jar
    $locale=& $adb -s $serial shell 'chmod 444 /data/local/tmp/andows-fast1.jar; CLASSPATH=/data/local/tmp/andows-fast1.jar app_process / top.andows.Bridge locale'
    if($locale -notcontains 'LOCALE=zh-CN'){throw 'Locale setup failed'}
    if(!((& $adb -s $serial install --no-incremental $apk) -contains 'Success')){throw 'Offline install failed'}
    $open=& $adb -s $serial shell 'am start -W -n top.andows.probe1/top.andows.test.Probe'
    if(!($open -contains 'Status: ok')){throw ($open -join ' ')}
    "Android $(& $adb -s $serial shell getprop ro.build.version.release), $locale, airplane mode, APK launched"
    $open
} finally {
    if($vm -and !$vm.HasExited -and ((& $adb -s $serial emu avd name | Select-Object -First 1) -eq $id)){
        & $adb -s $serial emu kill
        $null=$vm.WaitForExit(20000)
    }
    foreach($name in $envNames){
        if($null -eq $previous[$name]){Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue}
        else{[Environment]::SetEnvironmentVariable($name,$previous[$name])}
    }
    # The launcher may still have a child holding emulator.exe after emu kill.
    # Only wait on helpers started from this uniquely named test folder.
    if($vm -and $vm.HasExited){
        $helpers=Get-Process -Name emulator,qemu*,netsimd,crashpad_handler,adb -ErrorAction SilentlyContinue |
            Where-Object { $_.Path -and $_.Path.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase) }
        foreach($child in $helpers){$null=$child.WaitForExit(30000)}
    }
    if((!$vm -or $vm.HasExited) -and (Test-Path $dest)){
        $check=Get-Item -LiteralPath $dest
        if($check.FullName -eq $dest -and !$check.LinkType -and $check.Name -match '^AndowsTest[a-f0-9]{12}$'){
            for($attempt=1;$attempt -le 10;$attempt++){
                try{Remove-Item -LiteralPath $check.FullName -Recurse -Force;break}
                catch{if($attempt -eq 10){throw};Start-Sleep -Seconds 2}
            }
        }
    }
}
