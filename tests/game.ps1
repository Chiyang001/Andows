$ErrorActionPreference="Stop"
Set-Location (Split-Path $PSScriptRoot)
$sdk="$env:LOCALAPPDATA\Android\Sdk"
$bt="$sdk\build-tools\35.0.0"
$jar="$sdk\platforms\android-35\android.jar"
$dir=".cache\game"
New-Item -ItemType Directory -Force "$dir\assets" | Out-Null
function Invoke-GameBuild {
    $exe,$params = $args
    & $exe @params
    if($LASTEXITCODE){throw "$exe failed"}
}
Invoke-GameBuild javac -encoding UTF-8 --release 11 -classpath $jar -d $dir tests\GameProbe.java
Invoke-GameBuild java -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --lib $jar --min-api 28 --output $dir "$dir\top\andows\test\GameProbe.class"
"<manifest xmlns:android='http://schemas.android.com/apk/res/android' package='top.andows.gameprobe' android:versionCode='1'><uses-sdk android:minSdkVersion='28' android:targetSdkVersion='34'/><uses-feature android:glEsVersion='0x00030000'/><application android:appCategory='game' android:label='横屏图形测试' android:theme='@android:style/Theme.Material.NoActionBar.Fullscreen'><activity android:name='top.andows.test.GameProbe' android:exported='true' android:screenOrientation='sensorLandscape'><intent-filter><action android:name='android.intent.action.MAIN'/><category android:name='android.intent.category.LAUNCHER'/></intent-filter></activity></application></manifest>" | Set-Content -Encoding utf8 "$dir\AndroidManifest.xml"
$stream=[IO.File]::Create((Join-Path $PWD "$dir\assets\test.dat"))
try{$stream.SetLength(512MB)}finally{$stream.Dispose()}
Invoke-GameBuild "$bt\aapt2.exe" link -o "$dir\base.apk" -I $jar --manifest "$dir\AndroidManifest.xml"
Invoke-GameBuild jar uf0 "$dir\base.apk" -C $dir classes.dex -C $dir assets
Invoke-GameBuild java -jar "$bt\lib\apksigner.jar" sign --ks .cache\probe.jks --ks-pass pass:testpass --out "$dir\game.apk" "$dir\base.apk"
Get-Item "$dir\game.apk" | Format-Table Name,Length
