param([string]$Root,[string]$MSBuildPath)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
if(-not $MSBuildPath){$v=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe';$MSBuildPath=& $v -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1}
$dir=Join-Path $env:TEMP ('pcl-hex-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir|Out-Null
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\Modules\Pro\UltraHexSurface.vb') -Destination $dir
$source=@'
Imports System
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Module HexTests
 Dim Count As Integer
 Sub Check(Value As Boolean, Message As String)
  If Not Value Then Throw New Exception(Message)
  Count+=1
 End Sub
 <STAThread>
 Sub Main()
  Try
   For Each Viewport As Size In {New Size(8,8),New Size(24,24),New Size(100,36),New Size(420,280),New Size(900,600)}
    Dim Shape=UltraHexSurface.CreateGeometry(Viewport.Width,Viewport.Height,24)
    Check(Shape.IsFrozen,"Geometry not frozen")
    Check(Shape.FillContains(New Point(Viewport.Width/2,Viewport.Height/2)),"Missing center")
    Check(Not Shape.FillContains(New Point(0.01,0.01)),"Cut corner remained rectangular")
    Check(Shape.FillContains(New Point(1,Viewport.Height/2)),"Hex side not filled")
    Check(Shape.GetFlattenedPathGeometry().Figures.Count=1,"Geometry contour count")
    Check(Shape.Bounds.Width<=Viewport.Width AndAlso Shape.Bounds.Height<=Viewport.Height,"Geometry exceeded layout")
   Next
   For Each Bad As Double In {Double.NaN,Double.PositiveInfinity,-10,0}
    Dim Shape=UltraHexSurface.CreateGeometry(Bad,100,24)
    Check(Shape.Bounds.IsEmpty,"Invalid size had geometry")
   Next
   Dim Card As New UltraHexSurface With {.Width=240,.Height=130,.HexCut=28,.Background=Brushes.DarkSlateBlue,.BorderBrush=Brushes.Cyan,.BorderThickness=New Thickness(1),.Padding=New Thickness(32,16,32,16),.Child=New TextBlock With {.Text="HEX SURFACE",.Foreground=Brushes.White}}
   Card.Measure(New Size(240,130)):Card.Arrange(New Rect(0,0,240,130)):Card.UpdateLayout()
   Dim Clip=Card.Clip
   Check(Clip IsNot Nothing AndAlso Clip.IsFrozen,"Content clip missing")
   Dim Hit=GetType(UltraHexSurface).GetMethod("HitTestCore",BindingFlags.Instance Or BindingFlags.NonPublic,Nothing,{GetType(PointHitTestParameters)},Nothing)
   Check(Hit.Invoke(Card,{New PointHitTestParameters(New Point(1,1))}) Is Nothing,"Invisible corner accepted hit")
   Check(Hit.Invoke(Card,{New PointHitTestParameters(New Point(120,65))}) IsNot Nothing,"Visible center rejected hit")
   Dim Bitmap As New RenderTargetBitmap(240,130,96,96,PixelFormats.Pbgra32)
   Bitmap.Render(Card)
   Dim Bytes(240*130*4-1) As Byte
   Bitmap.CopyPixels(Bytes,240*4,0)
   Check(Bytes(3)=0,"Raster corner is opaque")
   Check(Bytes((65*240+120)*4+3)>0,"Raster center is empty")
   Card.Background=Brushes.Navy:Bitmap.Render(Card)
   Check(Object.ReferenceEquals(Clip,Card.Clip),"Unchanged size did not reuse geometry")
   Card.ClipContent=False
   Check(Card.Clip Is Nothing,"Disabling content clip did not clear it")
   Card.ClipContent=True:Card.HexCut=Double.NaN
   Check(Card.HexCut=24,"NaN cut not normalized")
   Card.HexCut=Double.PositiveInfinity:Check(Card.HexCut=24,"Infinite cut not normalized")
   Card.HexCut=-5:Check(Card.HexCut=0,"Negative cut not normalized")
   Card.HexCut=500:Check(Card.HexCut=100,"Cut upper bound ignored")
   Dim DpiBitmap As New RenderTargetBitmap(360,195,144,144,PixelFormats.Pbgra32)
   DpiBitmap.Render(Card):Check(DpiBitmap.PixelWidth=360,"150 percent render failed")
   Console.WriteLine("PASS: " & Count & " six-vertex geometry, raster, clipping, hit-test, cache and DPI checks")
  Catch ex As Exception
   Console.Error.WriteLine(ex.ToString()):Environment.ExitCode=1
  End Try
 End Sub
End Module
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vb'),$source,[Text.UTF8Encoding]::new($false))
$project=@'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003"><PropertyGroup><OutputType>Exe</OutputType><AssemblyName>HexTests</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace>PCL</RootNamespace><StartupObject>PCL.HexTests</StartupObject><OptionInfer>On</OptionInfer><OptionExplicit>On</OptionExplicit><OptionStrict>On</OptionStrict></PropertyGroup><ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationCore"/><Reference Include="PresentationFramework"/><Reference Include="System.Xaml"/><Compile Include="UltraHexSurface.vb"/><Compile Include="test.vb"/></ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/></Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'),$project,[Text.UTF8Encoding]::new($false))
& $MSBuildPath (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if($LASTEXITCODE -ne 0){throw 'Hex surface source compilation failed'}
& (Join-Path $dir 'out\HexTests.exe')
if($LASTEXITCODE -ne 0){throw 'Hex surface runtime checks failed'}
