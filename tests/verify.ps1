param([switch]$Cleanup)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path bin\Andows.exe).Path)
$apk=$assembly.GetType('Andows.Apk')
$engine=$assembly.GetType('Andows.Engine')
$entry=$assembly.GetType('Andows.Entry')
$desktop=$assembly.GetType('Andows.Desktop')
foreach($i in 1,2){
    $file=Get-Item -LiteralPath ".cache\测试 应用$i.apk"
    $pkg=[Activator]::CreateInstance($apk,@($file.FullName))
    try {
        if($pkg.Package -ne "top.andows.probe$i" -or $pkg.Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash){throw "Incorrect metadata"}
        "Parsed $($pkg.Package)"
    }finally{$pkg.Dispose()}
}
$failed=$false
try{ $bad=[Activator]::CreateInstance($apk,@((Resolve-Path .\src\config.ini).Path)) }catch{$failed=$true}
if(!$failed){throw 'Invalid package accepted'}
$check=$engine.GetMethod('HasContent',[Reflection.BindingFlags]'NonPublic,Static')
$sample="Display #8 (activities from top to bottom):`n    * Hist  #1: ActivityRecord{xx}`nDisplay #5 (activities from top to bottom):`n`n"
if(!$check.Invoke($null,@($sample,'8')) -or $check.Invoke($null,@($sample,'5'))){throw 'Window detection failed'}
'Empty display detection OK'
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$issue=$engine.GetMethod('StartupIssue',$flags)
foreach($case in @(
    @('ERROR | Not enough space to create userdata partition','磁盘'),
    @('PANIC: Broken AVD system path. Check your ANDROID_SDK_ROOT','设备配置'),
    @('qemu: could not load PC BIOS','设备配置'),
    @('x86_64 emulation currently requires hardware acceleration','虚拟机监控程序平台'),
    @('ERROR | emulator already running','占用'),
    @('Permission denied','权限'),
    @('vcruntime140_1.dll not found','运行库')
)){
    $msg=$issue.Invoke($null,@($case[0],1))
    if(!$msg -or !$msg.Contains($case[1])){throw "Startup error mismatch $case"}
}
foreach($trace in 'ERROR | Failed to initialize Vulkan','failed to allocate guest memory',''){
    if($issue.Invoke($null,@($trace,1))){throw "Unexpectedly prevented fallback for $trace"}
}
$disk=$engine.GetMethod('DataDiskSize',$flags)
foreach($case in @(@(6,0),@(8,4),@(14,10),@(22,14),@(60,48))){
    if($disk.Invoke($null,@([long]$case[0]*1GB)) -ne $case[1]){throw "Data disk budget $case"}
}
'Engine diagnostics, fallback eligibility and fresh disk sizing OK'
$close=$engine.GetMethod('CanCloseDisplay',$flags)
foreach($case in @(@(2500,$false,2200,$false),@(11999,$false,10000,$false),@(12100,$false,2200,$true),@(3700,$true,2080,$true),@(13500,$true,180,$false))){
    if($close.Invoke($null,@([double]$case[0],$case[1],[double]$case[2])) -ne $case[3]){throw "Window startup grace $case"}
}
$mode=$engine.GetMethod('WindowMode',$flags)
foreach($case in @(@($false,$false,0),@($false,$true,1),@($true,$false,2),@($true,$true,2))){
    if($mode.Invoke($null,@($case[0],$case[1])) -ne $case[2]){throw "Window pacing $case"}
}
$jar=$assembly.GetManifestResourceStream('andows-screen.jar')
try {
    $sha=[Security.Cryptography.SHA256]::Create()
    $digest=[BitConverter]::ToString($sha.ComputeHash($jar)).Replace('-','')
    if($digest -ne (Get-FileHash bin\andows-screen.jar).Hash){throw 'Stale Android display server'}
} finally { $jar.Dispose(); $sha.Dispose() }
'Startup grace, window pacing and embedded display server OK'
$ram=$engine.GetMethod('RamBudget',$flags)
if($ram.Invoke($null,@(15258,6861,25497)) -ne 3584){throw 'Mixed GPU, 16 GB host memory budget'}
$cores=$engine.GetMethod('CoreBudget',$flags)
foreach($case in @(@(8192,5600,7100,2560),@(16384,12000,8704,5632),@(31968,17000,18000,10752),@(65536,49000,31500,12288),@(32768,8400,14400,4096),@(32768,24000,5200,3072))){
    $result=$ram.Invoke($null,[object[]]$case[0..2])
    if($result -ne $case[3]){throw "Incorrect RAM budget $result on $case"}
}
foreach($case in @(@(2,2),@(4,3),@(8,6),@(32,6))){
    if($cores.Invoke($null,@($case[0])) -ne $case[1]){throw "Incorrect core budget $case"}
}
$failed=$false
try{$ram.Invoke($null,@(16384,2500,7400))}catch{$failed=$true}
if(!$failed){throw 'Low memory should be reported'}
'Adaptive CPU, physical memory and commit budget OK'
$stream=$engine.GetMethod('StreamSize',$flags)
foreach($case in @(@($false,$false,$false,'640x1152/256'),@($true,$true,$false,'1296x720/288'),@($false,$false,$true,'560x1008/224'))){
    if($stream.Invoke($null,[object[]]$case[0..2]) -ne $case[3]){throw 'Incorrect Android display dimensions'}
}
$job=$engine.GetMethod('CompilationId',$flags)
$uuid=[Guid]::NewGuid().ToString('D')
if($job.Invoke($null,@("Job running. To cancel it, run 'pm art cancel $uuid' in a separate shell.")) -ne $uuid){throw 'Missing ART job identifier'}
if($job.Invoke($null,@("pm art cancel invalid'"))){throw 'Invalid job identifier accepted'}
'Display scaling and ART cancellation identifier OK'
$hangs=$engine.GetMethod('RepeatedHang',$flags)
$first='12-13 13:44:42.658'
if(!$hangs.Invoke($null,@($first,'12-13 13:45:50.372'))){throw 'Missed repeated ANR'}
foreach($stamp in @($first,'12-13 13:44:41.000','12-13 14:05:00.000','malformed')){
    if($hangs.Invoke($null,@($first,$stamp))){throw 'Unexpected cold-start marker'}
}
'Repeated ANR detection OK'
$identity=$assembly.GetType('Andows.Taskbar').GetMethod('Identity',$flags)
$id1=$identity.Invoke($null,@('top.andows.probe1'))
$id2=$identity.Invoke($null,@('top.andows.probe2'))
if($id1 -eq $id2 -or $id1 -ne 'Andows.Android.top.andows.probe1' -or $identity.Invoke($null,@(('top.'+('a'*170)))).Length -gt 128){throw 'Taskbar identity invalid'}
$nameCheck=$engine.GetMethod('ShareName',$flags)
foreach($name in @('../x','/root','user/a:b','con.txt','old/../path','temp.andowstmp','a\b','file.','.hidden/settings')){
    if($nameCheck.Invoke($null,@($name))){throw "Unexpected shared path $name"}
}
if(!$nameCheck.Invoke($null,@('目录/hello 你好.txt'))){throw 'Nested shared file rejected'}
$map=$engine.GetMethod('AndroidShare',$flags)
if($map.Invoke($null,@('C:\share1')) -eq $map.Invoke($null,@('C:\share2'))){throw 'Folder mappings should not overlap'}
'Taskbar IDs and shared folder paths OK'
if($Cleanup){
    $cases=@{'top.andows.probe1'=(Get-FileHash -LiteralPath '.cache\测试 应用1.apk').Hash;'top.andows.probe2'=(Get-FileHash -LiteralPath '.cache\测试 应用2.apk').Hash;'org.fossify.math'='7C5443C22D6D62C67DFE80DF33EA9161FF0FA440F92590BCB45D7008B57613ED'}
    foreach($id in $cases.Keys){
        $item=[Activator]::CreateInstance($entry,@($id))
        if(!$item.Hash){continue}
        if($item.Hash -ne $cases[$id] -or !$desktop.GetMethod('Owns').Invoke($null,@($item.Shortcut,$id))){throw "Unexpected package or shortcut for $id"}
        $engine.GetMethod('Execute').Invoke($null,@('remove',$id,[Action[string]]{param($str) Write-Host $str}))
        if((Test-Path -LiteralPath $item.FileName) -or (Test-Path -LiteralPath $item.Shortcut)){throw "Uninstall check failed"}
        "Removed test fixture $id"
    }
}
