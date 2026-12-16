# Build machine only. The published installer never runs this script.
param([switch]$Win7,[switch]$ScreenOnly)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$cache=Join-Path $root '.cache'
New-Item -ItemType Directory -Force $cache | Out-Null
$source=Get-Content -Raw -LiteralPath "$root\src\Provision.cs"
$list=if($Win7){'archives-win7.txt'}else{'archives.txt'}
foreach($line in (Get-Content -LiteralPath "$PSScriptRoot\$list")){
    $archive,$size,$file=$line.Split(' ')
    if($ScreenOnly -and $archive -ne 'scrcpy.zip'){continue}
    $path=Join-Path $cache $archive
    $pattern='new Part\("'+[regex]::Escape($archive)+'",[^\r\n]*?"([A-F0-9]{64})"'
    $expected=[regex]::Match($source,$pattern).Groups[1].Value
    if(!$expected){throw "Missing archive hash $archive"}
    if(!(Test-Path -LiteralPath $path)){
        if($archive -eq 'scrcpy.zip' -and $file -eq 'bundled'){
            # Developer dependency only. The application always ships these files.
            & curl.exe -q -fSL --retry 3 --proto '=https' --proto-redir '=https' -C - -o "$path.part" 'https://github.com/Genymobile/scrcpy/releases/download/v5.1/scrcpy-win64-v5.1.zip'
            if($LASTEXITCODE){throw "Download failed: $archive"}
        }else{
            if($file -notmatch '^[a-zA-Z0-9_./-]+\.zip$' -or $file.Contains('..')){throw "Invalid archive path $file"}
            $domain=if($archive -eq 'adb-win7.zip'){'dl.google.com'}else{'googledownloads.cn'}
            $done=$false
            foreach($node in Get-Content -LiteralPath "$PSScriptRoot\cn-nodes.txt"){
                if(([ipaddress]$node).ToString() -ne $node){throw "Invalid mirror IP $node"}
                if((Test-Path -LiteralPath "$path.part") -and (Get-Item -LiteralPath "$path.part").Length -ge [long]$size){
                    if((Get-FileHash -LiteralPath "$path.part").Hash -eq $expected){$done=$true;break}
                    Remove-Item -LiteralPath "$path.part"
                }
                $status=& curl.exe -q -fsS --proto '=https' --noproxy '*' --resolve "$($domain):443:$node" --connect-timeout 8 --speed-time 20 --speed-limit 1024 --max-redirs 0 -C - -w '%{http_code}' -o "$path.part" "https://$domain/android/repository/$file"
                if(!$LASTEXITCODE -and $status -in '200','206' -and (Get-FileHash -LiteralPath "$path.part").Hash -eq $expected){$done=$true;break}
            }
            if(!$done){throw "No available mainland mirror for $archive"}
        }
        if((Get-FileHash -LiteralPath "$path.part").Hash -ne $expected){throw "Bad download: $archive"}
        Move-Item -LiteralPath "$path.part" -Destination $path
    }
    if((Get-Item -LiteralPath $path).Length -ne [long]$size -or (Get-FileHash -LiteralPath $path).Hash -ne $expected){throw "Mismatched archive: $archive"}
    Write-Host "Verified $archive"
}
