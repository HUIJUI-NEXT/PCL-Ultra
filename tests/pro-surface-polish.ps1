param([string]$Root, [string]$ScreenshotDirectory, [switch]$UseBuiltAssembly)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
$Root = [IO.Path]::GetFullPath($Root)
$dir = Join-Path ([IO.Path]::GetTempPath()) ('pcl-pro-surface-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
if (-not $ScreenshotDirectory) { $ScreenshotDirectory = Join-Path $dir 'screenshots' }
$bin = Join-Path $Root 'Plain Craft Launcher 2\bin'
Copy-Item -Path (Join-Path $bin '*.dll'), (Join-Path $bin 'PCL Ultra.exe') -Destination $dir
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\Resources\Newtonsoft.Json.dll'), (Join-Path $Root 'Plain Craft Launcher 2\Resources\ThrottleDebounce.dll'), (Join-Path $PSScriptRoot 'pro-surface-polish.vb') -Destination $dir -Force
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\Application.xaml'), (Join-Path $Root 'Plain Craft Launcher 2\app.manifest') -Destination $dir
$sourceIncludes = ''
if (-not $UseBuiltAssembly) {
    foreach ($name in @('UltraProCommandPalette', 'UltraProStudioPreview')) {
        $text = [IO.File]::ReadAllText((Join-Path $Root ("Plain Craft Launcher 2\Modules\Pro\$name.vb")))
        $text = [regex]::Replace($text, '\A((?:Imports[^\r\n]*\r?\n|\r?\n)*)', ('$1Namespace PCL' + [Environment]::NewLine))
        [IO.File]::WriteAllText((Join-Path $dir ($name + '.vb')), ($text + [Environment]::NewLine + 'End Namespace'), [Text.UTF8Encoding]::new($false))
        $sourceIncludes += '<Compile Include="' + $name + '.vb"/>'
    }
}
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003"><PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ProSurfacePolishTest</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>ProSurfacePolishTest</StartupObject><OptionInfer>On</OptionInfer><ApplicationManifest>app.manifest</ApplicationManifest></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="System.Drawing"/><Reference Include="System.Xml"/><Reference Include="System.Xml.Linq"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/><Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference><Compile Include="pro-surface-polish.vb"/><!--SOURCE--></ItemGroup>
<ItemGroup><Import Include="System"/><Import Include="System.Collections.Generic"/><Import Include="System.Linq"/><Import Include="System.Xml.Linq"/><Import Include="System.Windows"/><Import Include="System.Windows.Controls"/><Import Include="System.Windows.Media"/><Import Include="Microsoft.VisualBasic"/><Import Include="MeloongCore"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
$project = $project.Replace('<!--SOURCE-->', $sourceIncludes)
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'), $project, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $dir 'app.config'), '<configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup></configuration>')
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'MSBuild was not found.' }
& $msbuild (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Pro surface test build failed.' }
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
& (Join-Path $dir 'out\ProSurfacePolishTest.exe') $ScreenshotDirectory (Join-Path $dir 'Application.xaml')
if ($LASTEXITCODE -ne 0) { throw 'Pro surface runtime test failed.' }
Write-Output ('Retained isolated surface fixture: ' + $dir)
