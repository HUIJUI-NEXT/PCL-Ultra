Imports System.Windows
Imports System.Windows.Media
Imports System.Windows.Media.Animation
Imports System.ComponentModel

''' <summary>全局动效令牌。单一入口控制所有新控件动画，关闭动画时仍保持最终状态。</summary>
Public Module UltraMotion
    Private ReducedMotionValue As Boolean
    Private IntensityValue As Double = 1.0
    Public Event MotionPreferenceChanged As EventHandler

    Sub New()
        '只保留一个应用生命周期的系统监听；控件在 Loaded/Unloaded 中订阅本模块事件。
        AddHandler SystemParameters.StaticPropertyChanged, AddressOf SystemPreferenceChanged
    End Sub

    Private Sub SystemPreferenceChanged(sender As Object, e As PropertyChangedEventArgs)
        If e.PropertyName = NameOf(SystemParameters.ClientAreaAnimation) OrElse e.PropertyName = NameOf(SystemParameters.HighContrast) Then
            RaiseEvent MotionPreferenceChanged(Nothing, EventArgs.Empty)
        End If
    End Sub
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
    Public Property Intensity As Double
        Get
            Return IntensityValue
        End Get
        Set(Value As Double)
            Dim Normalized = If(Double.IsNaN(Value) OrElse Double.IsInfinity(Value), 1.0, Math.Max(0, Math.Min(1.5, Value)))
            If IntensityValue = Normalized Then Return
            IntensityValue = Normalized
            RaiseEvent MotionPreferenceChanged(Nothing, EventArgs.Empty)
        End Set
    End Property

    Public ReadOnly Property Enabled As Boolean
        Get
            '系统关闭“在窗口内动画控件”只作为无障碍默认值参考，动效仍由应用内开关决定，否则多数机器上整页切换会完全无动画。
            Return Not ReducedMotion AndAlso Not SystemParameters.HighContrast AndAlso Intensity > 0
        End Get
    End Property

    Public Function Duration(BaseMs As Integer) As TimeSpan
        If Not Enabled Then Return TimeSpan.Zero
        Return TimeSpan.FromMilliseconds(Math.Max(1, Math.Max(0, BaseMs) * Math.Max(0.25, Intensity)))
    End Function

    Public Function EaseOut() As IEasingFunction
        Return New CubicEase With {.EasingMode = EasingMode.EaseOut}
    End Function

    Public Function EaseBack() As IEasingFunction
        Return New BackEase With {.Amplitude = 0.28, .EasingMode = EasingMode.EaseOut}
    End Function

    Public Function Fade([To] As Double, BaseMs As Integer, Optional DelayMs As Integer = 0) As DoubleAnimation
        Return New DoubleAnimation([To], Duration(BaseMs)) With {.EasingFunction = EaseOut(), .BeginTime = TimeSpan.FromMilliseconds(If(Enabled, Math.Max(0, DelayMs), 0))}
    End Function

    Public Function Slide([To] As Double, BaseMs As Integer, Optional DelayMs As Integer = 0) As DoubleAnimation
        Return New DoubleAnimation([To], Duration(BaseMs)) With {.EasingFunction = EaseBack(), .BeginTime = TimeSpan.FromMilliseconds(If(Enabled, Math.Max(0, DelayMs), 0))}
    End Function

    Public Sub ApplyOpacity(Target As UIElement, Value As Double, BaseMs As Integer, Optional DelayMs As Integer = 0)
        If Target Is Nothing Then Return
        Dim FromValue = Target.Opacity
        Target.BeginAnimation(UIElement.OpacityProperty, Nothing)
        Value = If(Double.IsNaN(Value) OrElse Double.IsInfinity(Value), 1.0, Math.Max(0, Math.Min(1, Value)))
        Target.Opacity = Value
        If Enabled AndAlso Target.IsVisible Then
            Dim Animation = Fade(Value, BaseMs, DelayMs)
            Animation.From = FromValue
            Animation.FillBehavior = FillBehavior.Stop
            Target.BeginAnimation(UIElement.OpacityProperty, Animation)
        End If
    End Sub
End Module
