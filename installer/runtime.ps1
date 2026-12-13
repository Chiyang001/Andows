# Build machine only. The published installer never runs this script.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$cache=Join-Path $root '.cache'
New-Item -ItemType Directory -Force $cache | Out-Null
$urls=@{
    'scrcpy.zip'='https://github.com/Genymobile/scrcpy/releases/download/v5.1/scrcpy-win64-v5.1.zip'
    'emulator.zip'='https://dl.google.com/android/repository/emulator-windows_x64-16970787.zip'
    'android.zip'='https://dl.google.com/android/repository/sys-img/google_apis/x86_64-34_r14.zip'
}
$source=Get-Content -Raw -LiteralPath "$root\src\Provision.cs"
foreach($archive in $urls.Keys){
    $path=Join-Path $cache $archive
    $pattern='new Part\("'+[regex]::Escape($archive)+'",[^\r\n]*?"([A-F0-9]{64})"'
    $expected=[regex]::Match($source,$pattern).Groups[1].Value
    if(!$expected){throw "Missing archive hash $archive"}
    if(!(Test-Path -LiteralPath $path)){
        & curl.exe -q -fSL --retry 3 --proto '=https' --proto-redir '=https' -C - -o "$path.part" $urls[$archive]
        if($LASTEXITCODE){throw "Download failed: $archive"}
        if((Get-FileHash -LiteralPath "$path.part").Hash -ne $expected){throw "Bad download: $archive"}
        Move-Item -LiteralPath "$path.part" -Destination $path
    }
    if((Get-FileHash -LiteralPath $path).Hash -ne $expected){throw "Mismatched archive: $archive"}
    Write-Host "Verified $archive"
}
