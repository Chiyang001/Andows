param([switch]$Tests)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$Sdk = "$env:LOCALAPPDATA\Android\Sdk"
if ($env:ANDROID_HOME) { $Sdk = $env:ANDROID_HOME }
$jar="$Sdk\platforms\android-35\android.jar"
$bt="$Sdk\build-tools\35.0.0"
function Invoke-Checked {
    $exe,$params = $args
    & $exe @params
    if($LASTEXITCODE){throw "$exe failed"}
}
foreach ($target in @("Bridge","Probe")) {
    if ($target -eq 'Probe' -and !$Tests){break}
    $dir = ".cache\$target"
    New-Item -ItemType Directory -Force $dir,bin | Out-Null
    $source=if($target -eq 'Bridge'){'src\Bridge.java'}else{'tests\Probe.java'}
    Invoke-Checked javac -encoding UTF-8 --release 11 -classpath $jar -d $dir $source
    $classes=(Get-ChildItem $dir -Filter *.class -Recurse).FullName
    Invoke-Checked java -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --lib $jar --min-api 28 --output $dir $classes
    if ($target -eq 'Bridge') {
        Invoke-Checked jar cf bin\bridge.jar -C $dir classes.dex
        continue
    }
    $key='.cache\probe.jks'
    if(!(Test-Path $key)){Invoke-Checked keytool -genkeypair -keyalg RSA -alias test -dname CN=Test -storepass testpass -keystore $key -validity 3650}
    foreach($id in 1,2){
        "<manifest xmlns:android='http://schemas.android.com/apk/res/android' package='top.andows.probe$id' android:versionCode='1'><uses-sdk android:minSdkVersion='28' android:targetSdkVersion='34'/><application android:label='窗口测试 $id' android:theme='@android:style/Theme.Material.Light.NoActionBar' android:icon='@android:drawable/ic_dialog_info'><activity android:name='top.andows.test.Probe' android:exported='true'><intent-filter><action android:name='android.intent.action.MAIN'/><category android:name='android.intent.category.LAUNCHER'/></intent-filter></activity></application></manifest>" | Set-Content -Encoding UTF8 "$dir\AndroidManifest.xml"
        Invoke-Checked "$bt\aapt2.exe" link -o "$dir\probe.apk" -I $jar --manifest "$dir\AndroidManifest.xml"
        Invoke-Checked jar uf "$dir\probe.apk" -C $dir classes.dex
        Invoke-Checked java -jar "$bt\lib\apksigner.jar" sign --ks $key --ks-pass pass:testpass --out ".cache\测试 应用$id.apk" "$dir\probe.apk"
    }
}
