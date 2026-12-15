# Use the same SDK and disposable signing key as build.ps1 -Tests.
param([string]$App='bin\Andows.exe',[switch]$Native)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{"$env:LOCALAPPDATA\Android\Sdk"}
$bt="$sdk\build-tools\35.0.0"
$platform="$sdk\platforms\android-35\android.jar"
$dir='.cache\apks'
New-Item -ItemType Directory -Force $dir | Out-Null
if(!(Test-Path '.cache\Probe\classes.dex')){throw 'Run build.ps1 -Tests first'}
function Invoke-SdkTool {
    $tool,$params=$args
    & $tool @params
    if($LASTEXITCODE){throw "$tool failed"}
}
if($Native){
    $ndk=Get-ChildItem "$sdk\ndk" -Directory | Sort-Object Name -Descending | Select-Object -First 1
    $clang=Join-Path $ndk.FullName 'toolchains\llvm\prebuilt\windows-x86_64\bin\clang.exe'
    $targets=@{'x86'='i686';'x86_64'='x86_64';'arm64-v8a'='aarch64';'armeabi-v7a'='armv7a'}
    foreach($abi in $targets.Keys){
        $target=$targets[$abi]+$(if($abi -eq 'armeabi-v7a'){'-linux-androideabi28'}else{'-linux-android28'})
        New-Item -ItemType Directory -Force "$dir\lib\$abi" | Out-Null
        "int andows_abi(void){return sizeof(void*);}" | Set-Content -Encoding ascii "$dir\probe.c"
        Invoke-SdkTool $clang "--target=$target" -shared -fPIC "$dir\probe.c" -o "$dir\lib\$abi\libsplitprobe.so"
    }
}
function New-SignedPart($name,$split,$version=1) {
    if($split){
        $xml="<manifest xmlns:android='http://schemas.android.com/apk/res/android' package='top.andows.splitprobe' android:versionCode='$version' split='$split'><uses-sdk android:minSdkVersion='28' android:targetSdkVersion='34'/><application android:hasCode='false'/></manifest>"
    }else{
        $xml=(Get-Content .cache\Probe\AndroidManifest.xml -Raw) -replace 'top.andows.probe\d','top.andows.splitprobe'
    }
    Set-Content "$dir\AndroidManifest.xml" $xml -Encoding utf8
    Invoke-SdkTool "$bt\aapt2.exe" link -o "$dir\raw.apk" -I $platform --manifest "$dir\AndroidManifest.xml"
    if(!$split){Invoke-SdkTool jar uf "$dir\raw.apk" -C .cache\Probe classes.dex}
    if($Native -and $split){
        foreach($abi in $targets.Keys){
            if("config."+$abi.Replace('-','_') -eq $split){
                Invoke-SdkTool jar uf "$dir\raw.apk" -C $dir "lib/$abi/libsplitprobe.so"
            }
        }
    }
    Invoke-SdkTool java -jar "$bt\lib\apksigner.jar" sign --ks .cache\probe.jks --ks-pass pass:testpass --out "$dir\$name.apk" "$dir\raw.apk"
}
New-SignedPart base ''
New-SignedPart zh 'config.zh'
New-SignedPart x64 'config.x86_64'
New-SignedPart arm64 'config.arm64_v8a'
New-SignedPart v7 'config.armeabi_v7a'
New-SignedPart x86 'config.x86'
New-SignedPart other 'config.en' 2
Add-Type -AssemblyName System.IO.Compression.FileSystem
function New-ApkSet($name,$parts) {
    $file=Join-Path (Resolve-Path $dir).Path "$name.apks"
    $zip=[IO.Compression.ZipArchive]::new([IO.File]::Create($file),[IO.Compression.ZipArchiveMode]::Create)
    try{
        $i=0
        foreach($part in $parts){
            $path=if($part -eq 'mixed'){'.cache\测试 应用1.apk'}else{"$dir\$part.apk"}
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Resolve-Path $path).Path,"splits/$i.apk") | Out-Null
            $i++
        }
    }finally{$zip.Dispose()}
    return $file
}
$type=[Reflection.Assembly]::LoadFile((Resolve-Path $App).Path).GetType('Andows.Apk')
foreach($case in @(
    @('多架构',@('v7','zh','base','x64','x86','arm64'),$false,'base,zh,x64','x86_64,arm64-v8a'),
    @('仅ARM64',@('base','arm64'),$false,'base,arm64','x86_64,arm64-v8a'),
    @('仅ARM32',@('v7','base','zh'),$true,'base,v7,zh','x86_64,x86,arm64-v8a,armeabi-v7a'),
    @('仅x86',@('base','x86'),$true,'base,x86','x86_64,x86,arm64-v8a,armeabi-v7a'),
    @('通用',@('base'),$false,'base','x86_64,arm64-v8a')
)){
    $file=New-ApkSet $case[0] $case[1]
    $a=[Activator]::CreateInstance($type,@([string]$file))
    try{
        if($a.Package -ne 'top.andows.splitprobe' -or $a.Needs32 -ne $case[2] -or $a.Hash -ne (Get-FileHash $file).Hash){throw 'Wrong metadata'}
        $files=$a.SelectFiles($case[4])
        $names=foreach($f in $files){$case[1][[int][IO.Path]::GetFileNameWithoutExtension($f)]}
        if(($names -join ',') -ne $case[3]){throw "Unexpected split selection $names"}
        if($a.Needs32){
            $failed=$false
            try{$a.SelectFiles('x86_64,arm64-v8a')}catch{$failed=$true}
            if(!$failed){throw 'Accepted mismatched ABI'}
        }
    }finally{$a.Dispose()}
    if(Test-Path (Split-Path $files[0])){throw 'Temporary APKs not removed'}
    "Verified $file"
}
foreach($bad in @(@('base','mixed'),@('zh','x86'),@('base','zh','zh'),@('base','other'))){
    $file=New-ApkSet 'invalid' $bad
    $failed=$false
    try{[Activator]::CreateInstance($type,@([string]$file)).Dispose()}catch{$failed=$_.Exception.GetBaseException() -is [FormatException]}
    if(!$failed){throw "Failed to reject $bad"}
}
'Rejected missing base, mixed packages, duplicate splits and version mismatch'
