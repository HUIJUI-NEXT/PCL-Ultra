Public Class MyCard

    '控件
    Inherits Grid
    Private ReadOnly MainGrid As Grid
    Public ReadOnly Property MainChrome As MyDropShadow
    Private ReadOnly MainBorder As Border
    Private ReadOnly IdleBorderBrush As Brush = New SolidColorBrush(Color.FromArgb(32, 85, 105, 140))
    Public Property BorderChild As UIElement
        Get
            Return MainBorder.Child
        End Get
        Set(value As UIElement)
            MainBorder.Child = value
        End Set
    End Property
    Private _MainTextBlock As TextBlock
    Public Property MainTextBlock As TextBlock
        Get
            Init() '当父级触发 Loaded 时，本卡片可能尚未触发 Loaded（该事件从父级向子级调用），因此这会是 null。手动触发以确保控件已加载。
            Return _MainTextBlock
        End Get
        Set(value As TextBlock)
            _MainTextBlock = value
        End Set
    End Property
    Private _MainSwap As Shapes.Path
    Public Property MainSwap As Shapes.Path
        Get
            Init()
            Return _MainSwap
        End Get
        Set(value As Shapes.Path)
            _MainSwap = value
        End Set
    End Property

    '属性
    Public Uuid As Integer = GetUuid()
    Public ReadOnly Property Inlines As InlineCollection
        Get
            Return MainTextBlock.Inlines
        End Get
    End Property
    Public Property CornerRadius As CornerRadius
        Get
            Return MainChrome.CornerRadius
        End Get
        Set(value As CornerRadius)
            MainChrome.CornerRadius = value
            MainBorder.CornerRadius = value
        End Set
    End Property
    Public Property Title As String
        Get
            Return GetValue(TitleProperty)
        End Get
        Set(value As String)
            SetValue(TitleProperty, value)
            If _MainTextBlock IsNot Nothing Then MainTextBlock.Text = value
        End Set
    End Property
    Public Shared ReadOnly TitleProperty As DependencyProperty = DependencyProperty.Register("Title", GetType(String), GetType(MyCard), New PropertyMetadata("", Sub(sender, e) DirectCast(sender, MyCard).RefreshTitleChrome()))
    Public Property ShowTitleChrome As Boolean
        Get
            Return CBool(GetValue(ShowTitleChromeProperty))
        End Get
        Set(value As Boolean)
            SetValue(ShowTitleChromeProperty, value)
        End Set
    End Property
    Public Shared ReadOnly ShowTitleChromeProperty As DependencyProperty = DependencyProperty.Register("ShowTitleChrome", GetType(Boolean), GetType(MyCard), New PropertyMetadata(True, Sub(sender, e) DirectCast(sender, MyCard).RefreshTitleChrome()))

    Private Sub RefreshTitleChrome()
        If _MainTextBlock Is Nothing Then Return
        _MainTextBlock.Visibility = If(ShowTitleChrome AndAlso Not String.IsNullOrWhiteSpace(Title), Visibility.Visible, Visibility.Collapsed)
    End Sub

    'UI 建立
    Public Sub New()
        UseLayoutRounding = True
        SnapsToDevicePixels = True
        '整张卡片的空白区域也要能命中，否则标题行里没有字形的地方点不动，折叠卡片看起来像坏了。
        Background = Brushes.Transparent
        MainChrome = New MyDropShadow With {
            .Margin = New Thickness(-5, -4, -5, -6 - GetWPFSize(1)), .ShadowRadius = 5, .Opacity = DropShadowIdleOpacity, .CornerRadius = New CornerRadius(14)}
        MainChrome.SetResourceReference(MyDropShadow.ColorProperty, "UltraProShadowColor")
        MainChrome.IsHitTestVisible = False
        Children.Insert(0, MainChrome)
        '沿用上游分离式阴影：正文不进入Effect中间位图。
        MainBorder = New Border With {.Background = New SolidColorBrush(Colors.White), .CornerRadius = New CornerRadius(14), .BorderThickness = New Thickness(1), .BorderBrush = IdleBorderBrush, .IsHitTestVisible = False, .UseLayoutRounding = True, .SnapsToDevicePixels = True}
        Children.Insert(1, MainBorder)
        MainGrid = New Grid
        Children.Add(MainGrid)
        '卡片整体入场由 MyPageRight 负责，避免背景、标题和正文分别移动。

    End Sub
    Private AppearanceSubscribed As Boolean
    Private Sub AttachAppearance(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If Not AppearanceSubscribed Then
            AddHandler UltraAppearance.Changed, AddressOf RefreshAppearance
            AddHandler UltraMotion.MotionPreferenceChanged, AddressOf RefreshMotion
            AppearanceSubscribed = True
        End If
        RefreshAppearance(Me, EventArgs.Empty)
    End Sub
    Private Sub DetachAppearance(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        If AppearanceSubscribed Then
            RemoveHandler UltraAppearance.Changed, AddressOf RefreshAppearance
            RemoveHandler UltraMotion.MotionPreferenceChanged, AddressOf RefreshMotion
        End If
        AppearanceSubscribed = False
        IsCustomMouseDown = False
        IsSwapMouseDown = False
        IsSwapKeyboardDown = False
        AniStop("MyCard Mouse " & Uuid)
        SettleMotion()
    End Sub
    Private Sub RefreshAppearance(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() RefreshAppearance(sender, e)))
            Return
        End If
        '只修改背景笔刷，不降低正文、图标、按钮或自定义 BorderChild 的不透明度。
        If MainBorder.Background Is Nothing Then Return
        If MainBorder.Background.IsFrozen Then MainBorder.Background = MainBorder.Background.Clone()
        Dim Appearance = UltraAppearance.Current
        Dim Surface = TryCast(MainBorder.Background, SolidColorBrush)
        If Surface IsNot Nothing AndAlso Application.Current IsNot Nothing Then
            Dim Key = If(Appearance.MaterialPreset = "graphite", "UltraProBrushSurface", "UltraProBrushSurfaceRaised")
            Surface.Color = DirectCast(Application.Current.Resources(Key), SolidColorBrush).Color
        End If
        MainBorder.Background.Opacity = UltraProDesign.CardGlassOpacity(Appearance)
        CornerRadius = New CornerRadius(Appearance.CardRadius)
        RefreshCardInteraction(False)
    End Sub

    Private Sub RefreshMotion(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() RefreshMotion(sender, e)))
            Return
        End If
        If Not IsLoaded Then Return
        If Not UltraMotion.Enabled Then SettleMotion()
        RefreshAppearance(Me, EventArgs.Empty)
    End Sub

    Private Sub SettleMotion()
        AniStop("MyCard Height " & Uuid)
        AniStop("MyCard Swap " & Uuid)
        If IsHeightAnimating Then Height = ActualUsedHeight
        IsHeightAnimating = False
        If SwapControl IsNot Nothing AndAlso IsSwapped Then SwapControl.Visibility = Visibility.Collapsed
        If _MainSwap IsNot Nothing Then _MainSwap.RenderTransform = New RotateTransform(If(IsSwapped, If(SwapLogoRight, 270, 0), 180))
    End Sub

    Private IsLoad As Boolean = False
    Private Sub Init() Handles Me.Loaded
        If IsLoad Then Return
        IsLoad = True
        '初次加载限定
        If MainTextBlock Is Nothing Then
            MainTextBlock = New TextBlock With {.HorizontalAlignment = HorizontalAlignment.Left, .VerticalAlignment = VerticalAlignment.Top, .Margin = New Thickness(20, 13, 36, 0), .FontWeight = FontWeights.SemiBold, .FontSize = 14, .IsHitTestVisible = False}
            MainTextBlock.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
            MainTextBlock.SetBinding(TextBlock.TextProperty, New Binding("Title") With {.Source = Me, .Mode = BindingMode.OneWay})
            MainGrid.Children.Add(MainTextBlock)
            RefreshTitleChrome()
        End If
        If CanSwap OrElse SwapControl IsNot Nothing Then
            If SwapControl Is Nothing AndAlso Children.Count > 3 Then SwapControl = Children(3)
            MainSwap = New Shapes.Path With {.HorizontalAlignment = HorizontalAlignment.Right, .Stretch = Stretch.Uniform, .Height = 6, .Width = 10, .VerticalAlignment = VerticalAlignment.Top, .Margin = New Thickness(0, 17, 16, 0), .Data = New GeometryConverter().ConvertFromString("M2,4 l-2,2 10,10 10,-10 -2,-2 -8,8 -8,-8 z"), .RenderTransform = New RotateTransform(180), .RenderTransformOrigin = New Point(0.5, 0.5)}
            MainSwap.SetResourceReference(Shapes.Path.FillProperty, "ColorBrush1")
            MainGrid.Children.Add(MainSwap)
            Focusable = True
            KeyboardNavigation.SetIsTabStop(Me, True)
            Automation.AutomationProperties.SetName(Me, If(Title, "可折叠卡片"))
            Automation.AutomationProperties.SetHelpText(Me, "按 Enter 或空格展开或折叠")
        End If
        '改变默认的折叠
        If IsSwapped AndAlso SwapControl IsNot Nothing Then
            MainSwap.RenderTransform = New RotateTransform(If(SwapLogoRight, 270, 0))
            SwapControl.Visibility = Visibility.Collapsed
            '取消由于高度变化被迫触发的高度动画
            Dim RawUseAnimation As Boolean = UseAnimation
            UseAnimation = False
            Height = SwapedHeight
            AniStop("MyCard Height " & Uuid)
            IsHeightAnimating = False
            RunInUi(Sub() UseAnimation = RawUseAnimation, True)
        End If
    End Sub

    '填充
    Private ContentBuilder As Action(Of Panel)
    Public Sub SetContentBuilder(Builder As Action(Of Panel))
        ContentBuilder = Builder
    End Sub
    Public Sub SetContentBuilder(Of T)(Items As IEnumerable(Of T), ItemBuilder As Func(Of T, UIElement))
        SetContentBuilder(
        Sub(Stack)
            For Each Item In Items
                Stack.Children.Add(ItemBuilder(Item))
            Next
            Stack.Children.Add(New FrameworkElement With {.Height = 18})
        End Sub)
    End Sub
    ''' <summary>
    ''' 使用 ContentBuilder 生成卡片内容。
    ''' </summary>
    Public Sub BuildContent()
        If ContentBuilder Is Nothing Then Return
        Dim Stack = TryCast(SwapControl, Panel)
        If Stack Is Nothing Then Return
        Try
            ContentBuilder(Stack)
            ContentBuilder = Nothing
        Catch
            Stack.Children.Clear()
            Throw
        End Try
        TriggerForceResize()
    End Sub

    '动画
    Private Const DropShadowIdleOpacity As Double = 0.07
    Private Const DropShadowHoverOpacity As Double = 0.11
    Public Property HasMouseAnimation As Boolean = True
    Private Sub MyCard_MouseEnter(sender As Object, e As MouseEventArgs) Handles Me.MouseEnter
        RefreshCardInteraction()
    End Sub
    Private Sub MyCard_MouseLeave(sender As Object, e As MouseEventArgs) Handles Me.MouseLeave
        IsCustomMouseDown = False
        IsSwapMouseDown = False
        RefreshCardInteraction()
    End Sub

    Private Sub RefreshCardInteraction(Optional Animate As Boolean = True)
        '子按钮已经绘制自己的焦点，不再给整张父卡片叠加第二圈高亮。
        Dim Focused = IsKeyboardFocused
        Dim Active = IsEnabled AndAlso ((HasMouseAnimation AndAlso IsMouseOver) OrElse Focused)
        Dim TextKey = If(Active, "ColorBrush2", "ColorBrush1")
        Dim Appearance = UltraAppearance.Current
        Dim StrongContrast = UltraProDesign.UsesStrongContrast(Appearance)
        Dim ShadowOpacity = If(StrongContrast, 0, If(Active, DropShadowHoverOpacity, DropShadowIdleOpacity) * Appearance.CardShadow * Appearance.CardOpacity)
        '描边强度由画刷透明度控制，避免小数厚度在不同 DPI 下造成不均匀轮廓。
        Dim IdleThickness = If(StrongContrast OrElse Appearance.CardBorder > 0, 1.0, 0.0)
        MainBorder.BorderThickness = New Thickness(If(Focused, Math.Max(2, IdleThickness), IdleThickness))
        If Focused Then
            MainBorder.SetResourceReference(Border.BorderBrushProperty, "ColorBrush3")
        Else
            MainBorder.SetResourceReference(Border.BorderBrushProperty, "UltraProBrushCardBorder")
        End If
        If Not Animate OrElse Not IsLoaded OrElse AniControlEnabled <> 0 OrElse Not UltraMotion.Enabled Then
            AniStop("MyCard Mouse " & Uuid)
            If _MainTextBlock IsNot Nothing Then _MainTextBlock.SetResourceReference(TextBlock.ForegroundProperty, TextKey)
            If _MainSwap IsNot Nothing Then _MainSwap.SetResourceReference(Shapes.Path.FillProperty, TextKey)
            MainChrome.Opacity = ShadowOpacity
            Return
        End If
        Dim AniList As New List(Of AniData)
        If _MainTextBlock IsNot Nothing Then AniList.Add(AaColor(_MainTextBlock, TextBlock.ForegroundProperty, TextKey, 110))
        If _MainSwap IsNot Nothing Then AniList.Add(AaColor(_MainSwap, Shapes.Path.FillProperty, TextKey, 110))
        '阴影只过渡不透明度。逐帧改颜色会清掉 MyDropShadow 的九宫格渐变缓存。
        If Math.Abs(ShadowOpacity - MainChrome.Opacity) > 0.0001 Then AniList.Add(AaOpacity(MainChrome, ShadowOpacity - MainChrome.Opacity, 140))
        AniStart(AniList, "MyCard Mouse " & Uuid)
    End Sub

    Private Sub MyCard_FocusChanged(sender As Object, e As KeyboardFocusChangedEventArgs) Handles Me.GotKeyboardFocus, Me.LostKeyboardFocus
        If Not IsKeyboardFocusWithin Then IsSwapKeyboardDown = False
        RefreshCardInteraction()
    End Sub

    Private Sub MyCard_EnabledChanged(sender As Object, e As DependencyPropertyChangedEventArgs) Handles Me.IsEnabledChanged
        If Not IsEnabled Then
            IsCustomMouseDown = False
            IsSwapMouseDown = False
            IsSwapKeyboardDown = False
        End If
        RefreshCardInteraction(False)
    End Sub

#Region "高度改变动画"

    ''' <summary>
    ''' 是否启用高度改变动画。
    ''' </summary>
    Public Property UseAnimation As Boolean = True
    Private IsHeightAnimating As Boolean = False
    Private ActualUsedHeight As Double '回滚实际高度（例如 NaN）
    Private Sub MySizeChanged(sender As Object, e As SizeChangedEventArgs) Handles Me.SizeChanged
        If Not UseAnimation OrElse Not UltraMotion.Enabled Then Return
        Dim DeltaHeight As Double = If(IsSwapped, SwapedHeight, e.NewSize.Height) - e.PreviousSize.Height
        '卡片的进入时动画已被页面通用切换动画替代
        If e.PreviousSize.Height = 0 OrElse IsHeightAnimating OrElse Math.Abs(DeltaHeight) < 1 OrElse ActualHeight = 0 Then Return
        StartHeightAnimation(DeltaHeight, e.PreviousSize.Height, False)
    End Sub
    Private Sub StartHeightAnimation(Delta As Double, PreviousHeight As Double, IsLoadAnimation As Boolean)
        If IsHeightAnimating OrElse FrmMain Is Nothing OrElse Not UltraMotion.Enabled Then Return '避免 XAML 设计器出错

        Dim AnimList As New List(Of AniData)
        Dim AbsDelta = Math.Abs(Delta)

        If AbsDelta <= 800 Then
            '短距离，直接使用 150ms 的缓动动画
            AnimList.Add(AaHeight(Me, Delta, 150,, New AniEaseOutFluent(AniEasePower.ExtraStrong)))
        Else
            Dim EaseLength As Integer, EaseTime As Integer
            Dim InitSpeed As Integer '到达缓动区前的初速度
            If Delta < 0 AndAlso AbsDelta - EaseLength > 5000 * 0.1 Then
                '收回距离过长 (>0.1s)，强制以 100ms 完成匀速段，然后让减速段更长
                EaseLength = 200
                EaseTime = 150
                InitSpeed = (AbsDelta - EaseLength) / 0.1
            ElseIf Delta > 0 AndAlso AbsDelta - EaseLength > 5000 * 0.6 Then
                '展开距离过长 (>0.6s)，以 5000 速度展示 300ms 匀速段，剩下的距离全部归入减速段
                InitSpeed = 5000
                EaseLength = AbsDelta - InitSpeed * 0.3
                EaseTime = 400
            Else
                '中程，匀速地快速展开（或收回）
                EaseLength = 150
                EaseTime = 200
                InitSpeed = 4000
            End If
            '匀速段
            AnimList.Add(AaHeight(Me, (AbsDelta - EaseLength) * Math.Sign(Delta),
                (AbsDelta - EaseLength) / InitSpeed * 1000))
            '减速段
            AnimList.Add(AaHeight(Me, EaseLength * Math.Sign(Delta),
                EaseTime,, New AniEaseOutFluentWithInitial(InitSpeed, EaseTime / 1000, EaseLength), True))
        End If

        AnimList.Add(AaCode(
        Sub()
            IsHeightAnimating = False
            Height = ActualUsedHeight
            If IsSwapped AndAlso SwapControl IsNot Nothing Then SwapControl.Visibility = Visibility.Collapsed
        End Sub,, True))
        AniStart(AnimList, "MyCard Height " & Uuid)
        IsHeightAnimating = True
        ActualUsedHeight = If(IsSwapped, SwapedHeight, Height)
        Height = PreviousHeight
    End Sub
    ''' <summary>
    ''' 通知 MyCard，控件内容已改变，需要中断动画并瞬间更新高度。
    ''' </summary>
    Public Sub TriggerForceResize()
        Height = If(IsSwapped, SwapedHeight, Double.NaN)
        AniStop("MyCard Height " & Uuid)
        IsHeightAnimating = False
    End Sub

#End Region

#Region "折叠"

    '若设置了 CanSwap，或 SwapControl 不为空，则判定为会进行折叠
    '这是因为不能直接在 XAML 中设置 SwapControl
    Public SwapControl As FrameworkElement
    Public Property CanSwap As Boolean = False
    ''' <summary>
    ''' 是否已被折叠。
    ''' </summary>
    Public Property IsSwapped As Boolean
        Get
            Return _IsSwapped
        End Get
        Set(value As Boolean)
            If _IsSwapped = value Then Return
            _IsSwapped = value
            If SwapControl Is Nothing Then Return
            '展开
            If Not IsSwapped Then BuildContent()
            '若尚未加载，会在 Loaded 事件中触发无动画的折叠，不需要在这里进行
            If Not IsLoaded Then Return
            '更新样式
            SwapControl.Visibility = Visibility.Visible
            TriggerForceResize()
            UpdateCursorStyle()
            '改变箭头
            If UseAnimation AndAlso UltraMotion.Enabled Then
                AniStart(AaRotateTransform(MainSwap, If(_IsSwapped, If(SwapLogoRight, 270, 0), 180) - CType(MainSwap.RenderTransform, RotateTransform).Angle, 180,, New AniEaseOutFluent(AniEasePower.ExtraStrong)), "MyCard Swap " & Uuid, True)
            Else
                SettleMotion()
            End If
        End Set
    End Property
    Private _IsSwapped As Boolean = False
    <Obsolete("IsSwaped 存在拼写错误，请换用 IsSwapped 属性。")>
    Public Property IsSwaped As Boolean
        Get
            Return GetValue(IsSwapedProperty)
        End Get
        Set(value As Boolean)
            SetValue(IsSwapedProperty, value)
        End Set
    End Property
    Public Shared ReadOnly IsSwapedProperty As DependencyProperty = DependencyProperty.Register("IsSwaped", GetType(Boolean), GetType(MyCard), New PropertyMetadata(False,
    Sub(sender, e) If sender IsNot Nothing AndAlso TypeOf sender Is MyCard Then CType(sender, MyCard).IsSwapped = CType(e.NewValue, Boolean)))

    Public Property SwapLogoRight As Boolean = False
    Private IsSwapMouseDown As Boolean = False '用于触发卡片展开/折叠的 MouseDown
    Private IsSwapKeyboardDown As Boolean
    Private IsCustomMouseDown As Boolean = False '用于触发自定义事件的 MouseDown
    Public Event PreviewSwap(sender As Object, e As RouteEventArgs)
    Public Event Swap(sender As Object, e As RouteEventArgs)
    Public Const SwapedHeight As Integer = 40
    Private Sub MyCard_MouseLeftButtonDown(sender As Object, e As MouseButtonEventArgs) Handles Me.MouseLeftButtonDown
        If Not IsEnabled Then Return
        Dim Pos As Double = Mouse.GetPosition(Me).Y
        If Not IsSwapped AndAlso
            (Pos > If(IsSwapped, SwapedHeight, SwapedHeight - 6) OrElse (Pos = 0 AndAlso Not IsMouseDirectlyOver)) Then Return
        IsCustomMouseDown = True
        If Not IsSwapped AndAlso
            (SwapControl Is Nothing OrElse Pos > If(IsSwapped, SwapedHeight, SwapedHeight - 6) OrElse (Pos = 0 AndAlso Not IsMouseDirectlyOver)) Then Return '检测点击位置；或已经不在可视树上的误判
        IsSwapMouseDown = True
        If Not IsKeyboardFocusWithin Then Focus()
        RefreshCardInteraction()
    End Sub
    Private Sub MyCard_MouseLeftButtonUp() Handles Me.MouseLeftButtonUp
        If Not IsCustomMouseDown Then Return
        IsCustomMouseDown = False
        RaiseCustomEvent() '触发自定义事件

        If Not IsSwapMouseDown Then Return
        IsSwapMouseDown = False
        RefreshCardInteraction()

        Dim Pos As Double = Mouse.GetPosition(Me).Y
        If Not IsSwapped AndAlso
            (SwapControl Is Nothing OrElse Pos > If(IsSwapped, SwapedHeight, SwapedHeight - 6) OrElse (Pos = 0 AndAlso Not IsMouseDirectlyOver)) Then Return '检测点击位置；或已经不在可视树上的误判

        ToggleSwap()
    End Sub

    Private Sub ToggleSwap()
        If Not IsEnabled OrElse SwapControl Is Nothing Then Return
        Dim e = New RouteEventArgs(True)
        RaiseEvent PreviewSwap(Me, e)
        If e.Handled Then
            IsSwapMouseDown = False
            Return
        End If

        IsSwapped = Not IsSwapped
        Logger.Info($"{If(IsSwapped, "折叠卡片", "展开卡片")}{If(Title Is Nothing, "", "：" & Title)}")
        RaiseEvent Swap(Me, e)
    End Sub

    Private Sub MyCard_KeyDown(sender As Object, e As KeyEventArgs) Handles Me.KeyDown
        If Not IsEnabled OrElse SwapControl Is Nothing OrElse e.IsRepeat OrElse e.OriginalSource IsNot Me Then Return
        If e.Key = Key.Escape Then
            IsSwapKeyboardDown = False
            RefreshCardInteraction()
            Return
        End If
        If e.Key <> Key.Enter AndAlso e.Key <> Key.Space Then Return
        e.Handled = True
        If e.Key = Key.Space Then
            IsSwapKeyboardDown = True
            RefreshCardInteraction()
        Else
            RaiseCustomEvent()
            ToggleSwap()
        End If
    End Sub

    Private Sub MyCard_KeyUp(sender As Object, e As KeyEventArgs) Handles Me.KeyUp
        If e.Key <> Key.Space OrElse Not IsSwapKeyboardDown Then Return
        IsSwapKeyboardDown = False
        RefreshCardInteraction()
        e.Handled = True
        If IsKeyboardFocusWithin Then
            RaiseCustomEvent()
            ToggleSwap()
        End If
    End Sub
    Private Sub MyCard_MouseLeave_Swap(sender As Object, e As MouseEventArgs) Handles Me.MouseLeave
        IsSwapMouseDown = False
    End Sub
    Private Sub UpdateCursorStyle() Handles Me.MouseMove
        If _MainSwap Is Nothing Then Cursor = Nothing : Return
        Dim Pos As Double = Mouse.GetPosition(Me).Y
        Cursor = If(MainSwap.Visibility = Visibility.Visible AndAlso (IsSwapped OrElse (Pos <= SwapedHeight - 6 AndAlso Not (Pos = 0 AndAlso Not IsMouseDirectlyOver))),
            Cursors.Hand, Nothing)
    End Sub

