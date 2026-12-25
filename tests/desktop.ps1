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
