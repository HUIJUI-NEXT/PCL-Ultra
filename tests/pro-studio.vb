Imports System
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Controls.Primitives
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports MeloongCore
Imports PCL

Module ProStudioTest
    Private Count As Integer
    Private ReadOnly Flags As BindingFlags = BindingFlags.Instance Or BindingFlags.NonPublic Or BindingFlags.Public

    Private Sub Check(Value As Boolean, Label As String)
        If Not Value Then Throw New Exception(Label)
        Count += 1
    End Sub

    Private Function FindVisual(Of T As DependencyObject)(Root As DependencyObject) As T
        If TypeOf Root Is T Then Return DirectCast(Root, T)
        For Index = 0 To VisualTreeHelper.GetChildrenCount(Root) - 1
            Dim Result = FindVisual(Of T)(VisualTreeHelper.GetChild(Root, Index))
            If Result IsNot Nothing Then Return Result
        Next
        Return Nothing
    End Function

    Private Sub PrepareIsolation()
        MeloongCore.Main.Init("PCL-Pro-Studio-Test")
        ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "core-config.json"))
        For Each Entry In Settings.Entries.Values
            If Entry.Source = Settings.Sources.Instance Then Continue For
            Entry.Source = Settings.Sources.Normal
            Entry.Encrypted = False
            Entry.OnChanged = Nothing
            Entry.Set(Entry.DefaultValue, Nothing)
        Next
        Settings.Entries("SystemSystemCache").Set(Path.Combine(Paths.Base, "isolated-cache"), Nothing)
        Check(Path.GetFullPath(Paths.BaseThenName).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), StringComparison.OrdinalIgnoreCase), "Configuration escaped isolated copy")
    End Sub

    Private Sub Layout(Page As PageUltra, Width As Double)
        For Pass = 0 To 1
            Page.Measure(New Size(Width, 900))
            Page.Arrange(New Rect(0, 0, Width, 900))
            Page.UpdateLayout()
        Next
    End Sub

    Private Sub Render(Page As PageUltra, Width As Integer, Name As String, DirectoryPath As String)
        Dim Bitmap As New RenderTargetBitmap(Width, 900, 96, 96, PixelFormats.Pbgra32)
        Dim Backdrop As New DrawingVisual
        Using Context = Backdrop.RenderOpen()
            Context.DrawRectangle(DirectCast(System.Windows.Application.Current.Resources("UltraProBrushCanvas"), Brush), Nothing, New Rect(0, 0, Width, 900))
        End Using
        Bitmap.Render(Backdrop)
        Bitmap.Render(Page)
        If String.IsNullOrWhiteSpace(DirectoryPath) Then Return
        Directory.CreateDirectory(DirectoryPath)
        Dim Encoder As New PngBitmapEncoder
        Encoder.Frames.Add(BitmapFrame.Create(Bitmap))
        Using Output = File.Create(Path.Combine(DirectoryPath, Name & "-" & Width & ".png"))
            Encoder.Save(Output)
        End Using
    End Sub

    <STAThread>
    Sub Main(Args As String())
        Try
            PrepareIsolation()
            Dim App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            UltraAppearance.Save(New UltraAppearanceOptions)
            Dim Page As New PageUltra
            Dim Sections = {"WorkspaceAppearance", "WorkspaceMods", "WorkspaceNetwork", "WorkspaceAccount", "WorkspaceDiagnostics", "WorkspaceAdvanced"}
            Dim ScreenshotDirectory = If(Args.Length = 0, "", Args(0))
            For Each Width As Integer In {600, 1000}
                Page.ShowWorkbench()
                Layout(Page, Width)
                Check(DirectCast(Page.FindName("WorkspaceOverview"), FrameworkElement).Visibility = Visibility.Visible, "Workbench was not visible")
                Dim Index = DirectCast(Page.FindName("StudioToolsIndex"), UniformGrid)
                Check(Index.Children.Count = 6, "Workbench entries missing")
                Check(Index.Columns = If(Width = 600, 2, 3), "Workbench did not adapt columns: requested=" & Width & ", page=" & Page.ActualWidth & ", host=" & DirectCast(Page.FindName("StudioWorkspaceHost"), FrameworkElement).ActualWidth & ", columns=" & Index.Columns)
                Dim Hero = FindVisual(Of Border)(DirectCast(Page.FindName("WorkspaceOverview"), FrameworkElement))
                Check(Hero IsNot Nothing AndAlso Hero.GetType() Is GetType(Border) AndAlso Hero.CornerRadius.TopLeft = 18, "Workbench hero did not use the rounded surface")
                For Each Tile As FrameworkElement In Index.Children
                    Check(Tile.ActualWidth > 180, "Workspace tile became too narrow")
                    Dim Chrome = FindVisual(Of Border)(Tile)
                    Check(Chrome IsNot Nothing AndAlso Chrome.GetType() Is GetType(Border) AndAlso Chrome.CornerRadius.TopLeft = UltraAppearance.Current.CardRadius, "Tool tile did not follow the rounded card setting")
                Next
                Render(Page, Width, "tools-workbench", ScreenshotDirectory)
                For SectionIndex = 0 To Sections.Length - 1
                    Page.SelectProSection(SectionIndex)
                    Layout(Page, Width)
                    For OtherIndex = 0 To Sections.Length - 1
                        Check(DirectCast(Page.FindName(Sections(OtherIndex)), FrameworkElement).Visibility = If(OtherIndex = SectionIndex, Visibility.Visible, Visibility.Collapsed), "Workspace visibility mismatch")
                    Next
                Next
                Page.SelectProSection(0)
                Layout(Page, Width)
                Dim Editor = FindVisual(Of UltraAppearanceEditor)(Page)
                Check(Editor IsNot Nothing, "Appearance editor missing")
                Editor.GetType().GetMethod("LoadValues", Flags).Invoke(Editor, Nothing)
                Editor.GetType().GetMethod("SaveDraft", Flags).Invoke(Editor, Nothing)
                Layout(Page, Width)
                Dim Presets = DirectCast(Editor.GetType().GetField("PresetGrid", Flags).GetValue(Editor), UniformGrid)
                Check(Presets.Children.Count = 4 AndAlso Presets.Columns = If(Width = 600, 2, 4), "Material samples did not adapt")
                Check(DirectCast(Editor.GetType().GetField("Status", Flags).GetValue(Editor), TextBlock).Text.Contains("已保存"), "Save feedback missing")
                Check(DirectCast(Page.FindName("CardAppearance"), Border).GetType() Is GetType(Border) AndAlso DirectCast(Page.FindName("CardAppearance"), Border).CornerRadius.TopLeft = 16, "Appearance container did not use a modern rounded surface")
                Render(Page, Width, "appearance-studio", ScreenshotDirectory)
                Dim Preview = DirectCast(Editor.GetType().GetField("StudioPreview", Flags).GetValue(Editor), UltraProStudioPreview)
                Check(Preview.GetType().BaseType Is GetType(Border) AndAlso Preview.CornerRadius.TopLeft = 14, "Studio preview did not use the rounded preview frame")
            Next
            For Each Name In {"BtnNetCheck", "LabNetProgress", "BtnProxyTest", "BtnKeyCheck", "CardDownload", "CardAccount", "CardPerf", "CardInfo"}
                Check(Page.FindName(Name) IsNot Nothing, "Preserved tool control missing: " & Name)
            Next
            Check(FindVisual(Of UltraBatchModsPanel)(Page) IsNot Nothing, "Real batch mod panel missing")
            Check(FindVisual(Of UltraDiagnosticsPanel)(Page) IsNot Nothing, "Real diagnostic panel missing")
            Check(FindVisual(Of UltraUpdateStatusPanel)(Page) IsNot Nothing, "Real update panel missing")
            UltraAppearance.Preview(UltraProDesign.WithPreset(UltraAppearance.Current, "graphite"))
            'A detached visual tree has no presentation source to invalidate its global-resource cache.
            'Create each material's render tree after applying that material; live switching is tested below.
            Dim GraphitePage As New PageUltra
            For Each Width As Integer In {600, 1000}
                GraphitePage.ShowWorkbench()
                Layout(GraphitePage, Width)
                Render(GraphitePage, Width, "tools-workbench-graphite", ScreenshotDirectory)
                GraphitePage.SelectProSection(0)
                Dim GraphiteEditor = FindVisual(Of UltraAppearanceEditor)(GraphitePage)
                GraphiteEditor.GetType().GetMethod("LoadValues", Flags).Invoke(GraphiteEditor, Nothing)
                GraphiteEditor.GetType().GetMethod("SaveDraft", Flags).Invoke(GraphiteEditor, Nothing)
                Layout(GraphitePage, Width)
                Check(DirectCast(DirectCast(GraphitePage.FindName("CardAppearance"), Border).Background, SolidColorBrush).Color = DirectCast(App.Resources("UltraProBrushSurfaceRaised"), SolidColorBrush).Color, "Graphite studio container did not follow global material")
                Render(GraphitePage, Width, "appearance-studio-graphite", ScreenshotDirectory)
            Next
            UltraAppearance.Save(New UltraAppearanceOptions)
            Dim InteractionEditor As New UltraAppearanceEditor
            Dim Host As New Window With {.Content = New ScrollViewer With {.Content = InteractionEditor}, .ShowInTaskbar = False, .Left = -10000, .Top = -10000, .Width = 650, .Height = 800}
            Host.Show()
            Check(InteractionEditor.IsLoaded, "Editor interaction fixture did not load")
            Dim MaterialPicker = DirectCast(InteractionEditor.GetType().GetField("MaterialPreset", Flags).GetValue(InteractionEditor), ComboBox)
            MaterialPicker.SelectedIndex = 2
            Host.UpdateLayout()
            Dim LiveFrames = DirectCast(InteractionEditor.GetType().GetField("PresetFrames", Flags).GetValue(InteractionEditor), System.Collections.IList)
            Check(DirectCast(DirectCast(LiveFrames(0), Border).Background, SolidColorBrush).Color = DirectCast(App.Resources("UltraProBrushSurfaceRaised"), SolidColorBrush).Color, "Live loaded editor did not update its material background")
            DirectCast(InteractionEditor.GetType().GetField("MaterialPreset", Flags).GetValue(InteractionEditor), ComboBox).SelectedIndex = 1
            Check(UltraAppearance.Current.MaterialPreset = "porcelain", "Material selection did not preview")
            DirectCast(InteractionEditor.GetType().GetField("Density", Flags).GetValue(InteractionEditor), ComboBox).SelectedIndex = 2
            Check(UltraAppearance.Current.Density = "spacious", "Density selection did not preview")
            DirectCast(InteractionEditor.GetType().GetField("CardAlpha", Flags).GetValue(InteractionEditor), Slider).Value = 79
            DirectCast(InteractionEditor.GetType().GetField("Radius", Flags).GetValue(InteractionEditor), Slider).Value = 20
            Check(DirectCast(App.Resources("UltraProCornerRadius"), CornerRadius).TopLeft = 20 AndAlso DirectCast(App.Resources("UltraProRadius"), CornerRadius).TopLeft = 20, "Legacy radius option did not update the rounded surface resource")
            InteractionEditor.GetType().GetMethod("SaveDraft", Flags).Invoke(InteractionEditor, Nothing)
            Dim Json = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(Paths.BaseThenName, "UltraAppearance.json")))
            Check(CStr(Json("Density")) = "spacious" AndAlso CDbl(Json("CardOpacity")) = 0.79, "Interaction did not persist density and opacity")
            Check(CInt(Json("CardRadius")) = 20, "Rounded card setting did not keep the existing storage field")
            Check(DirectCast(InteractionEditor.GetType().GetField("Status", Flags).GetValue(InteractionEditor), TextBlock).Text.Contains("已保存"), "Interaction save confirmation missing")
            Host.Close()
            Console.WriteLine("PASS Pro studio: " & Count & " assertions; isolated WPF renders at 600/1000 widths")
            App.Shutdown()
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
End Module
