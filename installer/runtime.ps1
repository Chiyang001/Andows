# Build machine only. The published installer never runs this script.
param([switch]$Win7,[switch]$ScreenOnly)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$cache=Join-Path $root '.cache'
New-Item -ItemType Directory -Force $cache | Out-Null
$source=Get-Content -Raw -LiteralPath "$root\src\Provision.cs"
$list=if($Win7){'archives-win7.txt'}else{'archives.txt'}
foreach($line in (Get-Content -LiteralPath "$PSScriptRoot\$list")){
    $archive,$size,$url=$line.Split(' ')
    if($ScreenOnly -and $archive -ne 'scrcpy.zip'){continue}
    $path=Join-Path $cache $archive
    $pattern='new Part\("'+[regex]::Escape($archive)+'",[^\r\n]*?"([A-F0-9]{64})"'
    $expected=[regex]::Match($source,$pattern).Groups[1].Value
    if(!$expected){throw "Missing archive hash $archive"}
    if(!(Test-Path -LiteralPath $path)){
        & curl.exe -q -fSL --retry 3 --proto '=https' --proto-redir '=https' -C - -o "$path.part" $url
        if($LASTEXITCODE){throw "Download failed: $archive"}
        if((Get-FileHash -LiteralPath "$path.part").Hash -ne $expected){throw "Bad download: $archive"}
        Move-Item -LiteralPath "$path.part" -Destination $path
    }
    if((Get-Item -LiteralPath $path).Length -ne [long]$size -or (Get-FileHash -LiteralPath $path).Hash -ne $expected){throw "Mismatched archive: $archive"}
    Write-Host "Verified $archive"
}