#End Region

End Class
Partial Public Module ModAnimation
    Public Sub AniDispose(Control As MyCard, RemoveFromChildren As Boolean, Optional CallBack As ParameterizedThreadStart = Nothing)
        If Not UltraMotion.Enabled Then
            AniStop("MyCard Dispose " & Control.Uuid)
            Control.IsHitTestVisible = False
            If RemoveFromChildren Then
                If Control.Parent IsNot Nothing Then CType(Control.Parent, Object).Children.Remove(Control)
            Else
                Control.Visibility = Visibility.Collapsed
            End If
            If CallBack IsNot Nothing Then CallBack(Control)
            Return
        End If
        If Control.IsHitTestVisible Then
            Control.IsHitTestVisible = False
            AniStart({
                AaScaleTransform(Control, -0.08, 200,, New AniEaseInFluent),
                AaOpacity(Control, -1, 200,, New AniEaseOutFluent),
                AaHeight(Control, -Control.ActualHeight, 150, 100, New AniEaseOutFluent),
                AaCode(
                Sub()
                    If RemoveFromChildren Then
                        If Control.Parent Is Nothing Then Return
                        CType(Control.Parent, Object).Children.Remove(Control)
                    Else
                        Control.Visibility = Visibility.Collapsed
                    End If
                    If CallBack IsNot Nothing Then CallBack(Control)
                End Sub,, True)
            }, "MyCard Dispose " & Control.Uuid)
        Else
            If RemoveFromChildren Then
                If Control.Parent Is Nothing Then Return
                CType(Control.Parent, Object).Children.Remove(Control)
            Else
                Control.Visibility = Visibility.Collapsed
            End If
            If CallBack IsNot Nothing Then CallBack(Control)
        End If
    End Sub
End Module
