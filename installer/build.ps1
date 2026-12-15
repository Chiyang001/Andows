param([string]$MakeNSIS,[switch]$Online,[switch]$Win7,[switch]$Core,[switch]$ReuseCore,
    [string]$CoreSource="$env:ProgramFiles\Netease\MuMu")
$ErrorActionPreference='Stop'
if($Win7 -and $Online){throw 'Win7 uses the offline installer'}
if($ReuseCore -and !$Core){throw 'Use -ReuseCore only with -Core'}
Set-Location (Split-Path $PSScriptRoot)
if(!$MakeNSIS){
    $tool=Get-Command makensis.exe -ErrorAction SilentlyContinue
    $MakeNSIS=if($tool){$tool.Source}else{"$([Environment]::GetFolderPath('ProgramFilesX86'))\NSIS\makensis.exe"}
}
if(!(Test-Path -LiteralPath $MakeNSIS)){throw 'Install NSIS 3 or pass -MakeNSIS with the path to makensis.exe'}
$options=@()
if($Core){
    if($Online -or $Win7){throw 'Core uses the Android 15 offline installer'}
    $options+='/DCORE'
    & .\installer\runtime.ps1 -ScreenOnly
    New-Item -ItemType Directory -Force bin |Out-Null
    & .\tools\icon.ps1
    if($ReuseCore){
        foreach($pair in @(@('core.zip','core.sha256'),@('core-support.exe','core-support.sha256'))){
            if((Get-FileHash -LiteralPath ".cache\$($pair[0])").Hash -ne (Get-Content -LiteralPath ".cache\$($pair[1])" -Raw).Trim()){
                throw "Invalid cached payload $($pair[0])"
            }
        }
    }else{
        & .\installer\package-core.ps1 -Source $CoreSource -MakeNSIS $MakeNSIS
    }
    & .\build.ps1 -Core
}elseif($Online){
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
$dist=Join-Path $PWD.Path 'dist'
$stage=Join-Path $PWD.Path '.cache\setup'
New-Item -ItemType Directory -Force $dist,$stage | Out-Null
foreach($dir in @($dist,$stage,(Split-Path $stage))){
    if((Get-Item -LiteralPath $dir).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Unexpected output link $dir"}
}
& .\installer\branding.ps1
& $MakeNSIS /V3 /INPUTCHARSET UTF8 @options "/DOUTPUT_DIR=$stage" .\installer\Andows.nsi
if($LASTEXITCODE){throw 'NSIS build failed'}
$app=if($Core){'bin\core\Andows.exe'}elseif($Online){'bin\online\Andows.exe'}elseif($Win7){'bin\win7\Andows.exe'}else{'bin\Andows.exe'}
$version=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $app).Path).Version.ToString(3)
$variant=if($Core){'Android15'}elseif($Online){'Online'}elseif($Win7){'Win7-Offline'}else{'Offline'}
$file=Get-Item -LiteralPath "$stage\Andows-Setup-$version-x64-$variant.exe"
if($file.Length -eq 0 -or $file.Length -ge 2GB){throw 'Invalid installer size'}
$hash=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $($file.Name)" | Set-Content -Encoding ascii -LiteralPath "$stage\SHA256SUMS.txt"
# Keep the previous working setup until the new build and checksum are ready.
foreach($name in @($file.Name,'SHA256SUMS.txt')){
    $source=Join-Path $stage $name
    $target=Join-Path $dist $name
    if(Test-Path -LiteralPath $target){
        if((Get-Item -LiteralPath $target).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Unexpected output link $target"}
        [IO.File]::Replace($source,$target,[System.Management.Automation.Language.NullString]::Value)
    }else{[IO.File]::Move($source,$target)}
}
foreach($old in Get-ChildItem -LiteralPath $dist -File){
    if($old.Name -eq $file.Name -or ($old.Attributes -band [IO.FileAttributes]::ReparsePoint)){continue}
    if($old.Name -match '^Andows-Setup-\d+\.\d+\.\d+-x64-(Offline|Online|Win7-Offline|Android15)\.exe$' -or
       $old.Name -in 'header.bmp','wizard.bmp'){
        Remove-Item -LiteralPath $old.FullName
    }
}
Write-Host (Join-Path $dist $file.Name)
