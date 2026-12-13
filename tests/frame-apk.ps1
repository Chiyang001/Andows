$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$sdk="$env:LOCALAPPDATA\Android\Sdk"
$bt="$sdk\build-tools\35.0.0"
$jar="$sdk\platforms\android-35\android.jar"
$dir=".cache\frames"
New-Item -ItemType Directory -Force $dir | Out-Null
function Invoke-FrameBuild {
    $exe,$params = $args
    & $exe @params
    if($LASTEXITCODE){throw "$exe failed"}
}
Invoke-FrameBuild javac -encoding UTF-8 --release 11 -classpath $jar -d $dir tests\FrameProbe.java
$classes=(Get-ChildItem "$dir\top\andows\test" -Filter *.class).FullName
Invoke-FrameBuild java -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --lib $jar --min-api 28 --output $dir @classes
"<manifest xmlns:android='http://schemas.android.com/apk/res/android' package='top.andows.frameprobe' android:versionCode='1'><uses-sdk android:minSdkVersion='28' android:targetSdkVersion='34'/><application android:label='Andows 流畅度测试' android:theme='@android:style/Theme.Material.NoActionBar.Fullscreen'><activity android:name='top.andows.test.FrameProbe' android:exported='true'><intent-filter><action android:name='android.intent.action.MAIN'/><category android:name='android.intent.category.LAUNCHER'/></intent-filter></activity></application></manifest>" | Set-Content -Encoding utf8 "$dir\AndroidManifest.xml"
Invoke-FrameBuild "$bt\aapt2.exe" link -o "$dir\base.apk" -I $jar --manifest "$dir\AndroidManifest.xml"
Invoke-FrameBuild jar uf "$dir\base.apk" -C $dir classes.dex
if(!(Test-Path .cache\probe.jks)){Invoke-FrameBuild keytool -genkeypair -keyalg RSA -alias test -dname CN=Test -storepass testpass -keystore .cache\probe.jks -validity 3650}
Invoke-FrameBuild java -jar "$bt\lib\apksigner.jar" sign --ks .cache\probe.jks --ks-pass pass:testpass --out "$dir\frame.apk" "$dir\base.apk"
