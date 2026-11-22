param(
    [string]$Root,
    [string]$OutputDirectory,
    [string]$BinDirectory,
    [string]$MSBuildPath,
    [switch]$Baseline,
    [switch]$LegacyChecks,
    [switch]$ScreenshotsOnly
)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
if (-not $BinDirectory) { $BinDirectory = Join-Path $Root 'Plain Craft Launcher 2\bin' }
if (-not $MSBuildPath) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $MSBuildPath = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
}
if (-not $MSBuildPath) { throw 'MSBuild not found' }
# The launcher executable is referenced as a library in a unique TEMP fixture.
# PCL startup and the queued StartupUri are removed before pumping WPF.
$dir = Join-Path $env:TEMP ('pcl-input-polish-' + [guid]::NewGuid().ToString('N'))
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $dir 'results' }
New-Item -ItemType Directory -Path $dir, $OutputDirectory -Force | Out-Null
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
Copy-Item -Path (Join-Path $BinDirectory '*.dll'), (Join-Path $BinDirectory 'PCL Ultra.exe') -Destination $dir
foreach ($dependency in @('Newtonsoft.Json.dll', 'ThrottleDebounce.dll')) {
    $source = Join-Path $BinDirectory $dependency
    if (-not (Test-Path -LiteralPath $source)) { $source = Join-Path $Root ('Plain Craft Launcher 2\Resources\' + $dependency) }
    Copy-Item -LiteralPath $source -Destination $dir -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'pro-input-polish.vb') -Destination $dir
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
<PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ProInputPolish</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>ProInputPolish</StartupObject><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit><OptionStrict>On</OptionStrict></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
<Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference>
<Compile Include="pro-input-polish.vb"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'), $project, [Text.UTF8Encoding]::new($false))
& $MSBuildPath (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Input polish fixture build failed' }
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
$output = Join-Path $OutputDirectory $(if ($ScreenshotsOnly) { 'pro-input-polish-screenshots.json' } else { 'pro-input-polish.json' })
$phase = if ($ScreenshotsOnly) { 'screenshots' } elseif ($Baseline) { 'baseline' } else { 'verify' }
& (Join-Path $dir 'out\ProInputPolish.exe') $output $phase
if ($LASTEXITCODE -ne 0) { throw ('Input polish checks failed: ' + $LASTEXITCODE + '; result: ' + $output) }
Write-Output ('Input polish result: ' + $output)
Write-Output ('Retained isolated input fixture: ' + $dir)
if ($LegacyChecks) {
    # Preserve the old suites byte-for-byte in the repository. Temporary wrappers
    # add only isolation/startup guards before executing their original checks.
    $legacyRoot = Join-Path $dir 'legacy'
    $legacyBin = Join-Path $legacyRoot 'Plain Craft Launcher 2\bin'
    $legacyResources = Join-Path $legacyRoot 'Plain Craft Launcher 2\Resources'
    New-Item -ItemType Directory -Path $legacyBin, $legacyResources -Force | Out-Null
    Copy-Item -Path (Join-Path $dir '*.dll'), (Join-Path $dir 'PCL Ultra.exe') -Destination $legacyBin
    Copy-Item -LiteralPath (Join-Path $dir 'Newtonsoft.Json.dll'), (Join-Path $dir 'ThrottleDebounce.dll') -Destination $legacyResources
    $baseGuard = @'
[AppDomain]::CurrentDomain.SetData('APP_CONTEXT_BASE_DIRECTORY', ($PSScriptRoot + '\'))
'@
    $settingsGuard = @'
[MeloongCore.Main]::Init('PCL-Isolated-Legacy-Input-Fixture')
if (-not ([IO.Path]::GetFullPath([MeloongCore.Paths]::BaseThenName).StartsWith([IO.Path]::GetFullPath($PSScriptRoot), [StringComparison]::OrdinalIgnoreCase))) { throw 'Legacy fixture escaped TEMP' }
[MeloongCore.ConfigProviders]::Default = [MeloongCore.JsonConfigProvider]::new((Join-Path ([MeloongCore.Paths]::BaseThenName) 'fixture-settings.json'))
foreach ($entry in [PCL.Settings]::Entries.Values) {
    if ($entry.Source -eq [PCL.Settings+Sources]::Instance) { continue }
    $entry.Source = [PCL.Settings+Sources]::Normal; $entry.Encrypted = $false; $entry.OnChanged = $null
    $entry.Set($entry.DefaultValue, $null)
}
'@
    $startupGuard = @'
$startupFlags = [Reflection.BindingFlags]'Instance,NonPublic'
[Windows.Application].GetField('_startupUri', $startupFlags).SetValue($app, $null)
$app.remove_Startup([Delegate]::CreateDelegate([Windows.StartupEventHandler], $app, $app.GetType().GetMethod('Application_Startup', $startupFlags)))
$app.remove_DispatcherUnhandledException([Delegate]::CreateDelegate([Windows.Threading.DispatcherUnhandledExceptionEventHandler], $app, $app.GetType().GetMethod('Application_DispatcherUnhandledException', $startupFlags)))
'@
    foreach ($name in @('hex-shared-controls', 'pro-controls')) {
        $script = [IO.File]::ReadAllText((Join-Path $PSScriptRoot ($name + '.ps1')), [Text.Encoding]::UTF8)
        $firstNewline = $script.IndexOf("`n")
        $script = $script.Substring(0, $firstNewline + 1) + $baseGuard + "`n" + $script.Substring($firstNewline + 1)
        $appAssignment = [regex]::Match($script, '(?m)^\$app\s*=')
        if (-not $appAssignment.Success -or -not $script.Contains('$app.InitializeComponent()')) { throw ('Cannot guard legacy suite: ' + $name) }
        $script = $script.Insert($appAssignment.Index, $settingsGuard + "`n")
        $script = $script.Replace('$app.InitializeComponent()', ('$app.InitializeComponent()' + "`n" + $startupGuard + "`n"))
        $wrapper = Join-Path $legacyRoot ($name + '-isolated.ps1')
        [IO.File]::WriteAllText($wrapper, $script, [Text.UTF8Encoding]::new($false))
        & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File $wrapper -Root $legacyRoot | Tee-Object -FilePath (Join-Path $OutputDirectory ($name + '.log'))
        if ($LASTEXITCODE -ne 0) { throw ('Isolated legacy suite failed: ' + $name) }
    }
}
