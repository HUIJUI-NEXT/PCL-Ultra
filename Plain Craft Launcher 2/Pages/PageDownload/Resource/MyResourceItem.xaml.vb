Public Class MyResourceItem

#Region "基础属性"
    Public Uuid As Integer = GetUuid()

    '标题
    Public Property Title As String
        Get
            Return LabTitle.Text
        End Get
        Set(value As String)
            If LabTitle.Text = value Then Return
            LabTitle.Text = value
        End Set
    End Property

    '副标题
    Public Property SubTitle As String
        Get
            Return If(LabTitleRaw?.Text, "")
        End Get
        Set(value As String)
            If LabTitleRaw.Text = value Then Return
            LabTitleRaw.Text = value
            LabTitleRaw.Visibility = If(value = "", Visibility.Collapsed, Visibility.Visible)
        End Set
    End Property

    '描述
    Public Property Description As String
        Get
            Return LabInfo.Text
        End Get
        Set(value As String)
            If LabInfo.Text = value Then Return
            LabInfo.Text = value
        End Set
    End Property
    '指向时扩展描述
    Private Sub LabInfo_MouseEnter(sender As Object, e As MouseEventArgs) Handles LabInfo.MouseEnter
        ToolTipInfo.Content = LabInfo.Text
        LabInfo.ToolTip = If(IsTextTrimmed(LabInfo), ToolTipInfo, Nothing)
    End Sub

    'Tag
    Public WriteOnly Property Tags As List(Of String)
        Set(Tags As List(Of String))
            PanTags.Children.Clear()
            PanTags.Visibility = If(Tags.Any(), Visibility.Visible, Visibility.Collapsed)
            For Each TagText In Tags
                Dim BorderTag As New Border With {
                    .Padding = New Thickness(5, 0, 5, 0), .CornerRadius = New CornerRadius(5),
                    .Margin = New Thickness(0, 0, 4, 0), .SnapsToDevicePixels = True}
                BorderTag.SetResourceReference(Border.BackgroundProperty, "UltraProBrushAccentSoft")
                Dim LabTag As New TextBlock With {
                    .Text = TagText, .FontSize = 11}
                LabTag.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushAccent")
                BorderTag.Child = LabTag
                PanTags.Children.Add(BorderTag)
            Next
        End Set
    End Property

#End Region

#Region "点击"

    '触发点击事件
    Public Event Click(sender As Object, e As MouseButtonEventArgs)
    Private Sub Button_MouseUp(sender As Object, e As MouseButtonEventArgs) Handles Me.PreviewMouseLeftButtonUp
        If IsMouseDown AndAlso CanInteraction AndAlso IsEnabled Then
            RaiseEvent Click(sender, e)
            If e.Handled Then Return
            Logger.Info($"按下资源工程列表项：{LabTitle.Text}")
        End If
    End Sub
    Private Sub MyResourceItem_Click(sender As MyResourceItem, e As EventArgs) Handles Me.Click
        '记录当前展开的卡片标题（#2712）
        Dim Titles As New List(Of String)
        If FrmMain.PageCurrent.Page = FormMain.PageType.ResourceDetail Then
            For Each Card As MyCard In FrmDownloadResourceDetail.PanResults.Children
                If Card.Title <> "" AndAlso Not Card.IsSwapped Then Titles.Add(Card.Title)
            Next
            Logger.Info($"记录当前已展开的卡片：{String.Join("、", Titles)}")
        End If
        '打开详情页
        Dim TargetType As ResourceTypes
        Dim TargetInstance As String = Nothing
        Dim TargetLoader As ModLoaders = ModLoaders.None
        If FrmMain.PageCurrent.Page = FormMain.PageType.Download Then
            '从下载页进入
            Select Case FrmMain.PageCurrentSub
                Case FormMain.PageSubType.DownloadMod
                    TargetType = ResourceTypes.Mod
                    TargetInstance = FrmDownloadMod.Content.Loader.Input.GameVersion
                    TargetLoader = FrmDownloadMod.Content.Loader.Input.ModLoaders
                Case FormMain.PageSubType.DownloadPack
                    TargetType = ResourceTypes.ModPack
                    TargetInstance = FrmDownloadPack.Content.Loader.Input.GameVersion
                Case FormMain.PageSubType.DownloadDataPack
                    TargetType = ResourceTypes.DataPack
                    TargetInstance = FrmDownloadDataPack.Content.Loader.Input.GameVersion
                Case FormMain.PageSubType.DownloadResourcePack
                    TargetType = ResourceTypes.ResourcePack
                    TargetInstance = FrmDownloadResourcePack.Content.Loader.Input.GameVersion
                Case FormMain.PageSubType.DownloadShader
                    TargetType = ResourceTypes.Shader
                    TargetInstance = FrmDownloadShader.Content.Loader.Input.GameVersion
            End Select
        Else
            '从详情页进入（查看前置）
            TargetType = ResourceTypes.Any '允许任意类别
            TargetInstance = FrmMain.PageCurrent.Additional(2)
            TargetLoader = FrmMain.PageCurrent.Additional(3)
        End If
        FrmMain.PageChange(New FormMain.PageStackData With {.Page = FormMain.PageType.ResourceDetail,
                           .Additional = {sender.Tag, Titles, TargetInstance, TargetLoader, TargetType}})
    End Sub

    '鼠标点击判定
    Private IsMouseDown As Boolean = False
    Private Sub Button_MouseDown(sender As Object, e As MouseButtonEventArgs) Handles Me.PreviewMouseLeftButtonDown
        If IsMouseOver AndAlso CanInteraction AndAlso IsEnabled Then IsMouseDown = True
    End Sub
    Private Sub Button_MouseLeave(sender As Object, e As Object) Handles Me.MouseLeave, Me.PreviewMouseLeftButtonUp
        IsMouseDown = False
    End Sub

