Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Interop
Imports System.Windows.Media
Imports System.Windows.Threading
Imports Newtonsoft.Json
Imports PCL

'Isolated text rasterization probe. It never constructs PCL.Application or calls PCL startup.
Module ProRenderQualityText
    <StructLayout(LayoutKind.Sequential)>
    Private Structure NativeRect
        Public Left As Integer, Top As Integer, Right As Integer, Bottom As Integer
    End Structure
    <StructLayout(LayoutKind.Sequential, CharSet:=CharSet.Unicode)>
    Private Structure MonitorInfo
        Public Size As Integer
        Public Bounds As NativeRect
        Public Work As NativeRect
        Public Flags As UInteger
        <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=32)> Public Device As String
    End Structure
    Private Delegate Function MonitorCallback(Monitor As IntPtr, Hdc As IntPtr, Bounds As IntPtr, Data As IntPtr) As Boolean
    <DllImport("user32.dll")> Private Function EnumDisplayMonitors(Hdc As IntPtr, Clip As IntPtr, Callback As MonitorCallback, Data As IntPtr) As Boolean
    End Function
    <DllImport("user32.dll", CharSet:=CharSet.Unicode)> Private Function GetMonitorInfo(Monitor As IntPtr, ByRef Info As MonitorInfo) As Boolean
    End Function
    <DllImport("shcore.dll")> Private Function GetDpiForMonitor(Monitor As IntPtr, Kind As Integer, ByRef X As UInteger, ByRef Y As UInteger) As Integer
    End Function
    <DllImport("user32.dll")> Private Function SystemParametersInfo(Action As UInteger, Parameter As UInteger, ByRef Value As Integer, Flags As UInteger) As Boolean
    End Function
    <DllImport("user32.dll")> Private Function GetDpiForWindow(Hwnd As IntPtr) As UInteger
    End Function
    <DllImport("user32.dll")> Private Function GetThreadDpiAwarenessContext() As IntPtr
    End Function
    <DllImport("user32.dll")> Private Function GetWindowRect(Hwnd As IntPtr, ByRef Bounds As NativeRect) As Boolean
    End Function
    <DllImport("user32.dll")> Private Function PrintWindow(Hwnd As IntPtr, Hdc As IntPtr, Flags As UInteger) As Boolean
    End Function
    Private ReadOnly Monitors As New List(Of Object)
    Private ReadOnly Samples As New List(Of TextBlock)
    Private ReadOnly Records As New List(Of Object)
    Private Output As String, Page As String
    Private Host As Window
    Private Dark As Boolean

    Private Function Spi(Code As UInteger) As Object
        Dim Value As Integer
        Dim Success = SystemParametersInfo(Code, 0UI, Value, 0UI)
        Return New With {.success=Success, .value=Value}
    End Function
    Private Function Inventory() As Object
        Monitors.Clear()
        Dim Callback As MonitorCallback = Function(Monitor, Hdc, Bounds, Data)
                                               Dim Info As New MonitorInfo With {.Size=Marshal.SizeOf(GetType(MonitorInfo))}
                                               If Not GetMonitorInfo(Monitor, Info) Then Return True
                                               Dim X As UInteger, Y As UInteger
                                               Dim Hr=GetDpiForMonitor(Monitor, 0, X, Y)
                                               Monitors.Add(New With {.device=Info.Device, .bounds=Info.Bounds, .work=Info.Work, .primary=(Info.Flags And 1UI)<>0, .effectiveDpiX=X, .effectiveDpiY=Y, .dpiResult=Hr})
                                               Return True
                                           End Function
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, Callback, IntPtr.Zero)
        Return New With {.fontSmoothing=Spi(&H4AUI), .fontSmoothingType=Spi(&H200AUI), .fontSmoothingContrast=Spi(&H200CUI), .fontSmoothingOrientation=Spi(&H2012UI), .monitors=Monitors, .threadDpiAwarenessContext=GetThreadDpiAwarenessContext().ToInt64()}
    End Function
    Private Sub Pump(Optional Milliseconds As Integer=150)
        Dim Frame As New DispatcherFrame
        Dim Timer As New DispatcherTimer(DispatcherPriority.Background) With {.Interval=TimeSpan.FromMilliseconds(Milliseconds)}
        AddHandler Timer.Tick, Sub()
                                   Timer.Stop() : Frame.Continue=False
                               End Sub
        Timer.Start() : Dispatcher.PushFrame(Frame)
    End Sub
    <STAThread>
    Sub Main(Args As String())
        Try
            Output=Args(0) : Page=Args(1) : Directory.CreateDirectory(Output)
            Dim EnvironmentInfo=Inventory()
            File.WriteAllText(Path.Combine(Output,"inventory.json"),JsonConvert.SerializeObject(EnvironmentInfo,Formatting.Indented))
            If Page="inventory" Then
                Console.WriteLine(JsonConvert.SerializeObject(EnvironmentInfo,Formatting.Indented)) : Return
            End If
            Dark=Page="main-dark"
            Dim App As New System.Windows.Application With {.ShutdownMode=ShutdownMode.OnExplicitShutdown}
            BuildWindow()
            AddHandler Host.Closed, Sub() App.Shutdown()
            Host.Show() : Host.UpdateLayout() : Pump(400)
            Capture(EnvironmentInfo)
            If Args.Length>2 AndAlso Args(2)="hold" Then
                App.Run()
            Else
                Host.Close()
            End If
        Catch ex As Exception
            Console.Error.WriteLine(ex.ToString()) : Environment.ExitCode=1
        End Try
    End Sub
    Private Sub BuildWindow()
        Dim Root As New Grid With {.Background=If(Dark,New SolidColorBrush(Color.FromRgb(24,29,38)),Brushes.White),.Margin=New Thickness(12)}
        Root.RowDefinitions.Add(New RowDefinition With {.Height=New GridLength(44)})
        Root.RowDefinitions.Add(New RowDefinition()) : Root.RowDefinitions.Add(New RowDefinition())
        For I=0 To 2 : Root.ColumnDefinitions.Add(New ColumnDefinition()) : Next
        Dim Caption As New TextBlock With {.Text="Native text probe | " & Page & " | Sarasa UI SC Regular | 11.5 / 12 / 12.5 / 13 / 14 DIPs",.FontFamily=New FontFamily("Segoe UI"),.FontSize=13,.Foreground=If(Dark,Brushes.White,Brushes.Black)}
        Grid.SetColumnSpan(Caption,3) : Root.Children.Add(Caption)
        For Index=0 To 5
            Dim Format=If(Index Mod 3=0,TextFormattingMode.Display,If(Index Mod 3=1,TextFormattingMode.Ideal,TextFormattingMode.Display))
            Dim Render=If(Index<3,TextRenderingMode.Auto,If(Index=5,TextRenderingMode.ClearType,TextRenderingMode.Grayscale))
            Dim Hint=TextHintingMode.Auto
            If Page="hinting" Then
                Format=If(Index<3,TextFormattingMode.Display,TextFormattingMode.Ideal)
                Render=If(Index<3,TextRenderingMode.Auto,TextRenderingMode.Grayscale)
                Hint=CType(Index Mod 3,TextHintingMode)
            Else
                Select Case Index
                    Case 0 : Format=TextFormattingMode.Display : Render=TextRenderingMode.Auto
                    Case 1 : Format=TextFormattingMode.Display : Render=TextRenderingMode.Grayscale
                    Case 2 : Format=TextFormattingMode.Ideal : Render=TextRenderingMode.Grayscale
                    Case 3 : Format=TextFormattingMode.Ideal : Render=TextRenderingMode.Auto
                    Case 4 : Format=TextFormattingMode.Display : Render=TextRenderingMode.ClearType
                    Case 5 : Format=TextFormattingMode.Display : Render=TextRenderingMode.Aliased
                End Select
            End If
            Dim Body As New StackPanel With {.Margin=New Thickness(10),.Background=Root.Background}
            Body.Children.Add(New TextBlock With {.Text=Format.ToString() & " / " & Render.ToString() & " / " & Hint.ToString(),.FontFamily=New FontFamily("Segoe UI"),.FontSize=12,.Foreground=If(Dark,Brushes.White,Brushes.Black),.Margin=New Thickness(0,0,0,12)})
            For Each Size As Double In New Double(){11.5,12,12.5,13,14}
                Dim Row As New StackPanel With {.Margin=New Thickness(0,0,0,10)}
                For Each SampleText As String In New String(){Size.ToString("0.#",Globalization.CultureInfo.InvariantCulture) & "  启动实例 游戏库 下载资源 文字抗锯齿", "PCL Ultra 1.21.4 Aa ag 0123456789 /\\()"}
                    Dim Label As New TextBlock With {.Text=SampleText,.FontFamily=UltraTypography.GetBodyFont("sarasa-ui"),.FontSize=Size,.FontWeight=FontWeights.Normal,.Foreground=If(Dark,Brushes.White,Brushes.Black),.Background=Root.Background,.UseLayoutRounding=True,.SnapsToDevicePixels=True,.Tag=New With {.format=Format.ToString(),.render=Render.ToString(),.hint=Hint.ToString(),.fontSizeDips=Size,.text=SampleText}}
                    TextOptions.SetTextFormattingMode(Label,Format) : TextOptions.SetTextRenderingMode(Label,Render) : TextOptions.SetTextHintingMode(Label,Hint)
                    Row.Children.Add(Label) : Samples.Add(Label)
                Next
                Body.Children.Add(Row)
            Next
            Grid.SetRow(Body,1+Index\3) : Grid.SetColumn(Body,Index Mod 3) : Root.Children.Add(Body)
        Next
        Host=New Window With {.Title="PCL Text Render Quality - " & Page,.Width=1160,.Height=680,.Left=20,.Top=20,.Content=Root,.Background=Root.Background,.WindowStyle=WindowStyle.None,.ResizeMode=ResizeMode.NoResize,.AllowsTransparency=False,.Opacity=1,.ShowInTaskbar=True,.ShowActivated=False,.UseLayoutRounding=True,.SnapsToDevicePixels=True}
    End Sub
    Private Sub Capture(EnvironmentInfo As Object)
        Dim Hwnd=New WindowInteropHelper(Host).Handle
        Dim Bounds As NativeRect
        If Not GetWindowRect(Hwnd,Bounds) Then Throw New InvalidOperationException("No native bounds")
        Dim Width=Bounds.Right-Bounds.Left, Height=Bounds.Bottom-Bounds.Top
        Dim VisualDpi=VisualTreeHelper.GetDpi(Host)
        Using Bitmap As New System.Drawing.Bitmap(Width,Height)
            Using Graphics=System.Drawing.Graphics.FromImage(Bitmap)
                Dim Hdc=Graphics.GetHdc()
                Try
                    If Not PrintWindow(Hwnd,Hdc,2UI) Then Throw New InvalidOperationException("Native PrintWindow failed")
                Finally
                    Graphics.ReleaseHdc(Hdc)
                End Try
            End Using
            Bitmap.Save(Path.Combine(Output,Page & "-native-printwindow.png"),System.Drawing.Imaging.ImageFormat.Png)
            For Each Label In Samples
                Dim Origin=Label.PointToScreen(New Point())
                Dim Left=Math.Max(0,CInt(Math.Floor(Origin.X-Bounds.Left))), Top=Math.Max(0,CInt(Math.Floor(Origin.Y-Bounds.Top)))
                Dim Right=Math.Min(Width-1,CInt(Math.Ceiling(Origin.X-Bounds.Left+Label.ActualWidth*VisualDpi.DpiScaleX)))
                Dim Bottom=Math.Min(Height-1,CInt(Math.Ceiling(Origin.Y-Bounds.Top+Label.ActualHeight*VisualDpi.DpiScaleY)))
                Dim Intermediate As Integer=0, Colored As Integer=0, Ink As Integer=0
                Dim Back=If(Dark,New Double(){24,29,38},New Double(){255,255,255})
                Dim Fore=If(Dark,255.0,0.0)
                For Y=Top To Bottom
                    For X=Left To Right
                        Dim Pixel=Bitmap.GetPixel(X,Y)
                        Dim R=(Pixel.R-Back(0))/(Fore-Back(0)), G=(Pixel.G-Back(1))/(Fore-Back(1)), B=(Pixel.B-Back(2))/(Fore-Back(2))
                        Dim Maximum=Math.Max(R,Math.Max(G,B)), Minimum=Math.Min(R,Math.Min(G,B))
                        If Maximum>0.02 Then Ink+=1
                        If Maximum-Minimum>0.04 Then Colored+=1
                        If Maximum>0.03 AndAlso Minimum<0.97 AndAlso Maximum-Minimum<=0.04 Then Intermediate+=1
                    Next
                Next
                Records.Add(New With {.sample=Label.Tag,.nativeRect=New With {.left=Left,.top=Top,.right=Right,.bottom=Bottom},.intermediateGrayPixels=Intermediate,.coloredEdgePixels=Colored,.inkPixels=Ink,.drawing=GlyphRecords(VisualTreeHelper.GetDrawing(Label))})
            Next
        End Using
        Dim Metadata=New With {.page=Page,.environment=EnvironmentInfo,.hwnd=Hwnd.ToInt64(),.getDpiForWindow=GetDpiForWindow(Hwnd),.visualDpiX=VisualDpi.PixelsPerInchX,.visualDpiY=VisualDpi.PixelsPerInchY,.nativeBounds=Bounds,.pixelWidth=Width,.pixelHeight=Height,.nativeCapture="PrintWindow, original pixels; no resampling",.samples=Records}
        File.WriteAllText(Path.Combine(Output,Page & ".json"),JsonConvert.SerializeObject(Metadata,Formatting.Indented))
        Console.WriteLine("READY " & Path.Combine(Output,Page & ".json"))
    End Sub
    Private Function GlyphRecords(Drawing As Drawing) As List(Of Object)
        Dim Result As New List(Of Object)
        Dim Glyph=TryCast(Drawing,GlyphRunDrawing)
        If Glyph IsNot Nothing Then Result.Add(New With {.fontUri=Glyph.GlyphRun.GlyphTypeface.FontUri.ToString(),.emSize=Glyph.GlyphRun.FontRenderingEmSize,.glyphCount=Glyph.GlyphRun.GlyphIndices.Count})
        Dim Group=TryCast(Drawing,DrawingGroup)
        If Group IsNot Nothing Then
            For Each Child In Group.Children : Result.AddRange(GlyphRecords(Child)) : Next
        End If
        Return Result
    End Function
End Module
