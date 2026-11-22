param([string]$Root,[string]$ScreenshotDirectory)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild=& $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
$dir=Join-Path $env:TEMP ('pcl-font-typography-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
Copy-Item -Path (Join-Path $bin '*.dll'),(Join-Path $bin 'PCL Ultra.exe') -Destination $dir
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\Resources\Newtonsoft.Json.dll'),(Join-Path $Root 'Plain Craft Launcher 2\Resources\ThrottleDebounce.dll'),(Join-Path $PSScriptRoot 'font-typography.vb'),(Join-Path $PSScriptRoot 'font-glyph-assertions.vb') -Destination $dir -Force
$project=@'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
<PropertyGroup><OutputType>Exe</OutputType><AssemblyName>FontTypographyTest</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>FontTypographyTest</StartupObject><OptionInfer>On</OptionInfer></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
<Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference>
<Compile Include="font-typography.vb"/><Compile Include="font-glyph-assertions.vb"/></ItemGroup>
<Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'),$project,[Text.UTF8Encoding]::new($false))
& $msbuild (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if($LASTEXITCODE -ne 0){throw 'Font typography test build failed'}
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
foreach($phase in @('default','migration-0','migration-1','migration-2','explicit-3','save','read')) {
 & (Join-Path $dir 'out\FontTypographyTest.exe') $phase $ScreenshotDirectory
 if($LASTEXITCODE -ne 0){throw "Font typography phase failed: $phase"}
}
Write-Output ('Retained isolated font test directory: '+$dir)