#End Region

#Region "后加载指向背景"

    Private _RectBack As Border = Nothing
    Public ReadOnly Property RectBack As Border
        Get
            If _RectBack Is Nothing Then
                Dim Rect As New Border With {
                    .Name = "RectBack",
                    .CornerRadius = New CornerRadius(9),
                    .BorderThickness = New Thickness(1),
                    .SnapsToDevicePixels = True,
                    .IsHitTestVisible = False,
                    .Opacity = 0
                }
                Rect.SetResourceReference(Border.BackgroundProperty, "UltraProBrushAccentSoft")
                Rect.SetResourceReference(Border.BorderBrushProperty, "UltraProBrushBorder")
                SetColumnSpan(Rect, 999)
                SetRowSpan(Rect, 999)
                Children.Insert(0, Rect)
                _RectBack = Rect
            End If
            Return _RectBack
        End Get
    End Property

#End Region

    Private HoverOpacity As Double
    Private MotionSubscribed As Boolean
    ''' <summary>
    ''' 是否允许交互。目前仅用于 PageDownloadResourceDetail 的顶部栏展示：若关闭碰撞检测，则无法展开 Tooltip。
    ''' </summary>
    Private InteractionEnabled As Boolean = True
    Public Property CanInteraction As Boolean
        Get
            Return InteractionEnabled
        End Get
        Set(value As Boolean)
            If InteractionEnabled = value Then Return
            InteractionEnabled = value
            IsMouseDown = False
            RefreshColor(Me, EventArgs.Empty)
        End Set
    End Property
    Public Sub RefreshColor(sender As Object, e As EventArgs) Handles Me.MouseEnter, Me.MouseLeave, Me.PreviewMouseLeftButtonDown, Me.PreviewMouseLeftButtonUp
        Dim Target = If(CanInteraction AndAlso IsEnabled AndAlso IsMouseOver, If(IsMouseDown, 1.0, 0.75), 0.0)
        If Target = HoverOpacity Then Return
        HoverOpacity = Target
        UltraMotion.ApplyOpacity(RectBack, Target, If(Target = 0, 130, 90))
    End Sub

    Private Sub AvailabilityChanged(sender As Object, e As DependencyPropertyChangedEventArgs) Handles Me.IsEnabledChanged
        IsMouseDown = False
        RefreshColor(Me, EventArgs.Empty)
    End Sub

    Private Sub AttachHover(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If Not MotionSubscribed Then
            AddHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
            MotionSubscribed = True
        End If
        RefreshColor(Me, EventArgs.Empty)
    End Sub

    Private Sub MotionChanged(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() MotionChanged(Me, EventArgs.Empty)))
            Return
        End If
        If Not UltraMotion.Enabled AndAlso _RectBack IsNot Nothing Then
            _RectBack.BeginAnimation(UIElement.OpacityProperty, Nothing)
            _RectBack.Opacity = HoverOpacity
        End If
    End Sub

    Private Sub ResetHover(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        IsMouseDown = False
        HoverOpacity = 0
        If MotionSubscribed Then RemoveHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
        MotionSubscribed = False
        If _RectBack Is Nothing Then Return
        _RectBack.BeginAnimation(UIElement.OpacityProperty, Nothing)
        _RectBack.Opacity = 0
    End Sub

End Class
