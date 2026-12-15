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
if(!$check.Invoke($null,@($sample.Replace('Hist  #','Hist #'),'8'))){throw 'Android 11 window detection failed'}
'Empty display detection OK'
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$route=$engine.GetMethod('DefaultTarget',$flags)
foreach($case in @(@($true,$true,$false,$false,28,$false,'Play32'),
    @($true,$true,$true,$false,28,$false,'Core'),
    @($true,$false,$false,$true,35,$false,'Core'),
    @($true,$false,$false,$true,36,$false,'Play64'),
    @($true,$false,$false,$false,29,$true,'Play64'),
    @($false,$false,$false,$true,29,$false,'Play64'),
    @($false,$false,$false,$false,29,$false,'Standard'))){
    if($route.Invoke($null,[object[]]$case[0..5]).ToString() -ne $case[6]){throw "Wrong automatic target $case"}
}
'Android routing by ABI, minimum SDK and Google requirements OK'
foreach($case in @(@($true,$true,$false,$false,31,$false),@($true,$true,$true,$false,36,$false),
        @($true,$true,$true,$false,31,$true),@($true,$false,$false,$false,37,$false))){
    $unsupported=$false
    try{$null=$route.Invoke($null,[object[]]$case)}catch{$unsupported=$_.Exception.GetBaseException() -is [IO.IOException]}
    if(!$unsupported){throw "Unsupported ABI and SDK combination incorrectly routed $case"}
}
'Unsupported ABI and SDK combinations rejected before download'
$position=$assembly.GetType('Andows.SidebarPosition')
$fraction=$position.GetMethod('Fraction',$flags)
foreach($case in @(@(0,0,24,0.5),@(7,500,24,0.0),@(488,500,24,1.0),@(251,500,24,0.5),@(350,500,24,0.7),@(7,500,0,0.014))){
    $mapped=$fraction.Invoke($null,[object[]]$case[0..2])
    if([Math]::Abs($mapped-$case[3]) -gt 0.0001){throw "Wrong sidebar placement $case"}
}
$parseLevels=$engine.GetMethod('ParseLevels',$flags)
$instance=[Reflection.BindingFlags]'Instance,NonPublic'
foreach($case in @(@(35,100,21,35,50),@(10,15,255,67,100),@(0,15,0,0,0))){
    $levels=$parseLevels.Invoke($null,@("[V] volume is $($case[0]) in range [0..$($case[1])] ANDOWS_LIGHT=$($case[2])"))
    if($levels.GetType().GetProperty('Percent',$instance).GetValue($levels) -ne $case[3] -or
       $levels.GetType().GetField('Brightness',$instance).GetValue($levels) -ne $case[4]){throw "Unexpected media levels $case"}
}
'Sidebar snapping, media ranges and brightness curve OK'
$playRam=$engine.GetMethod('PlayRamBudget',$flags)
if($playRam.Invoke($null,@(5257,8409)) -ne 3072 -or $playRam.Invoke($null,@(16000,19000)) -ne 4096){throw 'Play VM budget'}
$key=$entry.GetMethod('ValidKey',$flags)
foreach($good in 'top.andows.probe1','32+top.andows.probe1','64+top.andows.probe1','15+top.andows.probe1','15+2+top.andows.probe1','15+3+top.andows.probe1','15+132+top.andows.probe1'){
    if(!$key.Invoke($null,@($good))){throw "Guest key $good"}
}
foreach($badKey in '32+../a.b','64+','64+a.b --other','32+64+a.b','99+a.b','mu+a.b','15+../x.y','15+2+../a.b','15+2+2+a.b','32+2+a.b','15+2+','15+1+a.b','15+00+a.b','15+03+a.b','15+9999999999999+a.b','15+-3+a.b'){
    if($key.Invoke($null,@($badKey))){throw "Bad guest key $badKey"}
}
$original=[Activator]::CreateInstance($entry,@('15+top.andows.probe1'))
$copy=[Activator]::CreateInstance($entry,@('15+2+top.andows.probe1'))
if($copy.Id -ne $original.Id -or !$copy.IsClone -or $original.IsClone -or $copy.Folder -eq $original.Folder){throw 'Overlapping app entries'}
$displays="displayId=4, uniqueId='virtual:com.android.shell,2000,andows.2+top.andows.probe1,1' displayId=2, uniqueId='virtual:com.android.shell,2000,andows.top.andows.probe1,0'"
$match=$engine.GetMethod('AppDisplay',$flags)
if($match.Invoke($null,@($displays,$copy)).Groups[1].Value -ne '4' -or
   $match.Invoke($null,@($displays,$original)).Groups[1].Value -ne '2' -or
   $match.Invoke($null,@($displays.Replace('displayId=2','displayId=0'),$original)).Success){throw 'Window routing failed'}
