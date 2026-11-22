Imports System
Imports System.Reflection
Imports System.Windows
Imports PCL

Module SettingsPersistenceTest
    <STAThread>
    Sub Main(Args As String())
        Try
            MeloongCore.Main.Init("PCL")
            Dim App As PCL.Application = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            If Args(0) = "write" Then
                ModUltraTheme.ApplyTheme("spectrum-35-2")
                If Not ModUltraTheme.Save() Then Throw New Exception("Theme save failed")
                Settings.Set("UltraReducedMotion", True)
                Settings.Set("UltraMotionPreset", 119)
                UltraAppearance.Save(New UltraAppearanceOptions With {.CardOpacity = 0.42, .WallpaperShade = 0.31, .PauseDuringGame = True, .BodyFont = "system", .TitleOpacity = 0.6})
                Dim Preview As UltraAppearanceOptions = UltraAppearance.Current
                Preview.CardOpacity = 0.1
                Preview.BodyFont = "embedded"
                UltraAppearance.Preview(Preview)
                If UltraAppearance.Current.CardOpacity <> 0.1 Then Throw New Exception("Appearance preview failed")
                If FontGlyphAssertions.AssertEmbedded(App) = 0 Then Throw New Exception("Embedded font preview rendered no actual glyphs")
                Dim StableFont As Object = App.Resources("UltraBodyFont")
                Preview.WallpaperPath = "C:\PrivateUser\token-secret\wallpaper.mp4"
                UltraAppearance.Preview(Preview)
                If Not Object.ReferenceEquals(StableFont, App.Resources("UltraBodyFont")) Then Throw New Exception("Unchanged font was unnecessarily rebuilt")
                Dim Diagnostic As String = UltraDiagnostics.CreateReport()
                If Diagnostic.Contains("PrivateUser") OrElse Diagnostic.Contains("token-secret") OrElse Diagnostic.Contains(Preview.WallpaperPath) Then Throw New Exception("Diagnostic leaked wallpaper path")
                If Not Diagnostic.Contains(".mp4") Then Throw New Exception("Diagnostic omitted media kind")
                Dim Scheme As String = UltraAppearanceScheme.Export(Preview)
                If Scheme.Contains("PrivateUser") OrElse Scheme.Contains("WallpaperPath") Then Throw New Exception("Scheme leaked local media path")
                Dim Imported As UltraAppearanceOptions = UltraAppearanceScheme.Import(Scheme, Preview)
                If Imported.WallpaperPath <> Preview.WallpaperPath OrElse Imported.CardOpacity <> Preview.CardOpacity OrElse Imported.BodyFont <> Preview.BodyFont Then Throw New Exception("Appearance scheme round trip failed")
                UltraAppearance.RevertPreview()
                If UltraAppearance.Current.CardOpacity <> 0.42 Then Throw New Exception("Appearance revert failed")
                If FontGlyphAssertions.AssertSystem(App) = 0 Then Throw New Exception("System font revert rendered no actual glyphs")
                Dim Card As New MyCard
                Dim Child As New System.Windows.Controls.TextBlock With {.Text = "Opaque content"}
                Card.Children.Add(Child)
                Card.RaiseEvent(New RoutedEventArgs(FrameworkElement.LoadedEvent))
                Dim Surface As System.Windows.Controls.Border = DirectCast(Card.GetType().GetField("MainBorder", BindingFlags.Instance Or BindingFlags.NonPublic Or BindingFlags.Public).GetValue(Card), System.Windows.Controls.Border)
                Dim Sidebar As New System.Windows.Shapes.Rectangle
                Sidebar.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "ColorBrushBackgroundTransparentSidebar")
                Dim Auxiliary As New System.Windows.Controls.Border
                Auxiliary.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "UltraAuxiliarySurface")
                '有壁纸时卡片允许进一步玻璃化，但正文必须仍然不透明。
                Preview.WallpaperPath = "C:\PrivateUser\token-secret\wallpaper.mp4"
                UltraAppearance.Preview(Preview)
                If Surface.Background.Opacity > 0.55 Then Throw New Exception("Wallpaper glass surface stayed opaque: " & Surface.Background.Opacity)
                If Child.Opacity <> 1 OrElse Card.Opacity <> 1 Then Throw New Exception("Wallpaper glass affected content")
                Preview.WallpaperPath = ""
                UltraAppearance.Preview(Preview)
                For Each Alpha As Double In New Double() {0, 0.5, 1}
                    Preview.CardOpacity = Alpha
                    UltraAppearance.Preview(Preview)
                    If Surface.Background.Opacity <> Alpha OrElse Child.Opacity <> 1 OrElse Card.Opacity <> 1 Then Throw New Exception("Card transparency affected content")
                    Sidebar.InvalidateProperty(System.Windows.Shapes.Shape.FillProperty)
                    Auxiliary.InvalidateProperty(System.Windows.Controls.Border.BackgroundProperty)
                    If Sidebar.Fill.Opacity <> Alpha OrElse Auxiliary.Background.Opacity <> Alpha Then Throw New Exception("Sidebar or auxiliary card did not follow global opacity: target=" & Alpha & " sidebar=" & Sidebar.Fill.Opacity & " auxiliary=" & Auxiliary.Background.Opacity & " resource=" & DirectCast(App.Resources("UltraAuxiliarySurface"), System.Windows.Media.Brush).Opacity)
                    If Alpha = 0 AndAlso Card.MainChrome.Opacity <> 0 Then Throw New Exception("Invisible card retained opaque shadow")
                Next
                Preview.CardShadow = 0
                Preview.CardBorder = 0
                Preview.CardRadius = 24
                UltraAppearance.Preview(Preview)
                If Card.MainChrome.Opacity <> 0 OrElse Surface.BorderThickness.Left <> 0 OrElse Surface.CornerRadius.TopLeft <> 24 Then Throw New Exception("Material preview endpoints failed")
                Card.RaiseEvent(New RoutedEventArgs(FrameworkElement.UnloadedEvent))
                UltraAppearance.RevertPreview()
                'Verify the page-unload flush before the debounce timer fires.
                Dim Editor As New UltraAppearanceEditor
                Editor.RaiseEvent(New RoutedEventArgs(FrameworkElement.LoadedEvent))
                Dim EditorFlags As BindingFlags = BindingFlags.Instance Or BindingFlags.NonPublic
                DirectCast(Editor.GetType().GetField("CardAlpha", EditorFlags).GetValue(Editor), System.Windows.Controls.Slider).Value = 37
                DirectCast(Editor.GetType().GetField("ShadeAlpha", EditorFlags).GetValue(Editor), System.Windows.Controls.Slider).Value = 46
                Editor.GetType().GetMethod("QueueSave", EditorFlags).Invoke(Editor, Nothing)
                Editor.RaiseEvent(New RoutedEventArgs(FrameworkElement.UnloadedEvent))
                If UltraAppearance.Current.CardOpacity <> 0.37 OrElse UltraAppearance.Current.WallpaperShade <> 0.46 Then Throw New Exception("Leaving appearance page discarded pending values")
                UltraAppearance.RevertPreview()
                If UltraAppearance.Current.CardOpacity <> 0.37 Then Throw New Exception("Unload flush did not persist the appearance")
                Editor.GetType().GetMethod("UndoSession", EditorFlags).Invoke(Editor, Nothing)
                If UltraAppearance.Current.CardOpacity <> 0.42 Then Throw New Exception("Explicit session undo failed")
                Dim ModFolder As String = IO.Path.Combine(IO.Path.GetTempPath(), "ultra-mod-manifest-" & Guid.NewGuid().ToString("N"))
                IO.Directory.CreateDirectory(ModFolder)
                IO.File.WriteAllText(IO.Path.Combine(ModFolder, "enabled.jar"), "abc", New System.Text.UTF8Encoding(False))
                IO.File.WriteAllText(IO.Path.Combine(ModFolder, "disabled.jar.disabled"), "abc", New System.Text.UTF8Encoding(False))
                IO.File.WriteAllText(IO.Path.Combine(ModFolder, "ignore.txt"), "ignored")
                Dim Manifest As Newtonsoft.Json.Linq.JObject = UltraModManifest.Collect(ModFolder, Threading.CancellationToken.None)
                Dim Files As Newtonsoft.Json.Linq.JArray = DirectCast(Manifest("Files"), Newtonsoft.Json.Linq.JArray)
                If Files.Count <> 2 Then Throw New Exception("Mod manifest file filter failed")
                For Each Entry As Newtonsoft.Json.Linq.JToken In Files
                    If CStr(Entry("SHA256")) <> "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad" Then Throw New Exception("Mod manifest SHA256 mismatch")
                    If CBool(Entry("Enabled")) <> CStr(Entry("File")).EndsWith(".jar") Then Throw New Exception("Mod enabled state mismatch")
                Next
                If Manifest.ToString().Contains(ModFolder) Then Throw New Exception("Manifest leaked absolute path")
                Console.WriteLine("PASS: appearance persistence, font reuse, private diagnostics, schemes and mod manifest hashes")
            Else
                ModUltraTheme.Load()
                If ModUltraTheme.CurrentTheme <> "spectrum-35-2" Then Throw New Exception("Theme key did not survive restart")
                ModUltraTheme.ApplyTheme(ModUltraTheme.CurrentTheme)
                Dim Preset As UltraThemePreset = UltraThemeCatalog.Find(ModUltraTheme.CurrentTheme)
                If Preset Is Nothing OrElse Preset.Hue <> 350 OrElse Preset.Saturation <> 76 Then Throw New Exception("Restored theme color mismatch")
                If Not App.Resources.Contains("ColorBrush3") Then Throw New Exception("Theme resources not initialized")
                If Not Settings.Get(Of Boolean)("UltraReducedMotion") Then Throw New Exception("Reduced motion did not survive restart")
                If Settings.Get(Of Integer)("UltraMotionPreset") <> 119 Then Throw New Exception("Preset did not survive restart")
                If UltraAppearance.Current.CardOpacity <> 0.42 OrElse UltraAppearance.Current.WallpaperShade <> 0.31 Then Throw New Exception("Appearance did not survive restart")
                UltraAppearance.ApplyResources()
                If UltraAppearance.Current.TitleOpacity <> 0.6 Then Throw New Exception("Title opacity did not survive restart")
                If UltraAppearance.Current.BodyFont <> "system" OrElse FontGlyphAssertions.AssertSystem(App) = 0 Then Throw New Exception("Actual native body glyphs did not survive restart")
                Console.WriteLine("PASS: second process restored theme, motion, font and V2 appearance settings")
            End If
            App.Shutdown()
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
End Module
