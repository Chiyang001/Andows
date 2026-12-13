param([string]$App='.cache\fast\Andows.exe')
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$asm=[Reflection.Assembly]::LoadFile((Resolve-Path $App).Path)
$id='top.andows.gameprobe'
$item=[Activator]::CreateInstance($asm.GetType('Andows.Entry'),@($id))
if(!$item.Hash){return}
if($item.Hash -ne (Get-FileHash -LiteralPath '.cache\game\game.apk').Hash){throw 'Unrecognized game test build'}
if(!$asm.GetType('Andows.Desktop').GetMethod('Owns').Invoke($null,@($item.Shortcut,$id))){throw 'Unexpected test shortcut'}
$asm.GetType('Andows.Engine').GetMethod('Execute').Invoke($null,@('remove',$id,[Action[string]]{param($message) Write-Host $message}))
if((Test-Path -LiteralPath $item.FileName) -or (Test-Path -LiteralPath $item.Shortcut)){throw 'Game test cleanup failed'}
