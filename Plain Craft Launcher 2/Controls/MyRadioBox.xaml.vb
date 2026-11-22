Imports System.Windows.Markup
Imports System.Windows.Shapes

<ContentProperty("Inlines")>
Public Class MyRadioBox
    Implements IMyRadio, ISettingControl

    '基础

    Public Uuid As Integer = GetUuid()
    Public Event PreviewCheck(sender As Object, e As RouteEventArgs)
    Public Event PreviewChange(sender As Object, e As RouteEventArgs)
    Public Event Check(sender As Object, e As RouteEventArgs) Implements IMyRadio.Check
    Public Event Changed(sender As Object, e As RouteEventArgs) Implements IMyRadio.Changed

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
        DependencyProperty.Register("Checked", GetType(Boolean), GetType(MyRadioBox), New PropertyMetadata(False,
        Sub(d As MyRadioBox, e As DependencyPropertyChangedEventArgs)
            '在使用 XAML 设置 Checked 属性时，不会触发 Checked_Set 方法，所以需要在这里手动触发 UI 改变
            If Not d.IsLoaded Then d.SyncUI()
        End Sub))

    ''' <summary>
    ''' 手动设置 Checked 属性。
    ''' </summary>
    ''' <param name="value">新的 Checked 属性。</param>
    ''' <param name="user">是否由用户引发。</param>
    Public Sub SetChecked(value As Boolean, user As Boolean)
        Try
            'Preview 事件
            If value AndAlso user Then
                Dim e = New RouteEventArgs(user)
                RaiseEvent PreviewCheck(Me, e)
                If e.Handled Then
                    Radiobox_MouseLeave()
                    Return
                End If
            End If

            '自定义属性基础
            Dim IsChanged As Boolean = False
            If IsLoaded AndAlso Not value = Checked Then RaiseEvent PreviewChange(Me, New RouteEventArgs(user))
            If value <> Checked Then
                SetValue(CheckedProperty, value)
                IsChanged = True
            End If

            '保证最多只有一个单选框选中
            If Parent Is Nothing Then Return
            Dim RadioboxList As New List(Of MyRadioBox)
            Dim CheckedCount As Integer = 0
            For Each Control In CType(Parent, Object).Children '收集控件列表与选中个数
                If TypeOf Control Is MyRadioBox Then
                    RadioboxList.Add(Control)
                    If Control.Checked Then CheckedCount += 1
                End If
            Next
            If CheckedCount > 1 Then
                If Checked Then
                    '如果本控件选中，则取消其他所有控件的选中
                    For Each Control As MyRadioBox In RadioboxList
                        If Control.Checked AndAlso Not Control.Equals(Me) Then Control.Checked = False
                    Next
                Else
                    '如果本控件未选中，则只保留第一个选中的控件
                    Dim FirstChecked = False
                    For Each Control As MyRadioBox In RadioboxList
                        If Control.Checked Then
                            If FirstChecked Then
                                Control.Checked = False '修改 Checked 会自动触发 Change 事件，所以不用额外触发
                            Else
                                FirstChecked = True
                            End If
                        End If
                    Next
                End If
            End If

            If IsChanged Then
                '触发事件
                If Checked Then RaiseEvent Check(Me, New RouteEventArgs(user))
                RaiseEvent Changed(Me, New RouteEventArgs(user))
                RaiseCustomEvent()
                '更改动画
                SyncUI()
            End If

        Catch ex As Exception
            Logger.Error(ex, "单选框勾选改变错误", LogBehavior.Toast)
        End Try
    End Sub
    Private Sub SyncUI()
        If AniControlEnabled = 0 AndAlso IsLoaded AndAlso UltraMotion.Enabled Then '防止默认属性变更触发动画
            If Checked Then
                '由无变有
                If ShapeDot.Opacity < 0.01 Then ShapeDot.Opacity = 1
                AniStart({
                          AaScale(ShapeBorder, 10 - ShapeBorder.Width, AnimationTimeOfCheck, , New AniEaseOutFluent(AniEasePower.Weak), , True),
                          AaScale(ShapeBorder, 8, AnimationTimeOfCheck * 2, AnimationTimeOfCheck * 0.6, New AniEaseOutBack, , True)
                     }, "MyRadioBox Border " & Uuid)
                AniStart({
                          AaScale(ShapeDot, 9 - ShapeDot.Width, AnimationTimeOfCheck * 2.6,, New AniEaseOutBack(AniEasePower.Weak), , True),
                          AaOpacity(ShapeDot, 1 - ShapeDot.Opacity, AnimationTimeOfCheck * 0.5, AnimationTimeOfCheck * 0.6)
                     }, "MyRadioBox Dot " & Uuid)
                AniStart({
                          AaColor(ShapeBorder, Ellipse.StrokeProperty, If(IsEnabled, If(IsMouseOver OrElse IsKeyboardFocusWithin, "ColorBrush3", "ColorBrush2"), "ColorBrushGray5"), AnimationTimeOfCheck)
                     }, "MyRadioBox BorderColor " & Uuid)
            Else
                '由有变无
                AniStart({
                          AaScale(ShapeBorder, 18 - ShapeBorder.Width, AnimationTimeOfCheck, , New AniEaseOutFluent, , True)
                     }, "MyRadioBox Border " & Uuid)
                AniStart({
                          AaScale(ShapeDot, -ShapeDot.Width, AnimationTimeOfCheck, , New AniEaseInFluent, , True),
                          AaOpacity(ShapeDot, -ShapeDot.Opacity, AnimationTimeOfCheck * 0.5, AnimationTimeOfCheck * 0.2)
                     }, "MyRadioBox Dot " & Uuid)
                AniStart({
                          AaColor(ShapeBorder, Ellipse.StrokeProperty, If(IsEnabled, If(IsMouseOver OrElse IsKeyboardFocusWithin, "ColorBrush3", "ColorBrush1"), "ColorBrushGray5"), AnimationTimeOfCheck)
                     }, "MyRadioBox BorderColor " & Uuid)
            End If
        Else
            '不使用动画
            AniStop("MyRadioBox Border " & Uuid)
            AniStop("MyRadioBox Dot " & Uuid)
            AniStop("MyRadioBox BorderColor " & Uuid)
            ShapeBorder.Width = 18 : ShapeBorder.Height = 18
            If Checked Then
                ShapeDot.Width = 9
                ShapeDot.Height = 9
                ShapeDot.Opacity = 1
                ShapeDot.Margin = New Thickness(5.5, 0, 0, 0)
                ShapeBorder.SetResourceReference(Ellipse.StrokeProperty, If(IsEnabled, If(IsMouseOver OrElse IsKeyboardFocusWithin, "ColorBrush3", "ColorBrush2"), "ColorBrushGray5"))
            Else
                ShapeDot.Width = 0
                ShapeDot.Height = 0
                ShapeDot.Opacity = 0
                ShapeDot.Margin = New Thickness(10, 0, 0, 0)
                ShapeBorder.SetResourceReference(Ellipse.StrokeProperty, If(IsEnabled, If(IsMouseOver OrElse IsKeyboardFocusWithin, "ColorBrush3", "ColorBrush1"), "ColorBrushGray5"))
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
    Public Shared ReadOnly TextProperty As DependencyProperty = DependencyProperty.Register("Text", GetType(String), GetType(MyRadioBox), New PropertyMetadata(New PropertyChangedCallback(
    Sub(sender, e) If sender IsNot Nothing Then CType(sender, MyRadioBox).LabText.Text = e.NewValue)))

    '点击事件

    Private MouseDowned As Boolean = False
    Private IsKeyboardDown As Boolean
    Private MotionSubscribed As Boolean

    Private Sub InvokeClick()
        If Not IsEnabled Then Return
        Logger.Info($"按下单选框：{Text}")
        SetChecked(True, True)
    End Sub
    Private Sub Radiobox_MouseUp() Handles Me.MouseLeftButtonUp
        If Not MouseDowned Then Return
        Dim Confirm = IsEnabled AndAlso IsMouseOver
        CancelPress()
        If Confirm Then InvokeClick()
    End Sub
    Private Sub Radiobox_MouseDown() Handles Me.MouseLeftButtonDown
        If Not IsEnabled Then Return
        Focus()
        MouseDowned = CaptureMouse()
        RefreshPress()
    End Sub
    Private Sub Radiobox_MouseLeave() Handles Me.MouseLeave
        If MouseDowned Then CancelPress()
    End Sub
    Private Sub Radiobox_LostCapture() Handles Me.LostMouseCapture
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
        Dim Width = If(Pressed AndAlso Not Checked, 16.5, 18)
        Dim Background = If(Pressed, "ColorBrushBg1", "ColorBrushHalfWhite")
        If IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled Then
            AniStart(AaColor(ShapeBorder, Ellipse.FillProperty, Background, 100), "MyRadioBox Background " & Uuid)
            If Not Checked Then AniStart(AaScale(ShapeBorder, Width - ShapeBorder.Width, If(Pressed, 1000, 400), , New AniEaseOutFluent(AniEasePower.Strong), Absolute:=True), "MyRadioBox Border " & Uuid)
        Else
            AniStop("MyRadioBox Background " & Uuid) : AniStop("MyRadioBox Border " & Uuid)
            ShapeBorder.Width = Width : ShapeBorder.Height = Width
            ShapeBorder.SetResourceReference(Ellipse.FillProperty, Background)
        End If
    End Sub
    Private Sub Radiobox_KeyDown(sender As Object, e As KeyEventArgs) Handles Me.KeyDown
        If Not IsEnabled OrElse e.OriginalSource IsNot Me Then Return
        If e.Key = Key.Escape Then
            CancelPress() : Return
        End If
        If e.Key = Key.Left OrElse e.Key = Key.Up OrElse e.Key = Key.Right OrElse e.Key = Key.Down Then
            '组与 SetChecked 保持一致：只在同一个实际 Panel 的直接子项间导航。
            Dim Container = TryCast(Parent, Panel)
            If Container Is Nothing Then Return
            Dim Options As New List(Of MyRadioBox)
            For Each Child As UIElement In Container.Children
                Dim OptionBox = TryCast(Child, MyRadioBox)
                If OptionBox IsNot Nothing AndAlso OptionBox.IsEnabled AndAlso OptionBox.IsVisible AndAlso OptionBox.Focusable Then Options.Add(OptionBox)
            Next
            Dim Index = Options.IndexOf(Me)
            If Index < 0 OrElse Options.Count < 2 Then Return
            Dim Offset = If(e.Key = Key.Left OrElse e.Key = Key.Up, -1, 1)
            Dim Target = Options((Index + Offset + Options.Count) Mod Options.Count)
            CancelPress()
            If Target.Focus() Then Target.SetChecked(True, True)
            e.Handled = True
            Return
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
    Private Sub Radiobox_KeyUp(sender As Object, e As KeyEventArgs) Handles Me.KeyUp
        If e.Key <> Key.Space OrElse Not IsKeyboardDown OrElse e.OriginalSource IsNot Me Then Return
        Dim Confirm = IsEnabled AndAlso IsKeyboardFocusWithin
        CancelPress() : e.Handled = True
        If Confirm Then InvokeClick()
    End Sub
    Private Sub Radiobox_FocusChanged() Handles Me.GotKeyboardFocus, Me.LostKeyboardFocus
        If Not IsKeyboardFocusWithin Then CancelPress()
        RefreshColor()
    End Sub
    Private Sub Radiobox_Loaded() Handles Me.Loaded
        If Not MotionSubscribed Then
            AddHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
            MotionSubscribed = True
        End If
        RefreshColor()
    End Sub
    Private Sub Radiobox_Unloaded() Handles Me.Unloaded
        If MotionSubscribed Then RemoveHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
        MotionSubscribed = False
        CancelPress()
        For Each AnimationName As String In {"Border", "Dot", "BorderColor", "TextColor", "Background"}
            AniStop("MyRadioBox " & AnimationName & " " & Uuid)
        Next
        '动画中卸载也保持当前选中状态，重挂载时不遗留半个圆点。
        ShapeDot.Width = If(Checked, 9, 0) : ShapeDot.Height = ShapeDot.Width
        ShapeDot.Opacity = If(Checked, 1, 0)
        ShapeDot.Margin = New Thickness(If(Checked, 5.5, 10), 0, 0, 0)
    End Sub
    Private Sub MotionChanged(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() MotionChanged(Me, EventArgs.Empty))) : Return
        End If
        If Not UltraMotion.Enabled Then CancelPress() : SyncUI()
        RefreshColor()
    End Sub

    '指向动画

    Private Const AnimationTimeOfMouseIn As Integer = 100 '鼠标指向动画长度
    Private Const AnimationTimeOfMouseOut As Integer = 200 '鼠标指向动画长度
    Private Const AnimationTimeOfCheck As Integer = 150 '勾选状态变更动画长度
    Private Sub RefreshColor() Handles Me.IsEnabledChanged, Me.MouseEnter, Me.MouseLeave
        If Not IsEnabled Then CancelPress()
        Dim Active = IsEnabled AndAlso (IsMouseOver OrElse IsKeyboardFocusWithin)
        Dim BorderKey = If(Not IsEnabled, "ColorBrushGray5", If(Active, "ColorBrush3", If(Checked, "ColorBrush2", "ColorBrush1")))
        Dim TextKey = If(Not IsEnabled, "ColorBrushGray5", If(Active, "ColorBrush3", "ColorBrush1"))
        ShapeBorder.StrokeThickness = If(IsEnabled AndAlso IsKeyboardFocusWithin, 2, 1.1)
        If IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled Then
            Dim Duration = If(Active, AnimationTimeOfMouseIn, AnimationTimeOfMouseOut)
            AniStart(AaColor(ShapeBorder, Ellipse.StrokeProperty, BorderKey, Duration), "MyRadioBox BorderColor " & Uuid)
            AniStart(AaColor(LabText, TextBlock.ForegroundProperty, TextKey, Duration), "MyRadioBox TextColor " & Uuid)
        Else
            AniStop("MyRadioBox BorderColor " & Uuid)
            AniStop("MyRadioBox TextColor " & Uuid)
            LabText.SetResourceReference(TextBlock.ForegroundProperty, TextKey)
            ShapeBorder.SetResourceReference(Ellipse.StrokeProperty, BorderKey)
        End If
    End Sub

#Region "设置"

    Private Sub RefreshSetting(NewValue As String) Implements ISettingControl.RefreshSetting
        Checked = NewValue = SettingService.GetValue(Me)
    End Sub

    Private Function GetCurrentSetting() As String Implements ISettingControl.GetCurrentSetting
        Return If(Checked, SettingService.GetValue(Me), Nothing)
    End Function

    Private Sub SaveSetting() Handles Me.Check
        SettingService.SaveSetting(Me)
    End Sub

#End Region

End Class
