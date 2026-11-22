param([string]$Root, [string]$ScreenshotDirectory, [string]$BinDirectory)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
if (-not $BinDirectory) { $BinDirectory = Join-Path $Root 'Plain Craft Launcher 2\bin' }
$dir = Join-Path $env:TEMP ('pcl-pro-popup-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
if (-not $ScreenshotDirectory) { $ScreenshotDirectory = Join-Path $dir 'screenshots' }
Copy-Item -Path (Join-Path $BinDirectory '*.dll'), (Join-Path $BinDirectory 'PCL Ultra.exe') -Destination $dir
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\Resources\Newtonsoft.Json.dll'), (Join-Path $Root 'Plain Craft Launcher 2\Resources\ThrottleDebounce.dll'), (Join-Path $PSScriptRoot 'pro-popup-polish.vb') -Destination $dir -Force
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003"><PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ProPopupPolishTest</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>ProPopupPolishTest</StartupObject><OptionInfer>On</OptionInfer></PropertyGroup><ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/><Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference><Compile Include="pro-popup-polish.vb"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'), $project, [Text.UTF8Encoding]::new($false))
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
& $msbuild (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Popup fixture compilation failed.' }
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
& (Join-Path $dir 'out\ProPopupPolishTest.exe') $ScreenshotDirectory
if ($LASTEXITCODE -ne 0) { throw 'Popup runtime checks failed.' }
Write-Output ('Retained isolated popup fixture: ' + $dir)