$third=[Activator]::CreateInstance($entry,@('15+3+top.andows.probe1'))
$tenth=[Activator]::CreateInstance($entry,@('15+10+top.andows.probe1'))
$another=[Activator]::CreateInstance($entry,@('15+2+top.andows.probe2'))
$extra=$displays+" displayId=17, uniqueId='virtual:com.android.shell,2000,andows.10+top.andows.probe1,4'"
if($match.Invoke($null,@($extra,$tenth)).Groups[1].Value -ne '17' -or $match.Invoke($null,@($extra,$third)).Success){throw 'Numbered display mismatch'}
$next=$engine.GetMethod('NextCloneNumber',$flags)
$entries=[Array]::CreateInstance($entry,5)
$entries[0]=$original;$entries[1]=$copy;$entries[2]=$third;$entries[3]=$tenth;$entries[4]=$another
if($next.Invoke($null,@('top.andows.probe1',$entries)) -ne 4 -or $next.Invoke($null,@('top.andows.probe2',$entries)) -ne 3){throw 'Per-package allocation'}
$entries[1]=$another
if($next.Invoke($null,@('top.andows.probe1',$entries)) -ne 2){throw 'Free slot not reused'}
$owner=$engine.GetMethod('CloneIdentity',$flags)
$profile="  UserInfo{10:AndowsClone:1030} serialNo=14 isPrimary=false parentId=0`n    Type: android.os.usertype.profile.CLONE`n    Has profile owner: false"
$multiple=$profile+"`n"+$profile.Replace('AndowsClone','AndowsClone3').Replace('CLONE','MANAGED').Replace('10:','12:').Replace('No=14','No=17')
if($owner.Invoke($null,@($profile,2,10)) -ne '10:14' -or $owner.Invoke($null,@($profile,2,11)) -or
   $owner.Invoke($null,@($profile.Replace('CLONE','MANAGED'),2,0)) -ne '10:14' -or
   $owner.Invoke($null,@($profile.Replace('CLONE','MANAGED'),2,10)) -or
   $owner.Invoke($null,@($multiple,3,12)) -ne '12:17' -or $owner.Invoke($null,@($multiple,4,0)) -or
   $owner.Invoke($null,@($multiple,3,10))){throw 'Unexpected clone identity'}
foreach($bad in $profile.Replace('AndowsClone','Work'),$profile.Replace('parentId=0','parentId=2'),$profile.Replace('owner: false','owner: true')){
    if($owner.Invoke($null,@($bad,2,0))){throw 'Accepted unrelated profile'}
}
'Original and clone identity, folder and display routing OK'
$moved=$engine.GetMethod('MovedTask',$flags)
$activity="Display #0 (activities from top to bottom):~ * Hist  #1: ActivityRecord{111 u0 com.android.permissioncontroller/.Dialog t54}~ * Hist  #0: ActivityRecord{123 u0 cn.kuwo.player/.Main t54}~Display #3 (activities from top to bottom):~ * Hist  #0: ActivityRecord{aaa u10 cn.kuwo.player/.Main t55}".Replace('~',[char]10)
if($moved.Invoke($null,@($activity,'cn.kuwo.player',0)) -ne '54' -or $moved.Invoke($null,@($activity,'cn.kuwo.player',10)) -or
   $moved.Invoke($null,@($activity,'cn.kuwo',0))){throw 'Incorrect moved task detection'}
$nav=$engine.GetMethod('NativeNavigation',$flags)
$system="Display: mDisplayId=0 mNavigationBar=Window{d53967c u0 NavigationBar0}"
if(!$nav.Invoke($null,@($true,$true,$system)) -or $nav.Invoke($null,@($false,$true,$system)) -or
   $nav.Invoke($null,@($true,$false,"Display: mDisplayId=0")) -or !$nav.Invoke($null,@($true,$true,""))){throw 'Duplicate or missing navigation'}
$crash=$engine.GetMethod('LaunchCrashed',$flags)
$event='  1797323175.592   843  4686 I am_crash: [0,843,com.sample.app,952680004,Native crash,Segmentation fault,unknown,0,0]'
if(!$crash.Invoke($null,@($event,'com.sample.app',1797323175500L,0)) -or
    $crash.Invoke($null,@($event,'com.sample.app',1797323175500L,10)) -or
    !$crash.Invoke($null,@($event.Replace('0,843,','10,843,'),'com.sample.app',1797323175500L,10)) -or
    $crash.Invoke($null,@($event,'com.sample.app',1797323175600L,0)) -or
    $crash.Invoke($null,@($event,'com.sample',1797323175500L,0)) -or
    $crash.Invoke($null,@($event.Replace('app,','app:service,'),'com.sample.app',1797323175500L,0))){throw 'Crash scope'}
