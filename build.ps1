param([switch]$Bridge,[switch]$Tests,[string]$OutputDir='bin',[switch]$Online,[switch]$Win7,[switch]$Core)
$ErrorActionPreference="Stop"
if($Core){
    $Online=$true
    if(!$PSBoundParameters.ContainsKey('OutputDir')){$OutputDir='bin\core'}
}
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
if(!(Test-Path bin\input.apk) -or (Get-ChildItem src\input\*,tools\home.ps1,tools\icon.ps1 -File | Where-Object LastWriteTimeUtc -gt (Get-Item bin\input.apk).LastWriteTimeUtc)){
    & .\tools\home.ps1 -InputMethod
}
if($Core -and (!(Test-Path bin\home.apk) -or (Get-ChildItem src\home\*,tools\home.ps1,tools\icon.ps1 -File | Where-Object LastWriteTimeUtc -gt (Get-Item bin\home.apk).LastWriteTimeUtc))){
    & .\tools\home.ps1
}
$net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("WPF\WindowsBase","WPF\PresentationFramework","WPF\PresentationCore","System.Xaml","System.IO.Compression","System.IO.Compression.FileSystem","Microsoft.CSharp","System.Drawing") | ForEach-Object {"/reference:$net\$_.dll"}
$refs+='/resource:installer\play-blocks.txt,play-blocks.txt'
$refs+='/resource:installer\cn-nodes.txt,cn-nodes.txt'
$refs+='/resource:bin\input.apk,input.apk'
$refs+=@("/reference:$net\System.Web.Extensions.dll","/reference:$net\System.Management.dll","/reference:$net\System.Windows.Forms.dll")
if($Online){$refs+=@('/define:ONLINE','/resource:installer\archives.txt,archives.txt','/resource:installer\blocks.txt,blocks.txt')}
if($Online -and !$Core){
    & .\installer\runtime.ps1 -ScreenOnly
    $refs+='/resource:.cache\scrcpy.zip,scrcpy.zip'
}
if($Win7){$refs+='/define:WIN7'}
if($Core){$refs+=@('/define:CORE','/resource:.cache\core.sha256,core.sha256','/resource:.cache\core-support.sha256,core-support.sha256','/resource:installer\core.json,core.json','/resource:bin\home.apk,home.apk')}
$ui = Get-ChildItem src -File | Where-Object { $_.Extension -in '.xaml','.png' } | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
& "$net\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$target" /win32icon:bin\Andows.ico /resource:src\config.ini,config.ini /resource:bin\bridge.jar,bridge.jar /resource:bin\andows-screen.jar,andows-screen.jar /resource:bin\Andows.ico,Andows.ico @ui @refs src\*.cs
if ($LASTEXITCODE) { throw "编译失败" }
Get-Item $target | Format-Table FullName,Length
