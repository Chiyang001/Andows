# Seed completed blocks from verified archives. Request missing ranges over HTTPS.
param([string]$App='bin\online\Andows.exe',[switch]$Full)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path $App).Path)
$type=$assembly.GetType('Andows.Provision')
$download=$type.GetMethod('DownloadMissing',[Reflection.BindingFlags]'NonPublic,Static')
if(!$download){throw 'Build the online edition first'}
$progress=[Action[string]][Console]::WriteLine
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
        }
    }
    $download.Invoke($null,@([string]$data,$progress))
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
