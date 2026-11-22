Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Runtime.InteropServices
Imports System.Xml
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Controls.Primitives
Imports System.Windows.Input
Imports System.Windows.Interop
Imports System.Windows.Media
Imports System.Windows.Threading
Imports MeloongCore
Imports PCL

Module ProSurfacePolishTest
    Private Count As Integer
    Private ReadOnly Flags As BindingFlags = BindingFlags.Instance Or BindingFlags.NonPublic Or BindingFlags.Public
    <StructLayout(LayoutKind.Sequential)>
    Private Structure NativeRect
        Public Left As Integer
        Public Top As Integer
        Public Right As Integer
        Public Bottom As Integer
    End Structure
    <DllImport("user32.dll")>
    Private Function GetWindowRect(Hwnd As IntPtr, ByRef Bounds As NativeRect) As Boolean
    End Function
    <DllImport("user32.dll")>
    Private Function PrintWindow(Hwnd As IntPtr, Hdc As IntPtr, CaptureFlags As UInteger) As Boolean
    End Function

    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New Exception(Message)
        Count += 1
    End Sub
    Private Sub Drain()
        Dim Frame As New DispatcherFrame
        Dim Timer As New DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(45)}
        AddHandler Timer.Tick, Sub()
                                   Timer.Stop() : Frame.Continue = False
                               End Sub
        Timer.Start() : Dispatcher.PushFrame(Frame)
    End Sub
    Private Function Field(Of T)(Target As Object, Name As String) As T
        Return DirectCast(Target.GetType().GetField(Name, Flags).GetValue(Target), T)
    End Function
    Private Function Visuals(Of T As DependencyObject)(Root As DependencyObject) As IEnumerable(Of T)
        Dim Found As New List(Of T)
        If TypeOf Root Is T Then Found.Add(DirectCast(Root, T))
        For Index = 0 To VisualTreeHelper.GetChildrenCount(Root) - 1
            Found.AddRange(Visuals(Of T)(VisualTreeHelper.GetChild(Root, Index)))
        Next
        Return Found
    End Function
    Private Sub CheckTextAncestors(Root As DependencyObject)
        For Each Label In Visuals(Of TextBlock)(Root)
            Dim Ancestor As DependencyObject = Label
            While Ancestor IsNot Nothing
                Dim Element = TryCast(Ancestor, UIElement)
                Check(Element Is Nothing OrElse Element.Effect Is Nothing, "Text entered an Effect subtree: " & Label.Text)
                Ancestor = VisualTreeHelper.GetParent(Ancestor)
            End While
        Next
    End Sub
    Private Sub Isolate()
        MeloongCore.Main.Init("PCL-Pro-Surface-Test")
        ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "core-config.json"))
        For Each Entry In Settings.Entries.Values
            If Entry.Source = Settings.Sources.Instance Then Continue For
            Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
            Entry.Set(Entry.DefaultValue, Nothing)
        Next
        Settings.Entries("SystemSystemCache").Set(Path.Combine(Paths.Base, "isolated-cache"), Nothing)
        Check(Path.GetFullPath(Paths.BaseThenName).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), StringComparison.OrdinalIgnoreCase), "Config escaped isolated copy")
    End Sub
    Private Function LoadResources(SourcePath As String) As ResourceDictionary
        Dim Source As New XmlDocument : Source.Load(SourcePath)
        Dim Node = Source.SelectSingleNode("//*[local-name()='Application.Resources']/*[local-name()='ResourceDictionary']")
        Dim Document As New XmlDocument
        Dim Root = Document.CreateElement("ResourceDictionary", "http://schemas.microsoft.com/winfx/2006/xaml/presentation")
        Document.AppendChild(Root)
        For Each Attribute As XmlAttribute In Source.DocumentElement.Attributes
            If Attribute.Prefix = "xmlns" OrElse Attribute.Name = "xmlns" Then Root.SetAttribute(Attribute.Name, Attribute.Value)
        Next
        For Each Child As XmlNode In Node.ChildNodes
            Root.AppendChild(Document.ImportNode(Child, True))
        Next
        For Each Child As XmlNode In Root.ChildNodes
            Dim Element = TryCast(Child, XmlElement)
            If Element IsNot Nothing Then Element.RemoveAttribute("Name", "http://schemas.microsoft.com/winfx/2006/xaml")
        Next
        Dim Xaml = Root.OuterXml.Replace("clr-namespace:PCL""", "clr-namespace:PCL;assembly=PCL Ultra""").Replace("clr-namespace:PCL.Controls.Behaviors""", "clr-namespace:PCL.Controls.Behaviors;assembly=PCL Ultra""")
        Return DirectCast(System.Windows.Markup.XamlReader.Parse(Xaml), ResourceDictionary)
    End Function
    Private Function Host(Content As UIElement, Width As Double, Height As Double) As Window
        Dim Target As New Window With {.Title = "Isolated Pro surface test", .Width = Width, .Height = Height, .Content = Content, .WindowStyle = WindowStyle.None, .ShowInTaskbar = False, .ShowActivated = False}
        Target.SetResourceReference(Control.BackgroundProperty, "UltraProBrushCanvas")
        UltraProWindowChrome.Configure(Target)
        Target.Show() : Target.UpdateLayout() : Drain()
        Return Target
    End Function
    Private Function Capture(Target As Window, DirectoryPath As String, Name As String, Optional Glyph As TextBlock = Nothing) As Integer
        If String.IsNullOrWhiteSpace(DirectoryPath) Then Return -1
        Directory.CreateDirectory(DirectoryPath) : Drain()
        Dim Bounds As NativeRect
        Dim Hwnd = New WindowInteropHelper(Target).Handle
        Check(GetWindowRect(Hwnd, Bounds), "Native bounds unavailable")
        Using Bitmap As New Global.System.Drawing.Bitmap(Bounds.Right - Bounds.Left, Bounds.Bottom - Bounds.Top)
            Dim HasContent As Boolean
            For Attempt = 1 To 3
                Target.UpdateLayout() : Target.InvalidateVisual() : Drain()
                Using Graphics = Global.System.Drawing.Graphics.FromImage(Bitmap)
                    Graphics.Clear(Global.System.Drawing.Color.Magenta)
                    Dim Hdc = Graphics.GetHdc()
                    Dim Captured As Boolean
                    Try
                        Captured = PrintWindow(Hwnd, Hdc, 2UI)
                    Finally
                        Graphics.ReleaseHdc(Hdc)
                    End Try
                    If Captured Then
                        Dim Minimum = 255, Maximum = 0
                        For Y = 0 To Bitmap.Height - 1 Step 3
                            For X = 0 To Bitmap.Width - 1 Step 3
                                Dim Pixel = Bitmap.GetPixel(X, Y)
                                Dim Light = CInt(Pixel.R) + CInt(Pixel.G) + CInt(Pixel.B)
                                Minimum = Math.Min(Minimum, Light \ 3)
                                Maximum = Math.Max(Maximum, Light \ 3)
                            Next
                        Next
                        HasContent = Maximum - Minimum >= 20
                    End If
                End Using
                If HasContent Then Exit For
                Console.WriteLine("Retry native capture " & Name & ": empty/monochrome frame " & Attempt)
                Dim RetryFrame As New DispatcherFrame
                Dim RetryTimer As New DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(150)}
                AddHandler RetryTimer.Tick, Sub()
                                                RetryTimer.Stop() : RetryFrame.Continue = False
                                            End Sub
                RetryTimer.Start() : Dispatcher.PushFrame(RetryFrame)
            Next
            Check(HasContent, "Native capture remained empty/monochrome after three attempts: " & Name)
            Bitmap.Save(Path.Combine(DirectoryPath, Name & ".png"), Global.System.Drawing.Imaging.ImageFormat.Png)
            If Glyph Is Nothing Then Return -1
            Dim Dpi = VisualTreeHelper.GetDpi(Target)
            Dim Origin = Glyph.PointToScreen(New Point)
            Dim Colored As Integer
            For Y = Math.Max(0, CInt(Origin.Y) - Bounds.Top) To Math.Min(Bitmap.Height - 1, CInt(Math.Ceiling(Origin.Y - Bounds.Top + Glyph.ActualHeight * Dpi.DpiScaleY)))
                For X = Math.Max(0, CInt(Origin.X) - Bounds.Left) To Math.Min(Bitmap.Width - 1, CInt(Math.Ceiling(Origin.X - Bounds.Left + Glyph.ActualWidth * Dpi.DpiScaleX)))
                    Dim Pixel = Bitmap.GetPixel(X, Y)
                    If Math.Max(CInt(Pixel.R), Math.Max(CInt(Pixel.G), CInt(Pixel.B))) - Math.Min(CInt(Pixel.R), Math.Min(CInt(Pixel.G), CInt(Pixel.B))) >= 8 Then Colored += 1
                Next
            Next
            Console.WriteLine(Name & ": monochrome glyph colored-edge pixels=" & Colored)
            Return Colored
        End Using
    End Function
    Private Function Channel(Value As Double) As Double
        Value /= 255
        Return If(Value <= 0.04045, Value / 12.92, Math.Pow((Value + 0.055) / 1.055, 2.4))
    End Function
    Private Function ThumbContrast(Thumb As Thumb, Back As Color) As Double
        Dim Fore = DirectCast(Thumb.Background, SolidColorBrush).Color
        Dim Alpha = Thumb.Opacity * DirectCast(Thumb.Background, SolidColorBrush).Opacity
        Dim F = 0.2126 * Channel(Fore.R * Alpha + Back.R * (1 - Alpha)) + 0.7152 * Channel(Fore.G * Alpha + Back.G * (1 - Alpha)) + 0.0722 * Channel(Fore.B * Alpha + Back.B * (1 - Alpha))
        Dim B = 0.2126 * Channel(Back.R) + 0.7152 * Channel(Back.G) + 0.0722 * Channel(Back.B)
        Return (Math.Max(F, B) + 0.05) / (Math.Min(F, B) + 0.05)
    End Function
    Private Sub CheckPalette(App As System.Windows.Application, Output As String)
        For Each Material In {"frost", "porcelain", "graphite"}
            Dim Options = UltraProDesign.WithPreset(New UltraAppearanceOptions, Material)
            UltraAppearance.Preview(Options)
            Dim Palette As New UltraProCommandPalette
            Dim Target = Host(Palette, 860, 480)
            Try
                Palette.ShowPalette() : Drain() : Target.UpdateLayout()
                Dim Card = Field(Of Border)(Palette, "Card")
                Dim Shadow = Field(Of MyDropShadow)(Palette, "CardShadow")
                Dim Shell = Field(Of Grid)(Palette, "CardHost")
                Dim Results = Field(Of ListBox)(Palette, "Results")
                Dim Input = Field(Of TextBox)(Palette, "SearchInput")
                Check(Card.Effect Is Nothing AndAlso Shadow.Effect Is Nothing, "Palette retained an Effect")
                Check(Shadow.Child Is Nothing AndAlso Not Shadow.IsHitTestVisible, "Palette shadow contains content or receives input")
                Check(Shell.Children.Count = 2 AndAlso Object.ReferenceEquals(Shell.Children(0), Shadow) AndAlso Object.ReferenceEquals(Shell.Children(1), Card), "Palette shadow must be a separate native sibling")
                CheckTextAncestors(Palette)
                Dim Viewer = Visuals(Of ScrollViewer)(Results).First()
                Dim Bar = Visuals(Of ScrollBar)(Results).First(Function(Item) Item.Orientation = Orientation.Vertical AndAlso Item.Visibility = Visibility.Visible)
                Check(Math.Abs(Bar.ActualWidth - 10) < 0.1, "Palette local scrollbar template was not applied")
                Dim Track = TryCast(Bar.Template.FindName("PART_Track", Bar), Track)
                Check(Track IsNot Nothing AndAlso Track.Thumb IsNot Nothing AndAlso Track.IncreaseRepeatButton IsNot Nothing AndAlso Track.DecreaseRepeatButton IsNot Nothing, "Palette scrollbar lost native Track parts")
                Check(Object.ReferenceEquals(Track.Thumb.Background, App.Resources("UltraProBrushMuted")), "Scrollbar thumb does not use semantic color")
                Dim Contrast = ThumbContrast(Track.Thumb, DirectCast(Card.Background, SolidColorBrush).Color)
                Console.WriteLine("Palette " & Material & " representative thumb/surface contrast=" & Contrast.ToString("0.00"))
                Check(Contrast >= 3, "Palette scrollbar thumb lacks surface contrast")
                Viewer.ScrollToVerticalOffset(0) : Drain()
                Viewer.RaiseEvent(New MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120) With {.RoutedEvent = Mouse.MouseWheelEvent})
                Drain()
                Check(Viewer.VerticalOffset > 0, "Palette mouse wheel no longer scrolls")
                Viewer.ScrollToVerticalOffset(0) : Drain()
                Dim Source = DirectCast(PresentationSource.FromVisual(Target), HwndSource)
                For Index = 1 To 15
                    Dim Down As New KeyEventArgs(Keyboard.PrimaryDevice, Source, Environment.TickCount, Key.Down) With {.RoutedEvent = Keyboard.PreviewKeyDownEvent}
                    Palette.GetType().GetMethod("PaletteKeyDown", Flags).Invoke(Palette, {Palette, Down})
                Next
                Drain()
                Check(Results.SelectedIndex = 15 AndAlso Viewer.VerticalOffset > 0, "Palette arrow selection/ScrollIntoView failed")
                Capture(Target, Output, "surface-polish-command-keyboard-" & Material & "-native")
                Viewer.ScrollToVerticalOffset(0) : Drain()
                Dim Before = Bar.Value
                Track.Thumb.RaiseEvent(New DragStartedEventArgs(0, 0) With {.RoutedEvent = Thumb.DragStartedEvent})
                Track.Thumb.RaiseEvent(New DragDeltaEventArgs(0, 35) With {.RoutedEvent = Thumb.DragDeltaEvent})
                Track.Thumb.RaiseEvent(New DragCompletedEventArgs(0, 35, False) With {.RoutedEvent = Thumb.DragCompletedEvent})
                Drain()
                Check(Bar.Value > Before AndAlso Viewer.VerticalOffset > 0, "Palette routed thumb drag did not update scroll position")
                For Each Alpha In {0.0, 0.35, 0.94, 1.0}
                    Options.CardOpacity = Alpha : UltraAppearance.Preview(Options) : Target.UpdateLayout() : Drain()
                    Check(Math.Abs(DirectCast(Card.Background, SolidColorBrush).Opacity - Alpha) < 0.00001, "Palette surface opacity changed after separating shadow")
                    Check(Math.Abs(Shadow.Opacity - DirectCast(App.Resources("UltraProShadow"), System.Windows.Media.Effects.DropShadowEffect).Opacity) < 0.00001, "Native palette shadow stopped following the material resource")
                Next
                Options.HighContrast = True : Options.CardOpacity = 0.25 : UltraAppearance.Preview(Options) : Drain()
                Check(DirectCast(Card.Background, SolidColorBrush).Opacity >= 0.96, "High contrast palette surface lost opacity floor")
                Check(Visuals(Of TextBlock)(Card).All(Function(Item) Item.Opacity = 1), "High contrast palette dimmed text elements")
                Options = UltraProDesign.WithPreset(New UltraAppearanceOptions, Material) : UltraAppearance.Preview(Options)
                For Each Size In {New Size(420, 480), New Size(860, 444), New Size(1180, 700)}
                    Target.Width = Size.Width : Target.Height = Size.Height : Drain() : Target.UpdateLayout()
                    Dim Bounds = Card.TransformToAncestor(Palette).TransformBounds(New Rect(Card.RenderSize))
                    Check(Bounds.Left >= -0.1 AndAlso Bounds.Right <= Palette.ActualWidth + 0.1 AndAlso Bounds.Top >= -0.1 AndAlso Bounds.Bottom <= Palette.ActualHeight + 0.1, "Palette narrow/short bounds clipped")
                    Dim Summary = Field(Of TextBlock)(Palette, "Summary")
                    Check(Summary.TransformToAncestor(Card).TransformBounds(New Rect(Summary.RenderSize)).Bottom <= Card.ActualHeight + 0.1, "Palette footer clipped")
                    Check(Summary.ActualHeight <= 20, "Palette key hints wrapped into a second line")
                    If Size.Width = 420 Then Capture(Target, Output, "surface-polish-command-" & Material & "-420-native")
                Next
                Target.Width = 860 : Target.Height = 480 : Input.Text = "" : Results.SelectedIndex = 0 : Viewer.ScrollToTop() : Drain()
                Capture(Target, Output, "surface-polish-command-" & Material & "-native")
                Input.Text = "no-such-command-fixture" : Drain()
                Check(Field(Of TextBlock)(Palette, "EmptyLabel").Visibility = Visibility.Visible AndAlso Results.Visibility = Visibility.Collapsed, "Empty result state missing")
                Target.Width = 420 : Drain()
                Capture(Target, Output, "surface-polish-command-empty-" & Material & "-420-native")
                Palette.HidePalette()
            Finally
                Target.Close()
            End Try
        Next
    End Sub
    Private Sub CheckPreview()
        For Each Small In {False, True}
            For Each Alpha In {0.0, 0.35, 0.94, 1.0}
                For Each Contrast In {False, True}
                    Dim Preview As New UltraProStudioPreview(Small)
                    Dim Options As New UltraAppearanceOptions With {.CardOpacity = Alpha, .HighContrast = Contrast, .CardRadius = 19}
                    Preview.UpdatePreview(Options)
                    Dim Surface = Field(Of Border)(Preview, "Surface")
                    Dim Shadow = Field(Of MyDropShadow)(Preview, "PreviewShadow")
                    Check(Surface.Effect Is Nothing AndAlso Preview.Effect Is Nothing AndAlso Shadow.Effect Is Nothing, "Studio preview retained an Effect")
                    Check(Shadow.Child Is Nothing AndAlso Not Shadow.IsHitTestVisible, "Studio shadow contains content or receives input")
                    Check(Math.Abs(DirectCast(Surface.Background, SolidColorBrush).Opacity - If(Contrast, Math.Max(0.96, Alpha), Alpha)) < 0.00001, "Studio alpha semantics changed")
                    Check(Shadow.CornerRadius = Surface.CornerRadius, "Studio shadow corner does not match surface")
                    If Contrast OrElse SystemParameters.HighContrast Then Check(Shadow.Opacity = 0, "High contrast retained studio shadow")
                    CheckTextAncestors(Preview)
                Next
            Next
        Next
    End Sub
    <STAThread>
    Public Function Main(Args As String()) As Integer
        Try
            Isolate()
            Dim App As New System.Windows.Application With {.ShutdownMode = ShutdownMode.OnExplicitShutdown}
            Check(App.GetType() Is GetType(System.Windows.Application) AndAlso App.StartupUri Is Nothing, "Fixture must not create PCL.Application or set StartupUri")
            App.Resources = LoadResources(Args(1))
            UltraMotion.ReducedMotion = True
            Dim Output = Args(0)
            CheckPalette(App, Output) : CheckPreview()
            UltraAppearance.Preview(New UltraAppearanceOptions With {.CardOpacity = 1})
            Dim Palette As New UltraProCommandPalette
            Dim Target = Host(Palette, 760, 650)
            Palette.ShowPalette() : Drain()
            Dim Heading = Visuals(Of TextBlock)(Palette).First(Function(Item) Item.Text = "快捷命令")
            Field(Of Border)(Palette, "Card").Background = Brushes.White : Heading.Foreground = Brushes.Black
            TextOptions.SetTextRenderingMode(Heading, TextRenderingMode.Auto)
            Capture(Target, Output, "surface-polish-command-glyph-native", Heading)
            Palette.HidePalette() : Target.Close()
            Dim Preview As New UltraProStudioPreview
            Preview.UpdatePreview(New UltraAppearanceOptions With {.CardOpacity = 1})
            Dim Studio = Host(Preview, 700, 280)
            Dim StudioHeading = Field(Of TextBlock)(Preview, "Heading")
            Field(Of Border)(Preview, "Surface").Background = Brushes.White : StudioHeading.Foreground = Brushes.Black
            TextOptions.SetTextRenderingMode(StudioHeading, TextRenderingMode.Auto)
            Capture(Studio, Output, "surface-polish-studio-glyph-native", StudioHeading)
            Studio.Close()
            Check(App.Windows.Cast(Of Window)().All(Function(Item) Not TypeOf Item Is FormMain), "Fixture created FormMain")
            App.Shutdown()
            Console.WriteLine("PASS Pro surface polish: " & Count & " assertions; plain Application; native captures; wheel, arrow and routed-thumb scroll; no text Effect ancestry.")
            Return 0
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString()) : Return 1
        End Try
    End Function
End Module
