# Offline checks. Run with PowerShell 7 after installer/build.ps1 -Core.
param([string]$App='bin\core\Andows.exe')
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path $App).Path)
function Read-BundledText([string]$Name){
    $reader=[IO.StreamReader]::new($assembly.GetManifestResourceStream($Name))
    try{return $reader.ReadToEnd().Trim()}finally{$reader.Dispose()}
}
foreach($pair in @(@('core.zip','core.sha256'),@('core-support.exe','core-support.sha256'))){
    if((Get-FileHash ".cache\$($pair[0])").Hash -ne (Read-BundledText $pair[1])){throw "Mismatched $($pair[0])"}
}
$config=(Read-BundledText 'core.json')|ConvertFrom-Json
if($config.product.name -ne 'AndowsPlayer' -or $config.product.product -ne 'Andows' -or $config.product.install_dir -ne '@ROOT@'){throw 'Engine isolation'}
if(@($config.exe_name.PSObject.Properties.Name | Where-Object {$_ -notin 'player','nx_device'}).Count){throw 'Unexpected launcher entry'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead((Resolve-Path .cache\core.zip).Path)
try{
    foreach($entry in $archive.Entries){
        $path=$entry.FullName.Replace('\','/')
        if($path -notmatch '^android15/nx_device/15\.0/(device|hypervisor|shell|vms/AndowsPlayer-15\.0-base)/' -or
            $path -match '(^|/)\.\./|mumu-cli|MuMuNxMain|customer_config|\.log$|\.db$|\.nemu$|\.apk$|\.jks$' -or
            $path -match '/shell/(CefView|resources|lua)/|/(NxCleaner|NxCrash)Resource\.rcc$|\.(reg|lnk|url)$'){throw "Unexpected payload $path"}
    }
    foreach($item in 'shell/MuMuNxDevice.exe','hypervisor/VBoxVMM.dll','device/libRenderer.dll','vms/AndowsPlayer-15.0-base/system.vdi'){
        if(!$archive.GetEntry("android15/nx_device/15.0/$item")){throw "Missing $item"}
    }
    $system=$archive.GetEntry('android15/nx_device/15.0/vms/AndowsPlayer-15.0-base/system.vdi')
    if($system.Length -ne 1880096768){throw 'Check Android AVC configuration for the new base image'}
    $reader=[IO.BinaryReader]::new($system.Open())
    try{
        $left=438900736
        $chunk=[byte[]]::new(1048576)
        while($left -gt 0){
            $n=$reader.Read($chunk,0,[Math]::Min($left,$chunk.Length))
            if(!$n){throw 'Truncated Android base image'}
            $left-=$n
        }
        $original=$reader.ReadBytes(6932)
    }finally{$reader.Dispose()}
    $select=$assembly.GetType('Andows.Provision').GetMethod('SelectAvcDecoder',[Reflection.BindingFlags]'NonPublic,Static')
    $updated=$select.Invoke($null,(,$original))
    if($updated.Length -ne $original.Length -or $null -ne $select.Invoke($null,(,$updated))){throw 'Non-idempotent AVC configuration'}
    $video=[xml]([Text.Encoding]::UTF8.GetString($updated))
    $decoders=@($video.Included.Decoders.MediaCodec|Where-Object type -eq 'video/avc')
    if($decoders.Count -ne 1 -or $decoders[0].name -ne 'OMX.google.h264.decoder' -or
       !($video.Included.Encoders.MediaCodec|Where-Object name -eq 'OMX.google.h264.encoder')){
        throw 'Incorrect AVC decoder or missing screen encoder'
    }
    $original[0]=$original[0] -bxor 1
    $rejected=$false
    try{$select.Invoke($null,(,$original))|Out-Null}catch{if($_.Exception.GetBaseException() -is [IO.InvalidDataException]){$rejected=$true}else{throw}}
    if(!$rejected){throw 'Unknown Android codec configuration must stay untouched'}
    'Verified AVC selection, encoder retention and rejection of unknown codec tables'
}finally{$archive.Dispose()}
$desktopStream=$assembly.GetManifestResourceStream('home.apk')
try{
    $hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($desktopStream))
    if($hash -ne (Get-FileHash bin\home.apk).Hash){throw 'Embedded desktop mismatch'}
}finally{$desktopStream.Dispose()}
$sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{"$env:LOCALAPPDATA\Android\Sdk"}
$manifest=& "$sdk\build-tools\35.0.0\aapt2.exe" dump xmltree bin\home.apk --file AndroidManifest.xml | Out-String
if($manifest -notmatch 'android.intent.category.HOME' -or
    $manifest -notmatch '(?s)E: activity .*?directBootAware\(0x01010505\)=true'){throw 'Desktop must be available before unlock'}
'Engine archive, host setup, private paths and direct boot desktop verified'
