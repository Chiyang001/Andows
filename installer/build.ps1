param([string]$MakeNSIS,[switch]$Online,[switch]$Win7)
$ErrorActionPreference='Stop'
if($Win7 -and $Online){throw 'Win7 uses the offline installer'}
Set-Location (Split-Path $PSScriptRoot)
if(!$MakeNSIS){
    $tool=Get-Command makensis.exe -ErrorAction SilentlyContinue
    $MakeNSIS=if($tool){$tool.Source}else{"$([Environment]::GetFolderPath('ProgramFilesX86'))\NSIS\makensis.exe"}
}
if(!(Test-Path -LiteralPath $MakeNSIS)){throw 'Install NSIS 3 or pass -MakeNSIS with the path to makensis.exe'}
$options=@()
if($Online){
    $options+='/DONLINE'
    & .\build.ps1 -Online -OutputDir bin\online
}elseif($Win7){
    $options+='/DLEGACY'
    & .\installer\runtime.ps1 -Win7
    & .\build.ps1 -Win7
}else{
    & .\installer\runtime.ps1
    & .\build.ps1
}
New-Item -ItemType Directory -Force dist | Out-Null
& .\installer\branding.ps1
& $MakeNSIS /V3 /INPUTCHARSET UTF8 @options .\installer\Andows.nsi
if($LASTEXITCODE){throw 'NSIS build failed'}
$app=if($Online){'bin\online\Andows.exe'}elseif($Win7){'bin\win7\Andows.exe'}else{'bin\Andows.exe'}
$version=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $app).Path).Version.ToString(3)
$checksums=foreach($variant in 'Offline','Online','Win7-Offline'){
    $path="dist\Andows-Setup-$version-x64-$variant.exe"
    if(!(Test-Path -LiteralPath $path)){continue}
    $file=Get-Item -LiteralPath $path
    if($file.Length -ge 2GB){throw "Installer exceeds release asset size limit"}
    $hash=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $($file.Name)"
    Write-Host $file.FullName
}
$checksums | Set-Content -Encoding ascii -LiteralPath "dist\SHA256SUMS.txt"
