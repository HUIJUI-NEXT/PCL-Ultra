param([string]$Root)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild=& $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
$dir=Join-Path $env:TEMP ('ultra-media-host-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $dir|Out-Null
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
Copy-Item -Path (Join-Path $bin '*.dll'),(Join-Path $bin 'PCL Ultra.exe') -Destination $dir
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\Resources\Newtonsoft.Json.dll'),(Join-Path $Root 'Plain Craft Launcher 2\Resources\ThrottleDebounce.dll'),(Join-Path $PSScriptRoot 'media-host-test.vb') -Destination $dir
$project=@'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
<PropertyGroup><OutputType>Exe</OutputType><AssemblyName>MediaHostTest</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><OptionInfer>On</OptionInfer><StartupObject>MediaHostTest</StartupObject></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="System.Drawing"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
<Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference>
<Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference>
<Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference>
<Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference>
<Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference>
<Compile Include="media-host-test.vb"/></ItemGroup>
<Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'),$project,[Text.UTF8Encoding]::new($false))
& $msbuild (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if($LASTEXITCODE -ne 0){throw 'Media host test build failed'}
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
& (Join-Path $dir 'out\MediaHostTest.exe')
if($LASTEXITCODE -ne 0){throw "Media host runtime failed: $LASTEXITCODE"}
Write-Output ('Retained isolated media host: '+$dir)
