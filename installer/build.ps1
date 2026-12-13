param([string]$MakeNSIS)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
if(!$MakeNSIS){
    $tool=Get-Command makensis.exe -ErrorAction SilentlyContinue
    $MakeNSIS=if($tool){$tool.Source}else{"$([Environment]::GetFolderPath('ProgramFilesX86'))\NSIS\makensis.exe"}
}
if(!(Test-Path -LiteralPath $MakeNSIS)){throw 'Install NSIS 3 or pass -MakeNSIS with the path to makensis.exe'}
& .\installer\runtime.ps1
& .\build.ps1
New-Item -ItemType Directory -Force dist | Out-Null
& .\installer\branding.ps1
& $MakeNSIS /V3 /INPUTCHARSET UTF8 .\installer\Andows.nsi
if($LASTEXITCODE){throw 'NSIS build failed'}
$version=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path bin\Andows.exe).Path).Version.ToString(3)
$file=Get-Item "dist\Andows-Setup-$version-x64-Offline.exe"
if($file.Length -ge 2GB){throw "Installer exceeds release asset size limit"}
$hash=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $($file.Name)" | Set-Content -Encoding ascii -LiteralPath "dist\SHA256SUMS.txt"
$file.FullName
