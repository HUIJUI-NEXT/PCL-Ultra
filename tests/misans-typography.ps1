param([string]$Root,[string]$BinDirectory,[string]$OutputDirectory)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
if(-not $BinDirectory){$BinDirectory=Join-Path $Root 'Plain Craft Launcher 2\bin'}
$artifactRoot=Join-Path $Root 'artifacts\misans-2.1.3'
$env:TEMP=Join-Path $artifactRoot 'temp'; $env:TMP=$env:TEMP
$dir=Join-Path $env:TEMP ('misans-headless-'+[guid]::NewGuid().ToString('N'))
if(-not $OutputDirectory){$OutputDirectory=Join-Path $artifactRoot 'headless-results'}
New-Item -ItemType Directory -Path $dir,$OutputDirectory -Force|Out-Null
Copy-Item -Path (Join-Path $BinDirectory '*.dll'),(Join-Path $BinDirectory 'PCL Ultra.exe') -Destination $dir
foreach($dependency in @('Newtonsoft.Json.dll','ThrottleDebounce.dll')){
    $source=Join-Path $BinDirectory $dependency
    if(-not(Test-Path -LiteralPath $source)){$source=Join-Path $Root ('Plain Craft Launcher 2\Resources\'+$dependency)}
    Copy-Item -LiteralPath $source -Destination $dir -Force
}
foreach($name in @('misans-typography.vb','font-glyph-assertions.vb')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $dir}
$project=@'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
<PropertyGroup><OutputType>Exe</OutputType><AssemblyName>MiSansTypographyHeadless</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>MiSansTypographyHeadless</StartupObject><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit><OptionStrict>On</OptionStrict></PropertyGroup>
<ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
<Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference>
<Compile Include="misans-typography.vb"/><Compile Include="font-glyph-assertions.vb"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'),$project,[Text.UTF8Encoding]::new($false))
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild=& $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe'|Select-Object -First 1
if(-not $msbuild){throw 'MSBuild not found'}
& $msbuild (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if($LASTEXITCODE -ne 0){throw 'MiSans headless fixture build failed'}
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
$phases=@('default','pure','editor')
foreach($key in @('misans','system','embedded','sarasa-ui')){
    $phases+=('save-'+$key)
    $phases+=('read-'+$key)
}
foreach($phase in $phases){
    & (Join-Path $dir 'out\MiSansTypographyHeadless.exe') $phase $OutputDirectory
    if($LASTEXITCODE -ne 0){throw ('MiSans headless phase failed: '+$phase)}
}
$results=foreach($phase in $phases){Get-Content -LiteralPath (Join-Path $OutputDirectory ($phase+'.json')) -Raw -Encoding UTF8|ConvertFrom-Json}
$total=($results|Measure-Object -Property count -Sum).Sum
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'summary.json'),([pscustomobject]@{status='passed';headless=$true;phases=$phases;count=$total;fixtureDirectory=$dir;launcherSha256=$results[0].launcherSha256}|ConvertTo-Json -Depth 4),[Text.UTF8Encoding]::new($false))
Write-Output ('PASS MiSans headless: '+$total+' checks in '+$phases.Count+' isolated process phases; '+$OutputDirectory)
Write-Output ('Retained D-drive fixture: '+$dir)
