param([switch]$InputMethod)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{"$env:LOCALAPPDATA\Android\Sdk"}
$jar="$sdk\platforms\android-35\android.jar"
$bt="$sdk\build-tools\35.0.0"
$module=if($InputMethod){'input'}else{'home'}
$work=".cache\$module"
New-Item -ItemType Directory -Force "$work\res\drawable-nodpi","$work\classes",'.cache\home',bin |Out-Null
function Invoke-HomeTool {
    $tool,$params=$args
    & $tool @params
    if($LASTEXITCODE){throw "$tool failed"}
}
# The icon generator writes a single PNG entry at byte 22.
$icon=[IO.File]::ReadAllBytes("$PWD\bin\Andows.ico")
[IO.File]::WriteAllBytes("$PWD\$work\res\drawable-nodpi\andows.png",$icon[22..($icon.Length-1)])
if($InputMethod){
    New-Item -ItemType Directory -Force "$work\res\xml" |Out-Null
    Copy-Item -LiteralPath 'src\input\keyboard.xml' -Destination "$work\res\xml\keyboard.xml" -Force
}
$sources=(Get-ChildItem "src\$module" -Filter '*.java' -File).FullName
Invoke-HomeTool javac -encoding UTF-8 --release 11 -classpath $jar -d "$work\classes" @sources
$classes=(Get-ChildItem "$work\classes" -Filter *.class -File -Recurse).FullName
Invoke-HomeTool java -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --lib $jar --min-api 28 --output $work $classes
Invoke-HomeTool "$bt\aapt2.exe" compile --dir "$work\res" -o "$work\assets.zip"
Invoke-HomeTool "$bt\aapt2.exe" link -o "$work\unsigned.apk" -I $jar --manifest "src\$module\AndroidManifest.xml" "$work\assets.zip"
Invoke-HomeTool jar uf "$work\unsigned.apk" -C $work classes.dex
$key='.cache\home\home.jks'
$secret='.cache\home\home.dpapi'
if(!(Test-Path $key)){
    $password=ConvertTo-SecureString ([Guid]::NewGuid().ToString('N')) -AsPlainText -Force
    $password|ConvertFrom-SecureString|Set-Content -Encoding ascii $secret
}
try{
    $env:ANDOWS_HOME_KEY=([Net.NetworkCredential]::new('',((Get-Content $secret)|ConvertTo-SecureString))).Password
    if(!(Test-Path $key)){
        Invoke-HomeTool keytool -genkeypair -keyalg RSA -keysize 3072 -alias home -dname CN=Andows '-storepass:env' ANDOWS_HOME_KEY -keystore $key -validity 10000
    }
    Invoke-HomeTool java -jar "$bt\lib\apksigner.jar" sign --ks $key --ks-pass env:ANDOWS_HOME_KEY --out "bin\$module.apk" "$work\unsigned.apk"
    Invoke-HomeTool java -jar "$bt\lib\apksigner.jar" verify "bin\$module.apk"
}finally{Remove-Item Env:\ANDOWS_HOME_KEY -ErrorAction SilentlyContinue}