$plan=$engine.GetMethod('PlatformPlan',$flags)
foreach($case in @(@($true,$true,'False','2',$true,'None'),@($false,$false,'False','2',$false,'None'),
        @($false,$false,'True','2',$false,'Platform'),@($false,$false,'True','1',$true,'Launch'),@($false,$true,'False','1',$false,'None'))){
    if($plan.Invoke($null,[object[]]$case[0..4]).Repair.ToString() -ne $case[5]){throw "Unsafe platform plan $case"}
}
'Navigation, crash detection and hypervisor repair eligibility OK'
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
foreach($case in @(@($false,0),@($true,2))){
    if($mode.Invoke($null,@($case[0])) -ne $case[1]){throw "Window pacing $case"}
}
$playback=$engine.GetMethod('PlaybackOptions',$flags)
if($playback.Invoke($null,@($false,664,$false)) -notmatch '--max-size=1280 --video-buffer=24' -or
   $playback.Invoke($null,@($true,1700,$false)) -notmatch '--max-size=1536 --video-buffer=24' -or
   $playback.Invoke($null,@($false,720,$true)) -ne ''){throw 'Screen encoding budget or game latency'}
$closeTarget=$engine.GetMethod('PrimaryCloseTarget',$flags)
$canStop=$engine.GetMethod('CanStopPackage',$flags)
$front="Display #0 (activities from top to bottom):`n  topResumedActivity=ActivityRecord{125 u0 tv.danmaku.bili/.Main t5}"
$other="Display #4 (activities from top to bottom):`n  topResumedActivity=ActivityRecord{234 u0 com.other/.Main t6}"
if($closeTarget.Invoke($null,@("$other`n$front",'org.old')) -ne 'tv.danmaku.bili'){throw 'Wrong primary foreground package'}
if($closeTarget.Invoke($null,@($other,'org.old')) -or
   $closeTarget.Invoke($null,@($front.Replace('u0 ','u10 '),'org.old'))){throw 'Wrong display or guest user'}
$homeActivity=$front.Replace('tv.danmaku.bili','top.andows.home')
if($closeTarget.Invoke($null,@($homeActivity,'')) -or $closeTarget.Invoke($null,@($homeActivity,'org.player')) -ne 'org.player'){throw 'Home/owner handoff'}
$apps="package:top.andows.home`npackage:top.andows.input`npackage:org.player`npackage:com.example.game"
foreach($name in 'top.andows.home','top.andows.input','com.android.settings','org.play','org.player;foo','com.example'){
    if($canStop.Invoke($null,@($name,$apps))){throw "Protected close target $name"}
}
if(!$canStop.Invoke($null,@('org.player',$apps))){throw 'App close target missing'}
$live=$engine.GetMethod('LiveRecentApps',$flags)
$history=@'
  * Recent #0: Task{abcd #15 type=standard A=10054:tv.danmaku.bili}
    Activities=[]
  * Recent #1: Task{abcd #2 type=home A=10051:top.andows.home}
    Activities=[ActivityRecord{d u0 top.andows.home/.Home t2}]
  * Recent #2: Task{abcd #3 type=standard A=10052:org.player}
    Activities=[ActivityRecord{e u0 org.player/.Main t3}]
'@
if($live.Invoke($null,@($history)) -ne 'org.player'){throw 'Stopped apps must not appear as running tasks'}
'Playback pacing and app window close targeting OK'
foreach($resource in 'andows-screen.jar','input.apk'){
    $stream=$assembly.GetManifestResourceStream($resource)
    if(!$stream){throw "Missing embedded $resource"}
    try {
        $sha=[Security.Cryptography.SHA256]::Create()
        $digest=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')
        if($digest -ne (Get-FileHash "bin\$resource").Hash){throw "Stale embedded $resource"}
    } finally { $stream.Dispose(); $sha.Dispose() }
}
$factoryKeyboard=$engine.GetMethod('FactoryKeyboard',$flags)
foreach($id in 'null','com.sohu.inputmethod.sogou.chuizi/com.sohu.inputmethod.sogou.SogouIME','com.android.inputmethod.latin/.LatinIME','com.google.android.inputmethod.latin/.LatinIME'){
    if(!$factoryKeyboard.Invoke($null,@($id))){throw "Missing built-in keyboard $id"}
}
foreach($id in 'top.andows.input/.Keyboard','org.example/.UserKeyboard','com.android.inputmethod.latin.extra/.Keyboard'){
    if($factoryKeyboard.Invoke($null,@($id))){throw "Unexpected keyboard override $id"}
}
'Startup grace, window pacing, embedded display server and input method OK'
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
