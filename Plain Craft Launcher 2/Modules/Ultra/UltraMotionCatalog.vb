Imports System.Windows.Media.Animation

''' <summary>12 种入场方式 × 10 档节奏，共 120 个预设组合，不是 120 种独立算法。</summary>
Public Module UltraMotionCatalog
    Public ReadOnly Styles As String() = {"淡入", "上浮", "下落", "左入", "右入", "轻缩放", "回弹缩放", "横向展开", "纵向展开", "左斜入", "右斜入", "微旋归位"}
    Public Const Count As Integer = 120
    Private ReadOnly PlaybackOwnerProperty As DependencyProperty = DependencyProperty.RegisterAttached("PlaybackOwner", GetType(Object), GetType(UltraMotionCatalog))

    Public Function PresetName(Index As Integer) As String
        Index = Math.Max(0, Math.Min(Count - 1, Index))
        Return Styles(Index \ 10) & " · 节奏 " & (Index Mod 10 + 1)
    End Function

    ''' <summary>只用于由调用方独占变换的视觉容器；不会覆盖业务控件的 RenderTransform。</summary>
    Public Sub Play(Target As FrameworkElement, Index As Integer, Optional Delay As Integer = 0)
        If Target Is Nothing Then Return
        Target.ClearValue(PlaybackOwnerProperty)
        Target.BeginAnimation(UIElement.OpacityProperty, Nothing)
        Target.Opacity = 1
        Target.RenderTransform = Transform.Identity
        If Not UltraMotion.Enabled OrElse Not Target.IsVisible Then Return
        Index = Math.Max(0, Math.Min(Count - 1, Index))
        Dim Style = Index \ 10
        Dim Duration = UltraMotion.Duration(140 + (Index Mod 10) * 32)
        '每个预设最多使用一种变换；淡入不需要为三种未使用的变换建组。
        Dim Scale As ScaleTransform = Nothing
        Dim Move As TranslateTransform = Nothing
        Dim Rotate As RotateTransform = Nothing
        Dim OwnedTransform As Transform = Transform.Identity
        Select Case Style
            Case 1 To 4, 9, 10
                Move = New TranslateTransform
                OwnedTransform = Move
            Case 5 To 8
                Scale = New ScaleTransform(1, 1)
                OwnedTransform = Scale
            Case 11
                Rotate = New RotateTransform
                OwnedTransform = Rotate
        End Select
        If Style <> 0 Then
            Target.RenderTransformOrigin = New Point(0.5, 0.5)
            Target.RenderTransform = OwnedTransform
        End If
        Dim Ease As IEasingFunction = If(Style = 6, UltraMotion.EaseBack(), UltraMotion.EaseOut())
        Dim Animate As Action(Of Animatable, DependencyProperty, Double, Double) =
            Sub(ObjectToAnimate, Prop, StartValue, EndValue)
                ObjectToAnimate.BeginAnimation(Prop, New DoubleAnimation(StartValue, EndValue, Duration) With {.EasingFunction = Ease, .BeginTime = TimeSpan.FromMilliseconds(Math.Min(240, Math.Max(0, Delay))), .FillBehavior = FillBehavior.Stop})
            End Sub
        '延迟阶段保持透明；零时刻关键帧避免先显示一帧再突然消失。
        Dim DelayMs = Math.Min(240, Math.Max(0, Delay))
        Dim Fade As New DoubleAnimationUsingKeyFrames With {.FillBehavior = FillBehavior.Stop}
        Fade.KeyFrames.Add(New DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)))
        Fade.KeyFrames.Add(New DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(DelayMs))))
        Fade.KeyFrames.Add(New EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(DelayMs) + Duration)) With {.EasingFunction = UltraMotion.EaseOut()})
        Target.SetValue(PlaybackOwnerProperty, Fade)
        AddHandler Fade.Completed,
            Sub(sender, e)
                '只清理这一轮仍持有的变换；旧动画回调不能覆盖新入场或退出动画。
                If Not Object.ReferenceEquals(Target.GetValue(PlaybackOwnerProperty), Fade) Then Return
                Target.ClearValue(PlaybackOwnerProperty)
                If Not Object.ReferenceEquals(Target.RenderTransform, OwnedTransform) Then Return
                Target.RenderTransform = Transform.Identity
                Target.BeginAnimation(UIElement.OpacityProperty, Nothing)
                Target.Opacity = 1
            End Sub
        Target.BeginAnimation(UIElement.OpacityProperty, Fade)
        Select Case Style
            Case 1 : Animate(Move, TranslateTransform.YProperty, 12, 0)
            Case 2 : Animate(Move, TranslateTransform.YProperty, -10, 0)
            Case 3 : Animate(Move, TranslateTransform.XProperty, -16, 0)
            Case 4 : Animate(Move, TranslateTransform.XProperty, 16, 0)
            Case 5, 6
                Animate(Scale, ScaleTransform.ScaleXProperty, 0.96, 1)
                Animate(Scale, ScaleTransform.ScaleYProperty, 0.96, 1)
            Case 7 : Animate(Scale, ScaleTransform.ScaleXProperty, 0.94, 1)
            Case 8 : Animate(Scale, ScaleTransform.ScaleYProperty, 0.94, 1)
            Case 9, 10
                Animate(Move, TranslateTransform.XProperty, If(Style = 9, -12, 12), 0)
                Animate(Move, TranslateTransform.YProperty, 8, 0)
            Case 11 : Animate(Rotate, RotateTransform.AngleProperty, -1.2, 0)
        End Select
    End Sub
End Module
