param(
    [string]$Root,
    [string]$BinDirectory,
    [string]$OutputDirectory = (Join-Path $env:TEMP ('pcl-lazy-performance-results-' + [guid]::NewGuid().ToString('N'))),
    [string]$Label = 'baseline',
    [ValidateSet('eager', 'observer', 'placeholder')][string[]]$Scenario = @('eager', 'observer', 'placeholder'),
    [int[]]$Rows = @(100, 1000),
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
foreach ($count in $Rows) { if ($count -lt 100 -or $count -gt 10000) { throw 'Rows must be 100..10000' } }
$dir = Join-Path $env:TEMP ('pcl-lazy-performance-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir, $OutputDirectory -Force | Out-Null
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
Copy-Item -Path (Join-Path $BinDirectory '*.dll'), (Join-Path $BinDirectory 'PCL Ultra.exe') -Destination $dir
foreach ($dependency in @('Newtonsoft.Json.dll', 'ThrottleDebounce.dll')) {
    $source = Join-Path $BinDirectory $dependency
    if (-not (Test-Path -LiteralPath $source)) { $source = Join-Path $Root ('Plain Craft Launcher 2\Resources\' + $dependency) }
    Copy-Item -LiteralPath $source -Destination $dir -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'pro-lazy-load-performance.vb') -Destination $dir
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
<PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ScrollProbe</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>ScrollProbe</StartupObject><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit><OptionStrict>On</OptionStrict></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
<Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference>
<Compile Include="pro-lazy-load-performance.vb"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'), $project, [Text.UTF8Encoding]::new($false))
& $MSBuildPath (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Scroll probe fixture build failed' }
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
$manifest = [ordered]@{
    label = $Label; utc = [DateTime]::UtcNow.ToString('o')
    executableSha256 = (Get-FileHash -LiteralPath (Join-Path $dir 'PCL Ultra.exe') -Algorithm SHA256).Hash
    harnessSha256 = (Get-FileHash -LiteralPath (Join-Path $dir 'pro-lazy-load-performance.vb') -Algorithm SHA256).Hash
    fixtureDirectory = $dir; scenarios = $Scenario; rowCounts = $Rows
    data = 'Fixed 42-DIP rows with identical index text; 12 separated -120 routed PreviewMouseWheel inputs, target 500 -> 1940. Opaque visible 900x700 WPF window.'
    limitation = 'Input timestamps are software event injection to ScrollChanged/Rendering callbacks, not hardware input-to-photon. Rendering gaps are not confirmed display-present frame drops.'
}
$manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $OutputDirectory ($Label + '-manifest.json')) -Encoding UTF8
$failed = @()
foreach ($scenarioName in $Scenario) {
    foreach ($count in $Rows) {
        $output = Join-Path $OutputDirectory ($Label + '-' + $scenarioName + '-' + $count + '.json')
        & (Join-Path $dir 'out\ScrollProbe.exe') $output $scenarioName $count
        $exitCode = $LASTEXITCODE
        [pscustomobject]@{ scenario = $scenarioName; rows = $count; exitCode = $exitCode; result = $output } | ConvertTo-Json -Compress | Add-Content -LiteralPath (Join-Path $OutputDirectory ($Label + '-exit-codes.jsonl')) -Encoding UTF8
        if ($exitCode -ne 0) { $failed += ($scenarioName + '-' + $count) }
    }
}
Write-Output ('Retained isolated scroll probe: ' + $dir)
if ($failed.Count -gt 0) { throw ('Scroll probe failed: ' + ($failed -join ', ')) }
