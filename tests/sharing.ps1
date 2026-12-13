param([string]$App="bin\Andows.exe")
$ErrorActionPreference="Stop"
Set-Location (Split-Path $PSScriptRoot)
$engine=([Reflection.Assembly]::LoadFile((Resolve-Path $App).Path)).GetType("Andows.Engine")
$read=$engine.GetMethod("ReadPhone",[Reflection.BindingFlags]"NonPublic,Static")
$inputRows=[IO.StringReader]::new("1 2026-01-10 12:00|./目录/a b'c.mp3`n1 2026-01-10 12:00|./../bad`nEND_1`nEND_2`n")
$files=$read.Invoke($null,@($inputRows,"END_1"))
if($files.Count -ne 1 -or $files["目录/a b'c.mp3"] -ne "1 2026-01-10 12:00"){throw "Incorrect remote file parsing"}
if($read.Invoke($null,@($inputRows,"END_2")).Count -ne 0){throw "Leaked results across polls"}
foreach($data in @("1 2026-01-10 12:00|./a`n","FAILED`nEND`n","invalid`nEND`n","1 2026-01-01|./a`n1 2026-01-02|./A`nEND`n")){
    $failed=$false
    try{$null=$read.Invoke($null,@([IO.StringReader]::new($data),"END"))}catch{$failed=$true}
    if(!$failed){throw "Invalid listing accepted"}
}
"Listing framing, partial results, duplicate names and path checks OK"
# Use a disposable local shell instead of the user's ADB and shared folders.
$tools=Join-Path $env:ProgramFiles "Git\usr\bin"
if(!(Test-Path (Join-Path $tools "sh.exe"))){Write-Output "Shell smoke test needs Git for Windows";return}
$info=[Diagnostics.ProcessStartInfo]::new((Join-Path $tools "sh.exe"))
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.RedirectStandardInput=$info.RedirectStandardOutput=$info.RedirectStandardError=$true
$info.StandardOutputEncoding=[Text.Encoding]::UTF8
$info.EnvironmentVariables["PATH"]="$tools;$env:PATH"
$info.EnvironmentVariables["LANG"]="en_US.UTF-8"
$sessionType=$engine.GetNestedType("ShareSession",[Reflection.BindingFlags]"NonPublic")
$session=[Activator]::CreateInstance($sessionType,$true)
$cache=Join-Path $PWD ".cache"
$dir=Join-Path $cache ([Guid]::NewGuid().ToString("N"))
$inner=Join-Path $dir "子目录"
$file=Join-Path $inner "demo's file.txt"
$unixDir=$dir.Replace('\','/')
try{
    $null=[IO.Directory]::CreateDirectory($dir)
    $proc=[Diagnostics.Process]::Start($info)
    $sessionType.GetField("shell",[Reflection.BindingFlags]"NonPublic,Instance").SetValue($session,$proc)
    $proc.BeginErrorReadLine()
    for($i=0;$i -lt 10;$i++){
        if($session.ListFiles($unixDir).Count -ne 0){throw "Expected empty folder"}
    }
    $null=[IO.Directory]::CreateDirectory($inner)
    [IO.File]::WriteAllText($file,"hello")
    if(!$session.ListFiles($unixDir)["子目录/demo's file.txt"].StartsWith("5 ")){throw "Did not see creation"}
    [IO.File]::AppendAllText($file,"!")
    if(!$session.ListFiles($unixDir)["子目录/demo's file.txt"].StartsWith("6 ")){throw "Did not see edit"}
    if($proc.HasExited){throw "Did not retain session"}
    "Single-shell idle, recursive listing and edit detection OK"
}finally{
    $session.Dispose()
    [IO.File]::Delete($file)
    if([IO.Directory]::Exists($inner)){[IO.Directory]::Delete($inner)}
    if([IO.Directory]::Exists($dir)){[IO.Directory]::Delete($dir)}
}
