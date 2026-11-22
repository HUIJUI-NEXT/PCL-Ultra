param(
    [string]$Root,
    [string]$BinDirectory,
    [string]$OutputDirectory,
    [string]$Label = 'sample',
    [ValidateSet('Opaque', 'Layered')][string]$WindowMode = 'Opaque',
    [int]$Runs = 3,
    [switch]$ContinueAfterFailure,
    [string]$MSBuildPath
)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
if (-not $BinDirectory) { $BinDirectory = Join-Path $Root 'Plain Craft Launcher 2\bin' }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $Root 'artifacts\motion-performance' }
if ($Runs -lt 1 -or $Runs -gt 10) { throw 'Runs must be between 1 and 10' }
if (-not $MSBuildPath) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $MSBuildPath = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
}
if (-not $MSBuildPath) { throw 'MSBuild not found' }
$dir = Join-Path $env:TEMP ('pcl-motion-performance-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir, $OutputDirectory -Force | Out-Null
Copy-Item -Path (Join-Path $BinDirectory '*.dll'), (Join-Path $BinDirectory 'PCL Ultra.exe') -Destination $dir
foreach ($dependency in @('Newtonsoft.Json.dll', 'ThrottleDebounce.dll')) {
    $source = Join-Path $BinDirectory $dependency
    if (-not (Test-Path -LiteralPath $source)) { $source = Join-Path $Root ('Plain Craft Launcher 2\Resources\' + $dependency) }
    Copy-Item -LiteralPath $source -Destination $dir -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'pro-motion-performance.vb') -Destination $dir
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
<PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ProMotionPerformance</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>ProMotionPerformance</StartupObject><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit><OptionStrict>On</OptionStrict></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
<Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference>
<Compile Include="pro-motion-performance.vb"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'), $project, [Text.UTF8Encoding]::new($false))
& $MSBuildPath (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Motion fixture build failed' }
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
$manifest = [ordered]@{
    label = $Label; windowMode = $WindowMode; utc = [DateTime]::UtcNow.ToString('o'); runs = $Runs
    executableSha256 = (Get-FileHash -LiteralPath (Join-Path $dir 'PCL Ultra.exe') -Algorithm SHA256).Hash
    harnessSha256 = (Get-FileHash -LiteralPath (Join-Path $dir 'pro-motion-performance.vb') -Algorithm SHA256).Hash
    isolatedHarness = $dir
    note = 'Visible isolated WPF window; do not cover or minimize it. Actual CompositionTarget.Rendering intervals are measured; this is not a display-present or input-to-photon measurement. No launcher startup, games, real configuration or credentials.'
}
$manifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutputDirectory ($Label + '-manifest.json')) -Encoding UTF8
$failedRuns = @()
for ($run = 1; $run -le $Runs; $run++) {
    $output = Join-Path $OutputDirectory ($Label + '-' + $run + '.json')
    & (Join-Path $dir 'out\ProMotionPerformance.exe') $output $Label $run $WindowMode
    if ($LASTEXITCODE -ne 0) {
        $failedRuns += $run
        if (-not $ContinueAfterFailure) { throw ('Motion runtime check failed: ' + $LASTEXITCODE + '; measurements/failure retained at ' + $output) }
        Write-Warning ('Run ' + $run + ' failed a functional check; preserving measurements and continuing baseline sampling: ' + $output)
    }
}
Write-Output ('Retained isolated motion harness: ' + $dir)
Write-Output ('Measurement files: ' + $OutputDirectory)
if ($failedRuns.Count -gt 0) { throw ('Functional checks failed in runs ' + ($failedRuns -join ', ') + '; all completed measurements and errors were retained') }
