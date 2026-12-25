# Rebuild the small elevated installer even when reusing the large Android image.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$cache=Join-Path $root '.cache'
$archive=Join-Path $cache 'core.zip'
if((Get-FileHash -LiteralPath $archive).Hash -ne (Get-Content -LiteralPath "$cache\core.sha256" -Raw).Trim()){
    throw 'Invalid Android 15 engine archive'
}
$stage=Join-Path $cache ('support-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
try{
    $service=@()
    $driver=@()
    $engine=[IO.Compression.ZipFile]::OpenRead($archive)
    try{
        $out=[IO.Compression.ZipFile]::Open("$stage\components.zip",[IO.Compression.ZipArchiveMode]::Create)
        try{
            foreach($entry in $engine.Entries){
                if($entry.FullName.Replace('\','/') -match '/shell/(CefView|resources|lua)/|/(NxCleaner|NxCrash)Resource\.rcc$|\.(reg|lnk|url)$'){
                    throw 'Rebuild the device archive without -ReuseCore to exclude obsolete launcher components.'
                }
                if($entry.FullName.Replace('\','/') -notmatch '^android15/nx_device/15\.0/hypervisor/[^/]+$'){continue}
                $name=$entry.Name
                $forService=$name -match '\.(dll|r0|fd)$|^MuMuNxVMMR0\.(inf|cat)$|^(MuMuNxSVC|MuMuNxHeadless|VBoxNetDHCP|VBoxNetNAT)\.exe$'
                $forDriver=$name -match '^(api-.*|msvc.*|vc.*|concrt140|ucrtbase|VBoxRT)\.dll$|^MuMuNxSup\.(inf|cat|sys)$|^SUP(Install|Uninstall)\.exe$'
                if($forService){$service+=$name}
                if($forDriver){$driver+=$name}
                if(!$forService -and !$forDriver){continue}
                $item=$out.CreateEntry($name,[IO.Compression.CompressionLevel]::Optimal)
                $item.LastWriteTime=$entry.LastWriteTime
                $inputStream=$entry.Open()
                try{
                    $dest=$item.Open()
                    try{$inputStream.CopyTo($dest)}finally{$dest.Dispose()}
                }finally{$inputStream.Dispose()}
            }
        }finally{$out.Dispose()}
    }finally{$engine.Dispose()}
    if($service.Count -ne 81 -or $driver.Count -ne 56 -or $service -notcontains 'MuMuNxSVC.exe' -or
       $service -notcontains 'VBoxC.dll' -or $service -notcontains 'VBoxProxyStub.dll' -or
       $driver -notcontains 'SUPInstall.exe' -or $driver -notcontains 'MuMuNxSup.sys'){
        throw 'Revalidate host files against the Android 15 release'
    }
    $service | Sort-Object | Set-Content -LiteralPath "$stage\service.txt" -Encoding ascii
    $driver | Sort-Object | Set-Content -LiteralPath "$stage\driver.txt" -Encoding ascii
    $opts=@('/nologo','/platform:x64','/target:winexe','/codepage:65001','/optimize+','/warnaserror+','/define:CORE',
        '/reference:System.IO.Compression.dll',"/win32icon:$root\bin\Andows.ico","/win32manifest:$PSScriptRoot\CoreSupport.manifest",
        "/out:$stage\AndowsSupport.exe","/resource:$stage\components.zip,components.zip",
        "/resource:$stage\service.txt,service.txt","/resource:$stage\driver.txt,driver.txt")
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" @opts "$root\src\SharedHost.cs" "$PSScriptRoot\CoreSupport.cs"
    if($LASTEXITCODE){throw 'Host support build failed'}
    [IO.File]::Copy("$stage\AndowsSupport.exe","$cache\core-support.exe",$true)
    (Get-FileHash -LiteralPath "$cache\core-support.exe").Hash | Set-Content "$cache\core-support.sha256" -Encoding ascii
}finally{
    $path=(Resolve-Path -LiteralPath $stage).Path
    if($path -eq $stage -and (Split-Path $path) -eq $cache -and (Split-Path -Leaf $path) -match '^support-[0-9a-f]{32}$'){
        Remove-Item -LiteralPath $path -Recurse -Force
    }
}
