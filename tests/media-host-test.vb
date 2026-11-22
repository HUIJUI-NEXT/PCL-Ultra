Imports System
Imports System.IO
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Threading
Imports System.Windows.Media
Imports MeloongCore
Imports PCL

Module MediaHostTest
    Private Failure As Exception
    Private Checks As Integer
    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New Exception(Message)
        Checks += 1
    End Sub
    Private Sub ColorBoundaryChecks(App As System.Windows.Application)
        Dim Gradient As New LinearGradientBrush(Colors.Red, Colors.Blue, 90) With {.Opacity = 0.5, .ColorInterpolationMode = ColorInterpolationMode.SRgbLinearInterpolation}
        Gradient.Freeze()
        Dim Sample As New ModBase.MyColor(DirectCast(Gradient, Object))
        Check(Sample.R = 128 AndAlso Sample.B = 128 AndAlso Sample.G = 0 AndAlso Sample.A = 128, "Boxed gradient midpoint/opacity conversion failed")
        Dim Typed As New ModBase.MyColor(DirectCast(Gradient, Brush))
        Check(Typed = Sample, "Brush and object color conversions disagreed")
        Check(Gradient.IsFrozen AndAlso Gradient.GradientStops(0).Color = Colors.Red AndAlso Gradient.Opacity = 0.5, "Color conversion mutated the shared gradient")
        Dim Solid As New SolidColorBrush(Colors.Cyan) With {.Opacity = 0.25}
        Check(New ModBase.MyColor(Solid).A = 64, "Solid brush opacity was lost")
        Dim Radial As New RadialGradientBrush(Colors.Red, Colors.Blue)
        Check(New ModBase.MyColor(DirectCast(Radial, Object)).A = 255, "Radial gradient conversion failed")
        Check(New ModBase.MyColor(DirectCast(New ImageBrush(), Object)).A = 0, "Non-color brush did not use transparent fallback")
        Check(New ModBase.MyColor(DirectCast(Color.FromArgb(77, 1, 2, 3), Object)).A = 77, "Boxed WPF color conversion failed")
        Check(New ModBase.MyColor(DirectCast(System.Drawing.Color.FromArgb(66, 1, 2, 3), Object)).A = 66, "Boxed drawing color conversion failed")
        Dim Rejected As Boolean
        Try
            Dim Unsupported As New ModBase.MyColor(New Object())
        Catch ex As ArgumentException
            Rejected = True
        End Try
        Check(Rejected, "Unsupported color object was not rejected explicitly")
        App.Resources("MediaTestSolid") = Solid
        Dim Subject As New System.Windows.Controls.Border With {.Background = Gradient}
        Dim Animation = ModAnimation.AaColor(Subject, System.Windows.Controls.Border.BackgroundProperty, "MediaTestSolid", 100)
        Animation.TimeFinished = 100
        GetType(ModAnimation).GetMethod("AniRun", BindingFlags.Static Or BindingFlags.NonPublic).Invoke(Nothing, {Animation})
        Dim Animated = TryCast(Subject.Background, SolidColorBrush)
        Check(Animated IsNot Nothing AndAlso Animated.Color.A = 64 AndAlso Animated.Color.G = 255 AndAlso Animated.Color.B = 255, "Gradient-to-solid animation did not reach the effective target color")
        App.Resources("MediaTestGradient") = Gradient
        Animation = ModAnimation.AaColor(Subject, System.Windows.Controls.Border.BackgroundProperty, "MediaTestGradient", 100)
        Animation.TimeFinished = 100
        GetType(ModAnimation).GetMethod("AniRun", BindingFlags.Static Or BindingFlags.NonPublic).Invoke(Nothing, {Animation})
        Check(DirectCast(Subject.Background, SolidColorBrush).Color.A = 128, "Gradient target could not be interpolated safely")
        Check(CStr(DirectCast(Animation.Obj, Object())(2)) = "MediaTestGradient", "Gradient animation lost its final dynamic resource reference")
        Console.WriteLine("PASS shared color/gradient boundary: " & Checks & " checks")
    End Sub
    <STAThread>
    Sub Main(Args As String())
        Try
            Check(Threading.Thread.CurrentThread.GetApartmentState() = Threading.ApartmentState.STA, "Native media fixture requires STA")
            MeloongCore.Main.Init("PCL-Media-Host-Isolated")
            ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "core-config.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            Settings.Entries("SystemSystemCache").Set(Path.Combine(Paths.Base, "isolated-cache"), Nothing)
            Dim App As New System.Windows.Application With {.ShutdownMode = ShutdownMode.OnExplicitShutdown}
            AddHandler App.DispatcherUnhandledException, Sub(sender, e)
                                                            If Failure Is Nothing Then Failure = e.Exception
                                                            Console.Error.WriteLine(e.Exception.ToString())
                                                            e.Handled = True
                                                        End Sub
            Check(Path.GetFullPath(Paths.BaseThenName).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), StringComparison.OrdinalIgnoreCase), "Media configuration escaped isolated copy")
            ColorBoundaryChecks(App)
            Dim Folder = Path.Combine(Paths.BaseThenName, "media-fixture")
            Directory.CreateDirectory(Folder)
            Dim Hex = "47494638396101000100800000000000FFFFFF21F904000A0000002C000000000100010000020244010021F90400190000002C00000000010001000002024C01003B"
            Dim Bytes(Hex.Length \ 2 - 1) As Byte
            For i = 0 To Bytes.Length - 1
                Bytes(i) = Convert.ToByte(Hex.Substring(i * 2, 2), 16)
            Next
            Dim GifPath = Path.Combine(Folder, "test.gif")
            File.WriteAllBytes(GifPath, Bytes)
            Dim Host As New UltraWallpaperHost
            Dim Window As New Window With {.Width = 320, .Height = 200, .Left = -10000, .Top = -10000, .ShowInTaskbar = False, .Content = Host}
            Dim Options As New UltraAppearanceOptions With {.WallpaperPath = GifPath, .PauseWhenInactive = False, .PauseDuringGame = False}
            UltraMotion.ReducedMotion = False
            UltraAppearance.Preview(Options)
            Window.Show()
            Pump(500)
            If GetField(Host, "Gif") Is Nothing Then Throw New Exception("Initial GIF failed: " & UltraWallpaperStatus.Message)
            Console.WriteLine("PASS initial GIF")
            Dim Bad = Path.Combine(Folder, "bad.mp4")
            File.WriteAllText(Bad, "invalid")
            Options.WallpaperPath = Bad
            UltraAppearance.Preview(Options)
            Pump(200)
            Console.WriteLine("Fallback: " & UltraWallpaperStatus.Message)
            If Host.Visibility <> Visibility.Collapsed Then Throw New Exception("Invalid header did not fall back")
            Options.WallpaperPath = GifPath
            UltraAppearance.Preview(Options)
            Pump(500)
            If GetField(Host, "Gif") Is Nothing Then Throw New Exception("GIF recovery failed: " & UltraWallpaperStatus.Message)
            Console.WriteLine("PASS GIF recovery after invalid MP4")
            'Reach actual native decoder failure with a container signature but no media tracks.
            File.WriteAllBytes(Bad, New Byte() {0, 0, 0, 24, 102, 116, 121, 112, 105, 115, 111, 109, 0, 0, 0, 0, 105, 115, 111, 109, 109, 112, 52, 50})
            Options.WallpaperPath = Bad
            UltraAppearance.Preview(Options)
            Pump(3000)
            If CBool(GetField(Host, "PlayingVideo")) Then Throw New Exception("Decoder failure unresolved")
            Options.WallpaperPath = GifPath
            UltraAppearance.Preview(Options)
            Pump(500)
            If GetField(Host, "Gif") Is Nothing Then Throw New Exception("GIF recovery after native failure failed")
            Options.WallpaperPath = ""
            UltraAppearance.Preview(Options)
            Pump(200)
            Dim Process As Diagnostics.Process = Diagnostics.Process.GetCurrentProcess()
            Dim BaselineManaged As Long = GC.GetTotalMemory(True)
            Process.Refresh()
            Dim BaselineHandles As Integer = Process.HandleCount
            For Cycle As Integer = 1 To 20
                Options.WallpaperPath = GifPath
                UltraAppearance.Preview(Options)
                Pump(75)
                Options.WallpaperPath = ""
                UltraAppearance.Preview(Options)
                Pump(25)
                Dim PlaybackTimer = DirectCast(GetField(Host, "GifTimer"), DispatcherTimer)
                If PlaybackTimer.IsEnabled OrElse GetField(Host, "Gif") IsNot Nothing OrElse GetField(Host, "DecodeCancellation") IsNot Nothing Then Throw New Exception("Media retained after clear cycle " & Cycle)
            Next
            Pump(200)
            Dim FinalManaged As Long = GC.GetTotalMemory(True)
            Process.Refresh()
            Console.WriteLine("MEASUREMENT small GIF x20: managed baseline=" & BaselineManaged & " final=" & FinalManaged & " delta=" & (FinalManaged - BaselineManaged) & " bytes; handles baseline=" & BaselineHandles & " final=" & Process.HandleCount)
            If FinalManaged - BaselineManaged > 16L * 1024 * 1024 Then Throw New Exception("Small GIF stress retained more than 16 MiB managed memory")
            App.Resources("ColorBrushSemiTransparent") = New System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(1, 255, 255, 255))
            App.Resources("ColorBrushHalfWhite") = New System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(128, 255, 255, 255))
            ModUltraTheme.ApplyTheme("default")
            Dim Editor As New UltraAppearanceEditor
            Dim Layout As New System.Windows.Controls.StackPanel
            Dim Sidebar As New System.Windows.Shapes.Rectangle With {.Width = 80, .Height = 20}
            Sidebar.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "ColorBrushBackgroundTransparentSidebar")
            Dim Auxiliary As New System.Windows.Controls.Border With {.Width = 80, .Height = 20}
            Auxiliary.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "UltraAuxiliarySurface")
            Layout.Children.Add(Sidebar)
            Layout.Children.Add(Auxiliary)
            Layout.Children.Add(Editor)
            Window.Content = Layout
            Pump(100)
            DirectCast(GetField(Editor, "CardAlpha"), System.Windows.Controls.Slider).Value = 33
            DirectCast(GetField(Editor, "ShadeAlpha"), System.Windows.Controls.Slider).Value = 47
            Pump(600)
            If CBool(GetField(Editor, "Dirty")) Then Throw New Exception("Debounced appearance save did not finish")
            If Sidebar.Fill.Opacity <> 0.33 OrElse Auxiliary.Background.Opacity <> 0.33 Then Throw New Exception("Mounted sidebar/material surface did not follow editor")
            UltraAppearance.RevertPreview()
            If UltraAppearance.Current.CardOpacity <> 0.33 OrElse UltraAppearance.Current.WallpaperShade <> 0.47 Then Throw New Exception("Auto-save did not persist adjusted values")
            DirectCast(GetField(Editor, "CardAlpha"), System.Windows.Controls.Slider).Value = 29
            Window.Content = Nothing
            Pump(50)
            UltraAppearance.RevertPreview()
            If UltraAppearance.Current.CardOpacity <> 0.29 Then Throw New Exception("Immediate page navigation discarded appearance values")
            Console.WriteLine("PASS editor debounce auto-save and immediate page-leave flush")
            Window.Close()
            UltraAppearance.RevertPreview()
            If Failure IsNot Nothing Then Throw New Exception("Unhandled WPF exception", Failure)
            Console.WriteLine("PASS native failure fallback and GIF recovery without production startup")
            App.Shutdown()
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
    Private Function GetField(Host As Object, Name As String) As Object
        Return Host.GetType().GetField(Name, BindingFlags.Instance Or BindingFlags.NonPublic).GetValue(Host)
    End Function
    Private Sub Pump(Milliseconds As Integer)
        Dim Frame As New DispatcherFrame
        Dim Timer As New DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(Milliseconds)}
        AddHandler Timer.Tick, Sub(sender, e)
                                   Timer.Stop()
                                   Frame.Continue = False
                               End Sub
        Timer.Start()
        Dispatcher.PushFrame(Frame)
        If Failure IsNot Nothing Then Throw Failure
    End Sub
End Module
