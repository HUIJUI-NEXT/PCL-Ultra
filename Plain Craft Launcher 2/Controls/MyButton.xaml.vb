Imports System.Windows.Markup

<ContentProperty("Inlines")>
Public Class MyButton

    '声明
    Public Event Click(sender As Object, e As MouseButtonEventArgs) '自定义事件

    '自定义属性
    Public Uuid As Integer = GetUuid()
    Public ReadOnly Property Inlines As InlineCollection
        Get
            Return LabText.Inlines
        End Get
    End Property
    Public Property Text As String
        Get
            Return GetValue(TextProperty)
        End Get
        Set(value As String)
            SetValue(TextProperty, value)
        End Set
    End Property '显示文本
    Public Shared ReadOnly TextProperty As DependencyProperty = DependencyProperty.Register("Text", GetType(String), GetType(MyButton), New PropertyMetadata(New PropertyChangedCallback(
    Sub(sender As DependencyObject, e As DependencyPropertyChangedEventArgs)
        If sender IsNot Nothing Then CType(sender, MyButton).LabText.Text = e.NewValue
    End Sub)))
    Public Property TextPadding As Thickness
        Get
            Return LabText.Padding
        End Get
        Set(value As Thickness)
            LabText.Padding = value
        End Set
    End Property
    Private _ColorType As ColorState = ColorState.Normal  '配色方案
    Public Property ColorType As ColorState
        Get
            Return _ColorType
        End Get
        Set(value As ColorState)
            _ColorType = value
            RefreshColor()
        End Set
    End Property
    Public Enum ColorState
        Normal = 0
        Highlight = 1
        Red = 2
    End Enum
    '属性穿透
    Public Shared Shadows ReadOnly PaddingProperty As DependencyProperty = DependencyProperty.Register("Padding", GetType(Thickness), GetType(MyButton), New PropertyMetadata(New PropertyChangedCallback(
        Sub(sender As MyButton, e As DependencyPropertyChangedEventArgs) If sender IsNot Nothing Then sender.PanFore.Padding = e.NewValue)))
    Public Overloads Property Padding As Thickness
        Get
            Return PanFore.Padding
        End Get
        Set(value As Thickness)
            PanFore.Padding = value
        End Set
    End Property
    Public Property RealRenderTransform As Transform
        Get
            Return PanFore.RenderTransform
        End Get
        Set(value As Transform)
            PanFore.RenderTransform = value
        End Set
    End Property

    '输入共享同一业务入口；空格在松开时确认，失焦/卸载只取消按压。
    Private Const AnimationColorIn As Integer = 100
    Private Const AnimationColorOut As Integer = 160
    Private IsMouseDown As Boolean
    Private IsKeyboardDown As Boolean
    Private MotionSubscribed As Boolean

    Private Sub Button_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If Not MotionSubscribed Then
            AddHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
            MotionSubscribed = True
        End If
        KeyboardNavigation.SetIsTabStop(Me, True)
        RefreshColor()
        RefreshScale(False)
    End Sub

    Private Sub Button_Unloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        If MotionSubscribed Then RemoveHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
        MotionSubscribed = False
        CancelPress()
        AniStop("MyButton Color " & Uuid)
        AniStop("MyButton Background " & Uuid)
        AniStop("MyButton Scale " & Uuid)
        RefreshScale(False)
    End Sub

    Private Sub MotionChanged(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() MotionChanged(sender, e)))
            Return
        End If
        If Not IsLoaded Then Return
        RefreshColor()
        RefreshScale()
    End Sub

    Private Sub RefreshColor(Optional obj As Object = Nothing, Optional e As Object = Nothing) Handles Me.MouseEnter, Me.MouseLeave, Me.IsEnabledChanged
        Try
            If Not IsEnabled Then CancelPress()
            Dim Active = IsEnabled AndAlso (IsMouseOver OrElse IsKeyboardFocusWithin)
            Dim Pressed = IsEnabled AndAlso (IsMouseDown OrElse IsKeyboardDown)
            Dim BorderKey As String
            Select Case ColorType
                Case ColorState.Red
                    BorderKey = If(Active, "ColorBrushRedLight", "ColorBrushRedDark")
                Case ColorState.Highlight
                    BorderKey = If(Active, "ColorBrush3", "ColorBrush2")
                Case Else
                    BorderKey = If(Active, "ColorBrush3", "ColorBrush1")
            End Select
            Dim BackgroundKey = If(Pressed, If(ColorType = ColorState.Red, "ColorBrushRedBack", "ColorBrush6"),
                If(Active, If(ColorType = ColorState.Red, "ColorBrushRedBack", "ColorBrush7"), "ColorBrushHalfWhite"))
            PanFore.BorderThickness = New Thickness(If(IsKeyboardFocusWithin AndAlso IsEnabled, 2, 1))
            If IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled Then
                If IsEnabled Then
                    AniStart(AaColor(PanFore, Border.BorderBrushProperty, BorderKey, AnimationColorIn), "MyButton Color " & Uuid)
                Else
                    AniStart(AaColor(PanFore, Border.BorderBrushProperty, ColorGray4 - PanFore.BorderBrush, AnimationColorOut), "MyButton Color " & Uuid)
                End If
                AniStart(AaColor(PanFore, BackgroundProperty, BackgroundKey, If(Active, AnimationColorIn, AnimationColorOut)), "MyButton Background " & Uuid)
            Else
                AniStop("MyButton Color " & Uuid)
                AniStop("MyButton Background " & Uuid)
                If IsEnabled Then PanFore.SetResourceReference(Border.BorderBrushProperty, BorderKey) Else PanFore.BorderBrush = ColorGray4
                PanFore.SetResourceReference(BackgroundProperty, BackgroundKey)
            End If
        Catch ex As Exception
            Logger.Warn(ex, "刷新按钮颜色出错")
        End Try
    End Sub

    Private Sub RefreshScale(Optional Animate As Boolean = True)
        Dim Scale = TryCast(PanFore.RenderTransform, ScaleTransform)
        If Scale Is Nothing Then Return '保留调用方设置的其他变换。
        Dim Target = If(IsEnabled AndAlso (IsMouseDown OrElse IsKeyboardDown), 0.975, 1.0)
        If Animate AndAlso IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled Then
            AniStart(AaScaleTransform(PanFore, Target - Scale.ScaleX, If(Target < 1, 80, 160),, New AniEaseOutFluent(AniEasePower.Strong)), "MyButton Scale " & Uuid)
        Else
            AniStop("MyButton Scale " & Uuid)
            Scale.ScaleX = Target
            Scale.ScaleY = Target
        End If
    End Sub

    Private Sub CancelPress()
        IsMouseDown = False
        IsKeyboardDown = False
        If IsMouseCaptured Then ReleaseMouseCapture()
        RefreshScale()
    End Sub

    Private Sub InvokeClick(e As MouseButtonEventArgs)
        If Not IsEnabled Then Return
        Logger.Info($"按下按钮：{Text}")
        RaiseEvent Click(Me, e)
        RaiseCustomEvent()
    End Sub

    Private Sub Button_KeyDown(sender As Object, e As KeyEventArgs) Handles Me.KeyDown
        If Not IsEnabled OrElse e.IsRepeat OrElse e.OriginalSource IsNot Me Then Return
        If e.Key = Key.Escape Then
            CancelPress()
            RefreshColor()
            Return
        End If
        If e.Key <> Key.Enter AndAlso e.Key <> Key.Space Then Return
        e.Handled = True
        If e.Key = Key.Space Then
            IsKeyboardDown = True
            RefreshScale()
            RefreshColor()
        Else
            InvokeClick(New MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) With {.RoutedEvent = Mouse.MouseUpEvent})
        End If
    End Sub

    Private Sub Button_KeyUp(sender As Object, e As KeyEventArgs) Handles Me.KeyUp
        If e.Key <> Key.Space OrElse Not IsKeyboardDown Then Return
        IsKeyboardDown = False
        RefreshScale()
        RefreshColor()
        e.Handled = True
        If IsKeyboardFocusWithin Then InvokeClick(New MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) With {.RoutedEvent = Mouse.MouseUpEvent})
    End Sub

    Private Sub Button_FocusChanged(sender As Object, e As KeyboardFocusChangedEventArgs) Handles Me.GotKeyboardFocus, Me.LostKeyboardFocus
        '焦点被滚动容器或页面重排短暂夺走时，不打断正在按下的鼠标手势，否则点击会被吞掉。
        If Not IsKeyboardFocusWithin AndAlso Not IsMouseDown Then CancelPress()
        RefreshColor()
    End Sub

    Private Sub Button_MouseDown(sender As Object, e As MouseButtonEventArgs) Handles Me.MouseLeftButtonDown
        If Not IsEnabled Then Return
        Focus()
        IsMouseDown = CaptureMouse()
        RefreshScale()
        RefreshColor()
    End Sub

    Private Sub Button_MouseUp(sender As Object, e As MouseButtonEventArgs) Handles Me.MouseLeftButtonUp
        If Not IsMouseDown Then Return
        Dim Confirm = IsEnabled AndAlso IsMouseOver
        CancelPress()
        RefreshColor()
        If Confirm Then InvokeClick(e)
    End Sub

    Private Sub Button_MouseLeave(sender As Object, e As MouseEventArgs) Handles Me.MouseLeave
        If Not IsMouseDown Then Return
        CancelPress()
        RefreshColor()
    End Sub

    Private Sub Button_LostCapture(sender As Object, e As MouseEventArgs) Handles Me.LostMouseCapture
        If Not IsMouseDown Then Return
        IsMouseDown = False
        RefreshScale()
        RefreshColor()
    End Sub
End Class
