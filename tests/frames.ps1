# Build with tests/frame-apk.ps1, install .cache/frames/frame.apk on the Andows
# test guest, then compare with -Server '' -Name old at the same resolution.
param([string]$Size="640x1152/256",[string]$Extra="--no-mouse-hover",[ValidateRange(5,500)][int]$Samples=24,[string]$Name="current",[string]$Server="bin\andows-screen.jar",[int]$WarmupMs=4500)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$screen="$env:LOCALAPPDATA\Andows\engine\screen"
$serial="emulator-5582"
if((& "$screen\adb.exe" -s $serial emu avd name | Select-Object -First 1).Trim() -ne 'Andows'){throw 'wrong device'}
if(!(& "$screen\adb.exe" -s $serial shell 'pm path top.andows.frameprobe')){throw 'Install frame.apk on the Andows test guest first'}
if($Name -notmatch '^[a-zA-Z0-9-]+$'){throw 'Invalid name'}
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /reference:System.Drawing.dll /out:.cache\frames\latency.exe tests\FrameLatency.cs
if($LASTEXITCODE){throw 'Failed to build latency test'}
$out="$PWD\.cache\frames\$Name.out"
$err="$PWD\.cache\frames\$Name.err"
$opts="-s $serial --new-display=$Size --vd-name=andows.top.andows.frameprobe --no-vd-system-decorations --start-app=top.andows.frameprobe --window-title=AndowsFrameProbe --no-audio --no-clipboard-autosync --video-codec-options=priority=0,latency=0,max-bframes=0 --window-width=332 --print-fps $Extra"
$vm=Get-Process qemu-system-x86_64-headless | Where-Object Path -eq "$env:LOCALAPPDATA\Andows\engine\emulator\qemu\windows-x86_64\qemu-system-x86_64-headless.exe"
if(@($vm).Count -ne 1){throw 'Expected one test environment'}
$previous=$vm.PriorityClass
$oldServer=$env:SCRCPY_SERVER_PATH
try {
    $env:SCRCPY_SERVER_PATH=if($Server){(Resolve-Path $Server).Path}else{$null}
    $p=Start-Process -FilePath "$screen\scrcpy.exe" -ArgumentList $opts -WindowStyle Hidden -RedirectStandardOutput $out -RedirectStandardError $err -PassThru
}finally{$env:SCRCPY_SERVER_PATH=$oldServer}
try{
    $p.PriorityClass='AboveNormal'
    $vm.PriorityClass='AboveNormal'
    Start-Sleep -Milliseconds 500
    $startup=Start-Process .\bin\Andows.exe -ArgumentList '--startup' -PassThru
    $null=$startup.WaitForExit(3000)
    Start-Sleep -Milliseconds $WarmupMs
    $cpu=$vm.CPU
    $sw=[Diagnostics.Stopwatch]::StartNew()
    "$Name $Size $Extra"
    & .\.cache\frames\latency.exe $p.Id $Samples
    if($LASTEXITCODE){throw "Latency probe failed $LASTEXITCODE"}
    $vm.Refresh()
    "CPU cores {0:N2}" -f (($vm.CPU-$cpu)/$sw.Elapsed.TotalSeconds)
}finally{
    $p.Refresh()
    if(!$p.HasExited){$null=$p.CloseMainWindow();if(!$p.WaitForExit(2000)){$p.Kill()}}
    $vm.PriorityClass=$previous
    Get-Content $out,$err | Select-String 'fps|ERROR|WARN|decoding' |Select-Object -Last 9|ForEach-Object Line
}
