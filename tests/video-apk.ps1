param([string]$FFmpeg='ffmpeg.exe',[string]$Size='1920x1080',[int]$Seconds=45)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$sdk="$env:LOCALAPPDATA\Android\Sdk"
$bt="$sdk\build-tools\35.0.0"
$jar="$sdk\platforms\android-35\android.jar"
$dir=".cache\videoprobe"
New-Item -ItemType Directory -Force $dir | Out-Null
function Invoke-VideoBuild {
    $exe,$params = $args
    & $exe @params
    if($LASTEXITCODE){throw "$exe failed"}
}
New-Item -ItemType Directory -Force "$dir\res\raw" |Out-Null
Invoke-VideoBuild $FFmpeg -loglevel error -y -f lavfi -i "testsrc2=size=${Size}:rate=60" -f lavfi -i 'anullsrc=r=48000:cl=stereo' -t $Seconds '-c:v' libx264 -preset veryfast -threads 6 -crf 20 -pix_fmt yuv420p -g 60 '-c:a' aac "$dir\res\raw\clip.mp4"
Invoke-VideoBuild "$bt\aapt2.exe" compile --dir "$dir\res" -o "$dir\assets.zip"
Invoke-VideoBuild javac -encoding UTF-8 --release 11 -classpath $jar -d $dir tests\VideoProbe.java
$classes=(Get-ChildItem "$dir\top\andows\test" -Filter *.class).FullName
Invoke-VideoBuild java -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --lib $jar --min-api 28 --output $dir @classes
"<manifest xmlns:android='http://schemas.android.com/apk/res/android' package='top.andows.videoprobe' android:versionCode='1'><uses-sdk android:minSdkVersion='28' android:targetSdkVersion='34'/><application android:label='Andows 视频测试' android:theme='@android:style/Theme.Material.NoActionBar.Fullscreen'><activity android:name='top.andows.test.VideoProbe' android:screenOrientation='portrait' android:exported='true'><intent-filter><action android:name='android.intent.action.MAIN'/><category android:name='android.intent.category.LAUNCHER'/></intent-filter></activity></application></manifest>" | Set-Content -Encoding utf8 "$dir\AndroidManifest.xml"
Invoke-VideoBuild "$bt\aapt2.exe" link -0 mp4 -o "$dir\base.apk" "$dir\assets.zip" -I $jar --manifest "$dir\AndroidManifest.xml"
Invoke-VideoBuild jar uf "$dir\base.apk" -C $dir classes.dex
if(!(Test-Path .cache\probe.jks)){Invoke-VideoBuild keytool -genkeypair -keyalg RSA -alias test -dname CN=Test -storepass testpass -keystore .cache\probe.jks -validity 3650}
Invoke-VideoBuild java -jar "$bt\lib\apksigner.jar" sign --ks .cache\probe.jks --ks-pass pass:testpass --out "$dir\video.apk" "$dir\base.apk"
