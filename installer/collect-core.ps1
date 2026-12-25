param([Parameter(Mandatory=$true)][string]$Destination,[string]$Source="$env:ProgramFiles\Netease\MuMu")
$ErrorActionPreference='Stop'
$Source=(Resolve-Path -LiteralPath $Source).Path
$Destination=[IO.Path]::GetFullPath($Destination)
if(Test-Path -LiteralPath $Destination){throw 'Stage only into a new directory'}
$family='nx_device\15.0'
$nx=Join-Path $Source $family
$boot=Join-Path $nx 'shell\MuMuNxDevice.exe'
if(!(Test-Path -LiteralPath $boot)){throw 'Android 15 engine missing'}
$version=(Get-Content -LiteralPath "$Source\configs\main\install_config.json" -Raw -Encoding UTF8|ConvertFrom-Json).engines.mumu15
if($version.player.version -ne '15.8.8.5893' -or $version.vms.version -ne '152.0.50.004'){throw 'Revalidate runtime config before packaging a new engine version'}
foreach($file in $boot,"$nx\hypervisor\MuMuNxSup.sys","$nx\hypervisor\SUPInstall.exe","$nx\hypervisor\MuMuNxSVC.exe"){
    if((Get-AuthenticodeSignature -LiteralPath $file).Status -ne 'Valid'){throw "Invalid engine signature $file"}
}
function Copy-EngineFile([string]$Relative){
    $file=Get-Item -LiteralPath (Join-Path $Source $Relative)
    if($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Invalid engine file $Relative"}
    $out=Join-Path $Destination $Relative
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($out))|Out-Null
    [IO.File]::Copy($file.FullName,$out)
}
# Only binaries and shipped static resources. Never collect live machines, preferences,
# shell state, logs, caches, phone identifiers, installation metadata or device keys.
foreach($part in 'shell','device','hypervisor'){
    foreach($file in (Get-ChildItem -LiteralPath "$nx\$part" -File)){
        if($file.Extension -eq '.dll' -or ($part -eq 'hypervisor' -and $file.Extension -in '.sys','.r0','.cat','.inf','.fd') -or
           $file.Name -in 'MuMuNxDevice.exe','qt.conf','licenses.txt','RendererDetector.exe','vkms.exe','MuMuNxSVC.exe','SUPInstall.exe','SUPUninstall.exe','VBoxManage.exe','MuMuNxHeadless.exe','VBoxNetNAT.exe','VBoxNetDHCP.exe','adb.exe'){
            Copy-EngineFile "$family\$part\$($file.Name)"
        }
    }
}
# Keep only the device shell. The standalone launcher's message center,
# browser helper, editor, maintenance UI and debug registration are unused.
Copy-EngineFile "$family\shell\rcc\NxDeviceResource.rcc"
Copy-EngineFile "$family\shell\theme\theme.ini"
foreach($part in 'shell\plugins','shell\qml','shell\x86','shell\sdk','device\sdk'){
    foreach($file in (Get-ChildItem -LiteralPath "$nx\$part" -File -Recurse)){
        Copy-EngineFile $file.FullName.Substring($Source.Length+1)
    }
}
foreach($file in 'system.vdi','system.raw','ota.vdi','data-lite.vdi','data.vdi'){
    Copy-EngineFile "$family\vms\MuMuPlayer-15.0-base\$file"
}
Rename-Item -LiteralPath "$Destination\$family\vms\MuMuPlayer-15.0-base" -NewName 'AndowsPlayer-15.0-base'
