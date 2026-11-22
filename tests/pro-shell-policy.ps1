param([string]$Root, [string]$MSBuildPath)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
if (-not $MSBuildPath) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $MSBuildPath = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
}
if (-not $MSBuildPath) { throw 'MSBuild was not found.' }
$bin = Join-Path $Root 'Plain Craft Launcher 2\bin'
$dir = Join-Path $env:TEMP ('pcl-pro-shell-policy-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
Copy-Item -Path (Join-Path $bin '*.dll'), (Join-Path $bin 'PCL Ultra.exe') -Destination $dir
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\Resources\Newtonsoft.Json.dll'), (Join-Path $Root 'Plain Craft Launcher 2\Resources\ThrottleDebounce.dll') -Destination $dir -Force
$source = @'
Imports System
Imports System.Windows
Imports PCL

Module ProShellPolicyTest
    Private Count As Integer
    Private Sub Check(Pass As Boolean, Label As String)
        If Not Pass Then Throw New Exception(Label)
        Count += 1
    End Sub

    Private Sub CheckGeometry()
        Dim P = UltraProWindowGeometry.Resolve(UltraProWindowGeometry.Unset, UltraProWindowGeometry.Unset, 1180, 760,
                                               0, 0, 1920, 1080, 0, 0, 1920, 1040)
        Check(P.X = 370 AndAlso P.Y = 140, "Unset position did not center in the work area: " & P.ToString())
        P = UltraProWindowGeometry.Resolve(100, 120, 1180, 760, 0, 0, 1920, 1080, 0, 0, 1920, 1040)
        Check(P.X = 100 AndAlso P.Y = 120, "Valid remembered position was not preserved: " & P.ToString())
        P = UltraProWindowGeometry.Resolve(-1500, 100, 1180, 760, -1920, 0, 3840, 1080, -1920, 0, 1920, 1040)
        Check(P.X = -1500 AndAlso P.Y = 100, "Second-monitor position was not preserved: " & P.ToString())
        P = UltraProWindowGeometry.Resolve(-1100, 100, 1180, 760, 0, 0, 1920, 1080, 0, 0, 1920, 1040)
        Check(P.X = 370 AndAlso P.Y = 140, "Nearly off-screen window did not fall back to center: " & P.ToString())
        P = UltraProWindowGeometry.Resolve(100, -200, 1180, 760, 0, 0, 1920, 1080, 0, 0, 1920, 1040)
        Check(P.X = 100 AndAlso P.Y = 0, "Title bar was allowed above the virtual desktop: " & P.ToString())
        P = UltraProWindowGeometry.Resolve(100, 900, 1180, 760, 0, 0, 1920, 1080, 0, 0, 1920, 1040)
        Check(P.X = 100 AndAlso P.Y = 900, "Bottom overflow within the virtual desktop was incorrectly rewritten: " & P.ToString())
        P = UltraProWindowGeometry.Resolve(100, 120, Double.NaN, 760, 0, 0, 1920, 1080, 0, 0, 1920, 1040)
        Check(P.X = 960 AndAlso P.Y = 140, "NaN width was not treated as an unusable window size: " & P.ToString())
        Check(Not UltraProWindowGeometry.ShouldPersist(100.4, 50.4, 100, 50), "Rounded-equal position wrote a redundant setting")
        Check(UltraProWindowGeometry.ShouldPersist(100.6, 50, 100, 50), "Changed position was not persisted")
        Check(UltraProWindowGeometry.ShouldPersist(100, 50, UltraProWindowGeometry.Unset, UltraProWindowGeometry.Unset), "First drag was not persisted")
        Check(Not UltraProWindowGeometry.ShouldPersist(Double.NaN, 50, 100, 50), "NaN position was persisted")
    End Sub

    Private Sub CheckShadowCurve()
        Dim Samples = UltraProShadowCurve.CreateSamples()
        Check(Samples.Length = UltraProShadowCurve.Samples AndAlso Samples.Length = 25, "Unexpected shadow sample count")
        Check(Samples(0).Position = 0.1 AndAlso Math.Abs(Samples(0).Alpha - 1) < 0.000001, "Shadow curve head changed")
        Check(Samples(Samples.Length - 1).Position = 1 AndAlso Samples(Samples.Length - 1).Alpha = 0, "Shadow curve tail changed")
        Dim Previous = 1.000001
        For Each Sample In Samples
            Check(Sample.Alpha <= Previous, "Shadow curve is not monotonically decreasing at " & Sample.Position)
            Check(Sample.Alpha >= 0 AndAlso Sample.Alpha <= 1, "Shadow alpha escaped 0..1: " & Sample.Alpha)
            Previous = Sample.Alpha
        Next
        Dim Anchors As Double() = {0.1, 0.3, 0.5, 0.7, 0.9, 1.0}
        Dim Values As Double() = {1.0, 0.74336, 0.38053, 0.12389, 0.02654, 0.0}
        For Index = 0 To Anchors.Length - 1
            Check(Math.Abs(UltraProShadowCurve.AlphaAt(Anchors(Index)) - Values(Index)) < 0.000001, "Interpolation missed anchor " & Anchors(Index))
        Next
        Check(UltraProShadowCurve.AlphaAt(0) = 1, "Inner edge is not fully opaque")
        Check(UltraProShadowCurve.AlphaAt(1) = 0, "Outer edge is not transparent")
        Check(UltraProShadowCurve.AlphaAt(1.5) = 0, "Overshoot beyond the outer edge was not clamped")
        Check(UltraProShadowCurve.AlphaAt(Double.NaN) = 0, "NaN progress was not handled")
    End Sub

    Private Sub CheckAutoTheme()
        Check(UltraSystemTheme.ResolvePreset("frost", True) = "graphite", "Dark system did not pick graphite")
        Check(UltraSystemTheme.ResolvePreset("graphite", False) = "frost", "Light system did not pick frost")
        Check(UltraSystemTheme.ResolvePreset("FROST", True) = "graphite", "Preset casing broke auto theme")
        Check(UltraSystemTheme.ResolvePreset("custom", True) = "custom", "Auto theme overwrote the custom palette")
        Check(UltraSystemTheme.ResolvePreset("porcelain", True) = "porcelain", "Auto theme overwrote the explicit porcelain choice")
        Check(UltraSystemTheme.ResolvePreset(Nothing, True) = "", "Null preset was not handled")
    End Sub

    Sub Main()
        Try
            CheckGeometry()
            CheckShadowCurve()
            CheckAutoTheme()
            Console.WriteLine("PASS Pro shell policy: " & Count & " assertions")
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
End Module
'@
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
  <PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ProShellPolicyTest</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>ProShellPolicyTest</StartupObject><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit><OptionStrict>On</OptionStrict></PropertyGroup>
  <ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
    <Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference><Compile Include="ProShellPolicyTest.vb"/>
  </ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/>
</Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'ProShellPolicyTest.vb'), $source, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'), $project, [Text.UTF8Encoding]::new($false))
& $MSBuildPath (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Pro shell policy test build failed.' }
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
& (Join-Path $dir 'out\ProShellPolicyTest.exe')
if ($LASTEXITCODE -ne 0) { throw 'Pro shell policy assertions failed.' }
Write-Output ('Retained isolated Pro shell policy test directory: ' + $dir)
