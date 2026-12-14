param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$Destination,[string]$Archives='.cache')
$ErrorActionPreference='Stop'
if($PSVersionTable.PSEdition -ne 'Desktop'){throw 'Use Windows PowerShell 5.1 (.NET Framework)'}
if(Test-Path -LiteralPath $Destination){throw 'Use a new destination'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path -LiteralPath $App).Path)
$install=$assembly.GetType('Andows.Provision').GetMethod('Install',[Reflection.BindingFlags]'NonPublic,Static')
$install.Invoke($null,@([string](Resolve-Path -LiteralPath $Archives).Path,[string]$Destination))
$api=$assembly.GetType('Andows.Engine').GetField('Api',[Reflection.BindingFlags]'NonPublic,Static').GetRawConstantValue()
$expected=if($api -eq '33'){'B8CB55D00A5CD18B9A2D71A3406F21BD56E8F3F64B254B24A02C2230561A7A3E'}else{'156534AA2C707EDFB57026F7B573A561E513433D7643D9CE3230AE6D65804C7A'}
$img=Get-Item -LiteralPath "$Destination\engine\system-images\android-$api\google_apis\x86_64\system.img"
if($img.Length -ne 4306501632 -or (Get-FileHash -LiteralPath $img.FullName).Hash -ne $expected){
    throw 'ZIP64 system image mismatch'
}
