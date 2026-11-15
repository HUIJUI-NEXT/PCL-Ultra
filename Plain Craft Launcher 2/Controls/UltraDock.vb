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
    Private ReadOnly SelectedBrush As Brush = New SolidColorBrush(Color.FromRgb(31, 38, 48))
    Private ReadOnly NormalBrush As Brush = New SolidColorBrush(Color.FromArgb(&HEE, 255, 255, 255))
    Private ReadOnly HoverFill As Brush = New SolidColorBrush(Color.FromArgb(&H1C, 255, 255, 255))
    Private _Selected As Integer = 0
    Private _Ready As Boolean
    Private _PressX As Double
    Private _Pressed As Boolean
    Private _Dragging As Boolean
    Private _GrabOffset As Double
    Private _HoverIndex As Integer = -1
    Private _RenderingAttached As Boolean
    Private ReadOnly _MotionClock As New System.Diagnostics.Stopwatch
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
        '文字所在容器不施加阴影，保持小字号边缘清晰。
        Effect = Nothing

        ' 外层玻璃：上亮下淡
        Dim GlassFill As New LinearGradientBrush With {.StartPoint = New Point(0, 0), .EndPoint = New Point(0, 1)}
        GlassFill.GradientStops.Add(New GradientStop(Color.FromArgb(24, 255, 255, 255), 0))
        GlassFill.GradientStops.Add(New GradientStop(Color.FromArgb(12, 255, 255, 255), 1))
        Background = GlassFill
        BorderBrush = New SolidColorBrush(Color.FromArgb(&H55, 255, 255, 255))

        CanvasHost = New Canvas With {.Height = DockHeight - 2, .IsHitTestVisible = False}
        Child = CanvasHost

        ' 滑块：低反差半透明表面，细描边和轻阴影，不叠加亮白高光条。
        Dim ThumbFill As New LinearGradientBrush With {.StartPoint = New Point(0, 0), .EndPoint = New Point(0, 1)}
        ThumbFill.GradientStops.Add(New GradientStop(Color.FromArgb(198, 255, 255, 255), 0))
        ThumbFill.GradientStops.Add(New GradientStop(Color.FromArgb(170, 248, 251, 255), 1))

        Thumb = New Border With {
            .Height = ItemHeight,
            .CornerRadius = New CornerRadius(ItemHeight / 2),
            .Background = ThumbFill,
            .BorderBrush = New SolidColorBrush(Color.FromArgb(&HD0, 255, 255, 255)),
            .BorderThickness = New Thickness(1),
            .IsHitTestVisible = False,
            .RenderTransform = New TranslateTransform(),
            .Child = Nothing
        }
        Thumb.Effect = New DropShadowEffect With {
            .BlurRadius = 5,
            .ShadowDepth = 1,
            .Opacity = 0.10,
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
        AddHandler PreviewKeyDown, AddressOf OnDockKeyDown
        AddHandler Loaded, AddressOf OnLoaded
        AddHandler Unloaded, AddressOf OnUnloaded
        AddHandler IsVisibleChanged, AddressOf OnVisibilityChanged
        AddHandler IsEnabledChanged, AddressOf OnEnabledChanged
        AddHandler GotKeyboardFocus, AddressOf OnFocusChanged
        AddHandler LostKeyboardFocus, AddressOf OnFocusChanged
        Focusable = True
        KeyboardNavigation.SetIsTabStop(Me, True)
        Automation.AutomationProperties.SetName(Me, "顶部导航")
    End Sub

    Private Sub OnLoaded(sender As Object, e As RoutedEventArgs)
        InvalidateOverlay()
        MoveThumb(False)
    End Sub

    Private Sub OnUnloaded(sender As Object, e As RoutedEventArgs)
        CancelInteraction(False)
        StopRendering()
    End Sub

    Private Sub OnVisibilityChanged(sender As Object, e As DependencyPropertyChangedEventArgs)
        If Not IsVisible Then CancelInteraction(False)
        InvalidateOverlay()
        MoveThumb(False)
    End Sub

    Private Sub OnEnabledChanged(sender As Object, e As DependencyPropertyChangedEventArgs)
        If Not IsEnabled Then CancelInteraction(False)
    End Sub

    Private Sub OnFocusChanged(sender As Object, e As KeyboardFocusChangedEventArgs)
        BorderBrush = New SolidColorBrush(Color.FromArgb(If(IsKeyboardFocusWithin, CByte(&HC0), CByte(&H55)), 255, 255, 255))
    End Sub

    Private Sub InvalidateOverlay()
        _LastTx = Double.NaN
        _LastTw = Double.NaN
    End Sub

    Private Sub StartRendering()
        _MotionClock.Restart()
        If _RenderingAttached Then Return
        AddHandler CompositionTarget.Rendering, AddressOf OnRendering
        _RenderingAttached = True
    End Sub

    Private Sub StopRendering()
        If _RenderingAttached Then RemoveHandler CompositionTarget.Rendering, AddressOf OnRendering
        _RenderingAttached = False
        _MotionClock.Reset()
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
        CancelInteraction(False)
        StopRendering()
        Dim PreviousSelection As Integer = _Selected
        CanvasHost.Children.Clear()
        ItemList.Clear()
        InvalidateOverlay()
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
            Overlay.Visibility = Visibility.Visible
            Overlay.Clip = New RectangleGeometry(Rect.Empty)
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
        _Selected = Math.Max(0, Math.Min(PreviousSelection, ItemList.Count - 1))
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
        TextOptions.SetTextFormattingMode(T, TextFormattingMode.Display)
        TextOptions.SetTextRenderingMode(T, TextRenderingMode.Grayscale)
        Return T
    End Function

    Private Function MakeLabel(Text As String, Br As Brush) As TextBlock
        Dim T As New TextBlock With {
            .Text = Text,
            .FontFamily = New FontFamily("Segoe UI, Microsoft YaHei UI"),
            .FontWeight = FontWeights.Medium,
            .FontSize = 13,
            .VerticalAlignment = VerticalAlignment.Center,
            .Foreground = Br,
            .Margin = New Thickness(7, 0, 0, 0)
        }
        TextOptions.SetTextFormattingMode(T, TextFormattingMode.Display)
        TextOptions.SetTextRenderingMode(T, TextRenderingMode.Grayscale)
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
        If Notify AndAlso Not IsItemVisible(Index) Then Return
        Dim Changed As Boolean = Index <> _Selected
        CancelInteraction(False)
        _Selected = Index
        UpdateHoverVisuals()
        MoveThumb(True)
        If Changed AndAlso Notify Then RaiseEvent ItemSelected(Me, Index)
    End Sub

    Public Function IsItemVisible(Index As Integer) As Boolean
        Return Index >= 0 AndAlso Index < ItemList.Count AndAlso ItemList(Index).Host.Visibility = Visibility.Visible
    End Function

    ''' <summary>隐藏项目仍保留逻辑序号，避免 Ultra(10) 等页面被当成视觉下标。</summary>
    Public Sub SetVisibleItems(VisibleItems As Boolean())
        If VisibleItems Is Nothing OrElse VisibleItems.Length <> ItemList.Count Then Throw New ArgumentException("导航可见性数量不匹配", NameOf(VisibleItems))
        Dim Changed As Boolean = False
        For i = 0 To ItemList.Count - 1
            If VisibleItems(i) <> IsItemVisible(i) Then Changed = True
        Next
        If Not Changed Then Return
        CancelInteraction(False)
        For i = 0 To ItemList.Count - 1
            ItemList(i).Host.Visibility = If(VisibleItems(i), Visibility.Visible, Visibility.Collapsed)
        Next
        LayoutItems()
    End Sub

    Public Sub SetItemText(Index As Integer, Text As String)
        If Index < 0 OrElse Index >= ItemList.Count Then Return
        Dim Item = ItemList(Index)
        If Item.Label.Text = Text Then Return
        CancelInteraction(False)
        Item.Label.Text = Text
        CType(Item.Overlay.Children(Item.Overlay.Children.Count - 1), TextBlock).Text = Text
        Item.Host.Width = Double.NaN
        Item.Host.Measure(New Size(Double.PositiveInfinity, ItemHeight))
        Item.Width = Math.Max(Item.Host.DesiredSize.Width, 56)
        Item.Host.Width = Item.Width
        LayoutItems()
    End Sub

    Private Sub LayoutItems()
        Dim X As Double = EdgePad
        For Each Item In ItemList
            If Item.Host.Visibility <> Visibility.Visible Then Continue For
            Canvas.SetLeft(Item.Host, X)
            X += Item.Width + ItemGap
        Next
        CanvasHost.Width = Math.Max(EdgePad * 2, X - ItemGap + EdgePad)
        Width = CanvasHost.Width + 2
        InvalidateOverlay()
        UpdateHoverVisuals()
        MoveThumb(False)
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
        StopRendering()
        If Not _Ready OrElse Thumb Is Nothing Then Return
        If Not IsItemVisible(_Selected) Then
            Thumb.Visibility = Visibility.Collapsed
            For Each Item In ItemList
                Item.Overlay.Clip = New RectangleGeometry(Rect.Empty)
            Next
            Return
        End If
        Thumb.Visibility = Visibility.Visible
        Dim TargetX As Double = Canvas.GetLeft(ItemList(_Selected).Host)
        Dim TargetW As Double = ItemList(_Selected).Width
        Dim Tf = CType(Thumb.RenderTransform, TranslateTransform)
        Dim FromX As Double = Tf.X
        Dim FromW As Double = If(Double.IsNaN(Thumb.Width), TargetW, Thumb.Width)
        Tf.BeginAnimation(TranslateTransform.XProperty, Nothing)
        Thumb.BeginAnimation(WidthProperty, Nothing)
        Tf.X = TargetX
        Thumb.Width = TargetW
        If Animate AndAlso IsLoaded AndAlso IsVisible AndAlso UltraMotion.Enabled Then
            Dim Ease As New CubicEase With {.EasingMode = EasingMode.EaseOut}
            Tf.BeginAnimation(TranslateTransform.XProperty, New DoubleAnimation(FromX, TargetX, TimeSpan.FromMilliseconds(240)) With {.EasingFunction = Ease, .FillBehavior = FillBehavior.Stop})
            Thumb.BeginAnimation(WidthProperty, New DoubleAnimation(FromW, TargetW, TimeSpan.FromMilliseconds(180)) With {.EasingFunction = Ease, .FillBehavior = FillBehavior.Stop})
            StartRendering()
        End If
        InvalidateOverlay()
        UpdateOverlays(Tf.X, Thumb.Width)
    End Sub

    ' 仅在吸附动画播放时订阅全局帧事件；拖动直接刷新，静止/隐藏/卸载均不占帧回调。
    Private Sub OnRendering(sender As Object, e As EventArgs)
        If Not _Ready OrElse Not IsVisible OrElse Not IsLoaded Then
            StopRendering()
            Return
        End If
        Dim Tf = CType(Thumb.RenderTransform, TranslateTransform)
        If Not UltraMotion.Enabled Then
            MoveThumb(False)
            Return
        End If
        Dim Tx As Double = Tf.X
        Dim Tw As Double = Thumb.Width
        If Double.IsNaN(_LastTx) OrElse Math.Abs(Tx - _LastTx) >= 0.01 OrElse Math.Abs(Tw - _LastTw) >= 0.01 Then
            _LastTx = Tx
            _LastTw = Tw
            UpdateOverlays(Tx, Tw)
        End If
        If _MotionClock.ElapsedMilliseconds >= 260 Then
            StopRendering()
            UpdateOverlays(Tf.X, Thumb.Width)
        End If
    End Sub

    Private Sub UpdateOverlays(Tx As Double, Tw As Double)
        If Double.IsNaN(Tx) OrElse Double.IsNaN(Tw) OrElse Tw <= 0 Then Return
        For Each it In ItemList
            If Not IsItemVisible(it.Index) Then
                it.Overlay.Clip = New RectangleGeometry(Rect.Empty)
                Continue For
            End If
            Dim L As Double = Canvas.GetLeft(it.Host)
            If Tx + Tw <= L OrElse Tx >= L + it.Width Then
                it.Overlay.Clip = New RectangleGeometry(Rect.Empty)
            Else
                ' 两层文字始终参与相同布局，裁剪到滑块真实圆角轮廓，避免整项提前变色。
                Dim ContentTop As Double = Math.Max(0, (ItemHeight - it.Overlay.ActualHeight) / 2)
                it.Overlay.Clip = New RectangleGeometry(New Rect(Tx - L - ItemPadX, -ContentTop, Tw, ItemHeight), ItemHeight / 2, ItemHeight / 2)
            End If
        Next
    End Sub

    Private Function HitItem(X As Double) As Integer
        For i = 0 To ItemList.Count - 1
            If Not IsItemVisible(i) Then Continue For
            Dim L As Double = Canvas.GetLeft(ItemList(i).Host)
            If X >= L AndAlso X <= L + ItemList(i).Width Then Return i
        Next
        Return -1
    End Function

    Private Function NearestItem(X As Double) As Integer
        Dim Best As Integer = -1
        Dim BestDist As Double = Double.MaxValue
        For i = 0 To ItemList.Count - 1
            If Not IsItemVisible(i) Then Continue For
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
        If Not _Ready OrElse Not IsEnabled OrElse NearestItem(0) < 0 Then Return
        Focus()
        If Not CaptureMouse() Then Return
        _PressX = e.GetPosition(CanvasHost).X
        _Pressed = True
        _Dragging = False
        Dim Tf = CType(Thumb.RenderTransform, TranslateTransform)
        Dim Tx = Tf.X
        Dim Tw = If(Double.IsNaN(Thumb.Width), ItemList(NearestItem(_PressX)).Width, Thumb.Width)
        _GrabOffset = If(Thumb.Visibility = Visibility.Visible AndAlso _PressX >= Tx AndAlso _PressX <= Tx + Tw, _PressX - Tx, Tw / 2)
        StopRendering()
        Tf.BeginAnimation(TranslateTransform.XProperty, Nothing)
        Thumb.BeginAnimation(WidthProperty, Nothing)
        Tf.X = Tx
        Thumb.Width = Tw
        e.Handled = True
    End Sub

    Private Sub OnMove(sender As Object, e As MouseEventArgs)
        If Not _Ready Then Return
        Dim X As Double = e.GetPosition(CanvasHost).X
        If Not _Pressed Then
            Dim H As Integer = HitItem(X)
            If H <> _HoverIndex Then
                _HoverIndex = H
                UpdateHoverVisuals()
            End If
            Return
        End If
        If Not IsMouseCaptured OrElse e.LeftButton <> MouseButtonState.Pressed Then
            CancelInteraction(True)
            Return
        End If
        If Not _Dragging AndAlso Math.Abs(X - _PressX) > DragThreshold Then _Dragging = True
        If _Dragging Then
            _HoverIndex = -1
            Thumb.Visibility = Visibility.Visible
            Dim Tf = CType(Thumb.RenderTransform, TranslateTransform)
            Dim MaxX As Double = Math.Max(EdgePad, CanvasHost.Width - Thumb.Width - EdgePad)
            Tf.X = Math.Max(EdgePad, Math.Min(X - _GrabOffset, MaxX))
            UpdateOverlays(Tf.X, Thumb.Width)
            UpdateHoverVisuals()
        End If
        e.Handled = True
    End Sub

    Private Sub OnUp(sender As Object, e As MouseButtonEventArgs)
        If Not _Ready OrElse Not _Pressed Then Return
        Dim X As Double = e.GetPosition(CanvasHost).X
        Dim Tf = CType(Thumb.RenderTransform, TranslateTransform)
        Dim Target As Integer = If(_Dragging, NearestItem(Tf.X + Thumb.Width / 2), HitItem(X))
        ' 必须先清理状态，再释放捕获；LostMouseCapture 会同步触发。
        _Pressed = False
        _Dragging = False
        If IsMouseCaptured Then ReleaseMouseCapture()
        If Target >= 0 Then
            SelectItem(Target)
        Else
            MoveThumb(True)
        End If
        _HoverIndex = HitItem(X)
        UpdateHoverVisuals()
        e.Handled = True
    End Sub

    Private Sub CancelInteraction(Animate As Boolean)
        Dim HadInteraction As Boolean = _Pressed OrElse _Dragging
        _Pressed = False
        _Dragging = False
        _HoverIndex = -1
        If IsMouseCaptured Then ReleaseMouseCapture()
        If HadInteraction Then
            UpdateHoverVisuals()
            MoveThumb(Animate)
        End If
    End Sub

    Private Sub OnLostCapture(sender As Object, e As MouseEventArgs)
        ' 失焦、弹窗抢捕获等不等于用户确认，不能擅自切页。
        CancelInteraction(True)
    End Sub

    Private Sub OnDockKeyDown(sender As Object, e As KeyEventArgs)
        If Not _Ready OrElse Not IsEnabled Then Return
        If e.Key = Key.Escape AndAlso _Pressed Then
            CancelInteraction(True)
            e.Handled = True
            Return
        End If
        If _Pressed Then Return
        Dim VisibleIndexes As New List(Of Integer)
        For i = 0 To ItemList.Count - 1
            If IsItemVisible(i) Then VisibleIndexes.Add(i)
        Next
        If VisibleIndexes.Count = 0 Then Return
        Dim Position As Integer = VisibleIndexes.IndexOf(_Selected)
        Select Case e.Key
            Case Key.Home
                Position = 0
            Case Key.End
                Position = VisibleIndexes.Count - 1
            Case Key.Left, Key.Up
                Position = If(Position < 0, VisibleIndexes.Count - 1, Math.Max(0, Position - 1))
            Case Key.Right, Key.Down
                Position = If(Position < 0, 0, Math.Min(VisibleIndexes.Count - 1, Position + 1))
            Case Key.Enter, Key.Space
                Position = Math.Max(0, Position)
            Case Else
                Return
        End Select
        SelectItem(VisibleIndexes(Position))
        e.Handled = True
    End Sub

    Private Sub OnLeave(sender As Object, e As MouseEventArgs)
        If _Dragging Then Return
        If _HoverIndex <> -1 Then
            _HoverIndex = -1
            UpdateHoverVisuals()
        End If
    End Sub
End Class
