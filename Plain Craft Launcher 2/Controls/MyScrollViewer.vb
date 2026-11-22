Public Class MyScrollViewer
    Inherits ScrollViewer

    Public Property DeltaMult As Double = 1

    Private RealOffset As Double
    Private TargetOffset As Double
    Private RequestedOffset As Double
    Private HasRequestedOffset As Boolean
    Private ReadOnly ScrollAnimationName As String = "MyScrollViewer Scroll " & GetUuid()
    Private Sub MyScrollViewer_PreviewMouseWheel(sender As Object, e As MouseWheelEventArgs) Handles Me.PreviewMouseWheel
        If e.Delta = 0 OrElse ActualHeight = 0 OrElse ScrollableHeight = 0 OrElse Content Is Nothing Then Return
        Dim Source = e.Source
        Dim ContentElement = TryCast(Content, FrameworkElement)
        If (ContentElement Is Nothing OrElse ContentElement.TemplatedParent Is Nothing) AndAlso (
                (TypeOf Source Is ComboBox AndAlso DirectCast(Source, ComboBox).IsDropDownOpen) OrElse
                (TypeOf Source Is TextBox AndAlso DirectCast(Source, TextBox).AcceptsReturn) OrElse
                TypeOf Source Is ComboBoxItem OrElse
                (TypeOf Source Is Visual AndAlso
                    PresentationSource.FromVisual(DirectCast(Source, Visual))?.RootVisual?.GetType().FullName = "System.Windows.Controls.Primitives.PopupRoot")) Then
            '如果当前是在对有滚动条的下拉框或文本框执行，则不接管操作
            Return
        End If
        e.Handled = True
        PerformVerticalOffsetDelta(-e.Delta)
    End Sub
    Public Sub PerformVerticalOffsetDelta(Delta As Double)
        Delta *= DeltaMult
        If Double.IsNaN(Delta) OrElse Double.IsInfinity(Delta) OrElse Delta = 0 Then Return
        '同一滚动容器只保留一个目标，连续滚轮不会堆叠多组 300 ms 增量回调。
        Dim IsAnimating = AniIsRun(ScrollAnimationName)
        If Not IsAnimating AndAlso Not HasRequestedOffset Then
            RealOffset = VerticalOffset
            TargetOffset = RealOffset
        End If
        Dim PreviousTarget = TargetOffset
        TargetOffset = (TargetOffset + Delta).Clamp(0, Math.Max(0, ScrollableHeight))
        If Not UltraMotion.Enabled Then
            If IsAnimating Then AniStop(ScrollAnimationName)
            ApplyScrollOffset(TargetOffset)
            Return
        End If
        '滚动已触及边界时，后续同方向输入不应反复重启动画或排队空滚动。
        If IsAnimating AndAlso TargetOffset = PreviousTarget Then Return
        If TargetOffset = RealOffset Then
            If IsAnimating Then AniStop(ScrollAnimationName)
            Return
        End If
        AniStart(
            AaDouble(
            Sub(AnimDelta As Double)
                If Not UltraMotion.Enabled Then
                    ApplyScrollOffset(TargetOffset)
                    AniStop(ScrollAnimationName)
                Else
                    ApplyScrollOffset(RealOffset + AnimDelta)
                End If
            End Sub, TargetOffset - RealOffset, CInt(UltraMotion.Duration(220).TotalMilliseconds),, New AniEaseOutFluent(6)), ScrollAnimationName)
    End Sub
    Private Sub ApplyScrollOffset(Value As Double)
        RealOffset = Value.Clamp(0, Math.Max(0, ScrollableHeight))
        If If(HasRequestedOffset, RealOffset = RequestedOffset, RealOffset = VerticalOffset) Then Return
        RequestedOffset = RealOffset
        HasRequestedOffset = True
        ScrollToVerticalOffset(RealOffset)
    End Sub
    Private Sub MyScrollViewer_ScrollChanged(sender As Object, e As ScrollChangedEventArgs) Handles Me.ScrollChanged
        If e.OriginalSource IsNot Me Then Return '子滚动区的路由事件不应重置此容器的动画与目标。
        Dim IsRequestedScroll = HasRequestedOffset AndAlso Math.Abs(VerticalOffset - RequestedOffset) < 0.75
        RealOffset = VerticalOffset
        HasRequestedOffset = False
        '拖动滚动条、键盘定位或内容尺寸变化应取得控制权，不能再被旧目标拉回。
        If (e.VerticalChange <> 0 AndAlso Not IsRequestedScroll) OrElse e.ExtentHeightChange <> 0 OrElse e.ViewportHeightChange <> 0 Then
            AniStop(ScrollAnimationName)
            TargetOffset = RealOffset
        End If
        If FrmMain IsNot Nothing AndAlso (e.VerticalChange OrElse e.ViewportHeightChange) Then FrmMain.BtnExtraBack.ShowRefresh()
    End Sub
    Private Sub MyScrollViewer_IsVisibleChanged(sender As Object, e As DependencyPropertyChangedEventArgs) Handles Me.IsVisibleChanged
        If FrmMain IsNot Nothing Then FrmMain.BtnExtraBack.ShowRefresh()
    End Sub
    Private Sub MyScrollViewer_Unloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        AniStop(ScrollAnimationName)
        HasRequestedOffset = False
        TargetOffset = VerticalOffset
    End Sub

    Public ScrollBar As MyScrollBar
    Public Overrides Sub OnApplyTemplate()
        MyBase.OnApplyTemplate()
        ScrollBar = TryCast(GetTemplateChild("PART_VerticalScrollBar"), MyScrollBar)
    End Sub

    Private Sub MyScrollViewer_PreviewGotKeyboardFocus(sender As Object, e As KeyboardFocusChangedEventArgs) Handles Me.PreviewGotKeyboardFocus
        If e.NewFocus IsNot Nothing AndAlso TypeOf e.NewFocus Is MySlider Then e.Handled = True '#3854，阻止获得焦点时自动滚动
    End Sub
End Class
