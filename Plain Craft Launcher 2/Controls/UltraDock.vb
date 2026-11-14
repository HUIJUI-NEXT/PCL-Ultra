Imports System.Windows.Media.Animation
Imports System.Windows.Media.Effects

''' <summary>
''' PCL Ultra：顶栏玻璃 Dock。
''' 玻璃滑块 + 逐像素覆盖高亮（滑块盖到哪一段字，哪一段才变色），
''' 支持点击切换、拖动跟手、松手吸附最近项、失败自动回退。
''' </summary>
Public Class UltraDock
    Inherits Border

    ''' <summary>选中项变化（Index 为 0 起始的项序号）。</summary>
    Public Event ItemSelected As EventHandler(Of Integer)

    Private Const DockHeight As Double = 36
    Private Const ItemHeight As Double = 30
    Private Const ItemGap As Double = 4
    Private Const EdgePad As Double = 4
    Private Const DragThreshold As Double = 4
    Private Const ItemPadX As Double = 14

    Private ReadOnly CanvasHost As Canvas
    Private ReadOnly Thumb As Border
    Private ReadOnly ItemList As New List(Of ItemVisual)
    Private ReadOnly SelectedBrush As Brush = New SolidColorBrush(Color.FromRgb(&H17, &H3F, &H6E))
    Private ReadOnly NormalBrush As Brush = New SolidColorBrush(Color.FromArgb(&HEE, 255, 255, 255))
    Private ReadOnly HoverFill As Brush = New SolidColorBrush(Color.FromArgb(&H1C, 255, 255, 255))
    Private _Selected As Integer = 0
    Private _Ready As Boolean
    Private _PressX As Double
    Private _Pressed As Boolean
    Private _Dragging As Boolean
    Private _DragTarget As Integer = -1
    Private _HoverIndex As Integer = -1
    Private _LastTx As Double = Double.NaN
    Private _LastTw As Double = Double.NaN

    Private Class ItemVisual
        Public Host As Border
        Public Overlay As StackPanel
        Public Icon As TextBlock
        Public Label As TextBlock
        Public Index As Integer
        Public Width As Double
    End Class

    Public Sub New()
        Height = DockHeight
        CornerRadius = New CornerRadius(DockHeight / 2)
        BorderThickness = New Thickness(1)
        SnapsToDevicePixels = True
        UseLayoutRounding = True
        Effect = New DropShadowEffect With {
            .BlurRadius = 16,
            .ShadowDepth = 2,
            .Opacity = 0.15,
            .Color = Colors.Black,
            .Direction = 270
        }

        ' 外层玻璃：上亮下淡
        Dim GlassFill As New LinearGradientBrush With {.StartPoint = New Point(0, 0), .EndPoint = New Point(0, 1)}
        GlassFill.GradientStops.Add(New GradientStop(Color.FromArgb(&H3A, 255, 255, 255), 0))
        GlassFill.GradientStops.Add(New GradientStop(Color.FromArgb(&H12, 255, 255, 255), 1))
        Background = GlassFill
        BorderBrush = New SolidColorBrush(Color.FromArgb(&H55, 255, 255, 255))

        CanvasHost = New Canvas With {.Height = DockHeight - 2, .IsHitTestVisible = False}
        Child = CanvasHost

        ' 滑块：多层玻璃（底色渐变 + 顶部高光 + 细描边 + 冷色投影）
        Dim ThumbFill As New LinearGradientBrush With {.StartPoint = New Point(0, 0), .EndPoint = New Point(0, 1)}
        ThumbFill.GradientStops.Add(New GradientStop(Color.FromArgb(&HA8, 255, 255, 255), 0))
        ThumbFill.GradientStops.Add(New GradientStop(Color.FromArgb(&H54, 255, 255, 255), 1))

        Dim GlossFill As New LinearGradientBrush With {.StartPoint = New Point(0, 0), .EndPoint = New Point(0, 1)}
        GlossFill.GradientStops.Add(New GradientStop(Color.FromArgb(&H78, 255, 255, 255), 0))
        GlossFill.GradientStops.Add(New GradientStop(Color.FromArgb(&H00, 255, 255, 255), 1))
        Dim Gloss As New Border With {
            .Height = 8,
            .VerticalAlignment = VerticalAlignment.Top,
            .Margin = New Thickness(1, 1, 1, 0),
            .CornerRadius = New CornerRadius(ItemHeight / 2, ItemHeight / 2, 0, 0),
            .Background = GlossFill,
            .IsHitTestVisible = False
        }

        Thumb = New Border With {
            .Height = ItemHeight,
            .CornerRadius = New CornerRadius(ItemHeight / 2),
            .Background = ThumbFill,
            .BorderBrush = New SolidColorBrush(Color.FromArgb(&HD0, 255, 255, 255)),
            .BorderThickness = New Thickness(1),
            .IsHitTestVisible = False,
            .RenderTransform = New TranslateTransform(),
            .Child = Gloss
        }
        Thumb.Effect = New DropShadowEffect With {
            .BlurRadius = 12,
            .ShadowDepth = 2,
            .Opacity = 0.22,
            .Color = Color.FromRgb(8, 42, 74),
            .Direction = 270
        }
        Canvas.SetTop(Thumb, (DockHeight - 2 - ItemHeight) / 2)
        Canvas.SetLeft(Thumb, 0)
        Panel.SetZIndex(Thumb, 0)
        CanvasHost.Children.Add(Thumb)

        AddHandler PreviewMouseLeftButtonDown, AddressOf OnDown
        AddHandler PreviewMouseMove, AddressOf OnMove
        AddHandler PreviewMouseLeftButtonUp, AddressOf OnUp
        AddHandler LostMouseCapture, AddressOf OnLostCapture
        AddHandler MouseLeave, AddressOf OnLeave
        AddHandler CompositionTarget.Rendering, AddressOf OnRendering
        AddHandler Unloaded, AddressOf OnUnloaded
    End Sub

    Private Sub OnUnloaded(sender As Object, e As RoutedEventArgs)
        RemoveHandler CompositionTarget.Rendering, AddressOf OnRendering
    End Sub

    ''' <summary>是否已成功初始化。</summary>
    Public ReadOnly Property IsReady As Boolean
        Get
            Return _Ready
        End Get
    End Property

    Public ReadOnly Property SelectedIndex As Integer
        Get
            Return _Selected
        End Get
    End Property

    ''' <summary>
    ''' 设置导航项。glyphs 为 Segoe MDL2 兼容字形码位，传入空字符串表示不显示图标。
    ''' </summary>
    Public Sub SetItems(titles As String(), glyphs As String())
        If titles Is Nothing OrElse titles.Length = 0 Then Throw New ArgumentException("导航项为空", NameOf(titles))
        CanvasHost.Children.Clear()
        ItemList.Clear()
        Panel.SetZIndex(Thumb, 0)
        CanvasHost.Children.Add(Thumb)

        Dim X As Double = EdgePad
        For i = 0 To titles.Length - 1
            Dim Glyph As String = ""
            If glyphs IsNot Nothing AndAlso i < glyphs.Length AndAlso Not String.IsNullOrEmpty(glyphs(i)) Then Glyph = glyphs(i)

            ' 白色层（常态）
            Dim Icon As TextBlock = MakeIcon(Glyph, NormalBrush)
            Dim Label As TextBlock = MakeLabel(titles(i), NormalBrush)
            Dim Row As StackPanel = MakeRow(Icon, Label, Glyph)

            ' 深色层（被滑块覆盖的部分才显示）
            Dim DarkIcon As TextBlock = MakeIcon(Glyph, SelectedBrush)
            Dim DarkLabel As TextBlock = MakeLabel(titles(i), SelectedBrush)
            Dim Overlay As StackPanel = MakeRow(DarkIcon, DarkLabel, Glyph)
            Overlay.Visibility = Visibility.Collapsed
            Overlay.IsHitTestVisible = False

            Dim Cell As New Grid
            Cell.Children.Add(Row)
            Cell.Children.Add(Overlay)

            Dim Host As New Border With {
                .Child = Cell,
                .Height = ItemHeight,
                .CornerRadius = New CornerRadius(ItemHeight / 2),
                .Background = Brushes.Transparent,
                .Padding = New Thickness(ItemPadX, 0, ItemPadX, 0),
                .IsHitTestVisible = False,
                .Tag = i
            }
            Host.Measure(New Size(Double.PositiveInfinity, Double.PositiveInfinity))
            Dim W As Double = Math.Max(Host.DesiredSize.Width, 56)
            Host.Width = W

            Canvas.SetLeft(Host, X)
            Canvas.SetTop(Host, (DockHeight - 2 - ItemHeight) / 2)
            Panel.SetZIndex(Host, 10)
            CanvasHost.Children.Add(Host)

            ItemList.Add(New ItemVisual With {
                .Host = Host,
                .Overlay = Overlay,
                .Icon = Icon,
                .Label = Label,
                .Index = i,
                .Width = W
            })
            X += W + ItemGap
        Next

        Dim TotalW As Double = X - ItemGap + EdgePad
        CanvasHost.Width = TotalW
        Me.Width = TotalW + 2
        _Selected = 0
        _Ready = True
        _HoverIndex = -1
        UpdateHoverVisuals()
        MoveThumb(False)
    End Sub

    Private Function MakeIcon(Glyph As String, Br As Brush) As TextBlock
        Dim T As New TextBlock With {
            .FontFamily = New FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            .FontSize = 15,
            .VerticalAlignment = VerticalAlignment.Center,
            .Foreground = Br,
            .Text = Glyph
        }
        TextOptions.SetTextRenderingMode(T, TextRenderingMode.Auto)
        Return T
    End Function

    Private Function MakeLabel(Text As String, Br As Brush) As TextBlock
        Dim T As New TextBlock With {
            .Text = Text,
            .FontSize = 12.5,
            .VerticalAlignment = VerticalAlignment.Center,
            .Foreground = Br,
            .Margin = New Thickness(7, 0, 0, 0)
        }
        TextOptions.SetTextRenderingMode(T, TextRenderingMode.Auto)
        Return T
    End Function

    Private Function MakeRow(Icon As TextBlock, Label As TextBlock, Glyph As String) As StackPanel
        Dim Row As New StackPanel With {.Orientation = Orientation.Horizontal, .VerticalAlignment = VerticalAlignment.Center}
        If Not String.IsNullOrEmpty(Glyph) Then Row.Children.Add(Icon)
        Row.Children.Add(Label)
        Return Row
    End Function

    ''' <summary>选中某一项。Notify 为 False 时不触发 ItemSelected（用于外部同步）。</summary>
    Public Sub SelectItem(Index As Integer, Optional Notify As Boolean = True)
        If Not _Ready OrElse Index < 0 OrElse Index >= ItemList.Count Then Return
        If Index = _Selected AndAlso Thumb.Width > 0 Then Return
        _Selected = Index
        MoveThumb(True)
        If Notify Then RaiseEvent ItemSelected(Me, Index)
    End Sub

    Private Sub UpdateHoverVisuals()
        For Each it In ItemList
            If it.Index = _HoverIndex AndAlso Not _Dragging AndAlso it.Index <> _Selected Then
                it.Host.Background = HoverFill
            Else
                it.Host.Background = Brushes.Transparent
            End If
        Next
    End Sub

    Private Sub MoveThumb(Animate As Boolean)
        If _Selected < 0 OrElse _Selected >= ItemList.Count Then Return
        Dim TargetX As Double = Canvas.GetLeft(ItemList(_Selected).Host)
        Dim TargetW As Double = ItemList(_Selected).Width
        Dim Tf = CType(Thumb.RenderTransform, TranslateTransform)
        If Animate Then
            Dim Ease As New CubicEase With {.EasingMode = EasingMode.EaseOut}
            Tf.BeginAnimation(TranslateTransform.XProperty, New DoubleAnimation(TargetX, TimeSpan.FromMilliseconds(240)) With {.EasingFunction = Ease})
            AnimateWidth(TargetW, Ease)
        Else
            Tf.BeginAnimation(TranslateTransform.XProperty, Nothing)
            Tf.X = TargetX
            Thumb.BeginAnimation(WidthProperty, Nothing)
            Thumb.Width = TargetW
        End If
    End Sub

    Private Sub AnimateWidth(TargetW As Double, Ease As IEasingFunction)
        Dim FromW As Double = If(Double.IsNaN(Thumb.Width) OrElse Thumb.Width <= 0, TargetW, Thumb.Width)
        Thumb.Width = TargetW
        Thumb.BeginAnimation(WidthProperty, New DoubleAnimation(FromW, TargetW, TimeSpan.FromMilliseconds(180)) With {.EasingFunction = Ease})
    End Sub

    ' 每帧把滑块的覆盖范围同步到各项目的深色层
    Private Sub OnRendering(sender As Object, e As EventArgs)
        If Not _Ready OrElse Not IsVisible Then Return
        Dim Tf = CType(Thumb.RenderTransform, TranslateTransform)
        Dim Tx As Double = Tf.X
        Dim Tw As Double = Thumb.Width
        If Math.Abs(Tx - _LastTx) < 0.25 AndAlso Math.Abs(Tw - _LastTw) < 0.25 Then Return
        _LastTx = Tx
        _LastTw = Tw
        UpdateOverlays(Tx, Tw)
    End Sub

    Private Sub UpdateOverlays(Tx As Double, Tw As Double)
        For Each it In ItemList
            Dim L As Double = Canvas.GetLeft(it.Host)
            Dim X0 As Double = Math.Max(Tx, L)
            Dim X1 As Double = Math.Min(Tx + Tw, L + it.Width)
            If X1 - X0 <= 0.5 Then
                it.Overlay.Visibility = Visibility.Collapsed
            Else
                it.Overlay.Visibility = Visibility.Visible
                ' 减去 Host 的左内边距：Overlay 的坐标原点是 Cell 左上（Padding 之后）
                it.Overlay.Clip = New RectangleGeometry(New Rect(X0 - L - ItemPadX, 0, X1 - X0, ItemHeight))
            End If
        Next
    End Sub

    Private Function HitItem(X As Double) As Integer
        For i = 0 To ItemList.Count - 1
            Dim L As Double = Canvas.GetLeft(ItemList(i).Host)
            If X >= L AndAlso X <= L + ItemList(i).Width Then Return i
        Next
        Return -1
    End Function

    Private Function NearestItem(X As Double) As Integer
        Dim Best As Integer = 0
        Dim BestDist As Double = Double.MaxValue
        For i = 0 To ItemList.Count - 1
            Dim C As Double = Canvas.GetLeft(ItemList(i).Host) + ItemList(i).Width / 2
            Dim D As Double = Math.Abs(C - X)
            If D < BestDist Then
                BestDist = D
                Best = i
            End If
        Next
        Return Best
    End Function

    Private Sub OnDown(sender As Object, e As MouseButtonEventArgs)
        If Not _Ready Then Return
        _PressX = e.GetPosition(CanvasHost).X
        _Pressed = True
        _Dragging = False
        _DragTarget = _Selected
        CaptureMouse()
        e.Handled = True
    End Sub

    Private Sub OnMove(sender As Object, e As MouseEventArgs)
        If Not _Ready Then Return
        Dim X As Double = e.GetPosition(CanvasHost).X
        If Not IsMouseCaptured Then
            Dim H As Integer = HitItem(X)
            If H <> _HoverIndex Then
                _HoverIndex = H
                UpdateHoverVisuals()
            End If
            Return
        End If
        If Not _Dragging AndAlso Math.Abs(X - _PressX) > DragThreshold Then _Dragging = True
        If _Dragging Then
            _HoverIndex = -1
            Dim Near As Integer = NearestItem(X)
            If Near <> _DragTarget Then
                _DragTarget = Near
                Thumb.BeginAnimation(WidthProperty, Nothing)
                Thumb.Width = ItemList(Near).Width
            End If
            Dim Tf = CType(Thumb.RenderTransform, TranslateTransform)
            Tf.BeginAnimation(TranslateTransform.XProperty, Nothing)
            Dim MinX As Double = EdgePad
            Dim MaxX As Double = Math.Max(MinX, CanvasHost.Width - Thumb.Width - EdgePad)
            Tf.X = Math.Max(MinX, Math.Min(X - Thumb.Width / 2, MaxX))
            UpdateHoverVisuals()
        End If
        e.Handled = True
    End Sub

    Private Sub OnUp(sender As Object, e As MouseButtonEventArgs)
        If Not _Ready OrElse Not _Pressed Then Return
        Dim X As Double = e.GetPosition(CanvasHost).X
        Dim WasDragging As Boolean = _Dragging
        _Pressed = False
        _Dragging = False
        _DragTarget = -1
        ' 先记下拖动状态再释放捕获：ReleaseMouseCapture 会同步触发 LostMouseCapture，
        ' 若那时 _Dragging 仍为 True 会把滑块弹回旧位置（拖到两端时的“反弹”就是这么来的）
        If IsMouseCaptured Then ReleaseMouseCapture()
        If WasDragging Then
            ' 拖动结束一律吸附最近项，即使指针已经越出 Dock 两端
            SelectItem(NearestItem(X), True)
        Else
            Dim H As Integer = HitItem(X)
            If H >= 0 Then
                SelectItem(H, True)
            Else
                MoveThumb(True)
            End If
        End If
        _HoverIndex = HitItem(X)
        UpdateHoverVisuals()
        e.Handled = True
    End Sub

    Private Sub OnLostCapture(sender As Object, e As MouseEventArgs)
        ' 拖动中意外丢捕获（窗口失焦等）：按“松手”处理，选中离指针最近的项，
        ' 而不是把滑块弹回旧位置——否则用户会觉得“拖到一半被弹回来”
        If _Dragging Then
            _Dragging = False
            _Pressed = False
            Dim Target As Integer = _DragTarget
            _DragTarget = -1
            Try
                Dim X As Double = Mouse.GetPosition(CanvasHost).X
                Target = NearestItem(X)
            Catch
            End Try
            If Target >= 0 AndAlso Target < ItemList.Count Then
                SelectItem(Target, True)
            Else
                UpdateHoverVisuals()
                MoveThumb(True)
            End If
        End If
    End Sub

    Private Sub OnLeave(sender As Object, e As MouseEventArgs)
        If _Dragging Then Return
        If _HoverIndex <> -1 Then
            _HoverIndex = -1
            UpdateHoverVisuals()
        End If
    End Sub
End Class
