param([string]$Root, [string]$MSBuildPath, [string]$ScreenshotDirectory)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
if (-not $MSBuildPath) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $MSBuildPath = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
}
if (-not $MSBuildPath) { throw 'MSBuild was not found.' }
$bin = Join-Path $Root 'Plain Craft Launcher 2\bin'
$dir = Join-Path $env:TEMP ('pcl-pro-materials-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
Copy-Item -Path (Join-Path $bin '*.dll'), (Join-Path $bin 'PCL Ultra.exe') -Destination $dir
Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\Resources\Newtonsoft.Json.dll'), (Join-Path $Root 'Plain Craft Launcher 2\Resources\ThrottleDebounce.dll') -Destination $dir -Force
$source = @'
Imports System
Imports System.IO
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports MeloongCore
Imports Newtonsoft.Json.Linq
Imports PCL

Module ProMaterialsTest
    Private Count As Integer
    Private Sub Check(Pass As Boolean, Label As String)
        If Not Pass Then Throw New Exception(Label)
        Count += 1
    End Sub

    Private Sub CheckStableMaterialResources(App As PCL.Application, Base As UltraAppearanceOptions)
        Dim Original = UltraAppearance.Current
        Dim Card As New MyCard With {.Title = "Material state regression", .HasMouseAnimation = False}
        'Detached offscreen controls need an owning resource scope to observe dictionary invalidation.
        Card.Resources.MergedDictionaries.Add(App.Resources)
        Card.RaiseEvent(New RoutedEventArgs(FrameworkElement.LoadedEvent))
        Dim Flags = BindingFlags.Instance Or BindingFlags.NonPublic
        Dim Surface = DirectCast(Card.GetType().GetField("MainBorder", Flags).GetValue(Card), Border)
        Dim GetShadowBrushes = GetType(MyDropShadow).GetMethod("GetBrushes", Flags)
        Try
            For Each Key As String In {"frost", "porcelain", "graphite", "custom"}
                Dim Options = UltraProDesign.WithPreset(Base, Key)
                Options.HighContrast = False
                Options.CardOpacity = 0.4
                Options.CardBorder = 0.5
                UltraAppearance.Preview(Options)
                Dim ExpectedSurface = DirectCast(App.Resources(If(Key = "graphite", "UltraProBrushSurface", "UltraProBrushSurfaceRaised")), SolidColorBrush)
                Check(DirectCast(Surface.Background, SolidColorBrush).Color = ExpectedSurface.Color, Key & " native card missed its semantic surface color")
                Check(Math.Abs(Surface.Background.Opacity - 0.4) < 0.000001, Key & " native card applied surface opacity more than once")
                Check(Surface.BorderThickness = New Thickness(1), Key & " native card used a fractional outline width")
                Check(Math.Abs(Surface.BorderBrush.Opacity - If(Key = "graphite", 0.28, 0.24) * 0.5) < 0.000001, Key & " native card border ignored its strength")
                Check(DirectCast(App.Resources("UltraProBrushPopup"), Brush).Opacity = 1, Key & " popup inherited translucent card opacity")
                Check(Card.MainChrome.Color = DirectCast(App.Resources("UltraProShadowColor"), Color), Key & " shadow color did not follow the material")
                Dim Shadow = App.Resources("UltraProShadow")
                Dim SurfaceBrush = App.Resources("UltraProBrushSurface")
                Dim BorderBrush = App.Resources("UltraProBrushCardBorder")
                Dim ShadowBrushes = GetShadowBrushes.Invoke(Card.MainChrome, New Object() {Card.MainChrome.Color, Card.MainChrome.CornerRadius})
                For Repeat As Integer = 1 To 3
                    UltraAppearance.Preview(Options)
                Next
                Check(Object.ReferenceEquals(Shadow, App.Resources("UltraProShadow")), Key & " repeated application recreated the frozen shadow effect")
                Check(Object.ReferenceEquals(SurfaceBrush, App.Resources("UltraProBrushSurface")) AndAlso Object.ReferenceEquals(BorderBrush, App.Resources("UltraProBrushCardBorder")), Key & " repeated application replaced semantic brushes (surface frozen=" & DirectCast(SurfaceBrush, Brush).IsFrozen & "; border frozen=" & DirectCast(BorderBrush, Brush).IsFrozen & ")")
                Check(Object.ReferenceEquals(ShadowBrushes, GetShadowBrushes.Invoke(Card.MainChrome, New Object() {Card.MainChrome.Color, Card.MainChrome.CornerRadius})), Key & " unchanged material invalidated native shadow gradients")
                Options.CardBorder = 0
                UltraAppearance.Preview(Options)
                Check(Surface.BorderThickness = New Thickness(0), Key & " zero border strength left an outline")
                Options.HighContrast = True
                UltraAppearance.Preview(Options)
                Check(Surface.BorderThickness = New Thickness(1) AndAlso Surface.BorderBrush.Opacity >= 0.8, Key & " high contrast did not restore a visible outline")
                Check(Surface.Background.Opacity >= 0.96 AndAlso Card.MainChrome.Opacity = 0, Key & " high contrast retained translucent surfaces or shadow")
            Next
        Finally
            Card.RaiseEvent(New RoutedEventArgs(FrameworkElement.UnloadedEvent))
            UltraAppearance.Preview(Original)
        End Try
    End Sub

    Private Sub CheckChromeAndCard(App As PCL.Application, Base As UltraAppearanceOptions)
        Dim Original = UltraAppearance.Current
        Dim Options = Base.Copy()
        Options.HighContrast = False
        Options.CardShadow = 1
        UltraAppearance.Preview(Options)
        Dim Card As New MyCard With {.Title = "Surface regression", .HasMouseAnimation = False}
        Dim Body As New TextBlock With {.Text = "Opaque body"}
        Card.Children.Add(Body)
        Card.RaiseEvent(New RoutedEventArgs(FrameworkElement.LoadedEvent))
        Dim Flags = BindingFlags.Instance Or BindingFlags.NonPublic
        Dim Surface = DirectCast(Card.GetType().GetField("MainBorder", Flags).GetValue(Card), Border)
        Check(Surface.Effect Is Nothing AndAlso Card.Effect Is Nothing, "Card stacked an Effect on its native shadow")
        Check(Card.MainChrome.Visibility = Visibility.Visible, "Native MainChrome shadow was hidden")
        Dim Button As New UltraProChromeButton With {.Text = "Chrome regression", .UseFilledBackground = True, .FontSize = 17}
        Dim Caption = DirectCast(Button.Content, TextBlock)
        Caption.GetBindingExpression(TextBlock.FontFamilyProperty).UpdateTarget()
        Caption.GetBindingExpression(TextBlock.FontSizeProperty).UpdateTarget()
        Check(Caption.FontFamily.Source = Button.FontFamily.Source AndAlso Caption.FontSize = 17, "Chrome caption did not inherit button typography")
        Button.FontFamily = New FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets")
        Caption.GetBindingExpression(TextBlock.FontFamilyProperty).UpdateTarget()
        Check(Caption.FontFamily.Source = Button.FontFamily.Source, "Icon caption lost its explicit glyph font")
        Check(Object.ReferenceEquals(Button.ReadLocalValue(Control.BackgroundProperty), DependencyProperty.UnsetValue) AndAlso Object.ReferenceEquals(Button.ReadLocalValue(Control.BorderBrushProperty), DependencyProperty.UnsetValue), "Filled chrome used local values that block state triggers")
        Check(DependencyPropertyHelper.GetValueSource(Button, Control.BackgroundProperty).BaseValueSource = BaseValueSource.StyleTrigger, "Filled chrome did not use its style trigger")
        Dim FilledIndex = -1, HoverIndex = -1, FocusIndex = -1
        For Index = 0 To Button.Style.Triggers.Count - 1
            Dim StateTrigger = TryCast(Button.Style.Triggers(Index), Trigger)
            If StateTrigger Is Nothing Then Continue For
            If StateTrigger.Property Is UltraProChromeButton.UseFilledBackgroundProperty Then FilledIndex = Index
            If StateTrigger.Property Is UIElement.IsMouseOverProperty Then HoverIndex = Index
            If StateTrigger.Property Is UIElement.IsKeyboardFocusedProperty Then FocusIndex = Index
        Next
        Check(FilledIndex >= 0 AndAlso HoverIndex > FilledIndex AndAlso FocusIndex > FilledIndex, "Filled chrome overrides later hover or focus states")
        Button.IsEnabled = False
        Check(Button.Cursor Is Cursors.Arrow AndAlso Math.Abs(Button.Opacity - 0.45) < 0.000001, "Disabled chrome cursor or visual state regressed")
        Button.IsEnabled = True
        Check(Button.Cursor Is Cursors.Hand AndAlso Button.Opacity = 1, "Re-enabled chrome did not restore its visual state")
        For Each Alpha As Double In New Double() {0, 0.5, 1}
            Options.CardOpacity = Alpha
            Options.TitleOpacity = 1 - Alpha
            UltraAppearance.Preview(Options)
            Dim Chrome = DirectCast(App.Resources("UltraProBrushChrome"), SolidColorBrush)
            Dim Raised = DirectCast(App.Resources("UltraProBrushSurfaceRaised"), SolidColorBrush)
            Check(Chrome.Opacity = Options.TitleOpacity AndAlso Raised.Opacity = Alpha, "Chrome and card opacity were not independent")
            Check(Not Object.ReferenceEquals(Chrome, Raised), "Chrome and card shared a mutable opacity brush")
            Check(Body.Opacity = 1 AndAlso Card.Opacity = 1 AndAlso Card.MainTextBlock.Opacity = 1 AndAlso Caption.Opacity = 1 AndAlso Button.Opacity = 1, "Surface opacity reduced text or interaction opacity")
            Check(DirectCast(App.Resources("UltraProBrushText"), Brush).Opacity = 1 AndAlso Caption.Foreground.Opacity = 1, "Surface opacity faded the foreground brush")
            Check(Math.Abs(Card.MainChrome.Opacity - If(SystemParameters.HighContrast, 0, 0.07 * Alpha)) < 0.000001, "Native card shadow did not follow card opacity")
            Check(Surface.Background.Opacity = Alpha, "Card surface did not follow its own opacity")
        Next
        Options.HighContrast = True
        Options.CardOpacity = 0.2
        Options.TitleOpacity = 0.1
        UltraAppearance.Preview(Options)
        Check(Card.MainChrome.Opacity = 0, "High contrast retained a card shadow")
        Check(DirectCast(App.Resources("UltraProBrushChrome"), Brush).Opacity >= 0.96 AndAlso DirectCast(App.Resources("UltraProBrushText"), Brush).Opacity = 1, "High-contrast chrome weakened foreground contrast")
        Card.RaiseEvent(New RoutedEventArgs(FrameworkElement.UnloadedEvent))
        UltraAppearance.Preview(Original)
    End Sub

    Private Sub RenderPalettes(DirectoryPath As String)
        Directory.CreateDirectory(DirectoryPath)
        Dim Original = UltraAppearance.Current
        For Each Key As String In {"frost", "porcelain", "graphite"}
            Dim Material = UltraProDesign.WithPreset(Original, Key)
            Material.HighContrast = False
            Material.Density = "comfortable"
            UltraAppearance.Preview(Material)
            Dim Canvas As New Grid With {.Width = 900, .Height = 700}
            Canvas.SetResourceReference(Panel.BackgroundProperty, "UltraProBrushCanvas")
            Dim Palette As New UltraProCommandPalette With {.Visibility = Visibility.Visible}
            Canvas.Children.Add(Palette)
            Palette.GetType().GetMethod("RebuildResults", BindingFlags.Instance Or BindingFlags.NonPublic).Invoke(Palette, Nothing)
            Canvas.Measure(New Size(900, 700))
            Canvas.Arrange(New Rect(0, 0, 900, 700))
            Canvas.UpdateLayout()
            Dim Bitmap As New RenderTargetBitmap(900, 700, 96, 96, PixelFormats.Pbgra32)
            Bitmap.Render(Canvas)
            Dim Encoder As New PngBitmapEncoder
            Encoder.Frames.Add(BitmapFrame.Create(Bitmap))
            Using Output = File.Create(Path.Combine(DirectoryPath, "materials-command-" & Key & ".png"))
                Encoder.Save(Output)
            End Using
        Next
        UltraAppearance.Preview(Original)
    End Sub

    <STAThread>
    Sub Main(Args As String())
        Try
            'The executable and all config live in the isolated test directory. No launcher startup is run.
            MeloongCore.Main.Init("PCL-Pro-Material-Test")
            Dim LocalBase = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
            Check(Path.GetFullPath(MeloongCore.Paths.BaseThenName).StartsWith(LocalBase, StringComparison.OrdinalIgnoreCase), "Configuration escaped isolated test base")
            Dim App As PCL.Application = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            If Args(0) = "read" Then
                Dim Saved = UltraAppearance.Current
                Check(Saved.MaterialPreset = "custom" AndAlso Saved.Density = "compact" AndAlso Saved.HighContrast, "Material settings did not survive restart")
                Check(Saved.CustomAccent = "#A0B0C0" AndAlso Saved.CardRadius = 19, "Custom colors or radius did not survive restart")
                UltraAppearance.ApplyResources()
                Check(DirectCast(App.Resources("UltraProBrushAccent"), SolidColorBrush).Color = Color.FromRgb(160, 176, 192), "Restored accent resource mismatch")
            Else
                Dim Invalid As New UltraAppearanceOptions With {.MaterialPreset = "bad", .Density = "bad", .CustomSurface = "invalid", .CardRadius = Double.NaN}
                Dim Safe = UltraAppearance.Normalize(Invalid)
                Check(Safe.MaterialPreset = "frost" AndAlso Safe.Density = "comfortable", "Unknown material keys were not normalized")
                Check(Safe.CustomSurface = "#F1F7FD" AndAlso Safe.CardRadius = 14, "Invalid custom values were not normalized")
                Check(UltraProDesign.NormalizeHex(" #a0b0c0 ", "") = "#A0B0C0", "Hex color normalization")
                Check(UltraProDesign.NormalizeHex("# 12345", "") = "" AndAlso UltraProDesign.NormalizeHex("#12ZZ34", "") = "", "Malformed hex color was accepted")
                CheckStableMaterialResources(App, Safe)
                CheckChromeAndCard(App, Safe)
                For Each Key As String In {"frost", "porcelain", "graphite", "custom"}
                    Dim Material = UltraProDesign.WithPreset(Safe, Key)
                    UltraAppearance.Preview(Material)
                    For Each BrushName As String In {"Surface", "SurfaceRaised", "Text", "Muted", "Border", "Accent", "AccentSoft", "Canvas"}
                        Check(TypeOf App.Resources("UltraProBrush" & BrushName) Is SolidColorBrush, Key & " missing semantic brush " & BrushName)
                    Next
                    Check(DirectCast(App.Resources("UltraProBrushText"), SolidColorBrush).Opacity = 1, "Text opacity was reduced")
                    Check(DirectCast(App.Resources("ColorBrushBackgroundTransparentSidebar"), SolidColorBrush).Color = DirectCast(App.Resources("UltraProBrushSurface"), SolidColorBrush).Color, "Global sidebar did not follow the Pro surface palette")
                Next
                Dim Options = UltraProDesign.WithPreset(Safe, "graphite")
                Options.HighContrast = True
                Options.CardOpacity = 0.2
                UltraAppearance.Preview(Options)
                Check(DirectCast(App.Resources("UltraProBrushSurface"), SolidColorBrush).Opacity >= 0.96, "High contrast failed to strengthen surface")
                Check(DirectCast(App.Resources("UltraProBrushText"), SolidColorBrush).Color = Colors.White, "High contrast foreground mismatch")
                Options.Density = "compact"
                UltraAppearance.Preview(Options)
                Check(CDbl(App.Resources("UltraProControlHeight")) = 32, "Compact density height mismatch")
                Options.Density = "spacious"
                UltraAppearance.Preview(Options)
                Check(CDbl(App.Resources("UltraProControlHeight")) = 42, "Spacious density height mismatch")
                Options.MaterialPreset = "custom"
                Options.Density = "compact"
                Options.CustomAccent = "#A0B0C0"
                Options.CardRadius = 19
                Options.WallpaperPath = "C:\Private\example-wallpaper.png"
                Dim Scheme = UltraAppearanceScheme.Export(Options)
                Check(Not Scheme.Contains("WallpaperPath") AndAlso Not Scheme.Contains("Private"), "Export leaked local wallpaper path")
                Dim Imported = UltraAppearanceScheme.Import(Scheme, Options)
                Check(Imported.CustomAccent = Options.CustomAccent AndAlso Imported.MaterialPreset = "custom" AndAlso Imported.Density = "compact", "Pro appearance scheme round trip failed")
                Dim Legacy = JObject.Parse(Scheme)
                Legacy("SchemaVersion") = 1
                Legacy.Remove("MaterialPreset")
                Check(UltraAppearanceScheme.Import(Legacy.ToString(), Options).MaterialPreset = "frost", "V1 appearance scheme was not accepted")
                Check(UltraProDesign.WithPreset(Options, "porcelain").CustomAccent = Options.CustomAccent, "Preset replaced stored custom palette")
                UltraAppearance.Save(Options)
                Dim Editor As New UltraAppearanceEditor
                Editor.RaiseEvent(New RoutedEventArgs(FrameworkElement.LoadedEvent))
                Dim Flags = BindingFlags.Instance Or BindingFlags.NonPublic
                Dim Presets = DirectCast(Editor.GetType().GetField("MaterialPreset", Flags).GetValue(Editor), ComboBox)
                Dim Density = DirectCast(Editor.GetType().GetField("Density", Flags).GetValue(Editor), ComboBox)
                Check(Presets.Items.Count = 4 AndAlso Presets.SelectedIndex = 3, "Editor did not restore selected material")
                Check(Density.Items.Count = 3 AndAlso Density.SelectedIndex = 0, "Editor did not restore selected density")
                Editor.RaiseEvent(New RoutedEventArgs(FrameworkElement.UnloadedEvent))
                Options.WallpaperPath = ""
                UltraAppearance.Save(Options)
                Check(CInt(JObject.Parse(File.ReadAllText(Path.Combine(MeloongCore.Paths.BaseThenName, "UltraAppearance.json")))("SchemaVersion")) = 3, "Saved schema version mismatch")
            End If
            If Args(0) = "write" AndAlso Args.Length > 1 AndAlso Args(1) <> "" Then RenderPalettes(Args(1))
            Console.WriteLine("PASS Pro materials " & Args(0) & ": " & Count & " assertions")
            App.Shutdown()
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
End Module
'@
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
  <PropertyGroup><OutputType>Exe</OutputType><AssemblyName>ProMaterialsTest</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><RootNamespace></RootNamespace><StartupObject>ProMaterialsTest</StartupObject><OptionInfer>On</OptionInfer></PropertyGroup>
  <ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/>
    <Reference Include="PCL Ultra"><HintPath>PCL Ultra.exe</HintPath></Reference><Reference Include="MeloongCore"><HintPath>MeloongCore.dll</HintPath></Reference><Reference Include="MeloongCore.Wpf"><HintPath>MeloongCore.Wpf.dll</HintPath></Reference><Reference Include="PCLCS"><HintPath>PCLCS.dll</HintPath></Reference><Reference Include="Newtonsoft.Json"><HintPath>Newtonsoft.Json.dll</HintPath></Reference><Compile Include="ProMaterialsTest.vb"/>
  </ItemGroup><Import Project="$(MSBuildToolsPath)\Microsoft.VisualBasic.targets"/>
</Project>
'@
[IO.File]::WriteAllText((Join-Path $dir 'ProMaterialsTest.vb'), $source, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $dir 'test.vbproj'), $project, [Text.UTF8Encoding]::new($false))
& $MSBuildPath (Join-Path $dir 'test.vbproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Pro materials test build failed.' }
Copy-Item -Path (Join-Path $dir '*.dll') -Destination (Join-Path $dir 'out') -Force
foreach ($phase in @('write', 'read')) {
    & (Join-Path $dir 'out\ProMaterialsTest.exe') $phase $ScreenshotDirectory
    if ($LASTEXITCODE -ne 0) { throw "Pro materials phase failed: $phase" }
}
Write-Output ('Retained isolated Pro materials test directory: ' + $dir)
