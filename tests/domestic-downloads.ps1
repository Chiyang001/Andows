param([string]$App='bin\core\Andows.exe',[switch]$Full)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$cache=(Resolve-Path -LiteralPath .cache).Path
$id='download-test-'+[Guid]::NewGuid().ToString('N')
$temp=Join-Path $cache $id
New-Item -ItemType Directory -Path $temp |Out-Null
try{
    Copy-Item -LiteralPath $App -Destination "$temp\Andows.exe"
    Copy-Item -LiteralPath installer\Andows.runtime -Destination $temp
    $options=@()
    if($Full){
        Copy-Item -LiteralPath .cache\scrcpy.zip -Destination $temp
        $options+='full'
    }
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /codepage:65001 "/out:$temp\Verify.exe" tests\DomesticDownloads.cs
    if($LASTEXITCODE){throw 'Compile failed'}
    & "$temp\Verify.exe" @options
    if($LASTEXITCODE){throw 'Download check failed'}
}finally{
    $path=(Resolve-Path -LiteralPath $temp).Path
    if($path -eq $temp -and (Split-Path $path) -eq $cache -and (Split-Path -Leaf $path) -eq $id -and !(Get-Item -LiteralPath $path).LinkType){
        Remove-Item -LiteralPath $path -Recurse -Force
    }
}
