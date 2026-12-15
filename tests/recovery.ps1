param([string]$App='bin\Andows.exe')
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path $App).Path)
$matchLaunch=$assembly.GetType('Andows.Engine').GetMethod('RecoveryProcess',[Reflection.BindingFlags]'NonPublic,Static')
if(!$matchLaunch){throw 'Missing startup recovery matcher'}

# Offline Android 14 event fixture. No ADB commands, windows or user data.
$entry='cn.kuwo.player/.activities.EntryActivity'
$full='cn.kuwo.player/cn.kuwo.player.activities.EntryActivity'
$permission='com.google.android.permissioncontroller/com.android.permissioncontroller.permission.ui.GrantPermissionsActivity'
$events=@(
    "1797141960.250   577  1111 I wm_task_to_front: [0,32,9]"
    "1797141960.250   577  1111 I wm_create_activity: [0,50571512,32,$entry,android.intent.action.MAIN,NULL,NULL,268435456]"
    "1797141960.287   577   617 I am_proc_start: [0,3874,10194,cn.kuwo.player,top-activity,{$full}]"
    "1797141965.050   577   700 I input_interaction: Interaction with: add6748 $full (server), PointerEventDispatcher9 (server), "
    "1797141967.516   577   577 I wm_create_activity: [0,232752164,32,$permission,android.content.pm.action.REQUEST_PERMISSIONS_FOR_OTHER,NULL,NULL,277086208]"
    "1797141974.095   577   700 I input_interaction: Interaction with: 47c39fa $permission (server), PointerEventDispatcher9 (server), "
    "1797141974.181   577  1797 I wm_finish_activity: [0,232752164,32,$permission,app-request]"
    "1797141974.202   577  1111 I wm_resume_activity: [0,50571512,32,$entry]"
    "1797141975.648   577   617 I am_proc_start: [0,6859,10194,cn.kuwo.player:service,service,{cn.kuwo.player/cn.kuwo.service.remote.RemoteService}]"
    "1797141976.584   577  1899 I wm_finish_activity: [0,50571512,32,$entry,app-request]"
    "1797141981.951   577  1797 I wm_task_removed: [32,32,9,removeChild, last child = ActivityRecord{example}]"
)
$sample=$events -join ([Environment]::NewLine+'         ')
function Assert-LaunchMatch([string]$Case,[string]$Trace,[string]$Expected='',[string]$Display='9',
        [long]$Started=1797141959850,[long]$Now=1797141982310) {
    $result=$matchLaunch.Invoke($null,@($Trace,$Display,$Started,$Now))
    if([string]$result -cne $Expected){throw "$Case failed ($result)"}
}
Assert-LaunchMatch 'Permission round trip with service' $sample '3874'
Assert-LaunchMatch 'Empty before final task removal' ($events[0..9] -join "`n") '3874'
Assert-LaunchMatch 'Different display' $sample -Display '10'
Assert-LaunchMatch 'Primary display' $sample -Display '0'
Assert-LaunchMatch 'Stale window' $sample -Started 1797141800000
Assert-LaunchMatch 'Previous launch' $sample -Started 1797141969850
Assert-LaunchMatch 'Stale finish' $sample -Now 1797142000000
Assert-LaunchMatch 'No permission return' ($sample.Replace($events[7],''))
Assert-LaunchMatch 'No permission interaction' ($sample.Replace($events[5],''))
Assert-LaunchMatch 'Process not started' ($sample.Replace($events[2],''))
Assert-LaunchMatch 'Different package' ($sample.Replace('cn.kuwo.player','org.example.app'))
Assert-LaunchMatch 'Different task' ($sample.Replace('232752164,32','232752164,35'))
Assert-LaunchMatch 'Different activity token' ($sample.Replace($events[9],$events[9].Replace('50571512','50571513')))
Assert-LaunchMatch 'User exit' ($sample.Replace('app-request','user-request'))
Assert-LaunchMatch 'Removed by user' ($sample.Replace('removeChild','removeTask'))
Assert-LaunchMatch 'No finish' ($events[0..8] -join "`n")
Assert-LaunchMatch 'Late finish' ($sample.Replace('1797141976.584','1797141980.584'))
Assert-LaunchMatch 'Already reopened' ($sample+"`n"+$events[0])
foreach($unexpected in @(
    "wm_create_activity: [0,12345,32,cn.kuwo.player/.activities.MainActivity,android.intent.action.MAIN,NULL,NULL,268435456]"
    "wm_create_activity: [0,12345,33,org.example.other/.Activity,NULL,NULL,NULL,0]"
    "input_interaction: Interaction with: add6748 $full (server), PointerEventDispatcher9 (server), "
    'wm_back_navi_canceled: back'
    'am_crash: [0,3874,cn.kuwo.player,0]'
    'am_anr: [0,3874,cn.kuwo.player,0]'
    'am_proc_died: [0,3874,cn.kuwo.player,0,0]'
    "am_proc_start: [0,3875,10194,cn.kuwo.player,top-activity,{$full}]"
)){
    Assert-LaunchMatch $unexpected ($sample.Replace($events[8],"1797141975.648   577   617 I $unexpected"))
}
$splash=$assembly.GetType('Andows.Engine').GetMethod('SplashTimeout',[Reflection.BindingFlags]'NonPublic,Static')
$dialog='com.android.permissioncontroller/.permission.ui.GrantPermissionsActivity'
$trace=@(
    '1797141960.250 832 830 I wm_task_to_front: [0,62,6]'
    "1797141960.250 832 830 I wm_create_activity: [0,213,62,$entry,android.intent.action.MAIN,NULL,NULL,268435456]"
    "1797141960.272 832 830 I wm_create_activity: [0,765,62,$dialog,android.content.pm.action.REQUEST_PERMISSIONS_FOR_OTHER,NULL,NULL,0]"
    "1797141960.283 832 830 I am_proc_start: [0,3617,10056,cn.kuwo.player,activity,{$full}]"
    "1797141966.641 832 830 I wm_finish_activity: [0,213,62,$entry,app-request]"
    "1797141966.912 832 830 I wm_resume_activity: [0,765,62,$dialog]"
    "1797141966.957 832 830 I wm_finish_activity: [0,765,62,$dialog,removeChild]"
    '1797141967.258 832 830 I wm_task_removed: [62,62,6,removeChild, last child]'
) -join "`n"
if($splash.Invoke($null,@($trace,'6',0,1797141959200L,1797141970000L)) -ne '3617' -or
   $splash.Invoke($null,@($trace,'7',0,1797141959200L,1797141970000L)) -or
   $splash.Invoke($null,@($trace,'6',10,1797141959200L,1797141970000L))){throw 'Android 15 task matching'}
foreach($other in $trace.Replace('app-request','user-request'),$trace.Replace('removeChild','app-request'),
    $trace.Replace('wm_resume_activity','input_interaction'),$trace.Replace('765,62','765,12')){
    if($splash.Invoke($null,@($other,'6',0,1797141959200L,1797141970000L))){throw 'Unexpected Android 15 retry'}
}
'Startup recovery event tests passed'
