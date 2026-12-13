param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$Destination,[string]$Archives='.cache')
$ErrorActionPreference='Stop'
if($PSVersionTable.PSEdition -ne 'Desktop'){throw 'Use Windows PowerShell 5.1 (.NET Framework)'}
if(Test-Path -LiteralPath $Destination){throw 'Use a new destination'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$assembly=[Reflection.Assembly]::LoadFile((Resolve-Path -LiteralPath $App).Path)
$install=$assembly.GetType('Andows.Provision').GetMethod('Install',[Reflection.BindingFlags]'NonPublic,Static')
$install.Invoke($null,@([string](Resolve-Path -LiteralPath $Archives).Path,[string]$Destination))
$img=Get-Item -LiteralPath "$Destination\engine\system-images\android-34\google_apis\x86_64\system.img"
if($img.Length -ne 4306501632 -or (Get-FileHash -LiteralPath $img.FullName).Hash -ne '156534AA2C707EDFB57026F7B573A561E513433D7643D9CE3230AE6D65804C7A'){
    throw 'ZIP64 system image mismatch'
}
