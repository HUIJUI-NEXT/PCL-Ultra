Imports System.Windows
Imports System.Windows.Media
Imports System.Windows.Media.Animation

''' <summary>全局动效令牌。单一入口控制所有新控件动画，关闭动画时仍保持最终状态。</summary>
Public Module UltraMotion
    Private ReducedMotionValue As Boolean
    Public Event MotionPreferenceChanged As EventHandler
    Public Property ReducedMotion As Boolean
        Get
            Return ReducedMotionValue
        End Get
        Set(Value As Boolean)
            If ReducedMotionValue = Value Then Return
            ReducedMotionValue = Value
            RaiseEvent MotionPreferenceChanged(Nothing, EventArgs.Empty)
        End Set
    End Property
    Public Property Intensity As Double = 1.0

    Public ReadOnly Property Enabled As Boolean
        Get
            Return Not ReducedMotion AndAlso SystemParameters.ClientAreaAnimation AndAlso Intensity > 0
        End Get
    End Property

    Public Function Duration(BaseMs As Integer) As TimeSpan
        If Not Enabled Then Return TimeSpan.Zero
        Return TimeSpan.FromMilliseconds(Math.Max(1, BaseMs * Math.Max(0.25, Math.Min(1.5, Intensity))))
    End Function

    Public Function EaseOut() As IEasingFunction
        Return New CubicEase With {.EasingMode = EasingMode.EaseOut}
    End Function

    Public Function EaseBack() As IEasingFunction
        Return New BackEase With {.Amplitude = 0.28, .EasingMode = EasingMode.EaseOut}
    End Function

    Public Function Fade([To] As Double, BaseMs As Integer, Optional DelayMs As Integer = 0) As DoubleAnimation
        Return New DoubleAnimation([To], Duration(BaseMs)) With {.EasingFunction = EaseOut(), .BeginTime = TimeSpan.FromMilliseconds(If(Enabled, DelayMs, 0))}
    End Function

    Public Function Slide([To] As Double, BaseMs As Integer, Optional DelayMs As Integer = 0) As DoubleAnimation
        Return New DoubleAnimation([To], Duration(BaseMs)) With {.EasingFunction = EaseBack(), .BeginTime = TimeSpan.FromMilliseconds(If(Enabled, DelayMs, 0))}
    End Function

    Public Sub ApplyOpacity(Target As UIElement, Value As Double, BaseMs As Integer, Optional DelayMs As Integer = 0)
        If Target Is Nothing Then Return
        Target.BeginAnimation(UIElement.OpacityProperty, Nothing)
        If Not Enabled Then Target.Opacity = Value Else Target.BeginAnimation(UIElement.OpacityProperty, Fade(Value, BaseMs, DelayMs))
    End Sub
End Module
