param([Parameter(Mandatory=$true)][string]$Source,[Parameter(Mandatory=$true)][string]$MakeNSIS)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$cache=(Resolve-Path -LiteralPath "$root\.cache").Path
$stage=Join-Path $cache ('engine-'+[Guid]::NewGuid().ToString('N'))
Add-Type -AssemblyName System.IO.Compression.FileSystem
try{
    & "$PSScriptRoot\collect-core.ps1" -Source $Source -Destination "$stage\android15"
    $hypervisor="$stage\android15\nx_device\15.0\hypervisor"
    & $MakeNSIS /V2 /INPUTCHARSET UTF8 "/DHV=$hypervisor" "$PSScriptRoot\CoreSupport.nsi"
    if($LASTEXITCODE){throw 'System support installer failed'}
    (Get-FileHash -LiteralPath "$cache\core-support.exe").Hash |Set-Content "$cache\core-support.sha256" -Encoding ascii
    $archive=Join-Path $stage 'core.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory("$stage\android15",$archive,[IO.Compression.CompressionLevel]::Fastest,$true)
    if((Get-Item -LiteralPath $archive).Length -gt 1980MB){throw 'Engine package too large for NSIS'}
    [IO.File]::Copy($archive,"$cache\core.zip",$true)
    (Get-FileHash -LiteralPath "$cache\core.zip").Hash |Set-Content "$cache\core.sha256" -Encoding ascii
}finally{
    if(Test-Path -LiteralPath $stage){
        $resolved=(Resolve-Path -LiteralPath $stage).Path
        if($resolved -ne $stage -or (Split-Path $resolved) -ne $cache -or (Split-Path $resolved -Leaf) -notmatch '^engine-[a-f0-9]{32}$'){throw 'Unexpected engine stage path'}
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
