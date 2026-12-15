param([string]$App='bin\Andows.exe',[string]$DestinationRoot='')
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path $App).Path)
$store=$assembly.GetType('Andows.Storage')
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$move=$store.GetMethod('Relocate',$flags)
$location=$store.GetMethod('Location',$flags)
$id='AndowsStorage-'+[Guid]::NewGuid().ToString('N')
if(!$DestinationRoot){$DestinationRoot=(Resolve-Path '.cache').Path}
$work=[IO.Path]::Combine((Resolve-Path '.cache').Path,$id)
$other=[IO.Path]::Combine((Resolve-Path -LiteralPath $DestinationRoot).Path,$id)
$old=[IO.Path]::Combine($work,'old')
$new=[IO.Path]::Combine($other,'AndowsData')
if((Test-Path -LiteralPath $work) -or (Test-Path -LiteralPath $other)){throw 'Test path in use'}
try{
    New-Item -ItemType Directory -Path "$old\avd\Andows.avd","$old\apps\32+top.andows.probe","$old\empty" -Force|Out-Null
    New-Item -ItemType Directory -Path $other -Force|Out-Null
    [IO.File]::WriteAllText("$other\Andows.runtime",'local')
    if($location.Invoke($null,@($other)) -ne $new){throw 'Runtime not next to application'}
    [IO.File]::WriteAllText("$old\apps\32+top.andows.probe\info.txt",'示例')
    [IO.File]::WriteAllBytes("$old\avd\Andows.avd\userdata-qemu.img",([byte[]]::new(100070)))
    $hash=(Get-FileHash "$old\avd\Andows.avd\userdata-qemu.img").Hash
    $blocked=$false
    try{$move.Invoke($null,@($old,"$old\inner"))}catch{$blocked=$true}
    if(!$blocked){throw 'Nested destination was allowed'}
    $move.Invoke($null,@($old,$new))
    if((Test-Path -LiteralPath $old) -or !(Test-Path -LiteralPath "$new\empty") -or
       (Get-FileHash "$new\avd\Andows.avd\userdata-qemu.img").Hash -ne $hash -or
       [IO.File]::ReadAllText("$new\apps\32+top.andows.probe\info.txt") -ne '示例'){throw 'Contents changed'}
    New-Item -ItemType Directory -Path $old |Out-Null
    $blocked=$false
    try{$move.Invoke($null,@($old,$new))}catch{$blocked=$true}
    if(!$blocked){throw 'Merged two installations'}
    "Verified runtime discovery, data move and conflict handling on $([IO.Path]::GetPathRoot($other))"
}finally{
    foreach($dir in @($work,$other) | Select-Object -Unique){
        if(!(Test-Path -LiteralPath $dir)){continue}
        $entry=Get-Item -LiteralPath $dir
        if($entry.FullName -eq $dir -and $entry.Name -eq $id -and !$entry.LinkType){
            Remove-Item -LiteralPath $entry.FullName -Recurse -Force
        }
    }
}
