param(
    [string]$Root,
    [string]$OutputDirectory,
    [string]$BinDirectory,
    [string]$MSBuildPath
)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
if (-not $BinDirectory) { $BinDirectory = Join-Path $Root 'Plain Craft Launcher 2\bin' }
if (-not $MSBuildPath) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $MSBuildPath = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
}
if (-not $MSBuildPath) { throw 'MSBuild not found' }

# Build/run only a copied fixture in a unique directory; never start PCL.Application.
$dir = Join-Path $env:TEMP ('pcl-motion-engine-' + [guid]::NewGuid().ToString('N'))
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $dir 'results' }
New-Item -ItemType Directory -Path $dir, $OutputDirectory -Force | Out-Null
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
Copy-Item -Path (Join-Path $BinDirectory '*.dll'), (Join-Path $BinDirectory 'PCL Ultra.exe') -Destination $dir
foreach ($dependency in @('Newtonsoft.Json.dll', 'ThrottleDebounce.dll')) {
    $source = Join-Path $BinDirectory $dependency
    if (-not (Test-Path -LiteralPath $source)) { $source = Join-Path $Root ('Plain Craft Launcher 2\Resources\' + $dependency) }
    Copy-Item -LiteralPath $source -Destination $dir -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'pro-motion-engine.vb') -Destination $dir
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
<PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ProMotionEngine</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>ProMotionEngine</StartupObject><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit><OptionStrict>On</OptionStrict></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
<Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference>
<Compile Include="pro-motion-engine.vb"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'), $project, [Text.UTF8Encoding]::new($false))
& $MSBuildPath (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Motion engine fixture build failed' }
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
$output = Join-Path $OutputDirectory 'pro-motion-engine.json'
& (Join-Path $dir 'out\ProMotionEngine.exe') $output
if ($LASTEXITCODE -ne 0) { throw ('Motion engine checks failed: ' + $LASTEXITCODE + '; result: ' + $output) }
Write-Output ('Motion engine result: ' + $output)
Write-Output ('Retained isolated motion engine fixture: ' + $dir)
