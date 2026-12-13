$ErrorActionPreference='Stop'
Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices;using System.Text;public class Associations { [DllImport("Shlwapi.dll",CharSet=CharSet.Unicode)] public static extern int AssocQueryString(uint flags,uint type,string association,string extra,StringBuilder result,ref int size); }'
$size=2048
$buf=[Text.StringBuilder]::new($size)
$res=[Associations]::AssocQueryString(0,2,'.apk','open',$buf,[ref]$size)
if($res){ throw "Windows association error $res" }
$buf.ToString()
if($buf.ToString() -ne (Resolve-Path .\bin\Andows.exe).Path){throw 'Unexpected APK association'}
