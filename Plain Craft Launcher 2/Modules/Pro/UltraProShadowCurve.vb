''' <summary>
''' 卡片阴影的 alpha 曲线。原实现只有 6 个渐层停靠点，线性插值会产生肉眼可见的色带；
''' 这里用单调三次插值（Fritsch–Carlson）穿过同样的锚点，在不改变整体明暗的前提下增加采样密度。
''' </summary>
Public Module UltraProShadowCurve

    ''' <summary>与原 6 段渐层完全相同的锚点。</summary>
    Private ReadOnly Positions As Double() = {0.1, 0.3, 0.5, 0.7, 0.9, 1.0}
    Private ReadOnly Values As Double() = {1.0, 0.74336, 0.38053, 0.12389, 0.02654, 0.0}
    Private ReadOnly Slopes As Double() = BuildSlopes()

    ''' <summary>生成的渐层停靠点数量；25 个足以消除线性分段的色带，又不拖慢画刷创建。</summary>
    Public Const Samples As Integer = 25

    Private Function BuildSlopes() As Double()
        Dim Count = Positions.Length
        Dim Delta(Count - 2) As Double
        For Index = 0 To Count - 2
            Delta(Index) = (Values(Index + 1) - Values(Index)) / (Positions(Index + 1) - Positions(Index))
        Next
        Dim Result(Count - 1) As Double
        Result(0) = Delta(0)
        Result(Count - 1) = Delta(Count - 2)
        For Index = 1 To Count - 2
            If Delta(Index - 1) * Delta(Index) <= 0 Then
                Result(Index) = 0
            Else
                Dim WeightLeft = 2 * (Positions(Index + 1) - Positions(Index)) + (Positions(Index) - Positions(Index - 1))
                Dim WeightRight = (Positions(Index + 1) - Positions(Index)) + 2 * (Positions(Index) - Positions(Index - 1))
                Result(Index) = (WeightLeft + WeightRight) / (WeightLeft / Delta(Index - 1) + WeightRight / Delta(Index))
            End If
        Next
        Return Result
    End Function

    ''' <summary>返回 0~1 渐层位置上的 alpha 比例；分段之间保持单调，不会出现亮环。</summary>
    Public Function AlphaAt(Progress As Double) As Double
        If Double.IsNaN(Progress) OrElse Double.IsInfinity(Progress) Then Return 0
        If Progress <= Positions(0) Then Return 1
        If Progress >= 1 Then Return 0
        Dim Index = 0
        While Index < Positions.Length - 2 AndAlso Progress > Positions(Index + 1)
            Index += 1
        End While
        Dim Span = Positions(Index + 1) - Positions(Index)
        Dim T = (Progress - Positions(Index)) / Span
        Dim T2 = T * T
        Dim T3 = T2 * T
        Dim H00 = 2 * T3 - 3 * T2 + 1
        Dim H10 = T3 - 2 * T2 + T
        Dim H01 = -2 * T3 + 3 * T2
        Dim H11 = T3 - T2
        Dim Alpha = H00 * Values(Index) + H10 * Span * Slopes(Index) + H01 * Values(Index + 1) + H11 * Span * Slopes(Index + 1)
        Return Math.Max(0, Math.Min(1, Alpha))
    End Function

    ''' <summary>生成渐层位置与 alpha 比例的配对，供 MyDropShadow 创建画笔。</summary>
    Public Function CreateSamples() As (Position As Double, Alpha As Double)()
        Dim Result(Samples - 1) As (Position As Double, Alpha As Double)
        For Index = 0 To Samples - 1
            Dim Progress = Positions(0) + (1 - Positions(0)) * Index / (Samples - 1)
            Result(Index) = (Progress, AlphaAt(Progress))
        Next
        Return Result
    End Function
End Module
