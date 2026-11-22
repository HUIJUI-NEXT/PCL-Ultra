Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports MeloongCore
Imports PCL

Module ProShellRender
    Private ReadOnly Flags As BindingFlags = BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic
    Private Count As Integer

    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New Exception(Message)
        Count += 1
    End Sub

    Private Function Named(Of T As DependencyObject)(Shell As FormMain, Name As String) As T
        Return DirectCast(Shell.FindName(Name), T)
    End Function

    Private Sub PrepareIsolation()
        MeloongCore.Main.Init("PCL-Pro-Shell-Isolated")
        ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "core-config.json"))
        'The test process never reads the user's normal registry/settings sources.
        For Each Entry In Settings.Entries.Values
            If Entry.Source = Settings.Sources.Instance Then Continue For
            Entry.Source = Settings.Sources.Normal
            Entry.Encrypted = False
            Entry.OnChanged = Nothing
            Entry.Set(Entry.DefaultValue, Nothing)
        Next
        Settings.Entries("SystemSystemCache").Set(Path.Combine(Paths.Base, "isolated-cache"), Nothing)
        Settings.Entries("SystemLastVersionReg").Set(ModBase.VersionCode, Nothing)
        Settings.Entries("LaunchArgumentIndieV2").Set(Settings.Entries("LaunchArgumentIndieV2").DefaultValue, Nothing)
        Settings.Entries("UiLogoType").Set(2, Nothing)
        Settings.Entries("UiLogoText").Set("PCL Ultra Pro", Nothing)
        'FormMain normally starts this scanner in its constructor. Keep this test
        'strictly visual: no AppData Minecraft scan or launcher-profile writes.
        ModMinecraft.McFolderListLoader = New ModLoader.LoaderTask(Of Integer, Integer)("Isolated shell fixture", Sub(Task) Task.Output = 0)
    End Sub

    Private Sub Layout(Shell As FormMain, Content As FrameworkElement, Viewport As Size)
        For Pass = 0 To 1
            Content.Measure(Viewport) : Content.Arrange(New Rect(New Point(), Viewport)) : Content.UpdateLayout()
            Shell.GetType().GetMethod("FormMain_SizeChanged", Flags).Invoke(Shell, Nothing)
            'Use the production responsive method; no HWND or Dispatcher frame.
            Shell.UpdateProWorkspaceLayout(Viewport.Width)
        Next
        Content.Measure(Viewport) : Content.Arrange(New Rect(New Point(), Viewport)) : Content.UpdateLayout()
    End Sub

    Private Function Bounds(Element As FrameworkElement, Root As FrameworkElement) As Rect
        Return Element.TransformToAncestor(Root).TransformBounds(New Rect(0, 0, Element.ActualWidth, Element.ActualHeight))
    End Function

    Private Sub InspectTitle(Shell As FormMain, Content As FrameworkElement, Viewport As Size)
        Dim Names = {"ProEditionBadge", "BtnTitleSearch", "BtnTitleMaterial", "BtnTitleAccount", "BtnTitleSettings", "BtnTitleMin", "BtnTitleClose"}
        Dim Previous As Rect = Rect.Empty
        For Each Name In Names
            Dim Element = Named(Of FrameworkElement)(Shell, Name)
            Dim Rectangle = Bounds(Element, Content)
            Check(Rectangle.Left >= 0 AndAlso Rectangle.Right <= Viewport.Width + 1, "Title control clipped horizontally: " & Name)
            Check(Rectangle.Top >= 0 AndAlso Rectangle.Bottom <= 84, "Title control escaped first row: " & Name)
            If Not Previous.IsEmpty Then Check(Previous.Right <= Rectangle.Left + 0.5, "Title control overlap before " & Name)
            Previous = Rectangle
            Console.WriteLine(Viewport.Width & " " & Name & " " & Rectangle.ToString())
        Next
        Dim Rail = Named(Of UltraProNavigationRail)(Shell, "ProNavigationRail")
        Check(Rail.Visibility = Visibility.Visible, "Workspace navigation not connected")
        Dim RailBounds = Bounds(Rail, Content)
        Check(RailBounds.Left >= 0 AndAlso RailBounds.Right <= Viewport.Width + 1, "Navigation is clipped")
        Console.WriteLine(Viewport.Width & " NavigationRail " & RailBounds.ToString())
    End Sub

    Private Sub InitializeVirtual(Node As DependencyObject)
        If TypeOf Node Is MyCard Then
            Dim Card = DirectCast(Node, MyCard)
            Dim Title = Card.MainTextBlock
            GetType(MyCard).GetMethod("RefreshAppearance", Flags).Invoke(Card, {Card, EventArgs.Empty})
            Check(Card.Effect Is Nothing, "Card content was flattened into an effect")
            Check(Card.MainChrome.Visibility = Visibility.Visible, "Native PCL shadow layer is missing")
        End If
        If Node.GetType().Name.StartsWith("MyVirtualizingElement", StringComparison.Ordinal) Then
            Node = DirectCast(Node.GetType().GetMethod("Init").Invoke(Node, Nothing), DependencyObject)
        End If
        Dim Children As New List(Of DependencyObject)
        For Index = 0 To VisualTreeHelper.GetChildrenCount(Node) - 1
            Children.Add(VisualTreeHelper.GetChild(Node, Index))
        Next
        For Each Item In Children
            InitializeVirtual(Item)
        Next
    End Sub

    Private Sub Render(Content As FrameworkElement, Viewport As Size, Output As String, Optional Dpi As Double = 96)
        Dim Bitmap As New RenderTargetBitmap(CInt(Viewport.Width * Dpi / 96), CInt(Viewport.Height * Dpi / 96), Dpi, Dpi, PixelFormats.Pbgra32)
        Bitmap.Render(Content)
        Dim Encoder As New PngBitmapEncoder
        Encoder.Frames.Add(BitmapFrame.Create(Bitmap))
        Using Stream = File.Create(Output)
            Encoder.Save(Stream)
        End Using
        Console.WriteLine("Rendered: " & Output)
    End Sub

    <STAThread>
    Sub Main(Args As String())
        Try
            PrepareIsolation()
            Check(Path.GetFullPath(Paths.BaseThenName).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), StringComparison.OrdinalIgnoreCase), "Configuration path escaped isolated copy")
            Dim App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            UltraMotion.ReducedMotion = True
            UltraAppearance.ApplyResources()
            Dim Shell As New FormMain
            Check(Not Shell.AllowsTransparency AndAlso Shell.Opacity = 1, "Shell returned to whole-window alpha composition")
            Check(TextOptions.GetTextRenderingMode(Shell) = TextRenderingMode.Auto, "Shell forced grayscale text")
            Check(Shell.Background IsNot Nothing AndAlso Shell.Background.Opacity = 1, "Native shell has no opaque backdrop")
            Shell.Opacity = 1
            Named(Of RotateTransform)(Shell, "TransformRotate").Angle = 0
            Named(Of TranslateTransform)(Shell, "TransformPos").X = 0
            Named(Of TranslateTransform)(Shell, "TransformPos").Y = 0
            Shell.GetType().GetMethod("DockInit", Flags).Invoke(Shell, Nothing)
            Dim Content = DirectCast(Shell.Content, FrameworkElement)
            Dim Palette = Named(Of UltraProCommandPalette)(Shell, "ProCommandPalette")
            Dim Output = Path.GetFullPath(Args(0))
            Directory.CreateDirectory(Output)
            For Each Theme In {"frost", "graphite"}
              UltraAppearance.Preview(UltraProDesign.WithPreset(UltraAppearance.Current, Theme))
              Dim Home As New PageLaunchRight With {.Opacity = 1, .PageState = MyPageRight.PageStates.ContentStay}
              Dim Instance As New ModMinecraft.McInstance(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixture-only", "versions", "Fabric Adventure"))
              Instance.Info = "Minecraft 1.21.4 · Fabric" : Instance.State = ModMinecraft.McInstance.McInstanceState.Fabric
              Instance.Version = New PCLCS.McVersion("1.21.4", True)
              Instance.Version.ModLoaderVersions.Add(PCLCS.ModLoaders.Fabric, "0.16.10")
              Instance.Logo = "pack://application:,,,/images/Blocks/Grass.png"
              Home.RenderDashboardInstance(Instance, False, False)
              Home.RenderDashboardAccount("预览角色", "离线角色", False)
              DirectCast(Home.FindName("PanHint"), FrameworkElement).Visibility = Visibility.Collapsed
              DirectCast(Home.FindName("PanLog"), FrameworkElement).Visibility = Visibility.Collapsed
              Named(Of Border)(Shell, "PanMainRight").Child = Home
              Check(RenderOptions.GetBitmapScalingMode(Named(Of Border)(Shell, "PanMainRight")) = BitmapScalingMode.HighQuality, "Workspace inherited pixelated sampling")
              For Each Viewport In {New Size(860, 600), New Size(1180, 760)}
                Dim SizeName = CInt(Viewport.Width) & "x" & CInt(Viewport.Height)
                Palette.HidePalette()
                Layout(Shell, Content, Viewport)
                InitializeVirtual(Home)
                Layout(Shell, Content, Viewport)
                InspectTitle(Shell, Content, Viewport)
                Render(Content, Viewport, Path.Combine(Output, "pro-shell-home-" & Theme & "-" & SizeName & ".png"))
                If Viewport.Width = 1180 Then
                    Render(Content, Viewport, Path.Combine(Output, "pro-shell-home-" & Theme & "-150pct.png"), 144)
                    Render(Content, Viewport, Path.Combine(Output, "pro-shell-home-" & Theme & "-200pct.png"), 192)
                End If
                Shell.OpenProCommands()
                Layout(Shell, Content, Viewport)
                Check(Palette.IsOpen, "FormMain command entry did not open palette")
                Dim Card = DirectCast(Palette.GetType().GetField("Card", Flags).GetValue(Palette), Border)
                Dim CardBounds = Bounds(Card, Content)
                Check(CardBounds.Left >= 0 AndAlso CardBounds.Right <= Viewport.Width + 1 AndAlso CardBounds.Top >= 0 AndAlso CardBounds.Bottom <= Viewport.Height + 1, "Command card clipped in actual shell")
                Console.WriteLine(Viewport.Width & " CommandCard " & CardBounds.ToString())
                Render(Content, Viewport, Path.Combine(Output, "pro-shell-command-" & Theme & "-" & SizeName & ".png"))
              Next
            Next
            Check(Not Shell.IsLoaded, "Shell unexpectedly entered Loaded/Startup")
            Console.WriteLine("PASS: " & Count & " isolated shell geometry and wiring checks; no Show, Run, or Dispatcher frame.")
            'Do not call Close/Shutdown: the real window's Closing handler ends the
            'launcher process. Natural process exit releases only this test copy.
        Catch ex As Exception
            Console.Error.WriteLine(ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
End Module
