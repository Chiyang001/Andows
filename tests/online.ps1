# Seed completed blocks from verified archives. Request missing ranges over HTTPS.
param([string]$App='bin\online\Andows.exe',[switch]$Full)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path $App).Path)
$type=$assembly.GetType('Andows.Provision')
$download=$type.GetMethod('DownloadMissing',[Reflection.BindingFlags]'NonPublic,Static')
if(!$download){throw 'Build the online edition first'}
$progress=[Action[string]]{param($message) Write-Host $message}
Add-Type -TypeDefinition @'
using System;
public static class DownloadProbe {
    public static long Total,Max;
    public static int Updates;
    public static bool Complete,Hidden;
    public static Action<long,long,double> Report=(done,total,speed)=>{
        if(total==0){Hidden=true;return;}
        if(done<0 || done>total || speed<0 || (Total>0 && total!=Total))throw new Exception("Bad transfer progress");
        Total=total;Updates++;
        if(done>Max+128*1048576L || done==total){
            Max=done;
            Console.WriteLine("{0:0.0}% {1:0.0} MiB/s",done*100.0/total,speed/1048576);
        }
        if(done==total)Complete=true;
    };
}
'@
$type.GetField('Progress',[Reflection.BindingFlags]'NonPublic,Static').SetValue($null,[DownloadProbe]::Report)
$id='online-test-'+[Guid]::NewGuid().ToString('N')
$cache=(Resolve-Path .cache).Path
$data=Join-Path $cache $id
$block=$type.GetField('Block',[Reflection.BindingFlags]'NonPublic,Static').GetRawConstantValue()
try {
    if(!$Full){
        & .\installer\runtime.ps1
        foreach($name in 'emulator.zip','android.zip'){
            $zip=Get-Item ".cache\$name"
            $dir=Join-Path "$data\downloads" (Get-FileHash $zip.FullName).Hash
            New-Item -ItemType Directory -Path $dir -Force|Out-Null
            $file=$zip.OpenRead()
            try{
                $buf=[byte[]]::new($block)
                for($i=0;$file.Position -lt $file.Length;$i++){
                    $n=$file.Read($buf,0,$block)
                    if($i -eq 0 -or $i -eq 3 -or $file.Position -eq $file.Length){continue}
                    if($n -ne $block){throw 'Unexpected short read'}
                    [IO.File]::WriteAllBytes("$dir\$name.$i.part",$buf)
                }
            }finally{$file.Dispose()}
            [IO.File]::WriteAllText("$dir\$name.3.part",'incomplete')
            [IO.File]::WriteAllBytes("$dir\$name.2.part",[byte[]]::new($block))
        }
    }
    $download.Invoke($null,@([string]$data,$progress))
    if(![DownloadProbe]::Complete -or ![DownloadProbe]::Hidden -or [DownloadProbe]::Updates -lt 6){throw 'Missing download progress'}
    "Verified $([DownloadProbe]::Updates) progress updates, $([DownloadProbe]::Total) bytes"
    if(!(Test-Path "$data\engine\platform-tools\adb.exe") -or !(Test-Path "$data\bridge.jar")){throw 'Missing support files'}
    if(Get-ChildItem "$data\downloads" -Recurse -File){throw 'Download cache not cleared'}
    # A null callback would fail immediately if a second invocation tried to download.
    $download.Invoke($null,@([string]$data,$null))
    'Online setup and reuse OK'
} finally {
    if(Test-Path -LiteralPath $data){
        $temp=Get-Item -LiteralPath $data
        if($temp.Parent.FullName -eq $cache -and $temp.Name -eq $id -and !$temp.LinkType){
            Remove-Item -LiteralPath $temp.FullName -Recurse -Force
        }
    }
}
