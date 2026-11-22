Imports System.Windows.Markup

<ContentProperty("Inlines")>
Public Class MyCheckBox
    Implements ISettingControl

    '基础

    Public Uuid As Integer = GetUuid()
    ''' <summary>
    ''' 复选框勾选状态改变。
    ''' </summary>
    ''' <param name="user">是否为用户手动改变的勾选状态。</param>
    Public Event Change(sender As Object, user As Boolean)
    Public Event PreviewChange(sender As Object, e As RouteEventArgs)

    '自定义属性
    Public Property Checked As Boolean
        Get
            Return GetValue(CheckedProperty)
        End Get
        Set(value As Boolean)
            SetChecked(value, False)
        End Set
    End Property
    Public Shared ReadOnly CheckedProperty As DependencyProperty =
        DependencyProperty.Register("Checked", GetType(Boolean), GetType(MyCheckBox), New PropertyMetadata(False,
        Sub(d As MyCheckBox, e As DependencyPropertyChangedEventArgs)
            '在使用 XAML 设置 Checked 属性时，不会触发 Checked_Set 方法，所以需要在这里手动触发 UI 改变
            If Not d.IsLoaded Then d.SyncUI()
        End Sub))

    Private Const AnimationTimeOfCheck As Integer = 150 '勾选状态变更动画长度
    ''' <summary>
    ''' 手动设置 Checked 属性。
    ''' </summary>
    ''' <param name="value">新的 Checked 属性。</param>
    ''' <param name="user">是否由用户引发。</param>
    Public Sub SetChecked(value As Boolean, user As Boolean)
        Try
            If value = Checked Then Return

            'Preview 事件
            If value AndAlso user Then
                Dim e = New RouteEventArgs(user)
                RaiseEvent PreviewChange(Me, e)
                If e.Handled Then
                    MouseDowned = True
                    Checkbox_MouseLeave()
                    MouseDowned = False
                    Return
                End If
            End If

            SetValue(CheckedProperty, value)
            If IsLoaded Then RaiseEvent Change(Me, user)

            '更改动画
            SyncUI()
            RaiseCustomEvent()
        Catch ex As Exception
            Logger.Warn(ex, "设置 Checked 失败")
        End Try
    End Sub
    Private Sub SyncUI()
        If AniControlEnabled = 0 AndAlso IsLoaded AndAlso UltraMotion.Enabled Then '防止默认属性变更触发动画
            AllowMouseDown = False
            If Checked Then
                '由无变有
                AniStart({
                      AaScale(ShapeBorder, 12 - ShapeBorder.Width, AnimationTimeOfCheck, , New AniEaseOutFluent, , True),
                      AaScaleTransform(ShapeCheck, 1 - CType(ShapeCheck.RenderTransform, ScaleTransform).ScaleX, AnimationTimeOfCheck * 2, AnimationTimeOfCheck * 0.7, New AniEaseOutBack(AniEasePower.Weak)),
                      AaScale(ShapeBorder, 6, AnimationTimeOfCheck * 2, AnimationTimeOfCheck * 0.7, New AniEaseOutBack, , True)
                 }, "MyCheckBox Scale " & Uuid)
                AniStart({
                      AaColor(ShapeBorder, Border.BorderBrushProperty, If(IsEnabled, If(IsMouseOver OrElse IsKeyboardFocusWithin, "ColorBrush3", "ColorBrush2"), "ColorBrushGray5"), AnimationTimeOfCheck)
                 }, "MyCheckBox BorderColor " & Uuid)
                AniStart({
                      AaCode(Sub() AllowMouseDown = True, AnimationTimeOfCheck * 2)
                 }, "MyCheckBox AllowMouseDown " & Uuid)
            Else
                '由有变无
                AniStart({
                      AaScale(ShapeBorder, 12 - ShapeBorder.Width, AnimationTimeOfCheck, , New AniEaseOutFluent, , True),
                      AaScaleTransform(ShapeCheck, -CType(ShapeCheck.RenderTransform, ScaleTransform).ScaleX, AnimationTimeOfCheck * 0.9, , New AniEaseInFluent(AniEasePower.Weak)),
                      AaScale(ShapeBorder, 6, AnimationTimeOfCheck * 2, AnimationTimeOfCheck * 0.7, New AniEaseOutBack, , True)
                 }, "MyCheckBox Scale " & Uuid)
                AniStart({
                      AaColor(ShapeBorder, Border.BorderBrushProperty, If(IsEnabled, If(IsMouseOver OrElse IsKeyboardFocusWithin, "ColorBrush3", "ColorBrush1"), "ColorBrushGray5"), AnimationTimeOfCheck)
                 }, "MyCheckBox BorderColor " & Uuid)
                AniStart({
                      AaCode(Sub() AllowMouseDown = True, AnimationTimeOfCheck * 2)
                 }, "MyCheckBox AllowMouseDown " & Uuid)
            End If
        Else
            '不使用动画
            AniStop("MyCheckBox Scale " & Uuid)
            AniStop("MyCheckBox BorderColor " & Uuid)
            AniStop("MyCheckBox AllowMouseDown " & Uuid)
            AllowMouseDown = True
            ShapeBorder.Width = 18 : ShapeBorder.Height = 18
            If Checked Then
                CType(ShapeCheck.RenderTransform, ScaleTransform).ScaleX = 1
                CType(ShapeCheck.RenderTransform, ScaleTransform).ScaleY = 1
                ShapeBorder.SetResourceReference(Border.BorderBrushProperty, If(IsEnabled, If(IsMouseOver OrElse IsKeyboardFocusWithin, "ColorBrush3", "ColorBrush2"), "ColorBrushGray5"))
            Else
                CType(ShapeCheck.RenderTransform, ScaleTransform).ScaleX = 0
                CType(ShapeCheck.RenderTransform, ScaleTransform).ScaleY = 0
                ShapeBorder.SetResourceReference(Border.BorderBrushProperty, If(IsEnabled, If(IsMouseOver OrElse IsKeyboardFocusWithin, "ColorBrush3", "ColorBrush1"), "ColorBrushGray5"))
            End If
        End If
    End Sub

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
    Public Shared ReadOnly TextProperty As DependencyProperty = DependencyProperty.Register("Text", GetType(String), GetType(MyCheckBox), New PropertyMetadata(New PropertyChangedCallback(
    Sub(sender As DependencyObject, e As DependencyPropertyChangedEventArgs)
        If Not IsNothing(sender) Then CType(sender, MyCheckBox).LabText.Text = e.NewValue
    End Sub)))

    '点击事件

    Private MouseDowned As Boolean = False
    Private AllowMouseDown As Boolean = True
    Private IsKeyboardDown As Boolean
    Private MotionSubscribed As Boolean

    Private Sub InvokeClick()
        If Not IsEnabled Then Return
        Logger.Info($"按下复选框（{(Not Checked)}）：{Text}")
        SetChecked(Not Checked, True)
    End Sub
    Private Sub Checkbox_MouseUp() Handles Me.MouseLeftButtonUp
        If Not MouseDowned Then Return
        Dim Confirm = IsEnabled AndAlso IsMouseOver
        CancelPress()
        If Confirm Then InvokeClick()
    End Sub
    Private Sub Checkbox_MouseDown() Handles Me.MouseLeftButtonDown
        If Not IsEnabled OrElse Not AllowMouseDown Then Return
        Focus()
        MouseDowned = CaptureMouse()
        RefreshPress()
    End Sub
    Private Sub Checkbox_MouseLeave() Handles Me.MouseLeave
        If MouseDowned Then CancelPress()
    End Sub
    Private Sub Checkbox_LostCapture() Handles Me.LostMouseCapture
        If MouseDowned Then CancelPress()
    End Sub
    Private Sub CancelPress()
        MouseDowned = False
        IsKeyboardDown = False
        If IsMouseCaptured Then ReleaseMouseCapture()
        RefreshPress()
    End Sub
    Private Sub RefreshPress()
        Dim Pressed = IsEnabled AndAlso (MouseDowned OrElse IsKeyboardDown)
        Dim Width = If(Pressed, 16.5, 18)
        Dim Scale = If(Checked, If(Pressed, 0.9, 1), 0)
        Dim Background = If(Pressed, "ColorBrushBg1", "ColorBrushHalfWhite")
        If IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled Then
            AniStart(AaColor(ShapeBorder, Border.BackgroundProperty, Background, 100), "MyCheckBox Background " & Uuid)
            AniStart({
                     AaScale(ShapeBorder, Width - ShapeBorder.Width, If(Pressed, 1000, 400), , New AniEaseOutFluent(AniEasePower.Strong), Absolute:=True),
                     AaScaleTransform(ShapeCheck, Scale - CType(ShapeCheck.RenderTransform, ScaleTransform).ScaleX, If(Pressed, 1000, 500), , New AniEaseOutFluent(AniEasePower.Strong))
                 }, "MyCheckBox Scale " & Uuid)
        Else
            AniStop("MyCheckBox Scale " & Uuid) : AniStop("MyCheckBox Background " & Uuid)
            ShapeBorder.Width = Width : ShapeBorder.Height = Width
            CType(ShapeCheck.RenderTransform, ScaleTransform).ScaleX = Scale
            CType(ShapeCheck.RenderTransform, ScaleTransform).ScaleY = Scale
            ShapeBorder.SetResourceReference(Border.BackgroundProperty, Background)
        End If
    End Sub
    Private Sub Checkbox_KeyDown(sender As Object, e As KeyEventArgs) Handles Me.KeyDown
        If Not IsEnabled OrElse e.OriginalSource IsNot Me Then Return
        If e.Key = Key.Escape Then
            CancelPress() : Return
        End If
        If e.Key <> Key.Space AndAlso e.Key <> Key.Enter Then Return
        e.Handled = True
        If e.IsRepeat Then Return
        If e.Key = Key.Space Then
            IsKeyboardDown = True : RefreshPress()
        Else
            InvokeClick()
        End If
    End Sub
    Private Sub Checkbox_KeyUp(sender As Object, e As KeyEventArgs) Handles Me.KeyUp
        If e.Key <> Key.Space OrElse Not IsKeyboardDown OrElse e.OriginalSource IsNot Me Then Return
        Dim Confirm = IsEnabled AndAlso IsKeyboardFocusWithin
        CancelPress() : e.Handled = True
        If Confirm Then InvokeClick()
    End Sub
    Private Sub Checkbox_FocusChanged() Handles Me.GotKeyboardFocus, Me.LostKeyboardFocus
        If Not IsKeyboardFocusWithin Then CancelPress()
        RefreshColor()
    End Sub
    Private Sub Checkbox_Loaded() Handles Me.Loaded
        If Not MotionSubscribed Then
            AddHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
            MotionSubscribed = True
        End If
        RefreshColor()
    End Sub
    Private Sub Checkbox_Unloaded() Handles Me.Unloaded
        If MotionSubscribed Then RemoveHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
        MotionSubscribed = False
        CancelPress()
        For Each AnimationName As String In {"Scale", "BorderColor", "AllowMouseDown", "TextColor", "Background"}
            AniStop("MyCheckBox " & AnimationName & " " & Uuid)
        Next
        AllowMouseDown = True
    End Sub
    Private Sub MotionChanged(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() MotionChanged(Me, EventArgs.Empty))) : Return
        End If
        If Not UltraMotion.Enabled Then CancelPress() : SyncUI()
        RefreshColor()
    End Sub

    '指向动画

    Private Const AnimationTimeOfMouseIn As Integer = 100
    Private Const AnimationTimeOfMouseOut As Integer = 200
    Private Sub RefreshColor() Handles Me.IsEnabledChanged, Me.MouseEnter, Me.MouseLeave
        If Not IsEnabled Then CancelPress()
        Dim Active = IsEnabled AndAlso (IsMouseOver OrElse IsKeyboardFocusWithin)
        Dim BorderKey = If(Not IsEnabled, "ColorBrushGray5", If(Active, "ColorBrush3", If(Checked, "ColorBrush2", "ColorBrush1")))
        Dim TextKey = If(Not IsEnabled, "ColorBrushGray5", If(Active, "ColorBrush3", "ColorBrush1"))
        ShapeBorder.BorderThickness = New Thickness(If(IsEnabled AndAlso IsKeyboardFocusWithin, 2, 1.1))
        If IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled Then
            Dim Duration = If(Active, AnimationTimeOfMouseIn, AnimationTimeOfMouseOut)
            AniStart(AaColor(ShapeBorder, Border.BorderBrushProperty, BorderKey, Duration), "MyCheckBox BorderColor " & Uuid)
            AniStart(AaColor(LabText, TextBlock.ForegroundProperty, TextKey, Duration), "MyCheckBox TextColor " & Uuid)
        Else
            AniStop("MyCheckBox TextColor " & Uuid)
            AniStop("MyCheckBox BorderColor " & Uuid)
            LabText.SetResourceReference(TextBlock.ForegroundProperty, TextKey)
            ShapeBorder.SetResourceReference(Border.BorderBrushProperty, BorderKey)
        End If
    End Sub

#Region "设置"

    Private Sub RefreshSetting(NewValue As String) Implements ISettingControl.RefreshSetting
        Checked = Boolean.Parse(NewValue)
    End Sub

    Private Function GetCurrentSetting() As String Implements ISettingControl.GetCurrentSetting
        Return Checked.ToString
    End Function

    Private Sub SaveSetting() Handles Me.Change
        SettingService.SaveSetting(Me)
    End Sub

#End Region

End Class
