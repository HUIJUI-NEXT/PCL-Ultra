Imports System.Globalization
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

''' <summary>全局统一的本地头像视图；页面卸载时释放全局事件订阅。</summary>
Public Class UltraProAvatarView
    Inherits Border
    Private ReadOnly Picture As New Image With {.Stretch = Stretch.UniformToFill}
    Private ReadOnly Initial As New TextBlock With {.FontSize = 24, .FontWeight = FontWeights.SemiBold, .HorizontalAlignment = HorizontalAlignment.Center, .VerticalAlignment = VerticalAlignment.Center}
    Private Attached As Boolean

    Public Sub New()
        Width = 64 : Height = 64 : CornerRadius = New CornerRadius(32)
        BorderThickness = New Thickness(1)
        SetResourceReference(BackgroundProperty, "UltraProBrushAccentSoft")
        SetResourceReference(BorderBrushProperty, "UltraProBrushBorder")
        Initial.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushAccent")
        Dim Layout As New Grid
        Layout.Children.Add(Picture) : Layout.Children.Add(Initial)
        Child = Layout
        RenderOptions.SetBitmapScalingMode(Picture, BitmapScalingMode.HighQuality)
        AddHandler SizeChanged, AddressOf RefreshClip
        AddHandler Loaded, AddressOf Attach
        AddHandler Unloaded, AddressOf Detach
    End Sub

    Private Sub RefreshClip(sender As Object, e As SizeChangedEventArgs)
        If ActualWidth <= 0 OrElse ActualHeight <= 0 Then Return
        Dim Radius = Math.Min(ActualWidth, ActualHeight) / 2
        CornerRadius = New CornerRadius(Radius)
        Clip = New RectangleGeometry(New Rect(0, 0, ActualWidth, ActualHeight), Radius, Radius)
    End Sub

    Private Sub Attach(sender As Object, e As RoutedEventArgs)
        If Not Attached Then
            AddHandler UltraProAvatarStore.Changed, AddressOf AvatarChanged
            AddHandler ModMinecraft.SelectedInstanceChanged, AddressOf IdentityChanged
            AddHandler ModLaunch.McLoginLoader.OnStateChangedUi, AddressOf LoginChanged
            Attached = True
        End If
        RefreshCurrent()
    End Sub
    Private Sub Detach(sender As Object, e As RoutedEventArgs)
        If Not Attached Then Return
        RemoveHandler UltraProAvatarStore.Changed, AddressOf AvatarChanged
        RemoveHandler ModMinecraft.SelectedInstanceChanged, AddressOf IdentityChanged
        RemoveHandler ModLaunch.McLoginLoader.OnStateChangedUi, AddressOf LoginChanged
        Attached = False
    End Sub
    Private Sub AvatarChanged(sender As Object, e As UltraProAvatarChangedEventArgs)
        RefreshCurrent()
    End Sub
    Private Sub IdentityChanged(sender As Object, e As EventArgs)
        RefreshCurrent()
    End Sub
    Private Sub LoginChanged(Loader As LoaderBase, State As LoadState, Previous As LoadState)
        RefreshCurrent()
    End Sub

    Public Sub RefreshCurrent()
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(AddressOf RefreshCurrent))
            Return
        End If
        Dim Identity = UltraProAvatarStore.GetCurrentIdentity()
        Dim Source = If(Identity Is Nothing, Nothing, UltraProAvatarStore.GetImage(Identity.Key))
        If Source Is Nothing Then Source = UltraProAvatarStore.GetCurrentDefaultImage()
        Picture.Source = Source
        Picture.Visibility = If(Source Is Nothing, Visibility.Collapsed, Visibility.Visible)
        Dim Caption = If(Identity Is Nothing, "", Identity.DisplayName).Trim()
        Initial.Text = If(Caption.Length = 0, "?", StringInfo.GetNextTextElement(Caption).ToUpperInvariant())
        Initial.Visibility = If(Source Is Nothing, Visibility.Visible, Visibility.Collapsed)
        Automation.AutomationProperties.SetName(Me, If(Identity Is Nothing, "尚未选择角色的头像", Identity.DisplayName & "的启动器头像"))
    End Sub
End Class
