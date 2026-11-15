param([string]$MSBuildPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $MSBuildPath) {
    $MSBuildPath = @(
        'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe'
    ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (-not $MSBuildPath) { throw 'Pass -MSBuildPath pointing to Visual Studio MSBuild.exe (with .NET Framework 4.8 targeting pack).' }
$testDir = Join-Path $env:TEMP ('pcl-ultra-update-tests-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testDir | Out-Null
$escape = { param($value) [Security.SecurityElement]::Escape($value) }
$policy = & $escape (Join-Path $root 'Plain Craft Launcher 2\Modules\Ultra\UltraReleasePolicy.vb')
$tests = & $escape (Join-Path $PSScriptRoot 'update-policy-tests.vb')
$json = & $escape (Join-Path $root 'Plain Craft Launcher 2\Resources\Newtonsoft.Json.dll')
$project = @"
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
  <PropertyGroup>
    <OutputType>Exe</OutputType><AssemblyName>UpdatePolicyTests</AssemblyName>
    <TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>bin\</OutputPath>
    <RootNamespace></RootNamespace><StartupObject>UpdatePolicyTests</StartupObject>
    <OptionStrict>On</OptionStrict><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="System"/><Reference Include="System.Core"/>
    <Reference Include="Newtonsoft.Json"><HintPath>$json</HintPath><Private>True</Private></Reference>
    <Compile Include="$policy"/><Compile Include="$tests"/>
  </ItemGroup>
  <Import Project="`$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/>
</Project>
"@
$projectPath = Join-Path $testDir 'UpdatePolicyTests.vbproj'
[IO.File]::WriteAllText($projectPath, $project, [Text.UTF8Encoding]::new($false))
& $MSBuildPath $projectPath /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw "Update policy test build failed: $LASTEXITCODE" }
& (Join-Path $testDir 'bin\UpdatePolicyTests.exe')
if ($LASTEXITCODE -ne 0) { throw "Update policy tests failed: $LASTEXITCODE" }
Write-Output "Test build retained at: $testDir"
