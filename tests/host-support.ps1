param([string]$OriginalComponents='')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$cache=(Resolve-Path -LiteralPath "$root\.cache").Path
$temp=Join-Path $cache ('host-tests-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try{
    $helper=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$cache\core-support.exe"))
    $refs=@('/nologo','/platform:x64','/codepage:65001','/target:exe','/main:TestHost','/define:CORE','/reference:System.IO.Compression.dll')
    foreach($resource in 'components.zip','service.txt','driver.txt'){
        $stream=$helper.GetManifestResourceStream($resource)
        try{
            $copy=[IO.File]::Create("$temp\$resource")
            try{$stream.CopyTo($copy)}finally{$copy.Dispose()}
        }finally{$stream.Dispose()}
        $refs+="/resource:$temp\$resource,$resource"
    }
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" @refs "/out:$temp\Test.exe" "$root\src\SharedHost.cs" "$root\installer\CoreSupport.cs" "$PSScriptRoot\HostSupport.cs"
    if($LASTEXITCODE){throw 'Cannot compile host setup tests'}
    $options=@($temp)
    if($OriginalComponents){$options+=(Resolve-Path -LiteralPath $OriginalComponents).Path}
    & "$temp\Test.exe" @options
    if($LASTEXITCODE){throw 'Host setup test failed'}
}finally{
    $resolved=(Resolve-Path -LiteralPath $temp).Path
    if($resolved -eq $temp -and (Split-Path $resolved) -eq $cache -and (Split-Path -Leaf $resolved) -match '^host-tests-[0-9a-f]{32}$'){
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
