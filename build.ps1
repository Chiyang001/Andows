param([switch]$Bridge,[switch]$Tests,[string]$OutputDir='bin',[switch]$Online,[switch]$Win7)
$ErrorActionPreference="Stop"
if($Win7 -and $Online){throw 'The Win7 edition uses its own offline runtime'}
if($Win7 -and !$PSBoundParameters.ContainsKey('OutputDir')){$OutputDir='bin\win7'}
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force bin | Out-Null
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$target=Join-Path $OutputDir 'Andows.exe'
if ($Bridge -or $Tests -or !(Test-Path bin\bridge.jar)) { & .\tools\android.ps1 -Tests:$Tests }
$server='bin\andows-screen.jar'
if (!(Test-Path $server) -or (Get-ChildItem src\screen\*,tools\screen.ps1 -File | Where-Object LastWriteTimeUtc -gt (Get-Item $server).LastWriteTimeUtc)) {
    & .\tools\screen.ps1
}
& .\tools\icon.ps1
$net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("WPF\WindowsBase","WPF\PresentationFramework","WPF\PresentationCore","System.Xaml","System.IO.Compression","System.IO.Compression.FileSystem","Microsoft.CSharp","System.Drawing") | ForEach-Object {"/reference:$net\$_.dll"}
if($Online){$refs+=@('/define:ONLINE','/resource:installer\archives.txt,archives.txt','/resource:installer\blocks.txt,blocks.txt')}
if($Win7){$refs+='/define:WIN7'}
$ui = Get-ChildItem src -File | Where-Object { $_.Extension -in '.xaml','.png' } | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
& "$net\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$target" /win32icon:bin\Andows.ico /resource:src\config.ini,config.ini /resource:bin\bridge.jar,bridge.jar /resource:bin\andows-screen.jar,andows-screen.jar /resource:bin\Andows.ico,Andows.ico @ui @refs src\*.cs
if ($LASTEXITCODE) { throw "编译失败" }
Get-Item $target | Format-Table FullName,Length
