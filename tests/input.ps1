# Run against an Andows test guest with the test APK from build.ps1 -Tests installed.
# Exercise the real screen control protocol without changing the Windows clipboard.
param([Parameter(Mandatory)][string]$Serial, [string]$Adb='adb.exe',
      [ValidateRange(0,65535)][int]$Display=0, [ValidateRange(0,65535)][int]$User=0,
      [ValidateRange(2,65535)][int]$Number=2)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
if($Serial -notmatch '^(127\.0\.0\.1:\d+|emulator-\d+)$'){throw 'Expected a local test guest'}
function Invoke-GuestShell([string]$Command){
    & $Adb -s $Serial shell $Command
}
if((Invoke-GuestShell "settings --user $User get secure default_input_method") -ne 'top.andows.input/.Keyboard'){
    throw 'Andows keyboard required'
}
if($Display -eq 0 -and $User -eq 0){
    Invoke-GuestShell 'am start -S -W -n top.andows.probe1/top.andows.test.Probe --ez ime_test true' |Out-Null
}else{
    $viewports=Invoke-GuestShell 'dumpsys display | grep mViewports'
    $key=if($User -eq 0){'top.andows.probe1'}else{"$Number+top.andows.probe1"}
    if(!$viewports.Contains("displayId=$Display, uniqueId='virtual:com.android.shell,2000,andows.$key,")){throw 'Unexpected test window'}
    Invoke-GuestShell "am start -W --user $User --display $Display -n top.andows.probe1/top.andows.test.Probe --ez ime_test true" |Out-Null
    Invoke-GuestShell "input -d $Display tap 290 700" |Out-Null
}
Start-Sleep -Milliseconds 650
if(!(Invoke-GuestShell 'dumpsys input_method | grep "packageName=top.andows.probe1"')){
    throw 'No active probe editor'
}
function Send-TextPacket([string]$Value,[switch]$Paste){
    $utf8=[Text.Encoding]::UTF8.GetBytes($Value)
    $size=[BitConverter]::GetBytes([Net.IPAddress]::HostToNetworkOrder([int]$utf8.Length))
    # INJECT_TEXT (1), or SET_CLIPBOARD (9) with no ACK before Ctrl+V.
    $header=if($Paste){@(9,0,0,0,0,0,0,0,0,0)}else{@(1)}
    $packet=[byte[]](@($header)+$size+$utf8)
    $stream.Write($packet,0,$packet.Length)
}
function Send-KeyPacket([int]$Key,[switch]$Ctrl,[switch]$Up){
    $packet=[byte[]]@(0,[int]$Up.IsPresent,0,0,0,$Key,0,0,0,0,0,0,(16*[int]$Ctrl.IsPresent),0)
    $stream.Write($packet,0,$packet.Length)
}
$id=(Get-Random -Minimum 65536 -Maximum 2147483647).ToString('x8')
$remote="/data/local/tmp/andows-input-$id"
try {
    & $Adb -s $Serial push bin\andows-screen.jar "$remote.jar" |Out-Null
    if($LASTEXITCODE){throw 'Could not send test display server'}
    $port=& $Adb -s $Serial forward tcp:0 localabstract:scrcpy_$id
    if($LASTEXITCODE -or !$port){throw 'ADB forwarding failed'}
    $server=Start-Process -FilePath $Adb -WindowStyle Hidden -PassThru -ArgumentList "-s $Serial shell CLASSPATH=$remote.jar app_process / com.genymobile.scrcpy.Server 5.1 scid=$id display_id=$Display video=false audio=false control=true tunnel_forward=true cleanup=false send_device_meta=false send_dummy_byte=true"
    Start-Sleep -Milliseconds 900
    $connection=[Net.Sockets.TcpClient]::new('127.0.0.1',[int]$port)
    $stream=$connection.GetStream()
    $stream.ReadTimeout=3500
    if($stream.ReadByte() -ne 0){throw 'Display server handshake failed'}
    $prefix="你好，Andows 123！$([char]::ConvertFromUtf32(0x1f600))"
    $paste='长段落'*50+'完。'
    Send-TextPacket ($prefix+'删')
    Send-KeyPacket 67
    Send-KeyPacket 67 -Up
    Start-Sleep -Milliseconds 120
    Send-KeyPacket 113 -Ctrl
    Send-TextPacket $paste -Paste
    Send-KeyPacket 50 -Ctrl
    Send-KeyPacket 50 -Ctrl -Up
    Send-KeyPacket 113 -Up
    Start-Sleep -Milliseconds 500
    $ui=[xml]((Invoke-GuestShell "uiautomator dump $remote.xml >/dev/null 2>&1; cat $remote.xml") -join '')
    $field=$ui.SelectSingleNode('//node[@package="top.andows.probe1" and @class="android.widget.EditText" and @focused="true"]')
    if(!$field -or $field.text -cne ($prefix+$paste)){throw 'Incorrect Unicode commit, backspace or paste'}
    'Chinese, punctuation, mixed text, emoji, backspace and long paste OK'
}finally{
    if($connection){$connection.Dispose()}
    if($port){& $Adb -s $Serial forward --remove tcp:$port}
    if($server){[void]$server.WaitForExit(3500)}
    Invoke-GuestShell "rm -f $remote.jar $remote.xml" |Out-Null
}
