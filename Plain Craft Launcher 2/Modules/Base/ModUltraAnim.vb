Imports System.Windows.Media.Animation

''' <summary>
''' PCL Ultra：全局动画令牌。
''' 所有自绘动效统一从这里取时长与缓动，避免每个控件各写一套数字。
''' </summary>
Public Module ModUltraAnim

    '时长梯度（毫秒）
    Public Const Instant As Integer = 80      ' 按下/微反馈
    Public Const Fast As Integer = 120        ' hover、颜色
    Public Const Base As Integer = 200        ' 常规过渡
    Public Const Slow As Integer = 320        ' 入场、位移
    Public Const Dock As Integer = 260        ' 导航滑块
    Public Const Emphasize As Integer = 460   ' 强调/生长

    ''' <summary>标准减速曲线（快进慢出）。</summary>
    Public Function EaseOut(Optional Mode As EasingMode = EasingMode.EaseOut) As IEasingFunction
        Return New CubicEase With {.EasingMode = Mode}
    End Function

    ''' <summary>回弹曲线（用于弹出、吸附）。</summary>
    Public Function EaseBack(Optional Amplitude As Double = 0.35) As IEasingFunction
        Return New BackEase With {.Amplitude = Amplitude, .EasingMode = EasingMode.EaseOut}
    End Function

    ''' <summary>正弦曲线（呼吸、循环）。</summary>
    Public Function EaseSine() As IEasingFunction
        Return New SineEase With {.EasingMode = EasingMode.EaseInOut}
    End Function

    ''' <summary>构造一个淡入/淡出动画。</summary>
    Public Function Fade(ToValue As Double, Ms As Integer, Optional DelayMs As Integer = 0) As DoubleAnimation
        Return New DoubleAnimation(ToValue, TimeSpan.FromMilliseconds(Ms)) With {
            .EasingFunction = EaseOut(),
            .BeginTime = TimeSpan.FromMilliseconds(DelayMs)
        }
    End Function

    ''' <summary>构造一个位移动画（配合 TranslateTransform）。</summary>
    Public Function Slide(ToValue As Double, Ms As Integer, Optional DelayMs As Integer = 0) As DoubleAnimation
        Return New DoubleAnimation(ToValue, TimeSpan.FromMilliseconds(Ms)) With {
            .EasingFunction = EaseOut(),
            .BeginTime = TimeSpan.FromMilliseconds(DelayMs)
        }
    End Function

End Module
