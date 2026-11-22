Imports System.Windows.Controls.Primitives
Imports System.Windows.Threading

Public Class PageSelectRight
    Private Shared ReadOnly Categories As McInstanceCardType() = {
        McInstanceCardType.Star, McInstanceCardType.OriginalLike, McInstanceCardType.API,
        McInstanceCardType.Rubbish, McInstanceCardType.Fool, McInstanceCardType.Error, McInstanceCardType.Hidden}

    ''' <summary>是否只显示隐藏实例。保留主窗口 F11 切换入口。</summary>
    Public ShowHidden As Boolean
    Private CompactMode As Boolean = True
    Private ResultNames As New List(Of String)
    Private WithEvents SearchDelay As New DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(160)}
    Private LibrarySubscribed As Boolean
    Private PauseLibraryFilters As Boolean
    Private LastLibraryIconInstance As McInstance
    Private LastLibraryIconSource As String

    Private Class LibraryEntry
        Public ReadOnly Instance As McInstance
        Public ReadOnly Category As String

        Public Sub New(Target As McInstance, CategoryName As String)
            Instance = Target
            Category = CategoryName
        End Sub
    End Class

    Private Sub LoaderInit() Handles Me.Initialized
        PageLoaderInit(Load, PanLoad, PanAllBack, Nothing, McInstanceListLoader, AddressOf McInstanceListUI, AutoRun:=False)
    End Sub

    Private Sub Load_Click(sender As Object, e As MouseButtonEventArgs) Handles Load.Click
        If McInstanceListLoader.State = LoadState.Failed Then ForceRefreshLibrary()
    End Sub

    Private Sub PageSelectRight_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If ComboSort.Items.Count = 0 Then
            ComboSort.Items.Add("按分类")
            ComboSort.Items.Add("名称升序")
            ComboSort.Items.Add("名称降序")
            ComboSort.Items.Add("Minecraft 版本")
            ComboSort.SelectedIndex = 0
        End If
        If ComboFilter.Items.Count = 0 Then
            For Each Caption In {"全部实例", "仅收藏", "模组实例", "原版与快照", "需要检查"}
                ComboFilter.Items.Add(Caption)
            Next
            ComboFilter.SelectedIndex = 0
        End If
        If Not LibrarySubscribed Then
            AddHandler SelectedInstanceChanged, AddressOf LibrarySelectionChanged
            LibrarySubscribed = True
        End If
        LoaderFolderRun(McInstanceListLoader, McFolderSelected, LoaderFolderRunType.RunOnUpdated, MaxDepth:=1, ExtraPath:="versions\")
        If McInstanceListLoader.State = LoadState.Finished Then RenderLibrary()
    End Sub

    Private Sub LibraryUnloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        SearchDelay.Stop()
        If Not LibrarySubscribed Then Return
        RemoveHandler SelectedInstanceChanged, AddressOf LibrarySelectionChanged
        LibrarySubscribed = False
    End Sub

    Private Sub LibrarySelectionChanged(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() LibrarySelectionChanged(sender, e)))
            Return
        End If
        UpdateSelectionSummary()
    End Sub

    Private Sub UpdateSelectionSummary()
        If LabLibrarySelection Is Nothing Then Return
        Dim Selected = McInstanceSelected
        LabLibrarySelection.Text = If(Selected Is Nothing, "尚未选择实例", Selected.Name)
        LabSelectedVersion.Text = If(Selected Is Nothing, "从下方实例列表中选择。", "当前实例 · " & UltraProWorkspaceUi.VersionCaption(Selected) & " · " & UltraProWorkspaceUi.LoaderCaption(Selected))
        Dim IconSource = Selected?.Logo
        If PanLibraryIcon.Children.Count = 0 OrElse Not Object.ReferenceEquals(Selected, LastLibraryIconInstance) OrElse Not String.Equals(IconSource, LastLibraryIconSource, StringComparison.Ordinal) Then
            PanLibraryIcon.Children.Clear()
            PanLibraryIcon.Children.Add(UltraProWorkspaceUi.InstanceIcon(Selected, 40))
            LastLibraryIconInstance = Selected
            LastLibraryIconSource = IconSource
        End If
        BtnSelectedSettings.IsEnabled = UltraProWorkspaceUi.CanManage(Selected)
        BtnSelectedFolder.IsEnabled = Selected IsNot Nothing
    End Sub

    Private Sub McInstanceListUI(Loader As LoaderTask(Of String, Integer))
        RenderLibrary()
    End Sub

    Private Sub UpdateLibrarySearchHint()
        If LabLibrarySearchHint Is Nothing OrElse SearchBox Is Nothing Then Return
        LabLibrarySearchHint.Visibility = If(SearchBox.Text.Length = 0, Visibility.Visible, Visibility.Collapsed)
    End Sub

    Private Sub LibraryFilterChanged(sender As Object, e As RoutedEventArgs) Handles SearchBox.TextChanged, ComboSort.SelectionChanged, ComboFilter.SelectionChanged
        UpdateLibrarySearchHint()
        If PauseLibraryFilters OrElse Not IsLoaded OrElse McInstanceListLoader.State <> LoadState.Finished Then Return
        SearchDelay.Stop()
        If sender Is SearchBox Then
            SearchDelay.Start()
        Else
            RenderLibrary()
        End If
    End Sub

    Private Sub SearchDelay_Tick(sender As Object, e As EventArgs) Handles SearchDelay.Tick
        SearchDelay.Stop()
        If IsLoaded AndAlso McInstanceListLoader.State = LoadState.Finished Then RenderLibrary()
    End Sub

    Private Sub SearchKeyDown(sender As Object, e As KeyEventArgs) Handles SearchBox.KeyDown
        If e.Key = Key.Escape AndAlso SearchBox.Text.Length > 0 Then
            ClearLibraryQuery()
            e.Handled = True
        ElseIf e.Key = Key.Enter Then
            SearchDelay.Stop()
            RenderLibrary()
            e.Handled = True
        End If
    End Sub

    Private Sub LibraryPreviewKeyDown(sender As Object, e As KeyEventArgs) Handles Me.PreviewKeyDown
        If e.Key <> Key.F OrElse Keyboard.Modifiers <> ModifierKeys.Control OrElse Not SearchBox.IsVisible Then Return
        SearchBox.Focus()
        SearchBox.SelectAll()
        e.Handled = True
    End Sub

    Private Sub BtnClearLibraryQuery_Click(sender As Object, e As RoutedEventArgs) Handles BtnClearLibraryQuery.Click
        ClearLibraryQuery()
    End Sub

    Private Sub ClearLibraryQuery()
        SearchBox.Focus()
        SearchBox.Clear()
        SearchDelay.Stop()
        If McInstanceListLoader.State = LoadState.Finished Then RenderLibrary()
    End Sub

    Private Sub BtnView_Click(sender As Object, e As RoutedEventArgs) Handles BtnViewGrid.Click, BtnViewCompact.Click
        Dim UseCompact = sender Is BtnViewCompact
        If CompactMode = UseCompact Then Return
        CompactMode = UseCompact
        RenderLibrary()
    End Sub

    Private Sub BtnToggleHidden_Click(sender As Object, e As RoutedEventArgs) Handles BtnToggleHidden.Click
        ShowHidden = Not ShowHidden
        RenderLibrary()
    End Sub

    Private Sub BtnRefreshLibrary_Click(sender As Object, e As RoutedEventArgs) Handles BtnRefreshLibrary.Click
        ForceRefreshLibrary()
    End Sub

    Friend Shared Sub ForceRefreshLibrary()
        McInstanceListForceRefresh = True
        LoaderFolderRun(McInstanceListLoader, McFolderSelected, LoaderFolderRunType.ForceRun, MaxDepth:=1, ExtraPath:="versions\")
    End Sub

    Friend Shared Sub ToggleFavorite(Instance As McInstance)
        If Instance Is Nothing OrElse McInstanceLock.IsLocked(Instance) Then Return
        Dim NewValue = Not Instance.IsStar
        WriteIni(Instance.PathVersion & "PCL\Setup.ini", "IsStar", NewValue)
        Instance.IsStar = NewValue
        If McInstanceSelected IsNot Nothing AndAlso PathUtils.IsSame(McInstanceSelected.PathVersion, Instance.PathVersion) Then McInstanceSelected.IsStar = NewValue
        ForceRefreshLibrary()
        FrmLaunchRight?.RefreshProIdentity()
    End Sub

    Private Sub BtnClearSearch_Click(sender As Object, e As RoutedEventArgs) Handles BtnClearSearch.Click, BtnResetToolbar.Click
        PauseLibraryFilters = True
        Try
            SearchBox.Clear()
            ComboFilter.SelectedIndex = 0
        Finally
            PauseLibraryFilters = False
        End Try
        SearchDelay.Stop()
        RenderLibrary()
        SearchBox.Focus()
    End Sub

    Private Sub BtnImportFolder_Click(sender As Object, e As RoutedEventArgs) Handles BtnImportFolder.Click
        FrmSelectLeft?.Add_Click()
    End Sub

    Private Sub BtnCopyResults_Click(sender As Object, e As RoutedEventArgs) Handles BtnCopyResults.Click
        If ResultNames.Count = 0 Then Return
        Try
            Clipboard.SetText(String.Join(Environment.NewLine, ResultNames))
            Hint($"已复制 {ResultNames.Count} 个实例的名称。", HintType.Green)
        Catch ex As System.Runtime.InteropServices.ExternalException
            Hint("剪贴板暂不可用，请稍后再试。", HintType.Red)
        End Try
    End Sub

    Private Sub BtnFilterFavorites_Click(sender As Object, e As RoutedEventArgs) Handles BtnFilterFavorites.Click
        SearchDelay.Stop()
        ComboFilter.SelectedIndex = If(ComboFilter.SelectedIndex = 1, 0, 1)
    End Sub
    Private Sub BtnSelectedDashboard_Click(sender As Object, e As RoutedEventArgs) Handles BtnSelectedDashboard.Click
        FrmMain?.PageChange(FormMain.PageType.Launch)
    End Sub
    Private Sub BtnSelectedSettings_Click(sender As Object, e As RoutedEventArgs) Handles BtnSelectedSettings.Click
        UltraProWorkspaceUi.OpenSettings(McInstanceSelected)
    End Sub
    Private Sub BtnSelectedFolder_Click(sender As Object, e As RoutedEventArgs) Handles BtnSelectedFolder.Click
        If McInstanceSelected IsNot Nothing Then PageInstanceOverall.OpenInstanceFolder(McInstanceSelected)
    End Sub

    Private Shared Function CategoryDisplayName(Kind As McInstanceCardType) As String
        Select Case Kind
            Case McInstanceCardType.Star : Return "收藏"
            Case McInstanceCardType.OriginalLike : Return "常规版本"
            Case McInstanceCardType.API : Return "模组实例"
            Case McInstanceCardType.Rubbish : Return "不常用版本"
            Case McInstanceCardType.Fool : Return "愚人节版本"
            Case McInstanceCardType.Error : Return "需要检查"
            Case McInstanceCardType.Hidden : Return "隐藏实例"
            Case Else : Return "游戏实例"
        End Select
    End Function

    Private Function GetLibraryEntries() As List(Of LibraryEntry)
        Dim Snapshot = McInstanceList
        Dim Entries As New List(Of LibraryEntry)
        Dim Paths As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each Kind In Categories
            If (Kind = McInstanceCardType.Hidden) Xor ShowHidden Then Continue For
            Dim Instances As List(Of McInstance) = Nothing
            If Not Snapshot.TryGetValue(Kind, Instances) OrElse Instances Is Nothing Then Continue For
            For Each Instance In Instances
                If Instance Is Nothing Then Continue For
                '收藏分组和常规分组可能包含同一实例，按目录合并。
                If Paths.Add(Instance.PathVersion) Then Entries.Add(New LibraryEntry(Instance, CategoryDisplayName(Kind)))
            Next
        Next
        Return Entries
    End Function

    Private Shared Function MatchesSearch(Entry As LibraryEntry, Query As String) As Boolean
        Return MatchesSearchTerms(Entry, SplitSearchTerms(Query))
    End Function

    Private Shared Function SplitSearchTerms(Query As String) As String()
        Return Query.Split(New Char() {" "c, ChrW(9), ChrW(&H3000)}, StringSplitOptions.RemoveEmptyEntries)
    End Function

    Private Shared Function MatchesSearchTerms(Entry As LibraryEntry, Terms As String()) As Boolean
        If Terms.Length = 0 Then Return True
        Dim Target = Entry.Instance
        Dim Values As New List(Of String) From {Target.Name, Target.Info, Entry.Category}
        If Target.State <> McInstance.McInstanceState.Error Then
            Values.Add(Target.Version.VanillaName)
            Values.Add(Target.Version.ModLoaders.ToString())
        End If
        '允许组合查询，例如“1.21 Fabric”；每个词都应命中一项真实信息。
        Return Terms.All(Function(Token) Values.Any(Function(Value) ContainsQuery(Value, Token)))
    End Function

    Private Shared Function MatchesFilter(Entry As LibraryEntry, Filter As Integer) As Boolean
        Select Case Filter
            Case 1 : Return Entry.Instance.IsStar
            Case 2
                Select Case Entry.Instance.State
                    Case McInstance.McInstanceState.Forge, McInstance.McInstanceState.NeoForge, McInstance.McInstanceState.Fabric, McInstance.McInstanceState.OptiFine, McInstance.McInstanceState.LiteLoader
                        Return True
                End Select
                Return False
            Case 3
                Select Case Entry.Instance.State
                    Case McInstance.McInstanceState.Original, McInstance.McInstanceState.Snapshot, McInstance.McInstanceState.Old, McInstance.McInstanceState.Fool
                        Return True
                End Select
                Return False
            Case 4 : Return Entry.Instance.State = McInstance.McInstanceState.Error
            Case Else : Return True
        End Select
    End Function

    Private Shared Function ContainsQuery(Value As String, Query As String) As Boolean
        Return Value IsNot Nothing AndAlso Value.IndexOf(Query, StringComparison.CurrentCultureIgnoreCase) >= 0
    End Function

    Private Shared Function VanillaSortKey(Entry As LibraryEntry) As String
        If Entry.Instance.State = McInstance.McInstanceState.Error Then Return ""
        Return If(Entry.Instance.Version.VanillaName, "")
    End Function

    Private Sub RenderLibrary()
        If PanInstanceResults Is Nothing OrElse ComboSort Is Nothing OrElse SearchBox Is Nothing OrElse PanEmpty Is Nothing Then Return
        UpdateLibrarySearchHint()
        Try
            Dim Entries = GetLibraryEntries()
            LabCollectionTotal.Text = Entries.Count.ToString()
            LabCollectionFavorites.Text = Entries.Where(Function(Entry) Entry.Instance.IsStar).Count().ToString()
            LabCollectionErrors.Text = Entries.Where(Function(Entry) Entry.Instance.State = McInstance.McInstanceState.Error).Count().ToString()
            Dim Terms = SplitSearchTerms(SearchBox.Text.Trim())
            Dim Filter = ComboFilter.SelectedIndex
            Dim Matches As IEnumerable(Of LibraryEntry) = Entries.Where(Function(Entry) MatchesFilter(Entry, Filter) AndAlso MatchesSearchTerms(Entry, Terms))
            Select Case ComboSort.SelectedIndex
                Case 1
                    Matches = Matches.OrderBy(Function(Entry) Entry.Instance.Name, StringComparer.CurrentCultureIgnoreCase)
                Case 2
                    Matches = Matches.OrderByDescending(Function(Entry) Entry.Instance.Name, StringComparer.CurrentCultureIgnoreCase)
                Case 3
                    Matches = Matches.OrderByDescending(AddressOf VanillaSortKey, Comparer(Of String).Create(AddressOf McUtils.CompareVersion)).
                        ThenBy(Function(Entry) Entry.Instance.Name, StringComparer.CurrentCultureIgnoreCase)
            End Select
            Dim VisibleEntries = Matches.ToList()

            PanInstanceResults.Children.Clear()
            If ComboSort.SelectedIndex <= 0 Then
                For Each Section In VisibleEntries.GroupBy(Function(Entry) Entry.Category)
                    AddTiles(Section, Section.Key & " · " & Section.Count())
                Next
            ElseIf VisibleEntries.Count > 0 Then
                AddTiles(VisibleEntries)
            End If

            ResultNames = VisibleEntries.Select(Function(Entry) Entry.Instance.Name).ToList()
            BtnCopyResults.IsEnabled = ResultNames.Count > 0
            Dim HasFilter = Terms.Length > 0 OrElse Filter > 0
            LabLibrarySummary.Text = If(HasFilter, $"匹配 {VisibleEntries.Count} / {Entries.Count} 个实例", $"{Entries.Count} 个实例 · {If(ShowHidden, "隐藏视图", "本地游戏")}")
            LabLibraryDirectory.Text = "当前目录 · " & McFolderSelected
            LabLibraryDirectory.ToolTip = McFolderSelected
            UpdateSelectionSummary()
            BtnToggleHidden.Text = If(ShowHidden, "退出隐藏视图", "显示隐藏实例")
            BtnViewGrid.ColorType = If(CompactMode, MyButton.ColorState.Normal, MyButton.ColorState.Highlight)
            BtnViewCompact.ColorType = If(CompactMode, MyButton.ColorState.Highlight, MyButton.ColorState.Normal)
            BtnFilterFavorites.ColorType = If(Filter = 1, MyButton.ColorState.Highlight, MyButton.ColorState.Normal)
            BtnResetToolbar.IsEnabled = HasFilter

            PanEmpty.Visibility = If(VisibleEntries.Count = 0, Visibility.Visible, Visibility.Collapsed)
            BtnClearSearch.Visibility = If(HasFilter, Visibility.Visible, Visibility.Collapsed)
            If VisibleEntries.Count = 0 Then
                If HasFilter Then
                    LabEmptyTitle.Text = "没有匹配的实例"
                    LabEmptyContent.Text = "试试更短的名称，或清除筛选。可组合搜索 Minecraft 版本和加载器，例如「1.21 Fabric」。"
                ElseIf ShowHidden Then
                    LabEmptyTitle.Text = "没有隐藏实例"
                    LabEmptyContent.Text = "点击退出隐藏视图，返回游戏库。"
                Else
                    LabEmptyTitle.Text = "当前目录没有可显示的实例"
                    LabEmptyContent.Text = "可以安装新版本，也可以添加已有的 Minecraft 目录。"
                End If
            End If
            BtnEmptyDownload_Loaded()
        Catch ex As Exception
            Logger.Error(ex, "构建游戏库失败")
        End Try
    End Sub

    Private Sub AddTiles(Entries As IEnumerable(Of LibraryEntry), Optional Title As String = Nothing)
        Dim Tiles As New UniformGrid With {.Columns = GetColumnCount(PanInstanceResults.ActualWidth)}
        For Each Entry In Entries
            Tiles.Children.Add(New UltraProInstanceTile(Entry.Instance, CompactMode, Entry.Category) With {.Margin = If(CompactMode, New Thickness(0, 0, 0, 5), New Thickness(0, 0, 12, 12))})
        Next
        If CompactMode Then
            Dim Group As New MyCard With {.Title = If(Title, "游戏实例"), .CornerRadius = New CornerRadius(16), .HasMouseAnimation = False, .Margin = New Thickness(0, 0, 0, 15)}
            Tiles.Margin = New Thickness(10, 36, 10, 7)
            Group.Children.Add(Tiles)
            PanInstanceResults.Children.Add(Group)
        Else
            If Not String.IsNullOrWhiteSpace(Title) Then
                Dim Heading = UltraProWorkspaceUi.Label(Title, 13)
                Heading.FontWeight = FontWeights.SemiBold : Heading.Margin = New Thickness(0, 0, 0, 10)
                PanInstanceResults.Children.Add(Heading)
            End If
            PanInstanceResults.Children.Add(Tiles)
        End If
    End Sub

    Private Function GetColumnCount(Width As Double) As Integer
        If CompactMode OrElse Width < 650 Then Return 1
        If Width < 1000 Then Return 2
        Return 3
    End Function

    Private Sub LibraryWidthChanged(sender As Object, e As SizeChangedEventArgs) Handles PanInstanceResults.SizeChanged
        If Not e.WidthChanged Then Return
        Dim Columns = GetColumnCount(e.NewSize.Width)
        For Each Tiles In PanInstanceResults.Children.OfType(Of UniformGrid)()
            If Tiles.Columns <> Columns Then Tiles.Columns = Columns
        Next
    End Sub

    Private Sub LibrarySelectionWidthChanged(sender As Object, e As SizeChangedEventArgs) Handles PanLibrarySelectionLayout.SizeChanged
        If Not e.WidthChanged Then Return
        Dim Stacked = e.NewSize.Width < 680
        LibrarySelectionActionColumn.Width = New GridLength(If(Stacked, 0, 355))
        Grid.SetRow(PanLibrarySelectedActions, If(Stacked, 1, 0))
        Grid.SetColumn(PanLibrarySelectedActions, If(Stacked, 0, 1))
        PanLibrarySelectedActions.Margin = If(Stacked, New Thickness(0, 8, 0, -5), New Thickness(8, 0, 0, -5))
        PanLibrarySelectedActions.HorizontalAlignment = If(Stacked, HorizontalAlignment.Left, HorizontalAlignment.Right)
    End Sub

    Public Shared Sub McInstanceListContent(sender As MyListItem, e As EventArgs)
        Dim Instance As McInstance = sender.Tag
        AddHandler sender.Click, AddressOf Item_Click
        Dim BtnStar As New MyIconButton With {
            .LogoScale = 1.1, .ToolTip = If(Instance.IsStar, "取消收藏", "收藏"),
            .Logo = If(Instance.IsStar, Logo.IconButtonLikeFill, Logo.IconButtonLikeLine)}
        AddHandler BtnStar.Click,
            Sub()
                ToggleFavorite(Instance)
            End Sub
        Dim BtnDel As New MyIconButton With {.LogoScale = 1.1, .Logo = Logo.IconButtonDelete, .ToolTip = "删除"}
        AddHandler BtnDel.Click, Sub() DeleteInstance(sender, Instance)
        Dim BtnCont As MyIconButton
        If Instance.State <> McInstance.McInstanceState.Error Then
            BtnCont = New MyIconButton With {.LogoScale = 1.1, .Logo = Logo.IconButtonSetup, .ToolTip = "设置"}
            Dim OpenSettings As Action = Sub()
                                             PageInstanceLeft.Instance = Instance
                                             FrmMain.PageChange(FormMain.PageType.InstanceSetup, 0)
                                         End Sub
            AddHandler BtnCont.Click, Sub() OpenSettings()
            AddHandler sender.MouseRightButtonUp, Sub() OpenSettings()
        Else
            BtnCont = New MyIconButton With {.LogoScale = 1.15, .Logo = Logo.IconButtonOpen, .ToolTip = "打开文件夹"}
            AddHandler BtnCont.Click, Sub() PageInstanceOverall.OpenInstanceFolder(Instance)
            AddHandler sender.MouseRightButtonUp, Sub() PageInstanceOverall.OpenInstanceFolder(Instance)
        End If
        sender.Buttons = {BtnStar, BtnDel, BtnCont}
    End Sub

    Public Shared Sub Item_Click(sender As MyListItem, e As EventArgs)
        ChooseInstance(TryCast(sender.Tag, McInstance))
    End Sub

    Friend Shared Sub ChooseInstance(Instance As McInstance)
        If Instance Is Nothing OrElse FrmMain Is Nothing Then Return
        If McInstanceLock.IsLocked(Instance) Then
            Hint("该实例正在被修改，请稍后再选择。", HintType.Red)
            Return
        End If
        If New McInstance(Instance.PathVersion).Check() Then
            McInstanceSelected = Instance
            '同一实例卡片也用于 Pro 首页；仅从选择页进入时返回上一页。
            If FrmMain.PageCurrent = FormMain.PageType.InstanceSelect Then FrmMain.PageBack()
        Else
            PageInstanceOverall.OpenInstanceFolder(Instance)
        End If
    End Sub

    Private Sub BtnDownload_Click(sender As Object, e As RoutedEventArgs) Handles BtnEmptyDownload.Click, BtnLibraryDownload.Click
        FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadInstall)
    End Sub

    Public Shared Sub DeleteInstance(Item As MyListItem, Instance As McInstance)
        Try
            If McInstanceLock.IsLocked(Instance) Then
                Hint("该实例正在被修改，请稍后再删除。", HintType.Red)
                Return
            End If
            Dim IsShiftPressed = My.Computer.Keyboard.ShiftKeyDown
            Dim SaveEntries As New List(Of String)
            Dim IsHintIndie As Boolean
            If Instance.State <> McInstance.McInstanceState.Error Then
                Dim GameFolder = Instance.PathIndie
                IsHintIndie = Not PathUtils.IsSame(GameFolder, McFolderSelected)
                If IsHintIndie Then
                    Dim SavesFolder = DirectoryUtils.GetInfo(GameFolder & "saves\")
                    If SavesFolder.Exists Then
                        SaveEntries = SavesFolder.EnumerateDirectories.OrderByDescending(Function(Save) Save.LastWriteTime).
                            Select(Function(Save) $"{Save.Name}（上次修改：{StringUtils.FormatTimeSpan(Save.LastWriteTime - Date.Now, False)}）").ToList()
                    End If
                End If
            End If
            If MyMsgBox($"你确定要{If(IsShiftPressed, "永久", "")}删除实例 {Instance.Name} 吗？" &
                        If(IsHintIndie, vbCrLf & "该实例对应的存档、资源包和 Mod 也将被一并删除。", "") &
                        If(SaveEntries.Any(), vbCrLf & vbCrLf & "这会删除以下存档：" & vbCrLf & "· " & SaveEntries.Join(vbCrLf & "· "), ""),
                        "实例删除确认", , "取消", , True) <> 1 Then Return
            If McInstanceLock.IsLocked(Instance) Then
                Hint("该实例正在被修改，请稍后再删除。", HintType.Red)
                Return
            End If
            Instance.ResetSettingsCache()
            DirectoryUtils.Delete(Instance.PathVersion, Not IsShiftPressed)
            If Item IsNot Nothing Then Item.IsEnabled = False
            If McInstanceSelected IsNot Nothing AndAlso PathUtils.IsSame(Instance.PathVersion, McInstanceSelected.PathVersion) Then
                McInstanceSelected = Nothing
            End If
            ForceRefreshLibrary()
            Hint($"实例 {Instance.Name} 已删除。", HintType.Green)
        Catch ex As OperationCanceledException
            Logger.Warn(ex, $"删除实例 {Instance.Name} 被主动取消")
        Catch ex As Exception
            Logger.Error(ex, $"删除实例 {Instance.Name} 失败", LogBehavior.Alert)
        End Try
    End Sub

    Public Sub BtnEmptyDownload_Loaded() Handles BtnEmptyDownload.Loaded
        Dim ShowDownload = Not Settings.Get(Of Boolean)("UiHiddenPageDownload") OrElse PageSetupUI.HiddenForceShow
        If BtnLibraryDownload IsNot Nothing Then BtnLibraryDownload.Visibility = If(ShowDownload AndAlso Not ShowHidden, Visibility.Visible, Visibility.Collapsed)
        If BtnEmptyDownload IsNot Nothing Then BtnEmptyDownload.Visibility = If(ShowDownload AndAlso Not ShowHidden AndAlso String.IsNullOrWhiteSpace(SearchBox?.Text) AndAlso ComboFilter.SelectedIndex <= 0, Visibility.Visible, Visibility.Collapsed)
    End Sub
End Class
