''' <summary>
''' 窗口几何的纯计算入口：记忆上次位置，并在显示器被拔掉或分辨率变化后安全回退到主屏居中。
''' 所有参数均为 DIP，便于离屏测试复用与真实窗口相同的规则。
''' </summary>
Public Module UltraProWindowGeometry

    ''' <summary>尚未保存过位置时使用的哨兵值。</summary>
    Public Const Unset As Integer = Integer.MinValue

    ''' <summary>至少要有这么多像素落在虚拟桌面内，才认为窗口“找得回来”。</summary>
    Public Const MinimumVisibleWidth As Double = 160
    Public Const MinimumVisibleHeight As Double = 96

    ''' <summary>
    ''' 计算窗口左上角。位置无效、显示器消失或窗口几乎完全离屏时，回退到工作区居中。
    ''' </summary>
    Public Function Resolve(Left As Integer, Top As Integer, Width As Double, Height As Double,
                            VirtualLeft As Double, VirtualTop As Double, VirtualWidth As Double, VirtualHeight As Double,
                            WorkLeft As Double, WorkTop As Double, WorkWidth As Double, WorkHeight As Double) As Point
        Dim SafeWidth = If(Double.IsNaN(Width) OrElse Double.IsInfinity(Width), 0.0, Math.Max(0, Width))
        Dim SafeHeight = If(Double.IsNaN(Height) OrElse Double.IsInfinity(Height), 0.0, Math.Max(0, Height))
        If Left = Unset OrElse Top = Unset Then Return CenterInWorkArea(SafeWidth, SafeHeight, WorkLeft, WorkTop, WorkWidth, WorkHeight)
        Dim VisibleWidth = Math.Min(Left + SafeWidth, VirtualLeft + VirtualWidth) - Math.Max(Left, VirtualLeft)
        Dim VisibleHeight = Math.Min(Top + SafeHeight, VirtualTop + VirtualHeight) - Math.Max(Top, VirtualTop)
        If VisibleWidth < MinimumVisibleWidth OrElse VisibleHeight < MinimumVisibleHeight Then
            Return CenterInWorkArea(SafeWidth, SafeHeight, WorkLeft, WorkTop, WorkWidth, WorkHeight)
        End If
        '标题栏不能被虚拟桌面上沿裁掉，否则用户无法拖动窗口。
        Dim SafeTop = Math.Max(Top, VirtualTop)
        Return New Point(Left, SafeTop)
    End Function

    Private Function CenterInWorkArea(Width As Double, Height As Double,
                                      WorkLeft As Double, WorkTop As Double, WorkWidth As Double, WorkHeight As Double) As Point
        Return New Point(Math.Round(WorkLeft + Math.Max(0, (WorkWidth - Width) / 2)),
                         Math.Round(WorkTop + Math.Max(0, (WorkHeight - Height) / 2)))
    End Function

    ''' <summary>位置是否与当前保存值不同；用于避免拖动过程中重复写设置。</summary>
    Public Function ShouldPersist(Left As Double, Top As Double, SavedLeft As Integer, SavedTop As Integer) As Boolean
        If Double.IsNaN(Left) OrElse Double.IsInfinity(Left) OrElse Double.IsNaN(Top) OrElse Double.IsInfinity(Top) Then Return False
        Return CInt(Math.Round(Left)) <> SavedLeft OrElse CInt(Math.Round(Top)) <> SavedTop
    End Function
End Module
