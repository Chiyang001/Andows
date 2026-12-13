param([switch]$CheckStartupToggle)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$app=(Resolve-Path bin\Andows.exe).Path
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
if(!$assembly.GetType('Andows.Provision').GetProperty('Ready').GetValue($null)){throw 'Finish initial setup before testing'}
$watch=[Diagnostics.Stopwatch]::StartNew()
$p=Start-Process -FilePath $app -ArgumentList '--startup' -PassThru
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
'Verified online state and silent background guard'
