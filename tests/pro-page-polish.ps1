param(
    [string]$Root,
    [string]$OutputDirectory,
    [string]$BinDirectory,
    [switch]$Baseline,
    [switch]$VerifyCompiledPages,
    [switch]$TaskMinimumOnly,
    [switch]$CompiledOnly
)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
$Root = [IO.Path]::GetFullPath($Root)
if (-not $BinDirectory) { $BinDirectory = Join-Path $Root 'Plain Craft Launcher 2\bin' }
$dir = Join-Path ([IO.Path]::GetTempPath()) ('pcl-page-polish-' + [guid]::NewGuid().ToString('N'))
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $dir 'results' }
New-Item -ItemType Directory -Path $dir, $OutputDirectory -Force | Out-Null
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
# Captures instantiate visual markup with x:Class removed. Optional compiled-page
# constructors stay detached: no Show, dispatcher pump, business Loaded or startup.
Copy-Item -Path (Join-Path $BinDirectory '*.dll'), (Join-Path $BinDirectory 'PCL Ultra.exe') -Destination $dir
[PSCustomObject]@{
    assembly = 'PCL Ultra.exe'
    sha256 = (Get-FileHash -LiteralPath (Join-Path $dir 'PCL Ultra.exe') -Algorithm SHA256).Hash
    lastWriteTimeUtc = (Get-Item -LiteralPath (Join-Path $dir 'PCL Ultra.exe')).LastWriteTimeUtc.ToString('o')
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory 'built-assembly.json') -Encoding utf8
foreach ($name in @('Newtonsoft.Json.dll', 'ThrottleDebounce.dll')) {
    $source = Join-Path $BinDirectory $name
    if (-not (Test-Path -LiteralPath $source)) { $source = Join-Path $Root ('Plain Craft Launcher 2\Resources\' + $name) }
    Copy-Item -LiteralPath $source -Destination $dir -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'pro-page-polish.vb'), (Join-Path $Root 'Plain Craft Launcher 2\Application.xaml'), (Join-Path $Root 'Plain Craft Launcher 2\app.manifest') -Destination $dir
$pages = @{
    'tasks.xaml' = 'Pages\PageSpeedRight.xaml'
    'mods.xaml' = 'Pages\PageInstance\PageInstanceMod.xaml'
    'mods-disabled.xaml' = 'Pages\PageInstance\PageInstanceModDisabled.xaml'
    'resources.xaml' = 'Pages\PageDownload\Resource\PageResource.xaml'
}
$hashes = foreach ($name in $pages.Keys) {
    $source = Join-Path (Join-Path $Root 'Plain Craft Launcher 2') $pages[$name]
    Copy-Item -LiteralPath $source -Destination (Join-Path $dir $name)
    [PSCustomObject]@{ source = $pages[$name]; sha256 = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash }
}
$hashes | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory 'page-source-hashes.json') -Encoding utf8
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
<PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ProPagePolish</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>ProPagePolish</StartupObject><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit><OptionStrict>On</OptionStrict><ApplicationManifest>app.manifest</ApplicationManifest></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="System.Xml"/><Reference Include="System.Drawing"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
<Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference>
<Compile Include="pro-page-polish.vb"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'), $project, [Text.UTF8Encoding]::new($false))
$vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'MSBuild was not found.' }
& $msbuild (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Page polish fixture build failed.' }
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
$phase = if ($Baseline) { 'baseline' } else { 'verify' }
$compiled = if ($VerifyCompiledPages -or $CompiledOnly) { 'compiled' } else { 'source-only' }
$scope = if ($CompiledOnly) { 'compiled-only' } elseif ($TaskMinimumOnly) { 'minimum' } else { 'all' }
& (Join-Path $dir 'out\ProPagePolish.exe') $OutputDirectory $dir $phase $compiled $scope
if ($LASTEXITCODE -ne 0) { throw ('Page polish runtime checks failed. Result: ' + (Join-Path $OutputDirectory 'pro-page-polish.json')) }
Write-Output ('Retained isolated page fixture: ' + $dir)
