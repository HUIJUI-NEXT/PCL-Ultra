param([ValidateSet('Debug','Release')][string]$Configuration = 'Release', [switch]$SkipTests, [string]$Mp4Fixture)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = if (Test-Path -LiteralPath $vswhere) { & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1 }
if (-not $msbuild) { throw 'Install Visual Studio with .NET desktop development and .NET Framework 4.8 targeting pack.' }
Push-Location $root
try {
    & dotnet restore 'PCLCS\PCLCS.csproj'
    if ($LASTEXITCODE -ne 0) { throw 'Dependency restore failed.' }
    & $msbuild 'Plain Craft Launcher 2\Plain Craft Launcher 2.vbproj' /nologo /m /v:minimal "/p:Configuration=$Configuration"
    if ($LASTEXITCODE -ne 0) { throw 'Launcher build failed.' }
    if (-not $SkipTests) {
        & "$root\tests\update-policy.ps1" -MSBuildPath $msbuild
        if ($LASTEXITCODE -ne 0) { throw 'Update policy tests failed.' }
        foreach ($test in @('dock-runtime.ps1','core-runtime.ps1','visual-resources.ps1','page-layout.ps1','page-transitions.ps1','wallpaper-decode.ps1','gif-composition.ps1','batch-mods.ps1')) {
            & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $root "tests\$test") -Root $root
            if ($LASTEXITCODE -ne 0) { throw "Runtime test failed: $test" }
        }
        & "$root\tests\settings-persistence.ps1" -Root $root
        & "$root\tests\media-host-test.ps1" -Root $root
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
    $output = Join-Path $root ('artifacts\PCL-Ultra-' + $version + '-' + $Configuration + '-' + [guid]::NewGuid().ToString('N').Substring(0,8))
    New-Item -ItemType Directory -Path $output | Out-Null
    foreach ($name in @('PCL Ultra.exe','PCL Ultra.exe.config','MeloongCore.dll','MeloongCore.Wpf.dll','PCLCS.dll','Microsoft.Win32.Registry.dll')) {
        Copy-Item -LiteralPath (Join-Path $bin $name) -Destination $output
    }
    Copy-Item -LiteralPath (Join-Path $root 'LICENCE') -Destination $output
    Copy-Item -LiteralPath (Join-Path $root 'Plain Craft Launcher 2\Resources\Fonts\OFL.txt') -Destination (Join-Path $output 'FONT-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $root 'docs\QUICKSTART-1.1.md') -Destination (Join-Path $output '使用说明.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\VISUAL-COVERAGE.md') -Destination (Join-Path $output '验证范围.md')
    Get-ChildItem -LiteralPath $output -File | Get-FileHash -Algorithm SHA256 | ForEach-Object { $_.Hash + '  ' + (Split-Path $_.Path -Leaf) } | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding UTF8
    Compress-Archive -Path (Join-Path $output '*') -DestinationPath ($output + '.zip')
    Write-Output ('PACKAGE=' + $output + '.zip')
} finally { Pop-Location }
