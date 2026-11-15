param([string]$Root)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Xaml
$bin = Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach ($name in @('Newtonsoft.Json','ThrottleDebounce')) { [Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$name.dll")) | Out-Null }
[Reflection.Assembly]::LoadFrom((Join-Path $bin 'MeloongCore.dll')) | Out-Null
[Reflection.Assembly]::LoadFrom((Join-Path $bin 'MeloongCore.Wpf.dll')) | Out-Null
[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCLCS.dll')) | Out-Null
[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe')) | Out-Null
$temp = Join-Path $env:TEMP ('pcl-ultra-core-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
$path = Join-Path $temp 'state.json'
$a = [Newtonsoft.Json.Linq.JObject]::Parse('{"value":1}')
$b = [Newtonsoft.Json.Linq.JObject]::Parse('{"value":2}')
[PCL.UltraJsonStore]::WriteObject($path,$a)
[PCL.UltraJsonStore]::WriteObject($path,$b)
if ([PCL.UltraJsonStore]::ReadObject($path)['value'].ToString() -ne '2') { throw 'Atomic JSON read failed' }
if (-not (Test-Path -LiteralPath ($path + '.bak'))) { throw 'JSON backup absent' }
if ((Get-ChildItem -LiteralPath $temp -Filter '*.tmp').Count -ne 0) { throw 'JSON temporary files leaked' }
[IO.File]::WriteAllText($path,'invalid json')
[PCL.UltraJsonStore]::WriteObject($path,$b)
$backup=[Newtonsoft.Json.Linq.JObject]::Parse([IO.File]::ReadAllText($path+'.bak'))
if ($backup['value'].ToString() -ne '1') { throw 'Damaged config overwrote valid backup' }
$normal = '<TextBlock xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Text="hello" />'
$obj = [PCL.UltraXaml]::Load($normal)
if ($obj.Text -ne 'hello') { throw 'XAML content failed' }
$legacy = '<local:MyCard xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:local="clr-namespace:PCL;assembly=Plain Craft Launcher 2" />'
$normalized = [PCL.UltraXaml]::NormalizeAssemblyNamespaces($legacy)
if ($normalized.Contains('assembly=Plain Craft Launcher 2')) { throw 'Legacy assembly not normalized' }
$rejected=$false
try { [PCL.UltraXaml]::Load('<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" />') | Out-Null } catch { $rejected=$true }
if (-not $rejected) { throw 'Disallowed Window accepted' }
$rejected=$false
try { [PCL.UltraXaml]::Load('<!DOCTYPE x [<!ENTITY x SYSTEM "file:///C:/Windows/win.ini">]><TextBlock xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Text="&x;"/>') | Out-Null } catch { $rejected=$true }
if (-not $rejected) { throw 'DTD accepted' }
Write-Output 'PASS: atomic JSON, backup, no temp leaks, dynamic XAML, legacy namespace, blocked Window and DTD'
Write-Output ('Test files retained: ' + $temp)
