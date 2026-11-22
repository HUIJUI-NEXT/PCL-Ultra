param([string]$Root, [string]$ScreenshotDirectory, [switch]$UseBuiltAssembly)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
$Root = [IO.Path]::GetFullPath($Root)
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'MSBuild was not found.' }
$dir = Join-Path ([IO.Path]::GetTempPath()) ('pcl-pro-native-window-' + [guid]::NewGuid().ToString('N'))
if (-not $ScreenshotDirectory) { $ScreenshotDirectory = Join-Path $dir 'screenshots' }
New-Item -ItemType Directory -Path $dir | Out-Null
$testSource = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'pro-native-window.vb'))
if ($UseBuiltAssembly) {
    $testSource = $testSource.Replace('Scope: source-linked helper', 'Scope: built PCL assembly helper').Replace('native-window-', 'native-built-window-')
    $bin = Join-Path $Root 'Plain Craft Launcher 2\bin'
    Copy-Item -LiteralPath (Join-Path $bin 'PCL Ultra.exe') -Destination $dir
    Copy-Item -Path (Join-Path $bin '*.dll') -Destination $dir
} else {
    Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\Modules\Pro\UltraProWindowChrome.vb') -Destination $dir
}
[IO.File]::WriteAllText((Join-Path $dir 'pro-native-window.vb'), $testSource, [Text.UTF8Encoding]::new($false))
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\app.manifest') -Destination $dir
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\FormMain.xaml') -Destination (Join-Path $dir 'FormMain.source.xaml')
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\FormMain.xaml.vb') -Destination (Join-Path $dir 'FormMain.source.vb')
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
  <PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ProNativeWindowTest</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace>PCL</RootNamespace><StartupObject>PCL.ProNativeWindowTest</StartupObject><OptionInfer>On</OptionInfer><PlatformTarget>AnyCPU</PlatformTarget><Prefer32Bit>false</Prefer32Bit><Optimize>true</Optimize><ApplicationManifest>app.manifest</ApplicationManifest></PropertyGroup>
  <ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="System.Drawing"/><Reference Include="System.Xml"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/><Reference Include="UIAutomationProvider"/><Reference Include="UIAutomationTypes"/>
    <Compile Include="pro-native-window.vb"/><!--HELPER_REFERENCE-->
  </ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/>
</Project>
'@
$helperReference = if ($UseBuiltAssembly) { '<Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference>' } else { '<Compile Include="UltraProWindowChrome.vb"/>' }
$project = $project.Replace('<!--HELPER_REFERENCE-->', $helperReference)
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'), $project, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $dir 'app.config'), '<configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup></configuration>')
& $msbuild (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Pro native window test build failed.' }
if ($UseBuiltAssembly) {
    Copy-Item -LiteralPath (Join-Path $dir 'PCL Ultra.exe') -Destination (Join-Path $dir 'out') -Force
    Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
}
& (Join-Path $dir 'out\ProNativeWindowTest.exe') $ScreenshotDirectory (Join-Path $dir 'FormMain.source.xaml') (Join-Path $dir 'FormMain.source.vb')
if ($LASTEXITCODE -ne 0) { throw 'Pro native window runtime test failed.' }
Write-Output ('Retained isolated native window test directory: ' + $dir)
