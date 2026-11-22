Imports System
Imports System.Runtime.InteropServices
Imports System.Windows
Imports System.Windows.Interop
Imports System.Windows.Media
Imports System.Windows.Shell

''' <summary>不透明 HWND 的非客户区配置；保留调用方现有的拖动和尺寸调整行为。</summary>
Public NotInheritable Class UltraProWindowChrome
    Private Sub New()
    End Sub

    Private Const DwmwaWindowCornerPreference As Integer = 33
    Private Const DwmwcpRound As Integer = 2
    Private Shared ReadOnly ConfiguredProperty As DependencyProperty = DependencyProperty.RegisterAttached(
        "Configured", GetType(Boolean), GetType(UltraProWindowChrome), New PropertyMetadata(False))

    <DllImport("dwmapi.dll", PreserveSig:=True)>
    Private Shared Function DwmSetWindowAttribute(Hwnd As IntPtr, Attribute As Integer, ByRef Value As Integer, Size As Integer) As Integer
    End Function

    <DllImport("dwmapi.dll", PreserveSig:=True)>
    Private Shared Function DwmGetWindowAttribute(Hwnd As IntPtr, Attribute As Integer, ByRef Value As Integer, Size As Integer) As Integer
    End Function

    ''' <summary>必须在创建 HWND 前调用；不会改变进程渲染模式、DPI 清单、注册表或 ResizeMode。</summary>
    Public Shared Sub Configure(Target As Window)
        If Target Is Nothing Then Throw New ArgumentNullException(NameOf(Target))
        If CBool(Target.GetValue(ConfiguredProperty)) Then Return
        If New WindowInteropHelper(Target).Handle <> IntPtr.Zero Then Throw New InvalidOperationException("请在创建窗口句柄前配置原生窗口外观。")

        Target.AllowsTransparency = False
        Target.WindowStyle = WindowStyle.None
        Target.BeginAnimation(UIElement.OpacityProperty, Nothing)
        Target.SetCurrentValue(UIElement.OpacityProperty, 1.0)
        If Target.Background Is Nothing Then Target.SetCurrentValue(System.Windows.Controls.Control.BackgroundProperty, SystemColors.WindowBrush)
        WindowChrome.SetWindowChrome(Target, New WindowChrome With {
            .CaptionHeight = 0,
            .ResizeBorderThickness = New Thickness(0),
            .GlassFrameThickness = New Thickness(0),
            .CornerRadius = New CornerRadius(0),
            .UseAeroCaptionButtons = False
        })
        AddHandler Target.SourceInitialized, AddressOf OnSourceInitialized
        AddHandler Target.Closed, AddressOf OnClosed
        Target.SetValue(ConfiguredProperty, True)
    End Sub

    Public Shared ReadOnly Property SupportsSystemRoundedCorners As Boolean
        Get
            Dim Version = Environment.OSVersion.Version
            Return Environment.OSVersion.Platform = PlatformID.Win32NT AndAlso Version.Major >= 10 AndAlso Version.Build >= 22000
        End Get
    End Property

    Private Shared Sub OnSourceInitialized(Sender As Object, E As EventArgs)
        Dim Target = TryCast(Sender, Window)
        If Target Is Nothing OrElse Not SupportsSystemRoundedCorners Then Return
        Dim Hwnd = New WindowInteropHelper(Target).Handle
        If Hwnd = IntPtr.Zero Then Return
        Try
            Dim Preference = DwmwcpRound
            DwmSetWindowAttribute(Hwnd, DwmwaWindowCornerPreference, Preference, Marshal.SizeOf(GetType(Integer)))
        Catch Ex As DllNotFoundException
            '不支持 DWM 的系统保留矩形 HWND，不退回逐像素透明或裁切 region。
        Catch Ex As EntryPointNotFoundException
            '旧版 DWM 不提供圆角属性时使用同样的矩形降级。
        End Try
    End Sub

    ''' <summary>读取 DWM 的圆角偏好；成功不代表系统在最大化等所有状态下都会绘制圆角。</summary>
    Public Shared Function TryGetCornerPreference(Target As Window, ByRef Preference As Integer) As Boolean
        Preference = 0
        If Target Is Nothing Then Return False
        Dim Hwnd = New WindowInteropHelper(Target).Handle
        If Hwnd = IntPtr.Zero Then Return False
        Try
            Return DwmGetWindowAttribute(Hwnd, DwmwaWindowCornerPreference, Preference, Marshal.SizeOf(GetType(Integer))) = 0
        Catch Ex As DllNotFoundException
            Return False
        Catch Ex As EntryPointNotFoundException
            Return False
        End Try
    End Function

    Private Shared Sub OnClosed(Sender As Object, E As EventArgs)
        Dim Target = TryCast(Sender, Window)
        If Target Is Nothing Then Return
        RemoveHandler Target.SourceInitialized, AddressOf OnSourceInitialized
        RemoveHandler Target.Closed, AddressOf OnClosed
    End Sub
End Class
