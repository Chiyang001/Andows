# Build the Android display server from the verified scrcpy v5.1 source.
# Mirrors server/build_without_gradle.sh. Only the staged copy is patched.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$cache = Join-Path $root '.cache'
$archive = Join-Path $cache 'scrcpy-src5.zip'
$sha = '50C1BA18BACFB820315E3D16DA8988B2ACA049836100BB79BDA64F588E022AF9'
$url = 'https://codeload.github.com/Genymobile/scrcpy/zip/refs/tags/v5.1'
$sdk = if ($env:ANDROID_HOME) { $env:ANDROID_HOME } elseif ($env:ANDROID_SDK_ROOT) { $env:ANDROID_SDK_ROOT } else { "$env:LOCALAPPDATA\Android\Sdk" }
function Invoke-ScreenTool($tool) {
    & $tool @args
    if ($LASTEXITCODE) { throw "$tool failed ($LASTEXITCODE)" }
}
$platform = Get-ChildItem "$sdk\platforms" -Directory | Where-Object {
    $_.Name -match '^android-3[67](\.\d+)?$' -and (Test-Path "$($_.FullName)\android.jar")
} | Sort-Object { [version]($_.Name.Substring(8)+'.0') } -Descending | Select-Object -First 1
$tools = Get-ChildItem "$sdk\build-tools" -Directory | Where-Object {
    $_.Name -match '^3[567]\.\d+\.\d+$' -and (Test-Path "$($_.FullName)\lib\d8.jar")
} | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$platform -or !$tools) { throw 'Install Android SDK platform 36 or 37 and build-tools 35-37.' }
$bt = $tools.FullName
$android = Join-Path $platform.FullName 'android.jar'
Write-Host "Building scrcpy 5.1 with $($platform.Name), build-tools $($tools.Name)"

New-Item -ItemType Directory -Force $cache,"$root\bin" | Out-Null
if (!(Test-Path -LiteralPath $archive)) {
    $download = "$archive.part"
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $download
    if ((Get-FileHash -LiteralPath $download).Hash -ne $sha) { throw 'scrcpy source download hash mismatch' }
    Move-Item -LiteralPath $download -Destination $archive
}
if ((Get-FileHash -LiteralPath $archive).Hash -ne $sha) { throw 'scrcpy source cache hash mismatch' }
$stage = Join-Path $cache 'screen-build'
if (Test-Path -LiteralPath $stage) {
    $existing = Get-Item -LiteralPath $stage
    if ($existing.FullName -ne "$root\.cache\screen-build" -or $existing.LinkType -or (Get-Item -LiteralPath $cache).LinkType) {
        throw 'Unexpected screen-build directory'
    }
    Remove-Item -LiteralPath $existing.FullName -Recurse -Force
}
New-Item -ItemType Directory -Force "$stage\gen","$stage\classes" | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
$source = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    foreach ($entry in $source.Entries) {
        if ($entry.FullName -eq 'scrcpy-5.1/LICENSE') { $path = "$stage\LICENSE" }
        elseif ($entry.FullName -match '^scrcpy-5\.1/server/src/main/((java|aidl)/[\w/]+[.](java|aidl))$') {
            $path = Join-Path $stage $Matches[1]
            [IO.Directory]::CreateDirectory((Split-Path $path)) | Out-Null
        } else { continue }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$path)
    }
} finally { $source.Dispose() }
$package = "$stage\java\com\genymobile\scrcpy"
# API 36 lacks this compile-time constant for the Android 17 runtime check.
if ($platform.Name -like 'android-36*') {
    $levels = "$package\AndroidVersions.java"
    [IO.File]::WriteAllText($levels,[IO.File]::ReadAllText($levels).Replace('Build.VERSION_CODES.CINNAMON_BUN','37'))
}
@'
package com.genymobile.scrcpy;
public final class BuildConfig {
    public static final boolean DEBUG = false;
    public static final String VERSION_NAME = "5.1";
}
'@ | Set-Content -LiteralPath "$package\BuildConfig.java" -Encoding ASCII
if (Test-Path "$root\src\screen") {
    Copy-Item -LiteralPath "$root\src\screen\LatestFrame.java" -Destination "$package\video"
    Copy-Item -LiteralPath "$root\src\screen\AndowsInput.java" -Destination "$package\wrappers"
    if (Test-Path "$root\src\screen\patch.ps1") { & "$root\src\screen\patch.ps1" $package }
}
Push-Location $stage
try {
    Invoke-ScreenTool "$bt\aidl.exe" -ogen -Iaidl 'aidl\android\content\IOnPrimaryClipChangedListener.aidl'
    Invoke-ScreenTool "$bt\aidl.exe" -ogen -Iaidl -p "$($platform.FullName)\framework.aidl" 'aidl\android\view\IDisplayWindowListener.aidl'
    $files = Get-ChildItem java,gen -File -Filter '*.java' -Recurse | ForEach-Object { $_.FullName.Substring($stage.Length+1) }
    Invoke-ScreenTool javac -encoding UTF-8 -source 8 -target 8 '-Xlint:-options' -bootclasspath $android -classpath "$bt\core-lambda-stubs.jar" -d classes @files
    Invoke-ScreenTool jar cf classes.jar -C classes .
    Invoke-ScreenTool java -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --lib $android --min-api 28 --output . classes.jar
    Invoke-ScreenTool jar cf andows-screen.jar classes.dex LICENSE
    Copy-Item -LiteralPath andows-screen.jar -Destination "$root\bin\andows-screen.jar" -Force
} finally { Pop-Location }
