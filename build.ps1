param([ValidateSet('Debug','Release')][string]$Configuration = 'Release', [switch]$SkipTests, [string]$Mp4Fixture, [string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = if (Test-Path -LiteralPath $vswhere) { & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1 }
if (-not $msbuild) { throw 'Install Visual Studio with .NET desktop development and .NET Framework 4.8 targeting pack.' }
Push-Location $root
    function Invoke-RuntimeTest([string]$TestName, [string[]]$ExtraArguments) {
        $path = Join-Path $root "tests\$TestName"
        for ($attempt = 1; $attempt -le 2; $attempt++) {
            & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File $path -Root $root @ExtraArguments
            if ($LASTEXITCODE -eq 0) { return }
            if ($attempt -eq 1) { Write-Host "Retrying focus/animation sensitive test: $TestName" -ForegroundColor Yellow }
        }
        throw "Runtime test failed: $TestName"
    }
try {
    & dotnet restore 'PCLCS\PCLCS.csproj'
    if ($LASTEXITCODE -ne 0) { throw 'Dependency restore failed.' }
    & $msbuild 'Plain Craft Launcher 2\Plain Craft Launcher 2.vbproj' /nologo /m /v:minimal "/p:Configuration=$Configuration"
    if ($LASTEXITCODE -ne 0) { throw 'Launcher build failed.' }
    if (-not $SkipTests) {
        & "$root\tests\update-policy.ps1" -MSBuildPath $msbuild
        if ($LASTEXITCODE -ne 0) { throw 'Update policy tests failed.' }
        foreach ($test in @('dock-runtime.ps1','core-runtime.ps1','visual-resources.ps1','page-layout.ps1','page-transitions.ps1','wallpaper-decode.ps1','gif-composition.ps1','batch-mods.ps1','pro-controls.ps1','pro-input-polish.ps1','pro-menu-surface-opacity.ps1','pro-popup-polish.ps1','pro-motion-engine.ps1','misans-typography.ps1','pro-home-library.ps1','pro-density.ps1','pro-lazy-load.ps1','pro-workspace-round2.ps1','hex-shared-controls.ps1','pro-hex-surface.ps1','pro-protocol.ps1','pro-shell-policy.ps1')) {
            Invoke-RuntimeTest $test @()
        }
        & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $root 'tests\pro-native-window.ps1') -Root $root -UseBuiltAssembly
        if ($LASTEXITCODE -ne 0) { throw 'Native window, resize and ClearType runtime tests failed.' }
        & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $root 'tests\pro-page-polish.ps1') -Root $root -VerifyCompiledPages
        if ($LASTEXITCODE -ne 0) { throw 'Page density, empty-state wrapping and compiled BAML contracts failed.' }
        & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $root 'tests\pro-surface-polish.ps1') -Root $root -UseBuiltAssembly
        if ($LASTEXITCODE -ne 0) { throw 'Native popup surfaces and scrollbar tests failed.' }
        & "$root\tests\settings-persistence.ps1" -Root $root
        if ($LASTEXITCODE -ne 0) { throw 'Settings persistence tests failed.' }
        & "$root\tests\pro-materials.ps1" -Root $root -MSBuildPath $msbuild
        if ($LASTEXITCODE -ne 0) { throw 'Pro material tests failed.' }
        & "$root\tests\pro-command-center.ps1" -Root $root -MSBuildPath $msbuild
        if ($LASTEXITCODE -ne 0) { throw 'Pro command center tests failed.' }
        foreach ($test in @('pro-studio.ps1','pro-avatar.ps1','pro-task-discovery.ps1')) {
            & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $root "tests\$test") -Root $root
            if ($LASTEXITCODE -ne 0) { throw "Pro runtime test failed: $test" }
        }
        & "$root\tests\media-host-test.ps1" -Root $root
        if ($LASTEXITCODE -ne 0) { throw 'Media host tests failed.' }
        if ($Mp4Fixture -and -not (Test-Path -LiteralPath $Mp4Fixture)) { throw 'Requested MP4 fixture was not found.' }
        if ($Mp4Fixture) {
            & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $root 'tests\wallpaper-runtime.ps1') -Root $root -Mp4Path $Mp4Fixture
            if ($LASTEXITCODE -ne 0) { throw 'Wallpaper media runtime tests failed.' }
        } else {
            & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $root 'tests\wallpaper-runtime.ps1') -Root $root
            if ($LASTEXITCODE -ne 0) { throw 'GIF wallpaper runtime tests failed.' }
            Write-Warning 'MP4 playback test skipped: pass -Mp4Fixture to test a local video.'
        }
    }
    $bin = Join-Path $root 'Plain Craft Launcher 2\bin'
    $exe = Join-Path $bin 'PCL Ultra.exe'
    $version = (Get-Item -LiteralPath $exe).VersionInfo.FileVersion
    $packageRoot = if ($OutputDirectory) { [IO.Path]::GetFullPath($OutputDirectory) } else { Join-Path $root 'artifacts' }
    New-Item -ItemType Directory -Force -Path $packageRoot | Out-Null
    $output = Join-Path $packageRoot ('PCL-Ultra-2-Pro-' + $version + '-' + $Configuration + '-' + [guid]::NewGuid().ToString('N').Substring(0,8))
    New-Item -ItemType Directory -Path $output | Out-Null
    foreach ($name in @('PCL Ultra.exe','PCL Ultra.exe.config','MeloongCore.dll','MeloongCore.Wpf.dll','PCLCS.dll','Microsoft.Win32.Registry.dll')) {
        Copy-Item -LiteralPath (Join-Path $bin $name) -Destination $output
    }
    Copy-Item -LiteralPath (Join-Path $root 'LICENCE') -Destination $output
    Copy-Item -LiteralPath (Join-Path $root 'Plain Craft Launcher 2\Resources\Fonts\OFL.txt') -Destination (Join-Path $output 'FONT-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $root 'Plain Craft Launcher 2\Resources\Fonts\Sarasa\LICENSE.txt') -Destination (Join-Path $output 'FONT-LICENSE-SARASA.txt')
    Copy-Item -LiteralPath (Join-Path $root 'Plain Craft Launcher 2\Resources\Fonts\Sarasa\SOURCE.json') -Destination (Join-Path $output 'FONT-SOURCE-SARASA.json')
    Copy-Item -LiteralPath (Join-Path $root 'Plain Craft Launcher 2\Resources\Fonts\MiSans\LICENSE-NOTICE.txt') -Destination (Join-Path $output 'FONT-LICENSE-MISANS.txt')
    Copy-Item -LiteralPath (Join-Path $root 'Plain Craft Launcher 2\Resources\Fonts\MiSans\SOURCE.json') -Destination (Join-Path $output 'FONT-SOURCE-MISANS.json')
    Copy-Item -LiteralPath (Join-Path $root 'Plain Craft Launcher 2\Resources\Fonts\MiSans\MiSans字体知识产权许可协议.pdf') -Destination (Join-Path $output 'MiSans官方许可协议.pdf')
    Copy-Item -LiteralPath (Join-Path $root 'docs\QUICKSTART-2-PRO.md') -Destination (Join-Path $output '使用说明.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\VALIDATION-2.1.10.md') -Destination (Join-Path $output '验证范围.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\RELEASE-2.1.10.md') -Destination (Join-Path $output '改造清单.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\PERFORMANCE-AND-FONT-FIX.md') -Destination (Join-Path $output '字体与流畅性修复.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\POLISH-2.1.1.md') -Destination (Join-Path $output '2.1.1打磨记录.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\GLOBAL-POLISH-2.1.2.md') -Destination (Join-Path $output '2.1.2全局优化记录.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\GLOBAL-POLISH-2.1.3.md') -Destination (Join-Path $output '2.1.3全局打磨记录.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\UPSTREAM-PCL-DESIGN-REVIEW.md') -Destination (Join-Path $output '原版PCL对照说明.md')
    # Portable copies use readable filenames; keep their internal document links usable.
    $portableDocNames = @{
        'QUICKSTART-2-PRO.md' = '使用说明.md'
        'VALIDATION-2.1.10.md' = '验证范围.md'
        'RELEASE-2.1.10.md' = '改造清单.md'
        'PERFORMANCE-AND-FONT-FIX.md' = '字体与流畅性修复.md'
        'POLISH-2.1.1.md' = '2.1.1打磨记录.md'
        'GLOBAL-POLISH-2.1.2.md' = '2.1.2全局优化记录.md'
        'GLOBAL-POLISH-2.1.3.md' = '2.1.3全局打磨记录.md'
        'UPSTREAM-PCL-DESIGN-REVIEW.md' = '原版PCL对照说明.md'
    }
    foreach ($document in Get-ChildItem -LiteralPath $output -Filter '*.md' -File) {
        $text = [IO.File]::ReadAllText($document.FullName)
        foreach ($sourceName in $portableDocNames.Keys) { $text = $text.Replace("]($sourceName)", "]($($portableDocNames[$sourceName]))") }
        [IO.File]::WriteAllText($document.FullName, $text, [Text.UTF8Encoding]::new($false))
    }
    Get-ChildItem -LiteralPath $output -File | Get-FileHash -Algorithm SHA256 | ForEach-Object { $_.Hash + '  ' + (Split-Path $_.Path -Leaf) } | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding UTF8
    Compress-Archive -Path (Join-Path $output '*') -DestinationPath ($output + '.zip')
    Write-Output ('PACKAGE=' + $output + '.zip')
} finally { Pop-Location }
