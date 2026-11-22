Imports System.Windows.Threading

Public Class PageLaunchRight
    Implements IRefreshable, IDispatcherUnhandledException

    Private LastRenderedInstanceKey As String = Nothing
    Private ProHomeSubscribed As Boolean

    Private Sub Init() Handles Me.Loaded
        PanBack.ScrollToHome()
        PanLog.Visibility = ModeDebug.ToVisibility
        ExpanderLog.Visibility = If(ModeDebug, Visibility.Visible, Visibility.Collapsed)
        PanHint.Visibility = (BuildType <> BuildTypes.Release AndAlso VersionBranchMain = "Official" AndAlso CurrentRank < DonationRank.Rank23 AndAlso Not Settings.Get(Of Boolean)("HintSnapshot")).ToVisibility
        If Not ProHomeSubscribed Then
            AddHandler SelectedInstanceChanged, AddressOf ProHomeRefresh
            AddHandler MinecraftRunningChanged, AddressOf ProHomeRefresh
            AddHandler McLoginLoader.OnStateChangedUi, AddressOf ProOperationChanged
            AddHandler McLaunchLoader.OnStateChangedUi, AddressOf ProOperationChanged
            AddHandler UltraProAvatarStore.Changed, AddressOf ProAvatarChanged
            ProHomeSubscribed = True
        End If
        ProHomeRefresh(Me, EventArgs.Empty)
    End Sub

    Private Sub DetachProHome(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        If Not ProHomeSubscribed Then Return
        RemoveHandler SelectedInstanceChanged, AddressOf ProHomeRefresh
        RemoveHandler MinecraftRunningChanged, AddressOf ProHomeRefresh
        RemoveHandler McLoginLoader.OnStateChangedUi, AddressOf ProOperationChanged
        RemoveHandler McLaunchLoader.OnStateChangedUi, AddressOf ProOperationChanged
        RemoveHandler UltraProAvatarStore.Changed, AddressOf ProAvatarChanged
        ProHomeSubscribed = False
    End Sub

    Private Sub ProOperationChanged(Loader As LoaderBase, State As LoadState, Previous As LoadState)
        ProHomeRefresh(Me, EventArgs.Empty)
    End Sub

    Public Sub RefreshProIdentity()
        ProHomeRefresh(Me, EventArgs.Empty)
    End Sub

    Private Sub ProHomeRefresh(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() ProHomeRefresh(sender, e)))
            Return
        End If
        If Not IsLoaded Then Return
        Dim Instance = McInstanceSelected
        Dim Launching = McLaunchLoader.State = LoadState.Loading
        RenderDashboardInstance(Instance, Launching, HasRunningMinecraft)
        Dim LoginType = Settings.Get(Of McLoginType)("LoginType")
        Dim Player As String
        Select Case LoginType
            Case McLoginType.Auth : Player = Settings.Get(Of String)("CacheAuthName")
            Case McLoginType.Ms : Player = Settings.Get(Of String)("CacheMsV2Name")
            Case McLoginType.Nide : Player = Settings.Get(Of String)("CacheNideName")
            Case Else : Player = If(Settings.Get(Of String)("LoginLegacyName"), "").Split("¨"c)(0)
        End Select
        Dim IsAuthor = LoginType = McLoginType.Auth AndAlso UltraProWelcome.MatchesAuthor(True,
            Not String.IsNullOrWhiteSpace(Settings.Get(Of String)("CacheAuthAccess")),
            Settings.Get(Of String)("CacheAuthServerServer"), Settings.Get(Of String)("CacheAuthUsername"), Player)
        Dim Kind = If(LoginType = McLoginType.Auth, "第三方 Authlib", If(LoginType = McLoginType.Ms, "微软账号", If(LoginType = McLoginType.Nide, "统一通行证", "离线角色")))
        RenderDashboardAccount(Player, Kind, IsAuthor)
        RefreshProAvatar()
        If McLaunchLoader.State = LoadState.Failed Then
            LabProTasks.Text = "上次启动未完成，可以查看失败原因。"
            GlyphProRuntime.Text = ChrW(&HE7BA)
        End If
    End Sub

    ''' <summary>显示传入的真实实例与运行状态；不读取账号，也不改变所选实例。</summary>
    Public Sub RenderDashboardInstance(Instance As McInstance, Launching As Boolean, Running As Boolean)
        Dim HasError = Instance IsNot Nothing AndAlso Instance.State = McInstance.McInstanceState.Error
        Dim Locked = Instance IsNot Nothing AndAlso McInstanceLock.IsLocked(Instance)
        LabProGreeting.Text = If(Instance Is Nothing, "欢迎使用 PCL Ultra", "当前实例")
        LabProInstance.Text = If(Instance Is Nothing, "选择你的下一个世界", Instance.Name)
        LabProDescription.Text = If(Instance Is Nothing, "在游戏库选择已有实例，或前往发现页安装 Minecraft。",
            If(HasError, If(String.IsNullOrWhiteSpace(Instance.Info), "实例文件需要检查。请打开目录确认文件是否完整。", Instance.Info), Instance.VersionDisplayName()))
        LabProStatus.Text = If(Launching, "正在启动", If(Instance Is Nothing, "尚未选择实例", If(HasError, "需要检查", If(Locked, "实例正在修改", If(Running, "游戏正在运行", "实例已选中")))))
        Dim ActiveStatus = Launching OrElse Running
        PanProStatus.SetResourceReference(Border.BackgroundProperty, If(ActiveStatus, "UltraProBrushAccentSoft", "UltraProBrushCanvas"))
        DotProStatus.SetResourceReference(Shapes.Shape.FillProperty, If(ActiveStatus, "UltraProBrushAccent", "UltraProBrushMuted"))
        BtnProLaunch.Text = If(Launching, "查看启动进度", If(Instance Is Nothing, "前往游戏库", If(HasError, "检查实例目录", "启动当前实例")))
        BtnProLaunch.Glyph = ChrW(If(Launching, &HE9D9, If(Instance Is Nothing, &HE8F1, If(HasError, &HE8B7, &HE768))))
        BtnProLaunch.IsEnabled = Instance Is Nothing OrElse Launching OrElse Not Locked
        BtnProInstanceSettings.IsEnabled = Instance IsNot Nothing AndAlso Not HasError AndAlso Not Locked
        BtnProOpenFolder.IsEnabled = Instance IsNot Nothing
        BtnProCopyPath.IsEnabled = Instance IsNot Nothing
        BtnProFavorite.IsEnabled = Instance IsNot Nothing AndAlso Not Locked
        BtnProFavorite.Text = If(Instance IsNot Nothing AndAlso Instance.IsStar, "取消收藏", "收藏实例")
        BtnProMods.IsEnabled = UltraProWorkspaceUi.CanManage(Instance) AndAlso
            (Instance.State = McInstance.McInstanceState.Fabric OrElse Instance.State = McInstance.McInstanceState.Forge OrElse Instance.State = McInstance.McInstanceState.NeoForge OrElse Instance.State = McInstance.McInstanceState.LiteLoader)
        LabProPath.Text = If(Instance Is Nothing, "尚未绑定实例目录", Instance.PathVersion)
        LabProPath.ToolTip = LabProPath.Text
        LabProRuntime.Text = If(Launching, "启动流程进行中", If(Running, "Minecraft 正在运行", "未检测到运行中的游戏"))
        LabProTasks.Text = If(Launching, "查看当前启动阶段与进度。", "查看下载、安装和启动任务。")
        GlyphProRuntime.Text = ChrW(If(ActiveStatus, &HE768, &HE9D9))
        CardProRecent.Visibility = If(Instance Is Nothing, Visibility.Collapsed, Visibility.Visible)
        Dim Key = If(Instance Is Nothing, "<none>", Instance.PathVersion & "|" & Instance.Info & "|" & Instance.State.ToString() & "|" & Instance.IsStar.ToString() & "|" & Instance.Logo)
        If Key <> LastRenderedInstanceKey Then
            PanProInstanceIcon.Children.Clear()
            PanProInstanceIcon.Children.Add(UltraProWorkspaceUi.InstanceIcon(Instance, 54))
            PanProMetadata.Children.Clear()
            If Instance IsNot Nothing AndAlso Not HasError Then
                PanProMetadata.Children.Add(UltraProWorkspaceUi.Chip(UltraProWorkspaceUi.VersionCaption(Instance)))
                PanProMetadata.Children.Add(UltraProWorkspaceUi.Chip(UltraProWorkspaceUi.LoaderCaption(Instance)))
            End If
            If Instance IsNot Nothing AndAlso Instance.IsStar Then PanProMetadata.Children.Add(UltraProWorkspaceUi.Chip("已收藏"))
            If Instance Is Nothing Then ExpanderProPath.IsExpanded = False
            PanProRecent.Children.Clear()
            If Instance IsNot Nothing Then
                PanProRecent.Children.Add(UltraProWorkspaceUi.Label(Instance.Name, 12, True))
            End If
            LastRenderedInstanceKey = Key
        End If
    End Sub

    ''' <summary>角色信息仅表述本地缓存，不把已缓存角色当作在线认证成功。</summary>
    Public Sub RenderDashboardAccount(Player As String, Kind As String, IsAuthor As Boolean)
        LabProAccount.Text = If(String.IsNullOrWhiteSpace(Player), "尚未选择角色", Player)
        LabProAccountKind.Text = If(String.IsNullOrWhiteSpace(Player), "登录账号或配置离线角色后再启动。", Kind & " · 本地缓存，启动时验证状态")
        BtnProAccount.Text = If(String.IsNullOrWhiteSpace(Player), "选择或登录账号", "管理账号与角色")
        BtnProAvatar.IsEnabled = Not String.IsNullOrWhiteSpace(Player)
        If IsAuthor Then
            LabProGreeting.Text = "作者大人欢迎回来"
            LabProAccountKind.Text = "LittleSkin · 本地缓存欢迎语"
        End If
    End Sub

    Private Sub BtnProLaunch_Click(sender As Object, e As RoutedEventArgs) Handles BtnProLaunch.Click
        If FrmMain Is Nothing Then Return
        If McLaunchLoader.State = LoadState.Loading Then
            FrmMain.ShowProAccountPanel(False)
        ElseIf McInstanceSelected Is Nothing Then
            FrmMain.PageChange(FormMain.PageType.InstanceSelect)
        ElseIf McInstanceSelected.State = McInstance.McInstanceState.Error Then
            PageInstanceOverall.OpenInstanceFolder(McInstanceSelected)
        Else
            FrmLaunchLeft.LaunchButtonClick()
        End If
    End Sub

    Private Sub BtnProLibrary_Click(sender As Object, e As RoutedEventArgs) Handles BtnProLibrary.Click
        FrmMain.PageChange(FormMain.PageType.InstanceSelect)
    End Sub
    Private Sub BtnProDiscover_Click(sender As Object, e As RoutedEventArgs) Handles BtnProDiscover.Click
        FrmMain.PageChange(FormMain.PageType.Download)
    End Sub
    Private Sub BtnProTasks_Click(sender As Object, e As RoutedEventArgs) Handles BtnProTasks.Click
        FrmMain.PageChange(FormMain.PageType.TaskManager)
    End Sub

    Private Sub BtnProInstanceSettings_Click(sender As Object, e As RoutedEventArgs) Handles BtnProInstanceSettings.Click
        Dim Instance = McInstanceSelected
        If Instance Is Nothing OrElse Instance.State = McInstance.McInstanceState.Error OrElse McInstanceLock.IsLocked(Instance) Then Return
        PageInstanceLeft.Instance = Instance
        FrmMain.PageChange(FormMain.PageType.InstanceSetup, 0)
    End Sub

    Private Sub BtnProOpenFolder_Click(sender As Object, e As RoutedEventArgs) Handles BtnProOpenFolder.Click
        If McInstanceSelected IsNot Nothing Then PageInstanceOverall.OpenInstanceFolder(McInstanceSelected)
    End Sub

    Private Sub ProHomeWidthChanged(sender As Object, e As SizeChangedEventArgs) Handles PanProQuickActions.SizeChanged
        If Not e.WidthChanged Then Return
        PanProQuickActions.Columns = If(e.NewSize.Width < 590, 1, If(e.NewSize.Width < 850, 2, 3))
    End Sub

    Private Sub ProHeroWidthChanged(sender As Object, e As SizeChangedEventArgs) Handles PanProHero.SizeChanged
        If Not e.WidthChanged Then Return
        Dim Stacked = e.NewSize.Width < 760
        HeroSideColumn.Width = New GridLength(If(Stacked, 0, 324))
        Grid.SetColumn(PanProSession, If(Stacked, 0, 1))
        Grid.SetRow(PanProSession, If(Stacked, 1, 0))
        CardProWelcome.SetResourceReference(MarginProperty, If(Stacked, "UltraProZeroMargin", "UltraProHeroTrailingGap"))
        PanProSession.SetResourceReference(MarginProperty, If(Stacked, "UltraProHeroTopGap", "UltraProZeroMargin"))
    End Sub
    Private Sub BtnProAccount_Click(sender As Object, e As RoutedEventArgs) Handles BtnProAccount.Click
        FrmMain?.ShowProAccountPanel()
    End Sub
    Private Sub BtnProAvatar_Click(sender As Object, e As RoutedEventArgs) Handles BtnProAvatar.Click
        UltraProAvatarEditor.ShowForCurrentAccount(Window.GetWindow(Me))
    End Sub
    Private Sub ProAvatarChanged(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(AddressOf RefreshProAvatar))
        Else
            RefreshProAvatar()
        End If
    End Sub
    Private Sub RefreshProAvatar()
        Try
            Dim Key = UltraProAvatarStore.GetCurrentKey()
            RenderDashboardAvatar(UltraProAvatarStore.GetCurrentImage())
            BtnProAvatar.IsEnabled = Not String.IsNullOrWhiteSpace(Key)
        Catch ex As Exception
            RenderDashboardAvatar(Nothing)
            Logger.Trace("主页头像暂不可用：" & ex.GetType().Name)
        End Try
    End Sub
    ''' <summary>可独立渲染账号头像；无图时显示符号，不访问认证信息。</summary>
    Public Sub RenderDashboardAvatar(Source As ImageSource)
        ImgProAvatar.Source = Source
        LabProAvatarFallback.Visibility = If(Source Is Nothing, Visibility.Visible, Visibility.Collapsed)
    End Sub
    Private Sub BtnProStudio_Click(sender As Object, e As RoutedEventArgs) Handles BtnProStudio.Click
        FrmMain?.PageChange(FormMain.PageType.Ultra)
    End Sub
    Private Sub BtnProMods_Click(sender As Object, e As RoutedEventArgs) Handles BtnProMods.Click
        UltraProWorkspaceUi.OpenSettings(McInstanceSelected, True)
    End Sub
    Private Sub BtnProFavorite_Click(sender As Object, e As RoutedEventArgs) Handles BtnProFavorite.Click
        If McInstanceSelected Is Nothing Then Return
        PageSelectRight.ToggleFavorite(McInstanceSelected)
        ProHomeRefresh(Me, EventArgs.Empty)
    End Sub
    Private Sub BtnProCopyPath_Click(sender As Object, e As RoutedEventArgs) Handles BtnProCopyPath.Click
        If McInstanceSelected IsNot Nothing Then UltraProWorkspaceUi.CopyText(McInstanceSelected.PathVersion, "已复制当前实例路径。")
    End Sub

#Region "主页"

    ''' <summary>
    ''' 刷新主页。
    ''' </summary>
    Private CustomRefreshPending As Integer

    Private Sub Refresh() Handles Me.Loaded
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(AddressOf Refresh))
            Return
        End If
        If Not IsLoaded OrElse ExpanderCustom Is Nothing OrElse Not ExpanderCustom.IsExpanded Then Return
        If Threading.Interlocked.CompareExchange(CustomRefreshPending, 1, 0) <> 0 Then Return
        RunInThread(
        Sub()
            Try
                SyncLock RefreshLock
                    RefreshReal()
                End SyncLock
            Catch ex As Exception
                Logger.Error(ex, "加载 PCL 主页自定义信息失败", If(ModeDebug, LogBehavior.Alert, LogBehavior.Toast))
            Finally
                Threading.Interlocked.Exchange(CustomRefreshPending, 0)
            End Try
        End Sub)
    End Sub

    Private Sub CustomExpanded(sender As Object, e As RoutedEventArgs) Handles ExpanderCustom.Expanded
        Refresh()
    End Sub
    Private Sub RefreshReal()
        Dim Content As String = Nothing, Url As String = Nothing
        Select Case Settings.Get(Of Integer)("UiCustomType")
            Case 1
                '加载本地文件
                Logger.Info("主页自定义数据来源：本地文件")
                Content = FileUtils.TryReadAsString(Paths.Base & "PCL\Custom.xaml")
            Case 2
                '联网下载
                Url = Settings.Get(Of String)("UiCustomNet")
            Case 3
                '预设
                Select Case Settings.Get(Of Integer)("UiCustomPreset")
                    Case 0
                        Logger.Info("主页预设：你知道吗")
                        Content = "
                            <local:MyCard Title=""你知道吗？"" Margin=""0,0,0,15"">
                                <TextBlock Margin=""25,38,23,15"" FontSize=""13.5"" IsHitTestVisible=""False"" Text=""{hint}"" TextWrapping=""Wrap"" Foreground=""{DynamicResource ColorBrush1}"" />
                                <local:MyIconButton Height=""22"" Width=""22"" Margin=""9"" VerticalAlignment=""Top"" HorizontalAlignment=""Right"" 
                                    EventType=""刷新主页"" EventData=""/""
                                    Logo=""M512.0 838.3c-80.2 0-153.4-29.3-210.2-77.4l75.5-75.5c11.5-11.5 25.8-22.0 25.8-37.0a27.2 27.2 0 0 0-27.1-27.1H104.0c-27.1 0-27.1 23.9-27.1 27.1v271.9a27.1 27.1 0 0 0 27.1 27.1c15.0 0 27.8-16.6 42.5-31.2l77.9-77.9c76.6 67.7 177.1 108.9 287.4 108.9 221.7 0 404.5-166.0 431.2-380.6h-109.8c-25.9 154.2-159.7 271.9-321.3 271.9zM919.9 76.6c-15.0 0-27.8 16.6-42.5 31.3L799.5 185.8c-76.5-67.7-177.1-108.9-287.4-108.9-221.8 0-404.5 166.1-431.3 380.6H190.6c25.9-154.2 159.7-271.9 321.4-271.9 80.2 0 153.4 29.3 210.1 77.4l-75.5 75.5c-11.6 11.5-25.8 22.0-25.8 37.1a27.2 27.2 0 0 0 27.1 27.1h271.9c27.1 0 27.1-23.9 27.1-27.1V103.8a27.1 27.1 0 0 0-27.1-27.1z"" />
                            </local:MyCard>"
                    Case 1
                        Logger.Info("主页预设：回声洞")
                        Content = "
                            <local:MyCard Title=""回声洞"" Margin=""0,0,0,15"">
                                <TextBlock Margin=""25,38,23,15"" FontSize=""13.5"" IsHitTestVisible=""False"" Text=""{cave}"" TextWrapping=""Wrap"" Foreground=""{DynamicResource ColorBrush1}"" />
                                <local:MyIconButton Height=""22"" Width=""22"" Margin=""9"" VerticalAlignment=""Top"" HorizontalAlignment=""Right"" 
                                    EventType=""刷新主页"" EventData=""/""
                                    Logo=""M512.0 838.3c-80.2 0-153.4-29.3-210.2-77.4l75.5-75.5c11.5-11.5 25.8-22.0 25.8-37.0a27.2 27.2 0 0 0-27.1-27.1H104.0c-27.1 0-27.1 23.9-27.1 27.1v271.9a27.1 27.1 0 0 0 27.1 27.1c15.0 0 27.8-16.6 42.5-31.2l77.9-77.9c76.6 67.7 177.1 108.9 287.4 108.9 221.7 0 404.5-166.0 431.2-380.6h-109.8c-25.9 154.2-159.7 271.9-321.3 271.9zM919.9 76.6c-15.0 0-27.8 16.6-42.5 31.3L799.5 185.8c-76.5-67.7-177.1-108.9-287.4-108.9-221.8 0-404.5 166.1-431.3 380.6H190.6c25.9-154.2 159.7-271.9 321.4-271.9 80.2 0 153.4 29.3 210.1 77.4l-75.5 75.5c-11.6 11.5-25.8 22.0-25.8 37.1a27.2 27.2 0 0 0 27.1 27.1h271.9c27.1 0 27.1-23.9 27.1-27.1V103.8a27.1 27.1 0 0 0-27.1-27.1z"" />
                            </local:MyCard>"
                    Case 2
                        Logger.Info("主页预设：Minecraft 新闻")
                        Url = "https://mcnews.meloong.com"
                    Case 3
                        Logger.Info("主页预设：简单主页")
                        Url = "https://pclhomeplazaoss.lingyunawa.top:26994/d/Homepages/MFn233/Custom.xaml"
                    Case 4
                        Logger.Info("主页预设：每日整合包推荐")
                        Url = "https://pclsub.sodamc.com/"
                    Case 5
                        Logger.Info("主页预设：Minecraft 皮肤推荐")
                        Url = "https://forgepixel.com/pcl_sub_file"
                    Case 6
                        Logger.Info("主页预设：OpenBMCLAPI 仪表盘 Lite")
                        Url = "https://pcl-bmcl.milu.ink/"
                    Case 7
                        Logger.Info("主页预设：主页市场")
                        Url = "https://pclhomeplazaoss.lingyunawa.top:26994/p/Homepages/Homepage.Market/Custom.xaml"
                    Case 8
                        Logger.Info("主页预设：更新日志")
                        Url = "https://pclhomeplazaoss.lingyunawa.top:26994/d/Homepages/Joker2184/UpdateHomepage.xaml"
                    Case 9
                        Logger.Info("主页预设：PCL 新功能说明书")
                        Url = "https://raw.gitcode.com/WForst-Breeze/WhatsNewPCL/raw/main/Custom.xaml"
                    Case 10
                        Logger.Info("主页预设：OpenMCIM Dashboard")
                        Url = "https://files.mcimirror.top/PCL"
                    Case 11
                        Logger.Info("主页预设：杂志主页")
                        Url = "https://gh-proxy.com/https://github.com/Neclyon/Magazine-Homepage-PCL/raw/main/output/Custom.xaml"
                    Case 12
                        Logger.Info("主页预设：PCL GitHub 仪表盘")
                        Url = "https://ddf.pcl-community.top/Custom.xaml"
                    Case 13
                        Logger.Info("主页预设：PCL 更新摘要")
                        Url = "https://raw.gitcode.com/ENC_Euphony/PCL-AI-Summary-HomePage/raw/master/Custom.xaml"
                    Case 14
                        Logger.Info("主页预设：今日新闻热点")
                        Url = "https://pcl.wyc-w.top/index.xaml"
                    Case 15
                        Logger.Info("主页预设：Minecraft 芝士站")
                        Url = "https://mkss-services.awaeric.xyz"
                    Case 16
                        Logger.Info("主页预设：整合包推荐引擎")
                        Url = "https://qawsedrftgyhujiko.fun/pcl2/Custom.xaml"
                    Case 17
                        Logger.Info("主页预设：Bangumi 番剧主页")
                        Url = "https://bangumi.p.kaphia.top"
                    Case 18
                        Logger.Info("主页预设：Bilibili 热门")
                        Url = "https://bilibili.p.kaphia.top"
                    Case 19
                        Logger.Info("主页预设：Music 云音乐热门")
                        Url = "https://cloudmusic.p.kaphia.top"
                    Case 20
                        Logger.Info("主页预设：模组推荐")
                        Url = "https://g-fish.dpdns.org/download/ModPage.xaml"
                    Case 21
                        Logger.Info("主页预设：每日游戏推荐")
                        Url = "https://pcl.xn--9iq209asnop94b.top/download/GamePage.xaml"
                    Case 22
                        Logger.Info("主页预设：Wallpaper 每日壁纸")
                        Url = "https://wallpaper.p.kaphia.top"
                    Case 23
                        Logger.Info("主页预设：Weather 天气预报")
                        Url = "https://weather-p.kaphia.top/{variable:PCLDailyWeatherPage:choose}.xaml"
                    Case 24
                        Logger.Info("主页预设：新一代狗屁王大杂烩主页")
                        Url = "https://end.g-fish.dpdns.org/Custom.xaml"
                End Select
        End Select
        '联网下载
        If Not String.IsNullOrWhiteSpace(Url) Then
            '替换自定义变量与设置
            Url = ArgumentReplace(Url, AddressOf WebUtility.HtmlEncode)
            If Url = Settings.Get(Of String)("CacheSavedPageUrl") AndAlso FileUtils.Exists(PathTemp & "Cache\Custom.xaml") Then
                '缓存可用
                Logger.Info("主页自定义数据来源：联网缓存文件")
                Content = FileUtils.TryReadAsString(PathTemp & "Cache\Custom.xaml")
                '后台更新缓存
                OnlineLoader.Start((Url, False))
            Else
                '缓存不可用
                Logger.Info("主页自定义数据来源：联网全新下载")
                Hint("正在加载主页……")
                RunInUiWait(Sub() LoadContent(Nothing)) '在加载结束前清空页面
                Settings.Set("CacheSavedPageVersion", "")
                OnlineLoader.Start((Url, True)) '下载完成后将会再次触发更新
                Return
            End If
        End If
        '同步到 UI
        RunInUi(Sub() LoadContent(Content))
    End Sub
    Private RefreshLock As New Object

    '联网获取主页文件
    Private OnlineLoader As New LoaderTask(Of (Address As String, ShouldRefresh As Boolean), Integer)("下载主页", AddressOf OnlineLoaderSub) With {.ReloadTimeout = 10 * 60 * 1000}
    Private Sub OnlineLoaderSub(Task As LoaderTask(Of (Address As String, ShouldRefresh As Boolean), Integer))
        Dim Address As String = Task.Input.Address '#3721 中连续触发两次导致内容变化
        Dim ShouldRefresh As Boolean = Task.Input.ShouldRefresh
        Try
            '获取版本校验地址
            Dim VersionAddress As String
            If Address.Contains(".xaml") Then
                VersionAddress = Address.Replace(".xaml", ".xaml.ini")
            Else
                VersionAddress = Address.BeforeFirst("?")
                If Not VersionAddress.EndsWithF("/") Then VersionAddress += "/"
                VersionAddress += "version"
                If Address.Contains("?") Then VersionAddress += "?" & Address.AfterFirst("?")
            End If
            '校验版本
            Dim Version As String = ""
            Try
                Version = NetRequestByClientRetry(VersionAddress)
                If Version.Length > 1000 Then Throw New Exception($"获取的主页版本过长（{Version.Length} 字符）")
                Dim CurrentVersion As String = Settings.Get(Of String)("CacheSavedPageVersion")
                If Version <> "" AndAlso CurrentVersion <> "" AndAlso Version = CurrentVersion Then
                    Logger.Info($"当前缓存的主页已为最新，当前版本：{Version}，检查源：{VersionAddress}")
                    Return
                End If
                Logger.Info($"需要下载联网主页，当前版本：{Version}，检查源：{VersionAddress}")
            Catch exx As Exception
                Logger.Warn(exx, $"联网获取主页版本失败")
                Logger.Info($"无法检查联网主页版本，将直接下载，检查源：{VersionAddress}")
            End Try
            '实际下载
            Dim FileContent As String = NetRequestByClientRetry(Address)
            Logger.Info($"已联网下载主页，内容长度：{FileContent.Length}，来源：{Address}")
            Settings.Set("CacheSavedPageUrl", Address)
            Settings.Set("CacheSavedPageVersion", Version)
            FileUtils.Write(PathTemp & "Cache\Custom.xaml", FileContent)
            '若内容变更则要求刷新
            If LoadedContentHash <> FileContent.GetStableHashCode() AndAlso ShouldRefresh Then Refresh()
        Catch ex As Exception
            Logger.Error(ex, $"下载主页失败（{Address}）", If(ModeDebug, LogBehavior.Alert, LogBehavior.Toast))
        End Try
    End Sub

    ''' <summary>
    ''' 立即强制刷新主页。
    ''' 必须在 UI 线程调用。
    ''' </summary>
    Public Sub ForceRefresh() Implements IRefreshable.Refresh
        Logger.Info("要求强制刷新主页")
        ClearCache()
        ExpanderCustom.IsExpanded = True
        '实际的刷新
        If FrmMain.PageCurrent.Page = FormMain.PageType.Launch Then
            PanBack.ScrollToHome()
            Refresh()
        Else
            FrmMain.PageChange(FormMain.PageType.Launch)
        End If
    End Sub

    ''' <summary>
    ''' 清空主页缓存信息。
    ''' </summary>
    Private Sub ClearCache()
        LoadedContentHash = Nothing
        OnlineLoader.Input = ("", True)
        Settings.Set("CacheSavedPageUrl", "")
        Settings.Set("CacheSavedPageVersion", "")
        Logger.Info("已清空主页缓存")
    End Sub

    ''' <summary>
    ''' 从文本内容中加载主页。
    ''' 必须在 UI 线程调用。
    ''' </summary>
    Private Sub LoadContent(Content As String)
        Try
            SyncLock LoadContentLock
                '如果加载目标内容一致则不加载
                Dim Hash = If(Content, "").GetStableHashCode()
                If Hash = LoadedContentHash Then Return
                '实际加载内容
                If String.IsNullOrWhiteSpace(Content) Then
                    Logger.Info($"实例化：清空主页 UI，来源为空")
                    PanCustom.Children.Clear()
                    PanCustom.Children.Add(New UltraHomeCard)
                    LoadedContentHash = Hash
                    Return
                End If
                Dim LoadStartTime As Date = Date.Now
                '修改时应同时修改 PageOtherHelpDetail.Init
                Content = ArgumentReplace(Content, AddressOf StringUtils.XmlEscape)
                Content = UltraXaml.PrepareFragment(Content)
                Logger.Info($"实例化：加载主页 UI 开始，最终内容长度：{Content.Count}")
                Dim View As UIElement = GetObjectFromXML(Content)
                PanCustom.Children.Clear()
                PanCustom.Children.Add(View)
                LoadedContentHash = Hash
                '加载计时
                Dim LoadCostTime = (Date.Now - LoadStartTime).TotalMilliseconds
                Logger.Info($"实例化：加载主页 UI 完成，耗时 {LoadCostTime}ms")
                If LoadCostTime > 3000 Then Hint($"主页加载过于缓慢（花费了 {Math.Round(LoadCostTime / 1000, 1)} 秒），请向主页作者反馈此问题，或暂时停止使用该主页")
            End SyncLock
        Catch ex As Exception
            Logger.Warn(ex, "加载主页内容失败")
            LoadedContentHash = Nothing
            If PanCustom.Children.Count = 0 Then PanCustom.Children.Add(New UltraHomeCard)
            OnLoadContentFailed(ex)
        End Try
    End Sub
    ''' <summary>
    ''' 加载主页失败时调用。
    ''' </summary>
    Private Sub OnLoadContentFailed(ex As Exception)
        If ModeDebug OrElse Settings.Get(Of Integer)("UiCustomType") = 1 Then
            Logger.Warn(ex, "加载主页失败")
            If MyMsgBox(If(TypeOf ex Is UnauthorizedAccessException, ex.Message, $"主页内容编写有误，请根据下列错误信息进行检查：{vbCrLf}{ex.GetDisplay(False)}"),
                        "加载主页失败", "重试", "取消") = 1 Then ForceRefresh()
        Else
            Logger.Error(ex, "加载主页失败", LogBehavior.Toast)
        End If
    End Sub
    ''' <summary>
    ''' 捕获主页在 Measure 和 Arrange 阶段抛出的异常。
    ''' </summary>
    Private Sub DispatcherUnhandledException(sender As Object, e As DispatcherUnhandledExceptionEventArgs) Implements IDispatcherUnhandledException.DispatcherUnhandledException
        If TypeOf e.Exception IsNot Markup.XamlParseException Then Return
        e.Handled = True
        LoadContent(Nothing)
        OnLoadContentFailed(e.Exception)
    End Sub

    Private LoadedContentHash As ULong? = Nothing
    Private LoadContentLock As New Object

#End Region

End Class
