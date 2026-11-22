Imports System
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

''' <summary>
''' 六顶点表面，保留 Border 的内容和布局 API。几何按尺寸缓存；不创建逐帧监听。
''' HexCut 是左右端点到上、下水平边起点的距离，而不是圆角半径。
''' </summary>
Public Class UltraHexSurface
    Inherits Border

    Public Shared ReadOnly HexCutProperty As DependencyProperty = DependencyProperty.Register(
        NameOf(HexCut), GetType(Double), GetType(UltraHexSurface),
        New FrameworkPropertyMetadata(24.0, FrameworkPropertyMetadataOptions.AffectsRender, AddressOf ShapeChanged, AddressOf CoerceCut))
    Public Shared ReadOnly ClipContentProperty As DependencyProperty = DependencyProperty.Register(
        NameOf(ClipContent), GetType(Boolean), GetType(UltraHexSurface),
        New FrameworkPropertyMetadata(True, AddressOf ShapeChanged))
    Private CachedSize As Size
    Private CachedCut As Double = -1
    Private Outline As StreamGeometry
    Private ContentClip As StreamGeometry

    Public Property HexCut As Double
        Get
            Return CDbl(GetValue(HexCutProperty))
        End Get
        Set(Value As Double)
            SetValue(HexCutProperty, Value)
        End Set
    End Property
    Public Property ClipContent As Boolean
        Get
            Return CBool(GetValue(ClipContentProperty))
        End Get
        Set(Value As Boolean)
            SetValue(ClipContentProperty, Value)
        End Set
    End Property

    Public Sub New()
        SnapsToDevicePixels = True
        UseLayoutRounding = True
    End Sub

    Private Shared Function CoerceCut(Target As DependencyObject, Value As Object) As Object
        Dim Number = CDbl(Value)
        Return If(Double.IsNaN(Number) OrElse Double.IsInfinity(Number), 24.0, Math.Max(0, Math.Min(100, Number)))
    End Function

    Private Shared Sub ShapeChanged(Target As DependencyObject, e As DependencyPropertyChangedEventArgs)
        Dim Surface = DirectCast(Target, UltraHexSurface)
        Surface.Outline = Nothing
        Surface.RefreshGeometry()
        Surface.InvalidateVisual()
    End Sub

    Protected Overrides Sub OnRenderSizeChanged(SizeInfo As SizeChangedInfo)
        MyBase.OnRenderSizeChanged(SizeInfo)
        RefreshGeometry()
    End Sub

    ''' <summary>公开的纯几何入口，供原生WPF模板与边界测试共用。</summary>
    Public Shared Function CreateGeometry(Width As Double, Height As Double, Cut As Double, Optional Inset As Double = 0) As StreamGeometry
        Dim Geometry As New StreamGeometry
        If Double.IsNaN(Width) OrElse Double.IsInfinity(Width) OrElse Double.IsNaN(Height) OrElse Double.IsInfinity(Height) OrElse Width <= 0 OrElse Height <= 0 Then
            Geometry.Freeze() : Return Geometry
        End If
        Inset = If(Double.IsNaN(Inset) OrElse Double.IsInfinity(Inset), 0, Math.Max(0, Math.Min(Math.Min(Width, Height) / 2, Inset)))
        Dim Left = Inset, Top = Inset, Right = Math.Max(Inset, Width - Inset), Bottom = Math.Max(Inset, Height - Inset)
        Cut = If(Double.IsNaN(Cut) OrElse Double.IsInfinity(Cut), 24, Math.Max(0, Cut))
        Cut = Math.Min(Cut, Math.Min((Right - Left) / 3, (Bottom - Top) / 2))
        Using Context = Geometry.Open()
            Context.BeginFigure(New Point(Left + Cut, Top), True, True)
            Context.LineTo(New Point(Right - Cut, Top), True, False)
            Context.LineTo(New Point(Right, (Top + Bottom) / 2), True, False)
            Context.LineTo(New Point(Right - Cut, Bottom), True, False)
            Context.LineTo(New Point(Left + Cut, Bottom), True, False)
            Context.LineTo(New Point(Left, (Top + Bottom) / 2), True, False)
        End Using
        Geometry.Freeze()
        Return Geometry
    End Function

    Private Sub RefreshGeometry()
        Dim PreviousClip = ContentClip
        If Outline Is Nothing OrElse CachedSize <> RenderSize OrElse CachedCut <> HexCut Then
            CachedSize = RenderSize : CachedCut = HexCut
            Outline = CreateGeometry(RenderSize.Width, RenderSize.Height, HexCut, 0.5)
            ContentClip = CreateGeometry(RenderSize.Width, RenderSize.Height, HexCut)
        End If
        If ClipContent Then
            Clip = ContentClip
        ElseIf Object.ReferenceEquals(Clip, PreviousClip) OrElse Object.ReferenceEquals(Clip, ContentClip) Then
            ClearValue(ClipProperty)
        End If
    End Sub

    Protected Overrides Sub OnRender(Context As DrawingContext)
        RefreshGeometry()
        Dim Thickness = Math.Max(Math.Max(BorderThickness.Left, BorderThickness.Top), Math.Max(BorderThickness.Right, BorderThickness.Bottom))
        Dim Stroke As Pen = Nothing
        If BorderBrush IsNot Nothing AndAlso Thickness > 0 Then Stroke = New Pen(BorderBrush, Thickness)
        Context.DrawGeometry(Background, Stroke, Outline)
    End Sub

    Protected Overrides Function HitTestCore(Parameters As PointHitTestParameters) As HitTestResult
        RefreshGeometry()
        If ContentClip IsNot Nothing AndAlso ContentClip.FillContains(Parameters.HitPoint) Then Return New PointHitTestResult(Me, Parameters.HitPoint)
        Return Nothing
    End Function
End Class
