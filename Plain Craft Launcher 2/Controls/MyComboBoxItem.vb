Public Class MyComboBoxItem
    Inherits ComboBoxItem

    '基础

    Public Uuid As Integer = GetUuid()
    Public Sub New()
        Style = FindResource("MyComboBoxItem")
    End Sub

    '指向动画

    Private Const AnimationTimeIn As Integer = 100
    Private Const AnimationTimeOut As Integer = 300
    Private BackColorName As String, FontOpacity As Double
    Private MotionSubscribed As Boolean

    Private Sub RefreshColor() Handles Me.Unselected, Me.MouseMove, Me.MouseLeave, Me.Selected, Me.IsEnabledChanged, Me.GotKeyboardFocus, Me.LostKeyboardFocus, Me.Loaded
        '判断当前颜色
        Dim NewBackColorName As String, NewFontOpacity As Double
        Dim Time As Integer
        If Not IsEnabled Then
            NewBackColorName = "ColorBrushTransparent"
            NewFontOpacity = 0.45
            Time = AnimationTimeOut
        ElseIf IsSelected Then
            NewBackColorName = "UltraProBrushAccentSoft"
            NewFontOpacity = 1
            Time = AnimationTimeIn
        ElseIf IsMouseOver OrElse IsKeyboardFocusWithin Then
            NewBackColorName = "UltraProBrushAccentSoft"
            NewFontOpacity = 1
            Time = AnimationTimeIn
        ElseIf IsEnabled Then
            NewBackColorName = "ColorBrushTransparent"
            NewFontOpacity = 1
            Time = AnimationTimeOut
        Else
            NewBackColorName = "ColorBrushTransparent"
            NewFontOpacity = 0.4
            Time = AnimationTimeOut
        End If
        If BackColorName = NewBackColorName AndAlso FontOpacity = NewFontOpacity Then Return
        BackColorName = NewBackColorName
        FontOpacity = NewFontOpacity
        SetResourceReference(ForegroundProperty, If(IsEnabled, "UltraProBrushText", "UltraProBrushMuted"))
        SetResourceReference(BorderBrushProperty, If(IsSelected, "UltraProBrushAccent", "UltraProBrushBorder"))
        '触发颜色动画
        If IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled Then '防止默认属性变更触发动画
            '有动画
            AniStart({
                AaColor(Me, BackgroundProperty, BackColorName, Time),
                AaOpacity(Me, FontOpacity - Opacity, Time)
            }, "ComboBoxItem Color " & Uuid)
        Else
            '无动画
            AniStop("ComboBoxItem Color " & Uuid)
            SetResourceReference(BackgroundProperty, BackColorName)
            Opacity = FontOpacity
        End If
    End Sub
    Private Sub AttachMotion(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If MotionSubscribed Then Return
        AddHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
        MotionSubscribed = True
    End Sub
    Private Sub DetachMotion(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        If MotionSubscribed Then RemoveHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
        MotionSubscribed = False
        AniStop("ComboBoxItem Color " & Uuid)
    End Sub
    Private Sub MotionChanged(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() MotionChanged(Me, EventArgs.Empty))) : Return
        End If
        BackColorName = Nothing
        RefreshColor()
    End Sub

    Public Overrides Function Tostring() As String
        Return Content.ToString
    End Function
    Public Shared Widening Operator CType(Value As MyComboBoxItem) As String
        Return Value.Content.ToString
    End Operator

    Private Sub MyComboBoxItem_MouseLeftButtonUp(sender As Object, e As MouseButtonEventArgs) Handles Me.MouseLeftButtonUp
        Logger.Info($"选择下拉列表项：{Tostring()}")
    End Sub

End Class
