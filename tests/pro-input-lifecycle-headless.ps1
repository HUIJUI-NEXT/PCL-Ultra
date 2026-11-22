param([string]$Root,[string]$BinDirectory,[string]$OutputDirectory)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
if(-not $BinDirectory){$BinDirectory=Join-Path $Root 'Plain Craft Launcher 2\bin'}
if(-not $OutputDirectory){$OutputDirectory=Join-Path $Root 'artifacts\resume-polish-20261121\input'}
$env:TEMP=Join-Path $OutputDirectory 'temp'; $env:TMP=$env:TEMP
$fixture=Join-Path $env:TEMP ('input-headless-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture,$OutputDirectory -Force|Out-Null
Copy-Item -Path (Join-Path $BinDirectory '*.dll'),(Join-Path $BinDirectory 'PCL Ultra.exe') -Destination $fixture
foreach($name in @('Newtonsoft.Json.dll','ThrottleDebounce.dll')){
    $source=Join-Path $BinDirectory $name
    if(-not(Test-Path -LiteralPath $source)){$source=Join-Path $Root ('Plain Craft Launcher 2\Resources\'+$name)}
    Copy-Item -LiteralPath $source -Destination $fixture -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'pro-input-lifecycle-headless.vb') -Destination $fixture
$project=@'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
<PropertyGroup><OutputType>Exe</OutputType><AssemblyName>InputLifecycleHeadless</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>InputLifecycleHeadless</StartupObject><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit><OptionStrict>On</OptionStrict></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
<Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference>
<Compile Include="pro-input-lifecycle-headless.vb"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $fixture 'test.vbproj'),$project,[Text.UTF8Encoding]::new($false))
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild=& $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe'|Select-Object -First 1
if(-not $msbuild){throw 'MSBuild not found'}
& $msbuild (Join-Path $fixture 'test.vbproj') /nologo /v:minimal
if($LASTEXITCODE -ne 0){throw 'Input lifecycle headless fixture build failed'}
Copy-Item -Path (Join-Path $fixture '*.dll') -Destination (Join-Path $fixture 'out') -Force
& (Join-Path $fixture 'out\InputLifecycleHeadless.exe') (Join-Path $OutputDirectory 'input-lifecycle.json')
if($LASTEXITCODE -ne 0){throw 'Input lifecycle headless checks failed'}
Write-Output ('Retained D-drive fixture: '+$fixture)
