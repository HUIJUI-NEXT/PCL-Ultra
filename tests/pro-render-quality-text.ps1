param(
    [string]$Root,
    [string]$OutputDirectory,
    [ValidateSet('inventory','main-light','main-dark','hinting')][string]$Page='inventory',
    [switch]$KeepOpen
)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
$artifacts=Join-Path $Root 'artifacts\render-quality-2.1.3'
$env:TEMP=Join-Path $artifacts 'temp'; $env:TMP=$env:TEMP
$build=Join-Path $artifacts 'text-probe-build'
if(-not $OutputDirectory){$OutputDirectory=Join-Path $artifacts 'text-native'}
New-Item -ItemType Directory -Path $env:TEMP,$build,$OutputDirectory -Force|Out-Null
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
Copy-Item -LiteralPath (Join-Path $bin 'PCL Ultra.exe') -Destination $build -Force
Copy-Item -Path (Join-Path $bin '*.dll') -Destination $build -Force
foreach($dependency in @('Newtonsoft.Json.dll','ThrottleDebounce.dll')){
    $source=Join-Path $bin $dependency
    if(-not(Test-Path -LiteralPath $source)){$source=Join-Path $Root ('Plain Craft Launcher 2\Resources\'+$dependency)}
    Copy-Item -LiteralPath $source -Destination $build -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'pro-render-quality-text.vb') -Destination $build -Force
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\app.manifest') -Destination $build -Force
$project=@'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
<PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ProRenderQualityText</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>ProRenderQualityText</StartupObject><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit><OptionStrict>On</OptionStrict><ApplicationManifest>app.manifest</ApplicationManifest><Prefer32Bit>false</Prefer32Bit></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="System.Drawing"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference><Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Compile Include="pro-render-quality-text.vb"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $build 'test.vbproj'),$project,[Text.UTF8Encoding]::new($false))
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild=& $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe'|Select-Object -First 1
& $msbuild (Join-Path $build 'test.vbproj') /nologo /v:minimal
if($LASTEXITCODE -ne 0){throw 'Text probe build failed'}
Copy-Item -Path (Join-Path $build '*.dll'),(Join-Path $build 'PCL Ultra.exe') -Destination (Join-Path $build 'out') -Force
$mode=if($KeepOpen){'hold'}else{'close'}
& (Join-Path $build 'out\ProRenderQualityText.exe') $OutputDirectory $Page $mode
if($LASTEXITCODE -ne 0){throw 'Text probe failed'}
