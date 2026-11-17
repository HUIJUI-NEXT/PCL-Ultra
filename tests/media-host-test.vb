Imports System
Imports System.IO
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Threading
Imports PCL

Module MediaHostTest
    Private Failure As Exception
    <STAThread>
    Sub Main(Args As String())
        Try
            Dim App As New System.Windows.Application With {.ShutdownMode = ShutdownMode.OnExplicitShutdown}
            AddHandler App.DispatcherUnhandledException, Sub(sender, e)
                                                            Failure = e.Exception
                                                            Console.Error.WriteLine(e.Exception.ToString())
                                                            e.Handled = True
                                                        End Sub
            Dim Folder = Path.Combine(Path.GetTempPath(), "ultra-native-media-" & Guid.NewGuid().ToString("N"))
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
