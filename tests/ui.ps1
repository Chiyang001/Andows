param([string]$App="bin\Andows.exe")
$ErrorActionPreference="Stop"
Set-Location (Split-Path $PSScriptRoot)
$net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("WPF\WindowsBase","WPF\PresentationFramework","WPF\PresentationCore","System.Xaml") | ForEach-Object {"/reference:$net\$_.dll"}
New-Item -ItemType Directory -Force .cache | Out-Null
& "$net\csc.exe" /nologo /codepage:65001 /platform:x64 /out:.cache\UiSmoke.exe @refs tests\UiSmoke.cs
if ($LASTEXITCODE){throw 'UI harness failed to compile'}
& .\.cache\UiSmoke.exe $App
if ($LASTEXITCODE){throw 'UI verification failed'}
