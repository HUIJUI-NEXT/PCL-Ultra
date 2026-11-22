Imports System
Imports System.Drawing.Imaging
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Xml
Imports System.Windows
Imports System.Windows.Automation.Peers
Imports System.Windows.Automation.Provider
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Interop
Imports System.Windows.Media
Imports System.Windows.Markup
Imports System.Windows.Shell
Imports System.Windows.Threading

Module ProNativeWindowTest
    Private Count As Integer
    Private Clicks As Integer
    Private Const WsExLayered As Long = &H80000L

    <StructLayout(LayoutKind.Sequential)>
    Private Structure NativeRect
        Public Left As Integer
        Public Top As Integer
        Public Right As Integer
        Public Bottom As Integer
    End Structure

    <DllImport("user32.dll", EntryPoint:="GetWindowLongPtrW")>
    Private Function GetWindowLongPtr64(Hwnd As IntPtr, Index As Integer) As IntPtr
    End Function
    <DllImport("user32.dll", EntryPoint:="GetWindowLongW")>
    Private Function GetWindowLong32(Hwnd As IntPtr, Index As Integer) As Integer
    End Function
    <DllImport("user32.dll")>
    Private Function GetWindowRect(Hwnd As IntPtr, ByRef Rect As NativeRect) As Boolean
    End Function
    <DllImport("user32.dll")>
    Private Function GetClientRect(Hwnd As IntPtr, ByRef Rect As NativeRect) As Boolean
    End Function
    <DllImport("user32.dll")>
    Private Function SendMessage(Hwnd As IntPtr, Message As Integer, Wparam As IntPtr, Lparam As IntPtr) As IntPtr
    End Function
    <DllImport("user32.dll")>
    Private Function GetDpiForWindow(Hwnd As IntPtr) As UInteger
    End Function
    <DllImport("user32.dll")>
    Private Function GetThreadDpiAwarenessContext() As IntPtr
    End Function
    <DllImport("user32.dll")>
    Private Function AreDpiAwarenessContextsEqual(First As IntPtr, Second As IntPtr) As Boolean
    End Function
    <DllImport("user32.dll")>
    Private Function PrintWindow(Hwnd As IntPtr, Hdc As IntPtr, Flags As UInteger) As Boolean
    End Function
    <DllImport("gdi32.dll")>
    Private Function CreateRectRgn(Left As Integer, Top As Integer, Right As Integer, Bottom As Integer) As IntPtr
    End Function
    <DllImport("user32.dll")>
    Private Function GetWindowRgn(Hwnd As IntPtr, Region As IntPtr) As Integer
    End Function
    <DllImport("gdi32.dll")>
    Private Function DeleteObject(Value As IntPtr) As Boolean
    End Function

    Private Sub Check(Condition As Boolean, Message As String)
        If Not Condition Then Throw New Exception(Message)
        Count += 1
    End Sub

    Private Sub Drain(Optional Milliseconds As Integer = 100)
        Dim Frame As New DispatcherFrame
        Dim Timer As New DispatcherTimer(DispatcherPriority.Background) With {.Interval = TimeSpan.FromMilliseconds(Milliseconds)}
        AddHandler Timer.Tick, Sub()
                                   Timer.Stop()
                                   Frame.Continue = False
                               End Sub
        Timer.Start()
        Dispatcher.PushFrame(Frame)
    End Sub

    Private Function ExtendedStyle(Hwnd As IntPtr) As Long
        Return If(IntPtr.Size = 8, GetWindowLongPtr64(Hwnd, -20).ToInt64(), CLng(GetWindowLong32(Hwnd, -20)))
    End Function

    Private Sub CheckOpaque(Target As Window)
        Check(Not Target.AllowsTransparency, "AllowsTransparency returned to True")
        Check(Math.Abs(Target.Opacity - 1) < 0.00001, "Window opacity is not 1")
        Check((ExtendedStyle(New WindowInteropHelper(Target).Handle) And WsExLayered) = 0, "HWND still has WS_EX_LAYERED")
    End Sub

    Private Sub CheckButtonHit(Target As Window, Button As Button)
        Dim Center As New Point(Button.ActualWidth / 2, Button.ActualHeight / 2)
        Dim Hit As DependencyObject = TryCast(Target.InputHitTest(Button.TranslatePoint(Center, Target)), DependencyObject)
        While Hit IsNot Nothing AndAlso Not Object.ReferenceEquals(Hit, Button)
            Hit = VisualTreeHelper.GetParent(Hit)
        End While
        Check(Object.ReferenceEquals(Hit, Button), "WPF button center is not hit-testable")
        Dim Screen = Button.PointToScreen(Center)
        Dim Packed As Long = (CLng(CInt(Screen.X)) And &HFFFFL) Or ((CLng(CInt(Screen.Y)) And &HFFFFL) << 16)
        Dim NativeHit = SendMessage(New WindowInteropHelper(Target).Handle, &H84, IntPtr.Zero, New IntPtr(Packed)).ToInt32()
        Check(NativeHit = 1, "Button center was claimed by non-client chrome (HTCLIENT expected)")
        Dim Peer As New ButtonAutomationPeer(Button)
        Dim Invoke = TryCast(Peer.GetPattern(PatternInterface.Invoke), IInvokeProvider)
        Check(Invoke IsNot Nothing, "Button invoke automation unavailable")
        Dim Before = Clicks
        Invoke.Invoke()
        Drain(50)
        Check(Clicks = Before + 1, "Button invocation did not reach Click handler")
    End Sub

    'PrintWindow is a native-window capture. It can be unavailable or flatten text on some
    'systems, so colored fringes are diagnostic evidence, never a pass/fail ClearType claim.
    Private Sub Capture(Target As Window, DirectoryPath As String, Name As String, Optional Glyph As TextBlock = Nothing)
        If String.IsNullOrWhiteSpace(DirectoryPath) Then Return
        Directory.CreateDirectory(DirectoryPath)
        Dim Bounds As NativeRect
        Dim Hwnd = New WindowInteropHelper(Target).Handle
        If Not GetWindowRect(Hwnd, Bounds) Then Return
        Using Bitmap As New Global.System.Drawing.Bitmap(Bounds.Right - Bounds.Left, Bounds.Bottom - Bounds.Top)
            Using Graphics = Global.System.Drawing.Graphics.FromImage(Bitmap)
                Dim Hdc = Graphics.GetHdc()
                Dim Captured As Boolean
                Try
                    Captured = PrintWindow(Hwnd, Hdc, 2UI)
                Finally
                    Graphics.ReleaseHdc(Hdc)
                End Try
                If Not Captured Then
                    Console.WriteLine("SKIP native capture: " & Name & " (PrintWindow unavailable)")
                    Return
                End If
            End Using
            Bitmap.Save(Path.Combine(DirectoryPath, Name & ".png"), ImageFormat.Png)
            Console.WriteLine("Native capture: " & Path.Combine(DirectoryPath, Name & ".png") & " (capture success does not prove subpixel AA)")
            If Glyph Is Nothing Then Return
            Dim Dpi = VisualTreeHelper.GetDpi(Target)
            Dim Origin = Glyph.PointToScreen(New Point(0, 0))
            Dim Colored As Integer
            For Y = Math.Max(0, CInt(Origin.Y) - Bounds.Top) To Math.Min(Bitmap.Height - 1, CInt(Math.Ceiling(Origin.Y - Bounds.Top + Glyph.ActualHeight * Dpi.DpiScaleY)))
                For X = Math.Max(0, CInt(Origin.X) - Bounds.Left) To Math.Min(Bitmap.Width - 1, CInt(Math.Ceiling(Origin.X - Bounds.Left + Glyph.ActualWidth * Dpi.DpiScaleX)))
                    Dim Pixel = Bitmap.GetPixel(X, Y)
                    If Math.Max(CInt(Pixel.R), Math.Max(CInt(Pixel.G), CInt(Pixel.B))) - Math.Min(CInt(Pixel.R), Math.Min(CInt(Pixel.G), CInt(Pixel.B))) >= 8 Then Colored += 1
                Next
            Next
            Console.WriteLine("Monochrome glyph capture: " & Name & "; colored-edge pixels=" & Colored & "; text mode=" & TextOptions.GetTextRenderingMode(Glyph).ToString())
        End Using
    End Sub

    Private Function HitBelongsTo(Root As UIElement, Position As Point, Expected As DependencyObject) As Boolean
        Dim Hit = TryCast(Root.InputHitTest(Position), DependencyObject)
        While Hit IsNot Nothing
            If Object.ReferenceEquals(Hit, Expected) Then Return True
            Hit = VisualTreeHelper.GetParent(Hit)
        End While
        Return False
    End Function

    Private Sub CheckSourceResize(XamlPath As String, CodePath As String, ScreenshotDirectory As String)
        Check(File.Exists(XamlPath) AndAlso File.Exists(CodePath), "Source resize fixture inputs missing")
        Dim Source As New XmlDocument
        Source.Load(XamlPath)
        Dim Nodes = Source.SelectNodes("//*[local-name()='Grid' and @*[local-name()='Name']='PanBack']/*[local-name()='Rectangle']")
        Check(Nodes.Count = 8, "Expected exactly eight source resize handles")
        Dim Expected = {"ResizerT", "ResizerB", "ResizerL", "ResizerR", "ResizerLT", "ResizerLB", "ResizerRT", "ResizerRB"}
        Dim Pieces As New StringBuilder("<Grid xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">")
        For Each Node As XmlElement In Nodes
            Check(Node.GetAttribute("Fill") = "Transparent", "Source resize handle must not paint an outer shadow")
            Check(Integer.Parse(Node.GetAttribute("Panel.ZIndex")) > 0, "Source resize handle is covered by BorderForm")
            Pieces.Append(Node.OuterXml)
        Next
        Pieces.Append("</Grid>")
        Dim Root = DirectCast(XamlReader.Parse(Pieces.ToString()), Grid)
        Dim Code = File.ReadAllText(CodePath)
        Dim GutterXMatch = Regex.Match(Code, "PanMain\.Width\s*=\s*Math\.Max\(0,\s*PanForm\.Width\s*-\s*RailWidth\s*-\s*(\d+(?:\.\d+)?)\)")
        Dim GutterYMatch = Regex.Match(Code, "PanMain\.Height\s*=\s*Math\.Max\(0,\s*PanForm\.Height\s*-\s*PanTitle\.ActualHeight\s*-\s*(\d+(?:\.\d+)?)\)")
        Check(GutterXMatch.Success AndAlso GutterYMatch.Success, "Content resize gutter expressions changed; update the source fixture")
        Dim GutterX = Double.Parse(GutterXMatch.Groups(1).Value, Globalization.CultureInfo.InvariantCulture)
        Dim GutterY = Double.Parse(GutterYMatch.Groups(1).Value, Globalization.CultureInfo.InvariantCulture)
        Check(GutterX >= 8 AndAlso GutterY >= 8, "Content does not reserve the straight resize handles")
        Dim Cover As New Border With {.Background = Brushes.White}
        Dim Canvas As New Canvas
        Cover.Child = Canvas
        Root.Children.Add(Cover)
        Dim Caption As New TextBlock With {.Text = "Source resize handles and content scrollbar gutter", .FontSize = 18, .Margin = New Thickness(24, 20, 0, 0)}
        Canvas.Children.Add(Caption)
        Dim Content As New Grid With {.Background = New SolidColorBrush(Color.FromRgb(238, 243, 248))}
        Canvas.Children.Add(Content)
        Dim Vertical As New Primitives.ScrollBar With {.Orientation = Orientation.Vertical, .Width = 16, .HorizontalAlignment = HorizontalAlignment.Right, .Minimum = 0, .Maximum = 100, .ViewportSize = 20, .Value = 40}
        Dim Horizontal As New Primitives.ScrollBar With {.Orientation = Orientation.Horizontal, .Height = 16, .VerticalAlignment = VerticalAlignment.Bottom, .Minimum = 0, .Maximum = 100, .ViewportSize = 20, .Value = 40, .Visibility = Visibility.Collapsed}
        Content.Children.Add(Vertical) : Content.Children.Add(Horizontal)
        Dim Host As New Window With {.Title = "Isolated source resize contract", .Width = 1180, .Height = 760, .Background = Brushes.White, .Content = Root, .WindowStyle = WindowStyle.None, .ResizeMode = ResizeMode.CanMinimize, .ShowInTaskbar = False, .ShowActivated = False}
        UltraProWindowChrome.Configure(Host)
        Host.Show()
        Try
            For Each Size In {New Size(1180, 760), New Size(860, 600)}
                Host.Width = Size.Width : Host.Height = Size.Height
                Dim RailWidth = If(Size.Width >= 1160, 174.0, 82.0)
                Canvas.SetLeft(Content, RailWidth) : Canvas.SetTop(Content, 64)
                Content.Width = Size.Width - RailWidth - GutterX
                Content.Height = Size.Height - 64 - GutterY
                Drain(60)
                Host.UpdateLayout()
                Dim Positions = {New Point(Size.Width / 2, 3), New Point(Size.Width / 2, Size.Height - 3), New Point(3, Size.Height / 2), New Point(Size.Width - 3, Size.Height / 2), New Point(9, 9), New Point(9, Size.Height - 9), New Point(Size.Width - 9, 9), New Point(Size.Width - 9, Size.Height - 9)}
                For Index = 0 To Expected.Length - 1
                    Dim Handle = DirectCast(Root.FindName(Expected(Index)), Shapes.Rectangle)
                    Check(Handle IsNot Nothing AndAlso HitBelongsTo(Root, Positions(Index), Handle), "Source edge hit failed at " & Expected(Index) & " / " & Size.Width)
                Next
                Console.WriteLine("PASS source resize handles: 8/8 at " & Size.Width & "x" & Size.Height)
                For Each Bar As Primitives.ScrollBar In {Vertical, Horizontal}
                    Vertical.Visibility = If(Bar Is Vertical, Visibility.Visible, Visibility.Collapsed)
                    Horizontal.Visibility = If(Bar Is Horizontal, Visibility.Visible, Visibility.Collapsed)
                    Host.UpdateLayout()
                    Dim Samples As Point()
                    If Bar Is Vertical Then
                        Samples = {New Point(Bar.ActualWidth - 0.5, 0.5), New Point(Bar.ActualWidth - 0.5, Bar.ActualHeight / 2), New Point(Bar.ActualWidth - 0.5, Bar.ActualHeight - 0.5)}
                    Else
                        Samples = {New Point(0.5, Bar.ActualHeight - 0.5), New Point(Bar.ActualWidth / 2, Bar.ActualHeight - 0.5), New Point(Bar.ActualWidth - 0.5, Bar.ActualHeight - 0.5)}
                    End If
                    Dim Hits = 0
                    For Index = 0 To Samples.Length - 1
                        Dim Position = Bar.TranslatePoint(Samples(Index), Root)
                        Dim Correct = HitBelongsTo(Root, Position, Bar)
                        If Correct Then Hits += 1
                        Dim Actual = TryCast(Root.InputHitTest(Position), FrameworkElement)
                        Console.WriteLine("Scrollbar gutter " & Bar.Orientation.ToString() & " sample=" & Index & "; position=" & Position.ToString() & "; hit=" & If(Actual Is Nothing, "none", Actual.GetType().Name & ":" & Actual.Name) & "; correct=" & Correct)
                    Next
                    Check(Hits = Samples.Length, "Resize handle overlaps " & Bar.Orientation.ToString() & " scrollbar near gutter, including endpoint; gutter=" & GutterX & "/" & GutterY)
                Next
                Vertical.Visibility = Visibility.Visible : Horizontal.Visibility = Visibility.Collapsed
                Host.UpdateLayout()
                Capture(Host, ScreenshotDirectory, "native-window-resize-gutter-" & Size.Width)
            Next
            CheckOpaque(Host)
        Finally
            Host.Close()
        End Try
        Console.WriteLine("PASS source resize contract: transparent raised handles; right/bottom gutters=" & GutterX & "/" & GutterY & "; scrollbars retain inner-edge and endpoint hits")
    End Sub

    <STAThread>
    Public Function Main(Args As String()) As Integer
        Try
            Dim ScreenshotDirectory = If(Args.Length > 0, Args(0), "")
            Dim App As New System.Windows.Application With {.ShutdownMode = ShutdownMode.OnExplicitShutdown}
            Dim InitialRenderMode = RenderOptions.ProcessRenderMode
            Dim Target As New Window With {
                .Title = "Isolated native HWND test", .WindowStyle = WindowStyle.None,
                .AllowsTransparency = True, .Opacity = 0.65, .Background = Brushes.White,
                .Width = 680, .Height = 440, .Left = 72, .Top = 72,
                .ResizeMode = ResizeMode.CanMinimize, .ShowInTaskbar = False, .ShowActivated = False
            }
            Dim Panel As New Grid With {.Background = Brushes.White, .Margin = New Thickness(24)}
            Panel.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
            Panel.RowDefinitions.Add(New RowDefinition With {.Height = New GridLength(1, GridUnitType.Star)})
            Panel.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
            Dim Glyph As New TextBlock With {.Text = "PCL Ultra · Aa 0123 中文", .FontFamily = New FontFamily("Segoe UI, Microsoft YaHei UI"), .FontSize = 26, .Foreground = Brushes.Black, .Margin = New Thickness(0, 12, 0, 20)}
            TextOptions.SetTextFormattingMode(Glyph, TextFormattingMode.Display)
            Dim Description As New TextBlock With {.Text = "Opaque HWND / Auto text rendering" & Environment.NewLine & "CaptionHeight = 0; existing client input retained.", .FontSize = 14, .Foreground = Brushes.Black, .TextWrapping = TextWrapping.Wrap}
            Grid.SetRow(Description, 1)
            Dim ActionButton As New Button With {.Content = "Client button / 命中测试", .Width = 210, .Height = 38, .HorizontalAlignment = HorizontalAlignment.Left}
            Grid.SetRow(ActionButton, 2)
            AddHandler ActionButton.Click, Sub() Clicks += 1
            Panel.Children.Add(Glyph) : Panel.Children.Add(Description) : Panel.Children.Add(ActionButton)
            Target.Content = Panel
            Dim SourceObserved As Boolean
            AddHandler Target.SourceInitialized, Sub() SourceObserved = True
            UltraProWindowChrome.Configure(Target)
            Dim Chrome = WindowChrome.GetWindowChrome(Target)
            UltraProWindowChrome.Configure(Target)
            Check(Object.ReferenceEquals(Chrome, WindowChrome.GetWindowChrome(Target)), "Configure was not idempotent")
            Check(Chrome IsNot Nothing, "WindowChrome was not attached")
            Check(Chrome.CaptionHeight = 0, "Unexpected native caption hit region")
            Check(Chrome.ResizeBorderThickness = New Thickness(0), "Unexpected native resize hit region")
            Check(Chrome.GlassFrameThickness = New Thickness(0), "Glass frame was enabled")
            Check(Chrome.CornerRadius = New CornerRadius(0), "A WPF rounded region was requested")
            Check(Not Chrome.UseAeroCaptionButtons, "System caption buttons were enabled")
            Check(Target.ResizeMode = ResizeMode.CanMinimize, "Helper changed caller ResizeMode")
            Check(Target.WindowStyle = WindowStyle.None, "Helper retained default non-client visuals")
            Check(Target.Background Is Brushes.White, "Helper replaced caller background")
            Check(RenderOptions.ProcessRenderMode = InitialRenderMode, "Helper forced process render mode")
            Check(TextOptions.GetTextRenderingMode(Glyph) = TextRenderingMode.Auto, "Helper forced glyph rendering mode")
            Target.Show()
            Drain(200)
            Target.UpdateLayout()
            Check(SourceObserved AndAlso New WindowInteropHelper(Target).Handle <> IntPtr.Zero, "Real HWND was not created")
            CheckOpaque(Target)
            UltraProWindowChrome.Configure(Target)
            Check(Object.ReferenceEquals(Chrome, WindowChrome.GetWindowChrome(Target)), "Loaded Configure replaced chrome")
            Dim Hwnd = New WindowInteropHelper(Target).Handle
            Dim Awareness = AreDpiAwarenessContextsEqual(GetThreadDpiAwarenessContext(), New IntPtr(-4))
            Check(Awareness, "Fixture did not start PerMonitorV2")
            Dim Dpi = GetDpiForWindow(Hwnd)
            Dim VisualDpi = VisualTreeHelper.GetDpi(Target)
            Check(Math.Abs(Dpi - 96 * VisualDpi.DpiScaleX) <= 1, "Native and WPF window DPI disagree")
            Dim Preference As Integer
            Dim CanRead = UltraProWindowChrome.TryGetCornerPreference(Target, Preference)
            If UltraProWindowChrome.SupportsSystemRoundedCorners Then
                Check(CanRead, "Windows 11 DWM corner preference could not be read")
                Check(Preference = 2, "Windows 11 rounded corner preference was not applied")
            Else
                Check(Chrome.CornerRadius = New CornerRadius(0), "Older Windows fallback requested a clipped rounded region")
            End If
            Dim Region = CreateRectRgn(0, 0, 0, 0)
            Try
                Check(GetWindowRgn(Hwnd, Region) <> 3, "A complex rounded window region was installed")
            Finally
                DeleteObject(Region)
            End Try
            CheckButtonHit(Target, ActionButton)
            Capture(Target, ScreenshotDirectory, "native-window-glyph-auto", Glyph)
            TextOptions.SetTextRenderingMode(Glyph, TextRenderingMode.Grayscale)
            Drain(100)
            Capture(Target, ScreenshotDirectory, "native-window-glyph-grayscale", Glyph)
            TextOptions.SetTextRenderingMode(Glyph, TextRenderingMode.Auto)
            Dim Sizes As Integer
            AddHandler Target.SizeChanged, Sub() Sizes += 1
            Target.Width = 880 : Target.Height = 620
            Drain(150)
            Target.UpdateLayout()
            Check(Sizes > 0, "Window did not receive SizeChanged")
            Check(Math.Abs(Target.ActualWidth - 880) < 1 AndAlso Math.Abs(Target.ActualHeight - 620) < 1, "Logical resized dimensions drifted")
            Dim Client As NativeRect
            Check(GetClientRect(Hwnd, Client), "Native client dimensions unavailable")
            Check(Math.Abs(Client.Right - Target.ActualWidth * VisualDpi.DpiScaleX) <= 2, "Native client width does not match DIP size")
            Check(Math.Abs(Client.Bottom - Target.ActualHeight * VisualDpi.DpiScaleY) <= 2, "Native client height does not match DIP size")
            CheckOpaque(Target)
            CheckButtonHit(Target, ActionButton)
            Capture(Target, ScreenshotDirectory, "native-window-resized", Glyph)
            Target.WindowState = WindowState.Minimized
            Drain(50)
            Target.WindowState = WindowState.Normal
            Drain(150)
            CheckOpaque(Target)
            Check(Target.ResizeMode = ResizeMode.CanMinimize, "Restore changed caller ResizeMode")
            If UltraProWindowChrome.SupportsSystemRoundedCorners Then Check(UltraProWindowChrome.TryGetCornerPreference(Target, Preference) AndAlso Preference = 2, "DWM preference was lost after resize/restore")
            Check(TextOptions.GetTextRenderingMode(Glyph) = TextRenderingMode.Auto, "Auto glyph mode was lost")
            Check(RenderOptions.ProcessRenderMode = InitialRenderMode, "Process render mode changed during lifecycle")
            Target.Close()
            Dim Fallback As New Window
            UltraProWindowChrome.Configure(Fallback)
            Check(Fallback.Background IsNot Nothing, "Null window background fallback missing")
            Fallback.Close()
            Dim BeforeSource As New Window
            Preference = -1
            Check(Not UltraProWindowChrome.TryGetCornerPreference(BeforeSource, Preference) AndAlso Preference = 0, "Pre-HWND corner query should be unavailable")
            Dim BeforeSourceInterop As New WindowInteropHelper(BeforeSource)
            BeforeSourceInterop.EnsureHandle()
            Dim LateRejected As Boolean
            Try
                UltraProWindowChrome.Configure(BeforeSource)
            Catch Ex As InvalidOperationException
                LateRejected = True
            End Try
            Check(LateRejected, "Late configure must reject a created HWND")
            BeforeSource.Close()
            If Args.Length > 2 Then CheckSourceResize(Args(1), Args(2), ScreenshotDirectory)
            Console.WriteLine("PASS Pro native window: " & Count & " assertions; HWND opaque; glyph mode Auto; DPI=" & Dpi & "; PMv2=" & Awareness & "; DWM round supported=" & UltraProWindowChrome.SupportsSystemRoundedCorners)
            Console.WriteLine("Scope: source-linked helper with plain System.Windows.Window. No FormMain/PCL Application, account settings or launcher execution. Auto mode eligibility is verified; pixel AA depends on OS/capture.")
            App.Shutdown()
            Return 0
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString())
            Return 1
        End Try
    End Function
End Module
