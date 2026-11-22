Imports System.Windows.Markup

<ContentProperty("Inlines")>
Public Class MyIconTextButton

    '基础

    Public Uuid As Integer = GetUuid()
    Public Event Check(sender As Object, raiseByMouse As Boolean)
    Public Event Change(sender As Object, raiseByMouse As Boolean)

    '自定义属性

    Public Property Logo As String
        Get
            Return ShapeLogo.Data.ToString
        End Get
        Set(value As String)
            ShapeLogo.Data = (New GeometryConverter).ConvertFromString(value)
        End Set
    End Property
    Private _LogoScale As Double = 1
    Public Property LogoScale() As Double
        Get
            Return _LogoScale
        End Get
        Set(value As Double)
            _LogoScale = value
            If Not IsNothing(ShapeLogo) Then ShapeLogo.RenderTransform = New ScaleTransform With {.ScaleX = LogoScale, .ScaleY = LogoScale}
        End Set
    End Property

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
    End Property '内容
    Public Shared ReadOnly TextProperty As DependencyProperty = DependencyProperty.Register("Text", GetType(String), GetType(MyIconTextButton), New PropertyMetadata(New PropertyChangedCallback(
    Sub(sender As DependencyObject, e As DependencyPropertyChangedEventArgs)
        If Not IsNothing(sender) Then CType(sender, MyIconTextButton).LabText.Text = e.NewValue
    End Sub)))
    Public Enum ColorState
        Black
        Highlight
    End Enum
    Public Property ColorType As ColorState
        Get
            Return GetValue(ColorTypeProperty)
        End Get
        Set(value As ColorState)
            If ColorType = value Then Return
            SetValue(ColorTypeProperty, value)
            RefreshColor()
        End Set
    End Property '颜色类别
    Public Shared ReadOnly ColorTypeProperty As DependencyProperty =
        DependencyProperty.Register("ColorType", GetType(ColorState), GetType(MyIconTextButton), New PropertyMetadata(ColorState.Black))

    '鼠标与键盘共享确认入口，保留原有 Click 和 RaiseCustomEvent 顺序。
    Public Event Click(sender As Object, e As RouteEventArgs)
    Private IsMouseDown As Boolean
    Private IsKeyboardDown As Boolean
    Private MotionSubscribed As Boolean

    Private Sub Button_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If Not MotionSubscribed Then
            AddHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
            MotionSubscribed = True
        End If
        RefreshColor()
    End Sub

    Private Sub Button_Unloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        If MotionSubscribed Then RemoveHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
        MotionSubscribed = False
        CancelPress()
        AniStop("MyIconTextButton Checked " & Uuid)
        AniStop("MyIconTextButton Color " & Uuid)
    End Sub

    Private Sub MotionChanged(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() MotionChanged(sender, e)))
            Return
        End If
        If IsLoaded Then RefreshColor()
    End Sub

    Private Sub CancelPress()
        IsMouseDown = False
        IsKeyboardDown = False
        If IsMouseCaptured Then ReleaseMouseCapture()
    End Sub

    Private Sub InvokeClick()
        If Not IsEnabled Then Return
        Logger.Info($"按下带图标按钮：{Text}")
        RaiseEvent Click(Me, New RouteEventArgs(True))
        RaiseCustomEvent()
    End Sub

    Private Sub MyIconTextButton_MouseUp(sender As Object, e As MouseButtonEventArgs) Handles Me.MouseLeftButtonUp
        If Not IsMouseDown Then Return
        Dim Confirm = IsEnabled AndAlso IsMouseOver
        CancelPress()
        RefreshColor()
        If Confirm Then InvokeClick()
    End Sub

    Private Sub MyIconTextButton_MouseDown(sender As Object, e As MouseButtonEventArgs) Handles Me.MouseLeftButtonDown
        If Not IsEnabled Then Return
        Focus()
        IsMouseDown = CaptureMouse()
        RefreshColor()
    End Sub

    Private Sub MyIconTextButton_MouseLeave(sender As Object, e As MouseEventArgs) Handles Me.MouseLeave
        CancelPress()
        RefreshColor()
    End Sub

    Private Sub MyIconTextButton_LostCapture(sender As Object, e As MouseEventArgs) Handles Me.LostMouseCapture
        If Not IsMouseDown Then Return
        IsMouseDown = False
        RefreshColor()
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
            RefreshColor()
        Else
            InvokeClick()
        End If
    End Sub

    Private Sub Button_KeyUp(sender As Object, e As KeyEventArgs) Handles Me.KeyUp
        If e.Key <> Key.Space OrElse Not IsKeyboardDown Then Return
        IsKeyboardDown = False
        RefreshColor()
        e.Handled = True
        If IsKeyboardFocusWithin Then InvokeClick()
    End Sub

    Private Sub Button_FocusChanged(sender As Object, e As KeyboardFocusChangedEventArgs) Handles Me.GotKeyboardFocus, Me.LostKeyboardFocus
        If Not IsKeyboardFocusWithin Then CancelPress()
        RefreshColor()
    End Sub

    Private Const AnimationTimeOfMouseIn As Integer = 100
    Private Const AnimationTimeOfMouseOut As Integer = 160
    Private Sub RefreshColor(Optional obj As Object = Nothing, Optional e As Object = Nothing) Handles Me.MouseEnter, Me.IsEnabledChanged
        Try
            If Not IsEnabled Then CancelPress()
            Dim Active = IsEnabled AndAlso (IsMouseOver OrElse IsKeyboardFocusWithin)
            Dim Pressed = IsEnabled AndAlso (IsMouseDown OrElse IsKeyboardDown)
            Dim TextKey = If(Not IsEnabled, "ColorBrushGray5", If(Active OrElse ColorType = ColorState.Highlight, "ColorBrush3", "ColorBrush1"))
            Dim BackgroundKey = If(Pressed, "ColorBrush6", If(Active, "ColorBrushBg1", "ColorBrushSemiTransparent"))
            If IsKeyboardFocusWithin AndAlso IsEnabled Then
                SetResourceReference(BorderBrushProperty, "ColorBrush3")
            Else
                BorderBrush = Brushes.Transparent
            End If
            If IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled AndAlso Not False.Equals(e) Then
                Dim Duration = If(Active, AnimationTimeOfMouseIn, AnimationTimeOfMouseOut)
                AniStart({AaColor(ShapeLogo, Shapes.Path.FillProperty, TextKey, Duration), AaColor(LabText, TextBlock.ForegroundProperty, TextKey, Duration)}, "MyIconTextButton Checked " & Uuid)
                AniStart(AaColor(Me, BackgroundProperty, BackgroundKey, If(Pressed, 70, Duration)), "MyIconTextButton Color " & Uuid)
            Else
                AniStop("MyIconTextButton Checked " & Uuid)
                AniStop("MyIconTextButton Color " & Uuid)
                ShapeLogo.SetResourceReference(Shapes.Path.FillProperty, TextKey)
                LabText.SetResourceReference(TextBlock.ForegroundProperty, TextKey)
                SetResourceReference(BackgroundProperty, BackgroundKey)
            End If
        Catch ex As Exception
            Logger.Warn(ex, "刷新带图标按钮颜色出错")
        End Try
    End Sub
End Class
