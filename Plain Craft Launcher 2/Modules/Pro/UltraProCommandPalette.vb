Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Threading
Imports Newtonsoft.Json.Linq

''' <summary>本地快捷命令。只发布语义命令，由主窗口执行已有业务入口。</summary>
Public NotInheritable Class UltraProCommand
    Public ReadOnly Property Id As String
    Public ReadOnly Property Title As String
    Public ReadOnly Property Description As String
    Public ReadOnly Property Keywords As String
    Public ReadOnly Property Glyph As String

    Public Sub New(Key As String, Caption As String, Detail As String, SearchTerms As String, Symbol As Integer)
        Id = Key : Title = Caption : Description = Detail
        Keywords = Caption & " " & Detail & " " & SearchTerms
        Glyph = ChrW(Symbol)
    End Sub
End Class

Public NotInheritable Class UltraProCommandEventArgs
    Inherits EventArgs
    Public ReadOnly Property CommandId As String
    Public Sub New(Key As String)
        CommandId = Key
    End Sub
End Class

Public NotInheritable Class UltraProCommandPalette
    Inherits Border

    Private ReadOnly Card As Border
    Private ReadOnly CardHost As Grid
    Private ReadOnly CardShadow As MyDropShadow
    Private ReadOnly SearchInput As TextBox
    Private ReadOnly Results As ListBox
    Private ReadOnly Summary As TextBlock
    Private ReadOnly EmptyLabel As TextBlock
    Private ReadOnly RecentIds As New List(Of String)
    Private PreviousFocus As IInputElement
    Private Opened As Boolean
    Public Event CommandInvoked As EventHandler(Of UltraProCommandEventArgs)
    Public Event Closed As EventHandler

    Public Shared ReadOnly Commands As UltraProCommand() = {
        New UltraProCommand("home", "回到首页", "当前实例、账号状态与快速启动", "home launch start 首页 启动", &HE80F),
        New UltraProCommand("library", "打开游戏库", "搜索、筛选和管理本地游戏实例", "library instances version 游戏库 版本", &HE8F1),
        New UltraProCommand("discover", "发现游戏与资源", "安装游戏，浏览模组和整合包", "discover download modpack mod 下载 发现", &HE721),
        New UltraProCommand("tasks", "查看任务中心", "下载进度、任务状态与传输记录", "tasks progress downloads 任务 下载", &HE9D5),
        New UltraProCommand("servers", "打开服务器列表", "收藏与探测 Minecraft Java 服务器", "server multiplayer 联机 服务器", &HE774),
        New UltraProCommand("tools", "打开 Pro 工具工作台", "外观、壁纸、诊断与批量模组工具", "tools ultra pro 工具 工作台", &HE770),
        New UltraProCommand("appearance", "打开外观工作室", "材质、配色、密度、壁纸与动画", "appearance material theme style 外观 材质 主题", &HE790),
        New UltraProCommand("settings", "打开启动器设置", "界面、启动参数与系统配置", "settings preferences options 设置", &HE713),
        New UltraProCommand("account", "管理游戏账号", "打开账号面板，不自动登录或切换账号", "account login profile 账号 登录", &HE77B),
        New UltraProCommand("folder", "打开游戏文件夹", "在资源管理器中查看当前 Minecraft 目录", "folder minecraft directory 文件夹 目录", &HE8B7),
        New UltraProCommand("refresh", "刷新当前页面", "重新读取当前页面支持的数据", "refresh reload 刷新 重载", &HE72C),
        New UltraProCommand("motion", "切换减少动画", "立即切换并保存动效偏好", "motion animation reduce 动画 流畅 性能", &HE768),
        New UltraProCommand("autotheme", "跟随系统深浅色", "浅色自动用冰川、深色自动用石墨；自定义与暖瓷保持手动", "auto system theme dark light 系统 深浅色 自动 主题", &HE706),
        New UltraProCommand("resetwindow", "重置窗口位置", "把启动器移回主屏中央并记住新位置", "window position center reset 窗口 位置 居中 重置", &HE737),
        New UltraProCommand("frost", "使用冰川玻璃材质", "浅色透明表面与冷色层次", "frost glass material 冰川 玻璃 材质", &HE790),
        New UltraProCommand("porcelain", "使用暖瓷材质", "实色表面、柔和阴影与暖色对比", "porcelain paper warm 暖瓷 材质", &HE790),
        New UltraProCommand("graphite", "使用石墨材质", "沉静深色表面，让内容更聚焦", "graphite dark 石墨 深色 材质 Pro 语义区域深色；旧页面保持兼容", &HE790),
        New UltraProCommand("mods", "查找模组", "在发现中打开模组资源浏览器", "mods modrinth 模组", &HE8B7),
        New UltraProCommand("packs", "查找整合包", "在发现中打开整合包浏览器", "packs modpack 整合包", &HE8B7),
        New UltraProCommand("resources", "查找资源包", "浏览 Minecraft 资源包", "resources texture 资源包 材质包", &HE790),
        New UltraProCommand("shaders", "查找光影", "浏览光影资源与项目说明", "shaders 光影", &HE790),
        New UltraProCommand("batchmods", "批量模组工作区", "输入 Modrinth 项目，预览依赖后下载", "batch mods 批量 模组 依赖", &HE8A5),
        New UltraProCommand("network", "网络与下载工具", "打开网络检测、代理与下载设置", "network proxy 网络 代理 检测", &HE774),
        New UltraProCommand("diagnostics", "诊断与更新工具", "查看脱敏环境摘要和更新状态", "diagnostics update 诊断 更新", &HE9D9),
        New UltraProCommand("advanced", "进阶性能设置", "打开工具工作台中的性能选项", "advanced performance 性能 进阶", &HE713),
        New UltraProCommand("compact", "使用紧凑密度", "缩小操作区域与内容间距，显示更多内容", "density compact 密度 紧凑 缩小 Pro 控件高度与内容间距并保存", &HE8A5),
        New UltraProCommand("comfortable", "使用舒适密度", "使用均衡的操作尺寸与内容间距", "density comfortable 密度 舒适 恢复标准 Pro 控件尺寸并保存", &HE8A5),
        New UltraProCommand("spacious", "使用宽松密度", "增大操作区域与内容间距，更易点击", "density spacious 密度 宽松 增大 Pro 控件高度与内容间距并保存", &HE8A5),
        New UltraProCommand("contrast", "切换增强对比度", "增强文字、边框与表面的可读性", "contrast accessibility 对比度 辅助 提高 Pro 文字、边框和表面可读性", &HE790),
        New UltraProCommand("multiplayer", "打开联机房间", "用 EasyTier 组建虚拟局域网，和朋友一起玩局域网世界", "multiplayer easytier lan 联机 房间 组网 朋友", &HE774),
        New UltraProCommand("donate", "赞助作者", "打开作者的赞助页，支持 PCL Ultra 继续更新", "donate sponsor support 赞助 打赏 支持 作者", &HE8AC),
        New UltraProCommand("wallpaper", "暂停或继续动态壁纸", "仅切换本次会话的壁纸播放", "wallpaper pause 壁纸 暂停", &HE714),
        New UltraProCommand("copydiagnostics", "复制环境诊断摘要", "只复制结构化摘要，不读取账号或原始日志", "copy diagnostics 复制 诊断 摘要", &HE8C8),
        New UltraProCommand("help", "打开帮助中心", "查看本地帮助与项目使用说明", "help docs 帮助 文档", &HE897),
        New UltraProCommand("launcherfolder", "打开启动器目录", "在资源管理器中查看程序所在目录", "launcher directory 启动器 目录", &HE8B7),
        New UltraProCommand("releases", "查看公开发布页", "在浏览器打开项目的 GitHub Releases", "release github 发布 下载", &HE774)
    }

    Public Sub New()
        Background = New SolidColorBrush(Color.FromArgb(110, 8, 18, 34))
        Visibility = Visibility.Collapsed
        KeyboardNavigation.SetTabNavigation(Me, KeyboardNavigationMode.Cycle)
        FocusManager.SetIsFocusScope(Me, True)
        Dim Host As New Grid With {.Background = Brushes.Transparent}
        Child = Host
        CardHost = New Grid With {.MaxWidth = 650, .MaxHeight = 570, .Margin = New Thickness(24, 56, 24, 20), .VerticalAlignment = VerticalAlignment.Top}
        CardShadow = New MyDropShadow With {.CornerRadius = New CornerRadius(24), .ShadowRadius = 5, .Margin = New Thickness(-5, -4, -5, -6), .IsHitTestVisible = False}
        '仅把资源中的阴影参数作为数据；Effect 不进入标题、输入框或结果文字的祖先链。
        CardShadow.SetResourceReference(TagProperty, "UltraProShadow")
        CardShadow.SetBinding(MyDropShadow.ColorProperty, New System.Windows.Data.Binding("Tag.Color") With {.RelativeSource = New System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.Self), .FallbackValue = Color.FromRgb(14, 27, 45)})
        CardShadow.SetBinding(OpacityProperty, New System.Windows.Data.Binding("Tag.Opacity") With {.RelativeSource = New System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.Self), .FallbackValue = 0.1})
        CardHost.Children.Add(CardShadow)
        Card = New Border With {.CornerRadius = New CornerRadius(24), .MaxWidth = 650, .MaxHeight = 570,
            .Padding = New Thickness(26, 22, 26, 22), .BorderThickness = New Thickness(1)}
        Card.SetResourceReference(BackgroundProperty, "UltraProBrushSurfaceRaised")
        Card.SetResourceReference(BorderBrushProperty, "UltraProBrushBorder")
        CardHost.Children.Add(Card)
        Host.Children.Add(CardHost)
        Dim Layout As New Grid
        Layout.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Layout.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Layout.RowDefinitions.Add(New RowDefinition With {.Height = New GridLength(1, GridUnitType.Star)})
        Layout.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Card.Child = Layout
        Dim Header As New DockPanel With {.Margin = New Thickness(0, 0, 0, 16)}
        Dim CloseButton As New UltraProChromeButton With {.Text = "Esc  关闭", .Height = 30, .Padding = New Thickness(10, 0, 10, 0)}
        Automation.AutomationProperties.SetName(CloseButton, "关闭快捷命令")
        DockPanel.SetDock(CloseButton, System.Windows.Controls.Dock.Right)
        Header.Children.Add(CloseButton)
        Dim Heading As New TextBlock With {.Text = "快捷命令", .FontSize = 21, .FontWeight = FontWeights.SemiBold, .VerticalAlignment = VerticalAlignment.Center}
        Heading.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushText")
        Header.Children.Add(Heading)
        Layout.Children.Add(Header)

        Dim InputBorder As New Border With {.CornerRadius = New CornerRadius(10), .BorderThickness = New Thickness(1), .Padding = New Thickness(14, 10, 14, 10), .Margin = New Thickness(0, 0, 0, 12)}
        InputBorder.SetResourceReference(BorderBrushProperty, "UltraProBrushAccent")
        InputBorder.SetResourceReference(BackgroundProperty, "UltraProBrushCanvas")
        SearchInput = New TextBox With {.BorderThickness = New Thickness(0), .Background = Brushes.Transparent, .FontSize = 15, .MaxLength = 120, .AcceptsReturn = False, .VerticalContentAlignment = VerticalAlignment.Center}
        SearchInput.SetResourceReference(Control.FontFamilyProperty, "UltraBodyFont")
        TextOptions.SetTextFormattingMode(SearchInput, TextFormattingMode.Display)
        TextOptions.SetTextRenderingMode(SearchInput, TextRenderingMode.Auto)
        SearchInput.UseLayoutRounding = True
        SearchInput.SnapsToDevicePixels = True
        SearchInput.SetResourceReference(Control.ForegroundProperty, "UltraProBrushText")
        SearchInput.SetResourceReference(TextBox.CaretBrushProperty, "UltraProBrushAccent")
        Automation.AutomationProperties.SetName(SearchInput, "搜索命令、页面或设置")
        Automation.AutomationProperties.SetHelpText(SearchInput, "输入名称或关键词；上下方向键选择，Enter 执行，Escape 关闭。")
        SearchInput.ToolTip = "搜索页面、材质、设置，例如：游戏库 / glass / 动画"
        InputBorder.Child = SearchInput
        Grid.SetRow(InputBorder, 1) : Layout.Children.Add(InputBorder)

        Dim ResultHost As New Grid With {.MinHeight = 100}
        Results = New ListBox With {.Background = Brushes.Transparent, .BorderThickness = New Thickness(0), .HorizontalContentAlignment = HorizontalAlignment.Stretch,
            .MaxHeight = 350, .Padding = New Thickness(0), .Focusable = False}
        Results.ItemContainerStyle = ResultStyle()
        Results.Resources.Add(GetType(System.Windows.Controls.Primitives.ScrollBar), ResultScrollBarStyle())
        Results.SetResourceReference(Control.ForegroundProperty, "UltraProBrushText")
        ScrollViewer.SetHorizontalScrollBarVisibility(Results, ScrollBarVisibility.Disabled)
        ScrollViewer.SetVerticalScrollBarVisibility(Results, ScrollBarVisibility.Auto)
        VirtualizingStackPanel.SetIsVirtualizing(Results, True)
        Automation.AutomationProperties.SetName(Results, "可用快捷命令")
        ResultHost.Children.Add(Results)
        EmptyLabel = New TextBlock With {.Text = "没有匹配的命令。试试 游戏库、材质 或 设置。", .TextWrapping = TextWrapping.Wrap,
            .Margin = New Thickness(12, 24, 12, 24), .Visibility = Visibility.Collapsed}
        EmptyLabel.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushMuted")
        ResultHost.Children.Add(EmptyLabel)
        Grid.SetRow(ResultHost, 2) : Layout.Children.Add(ResultHost)
        Summary = New TextBlock With {.FontSize = 11.5, .Margin = New Thickness(2, 14, 2, 0), .TextWrapping = TextWrapping.Wrap}
        Summary.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushMuted")
        Grid.SetRow(Summary, 3) : Layout.Children.Add(Summary)
        AddHandler SearchInput.TextChanged, Sub() RebuildResults()
        AddHandler PreviewKeyDown, AddressOf PaletteKeyDown
        AddHandler CloseButton.Click, Sub() HidePalette()
        AddHandler Host.MouseLeftButtonDown, Sub(sender, e)
                                                If Object.ReferenceEquals(e.OriginalSource, Host) Then HidePalette()
                                            End Sub
        AddHandler Results.PreviewMouseLeftButtonUp, AddressOf ResultsMouseUp
    End Sub

    Private Shared Function ResultScrollBarStyle() As Style
        'ListBox 内部创建的是原生 ScrollBar；此局部模板不改变应用的滚动条样式。
        Return DirectCast(System.Windows.Markup.XamlReader.Parse(
            <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="{x:Type ScrollBar}">
                <Setter Property="Width" Value="10"/>
                <Setter Property="MinWidth" Value="10"/>
                <Setter Property="Background" Value="Transparent"/>
                <Setter Property="Focusable" Value="False"/>
                <Setter Property="Stylus.IsPressAndHoldEnabled" Value="False"/>
                <Setter Property="Template">
                    <Setter.Value>
                        <ControlTemplate TargetType="{x:Type ScrollBar}">
                            <Grid Background="{TemplateBinding Background}" Margin="0,1">
                                <Track x:Name="PART_Track" Orientation="{TemplateBinding Orientation}" IsDirectionReversed="True" Minimum="{TemplateBinding Minimum}" Maximum="{TemplateBinding Maximum}" ViewportSize="{TemplateBinding ViewportSize}" Value="{Binding Value,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}">
                                    <Track.DecreaseRepeatButton>
                                        <RepeatButton Command="{x:Static ScrollBar.PageUpCommand}" Focusable="False" IsTabStop="False">
                                            <RepeatButton.Template><ControlTemplate TargetType="{x:Type RepeatButton}"><Border Background="Transparent"/></ControlTemplate></RepeatButton.Template>
                                        </RepeatButton>
                                    </Track.DecreaseRepeatButton>
                                    <Track.IncreaseRepeatButton>
                                        <RepeatButton Command="{x:Static ScrollBar.PageDownCommand}" Focusable="False" IsTabStop="False">
                                            <RepeatButton.Template><ControlTemplate TargetType="{x:Type RepeatButton}"><Border Background="Transparent"/></ControlTemplate></RepeatButton.Template>
                                        </RepeatButton>
                                    </Track.IncreaseRepeatButton>
                                    <Track.Thumb>
                                        <Thumb MinHeight="24" Background="{DynamicResource UltraProBrushMuted}">
                                            <Thumb.Style>
                                                <Style TargetType="{x:Type Thumb}">
                                                    <Setter Property="Opacity" Value="0.8"/>
                                                    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="{x:Type Thumb}"><Border Background="{TemplateBinding Background}" CornerRadius="4" Margin="2,0"/></ControlTemplate></Setter.Value></Setter>
                                                    <Style.Triggers>
                                                        <Trigger Property="IsMouseOver" Value="True"><Setter Property="Opacity" Value="1"/></Trigger>
                                                        <Trigger Property="IsDragging" Value="True"><Setter Property="Opacity" Value="1"/></Trigger>
                                                    </Style.Triggers>
                                                </Style>
                                            </Thumb.Style>
                                        </Thumb>
                                    </Track.Thumb>
                                </Track>
                            </Grid>
                        </ControlTemplate>
                    </Setter.Value>
                </Setter>
            </Style>.ToString()), Style)
    End Function

    Private Shared Function ResultStyle() As Style
        Dim Frame As New FrameworkElementFactory(GetType(Border))
        Frame.SetValue(Border.CornerRadiusProperty, New CornerRadius(10))
        For Each Prop In {Border.BackgroundProperty, Border.BorderBrushProperty, Border.BorderThicknessProperty, Border.PaddingProperty}
            Frame.SetBinding(Prop, New System.Windows.Data.Binding(Prop.Name) With {.RelativeSource = New System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)})
        Next
        Dim Presenter As New FrameworkElementFactory(GetType(ContentPresenter))
        Presenter.SetValue(ContentPresenter.ContentSourceProperty, "Content")
        Presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Stretch)
        Frame.AppendChild(Presenter)
        Dim Template As New ControlTemplate(GetType(ListBoxItem)) With {.VisualTree = Frame}
        Dim Result As New Style(GetType(ListBoxItem))
        Result.Setters.Add(New Setter(Control.TemplateProperty, Template))
        Result.Setters.Add(New Setter(Control.BackgroundProperty, Brushes.Transparent))
        Result.Setters.Add(New Setter(Control.BorderBrushProperty, Brushes.Transparent))
        Result.Setters.Add(New Setter(Control.BorderThicknessProperty, New Thickness(1)))
        Result.Setters.Add(New Setter(Control.PaddingProperty, New Thickness(6, 0, 6, 0)))
        Dim Hover As New Trigger With {.Property = IsMouseOverProperty, .Value = True}
        Hover.Setters.Add(New Setter(Control.BackgroundProperty, New DynamicResourceExtension("UltraProBrushAccentSoft")))
        Result.Triggers.Add(Hover)
        Dim Selected As New Trigger With {.Property = ListBoxItem.IsSelectedProperty, .Value = True}
        Selected.Setters.Add(New Setter(Control.BackgroundProperty, New DynamicResourceExtension("UltraProBrushAccentSoft")))
        Selected.Setters.Add(New Setter(Control.BorderBrushProperty, New DynamicResourceExtension("UltraProBrushAccent")))
        Result.Triggers.Add(Selected)
        Return Result
    End Function

    Public Shared Function Search(Query As String, Optional Recent As IEnumerable(Of String) = Nothing) As IEnumerable(Of UltraProCommand)
        Dim Terms = If(Query, "").Trim().Split(New Char() {" "c, ChrW(9)}, StringSplitOptions.RemoveEmptyEntries)
        Dim Candidates = Commands.Where(Function(Item) Terms.All(Function(Term) Item.Keywords.IndexOf(Term, StringComparison.OrdinalIgnoreCase) >= 0))
        If Terms.Length > 0 Then Return Candidates.ToArray()
        Dim RecentList = If(Recent, Enumerable.Empty(Of String)()).ToList()
        Return Candidates.OrderBy(Function(Item) If(RecentList.Contains(Item.Id), RecentList.IndexOf(Item.Id), Integer.MaxValue)).ToArray()
    End Function

    Public Sub ShowPalette()
        If Opened Then
            SearchInput.Focus() : Return
        End If
        PreviousFocus = Keyboard.FocusedElement
        Opened = True
        Visibility = Visibility.Visible
        SearchInput.Text = ""
        LoadRecent()
        RebuildResults()
        UltraMotionCatalog.Play(CardHost, 11)
        Dispatcher.BeginInvoke(DispatcherPriority.Input, New Action(Sub()
                                                                      If Opened Then SearchInput.Focus()
                                                                  End Sub))
    End Sub

    Public Sub HidePalette()
        If Not Opened Then Return
        Opened = False
        Visibility = Visibility.Collapsed
        If PreviousFocus IsNot Nothing Then Keyboard.Focus(PreviousFocus)
        PreviousFocus = Nothing
        RaiseEvent Closed(Me, EventArgs.Empty)
    End Sub

    Public ReadOnly Property IsOpen As Boolean
        Get
            Return Opened
        End Get
    End Property

    Private Sub RebuildResults()
        Results.Items.Clear()
        For Each EntryCommand As UltraProCommand In Search(SearchInput.Text, RecentIds)
            Dim Row As New Grid With {.Margin = New Thickness(5, 8, 5, 8)}
            Row.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(34)})
            Row.ColumnDefinitions.Add(New ColumnDefinition)
            Dim Icon As New TextBlock With {.Text = EntryCommand.Glyph, .FontFamily = New FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), .FontSize = 17, .VerticalAlignment = VerticalAlignment.Center}
            Icon.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushAccent")
            Row.Children.Add(Icon)
            Dim Labels As New StackPanel
            Dim Title As New TextBlock With {.Text = EntryCommand.Title, .FontSize = 13.5, .FontWeight = FontWeights.SemiBold, .TextTrimming = TextTrimming.CharacterEllipsis}
            Title.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushText")
            Dim Detail As New TextBlock With {.Text = EntryCommand.Description, .FontSize = 11.5, .Margin = New Thickness(0, 3, 0, 0), .TextTrimming = TextTrimming.CharacterEllipsis}
            Detail.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushMuted")
            Labels.Children.Add(Title) : Labels.Children.Add(Detail)
            Grid.SetColumn(Labels, 1) : Row.Children.Add(Labels)
            Dim Entry As New ListBoxItem With {.Content = Row, .Tag = EntryCommand.Id, .HorizontalContentAlignment = HorizontalAlignment.Stretch, .Padding = New Thickness(4, 0, 4, 0)}
            Automation.AutomationProperties.SetName(Entry, EntryCommand.Title)
            Results.Items.Add(Entry)
        Next
        EmptyLabel.Visibility = If(Results.Items.Count = 0, Visibility.Visible, Visibility.Collapsed)
        Results.Visibility = If(Results.Items.Count = 0, Visibility.Collapsed, Visibility.Visible)
        If Results.Items.Count > 0 Then Results.SelectedIndex = 0
        Summary.Text = Results.Items.Count & " 个命令 · ↑↓ 选择 · Enter 执行"
    End Sub

    Private Sub PaletteKeyDown(sender As Object, e As KeyEventArgs)
        If Not Opened Then Return
        Select Case e.Key
            Case Key.Escape
                HidePalette() : e.Handled = True
            Case Key.Down, Key.Up
                If Results.Items.Count > 0 Then
                    Dim Delta = If(e.Key = Key.Down, 1, -1)
                    Results.SelectedIndex = (Results.SelectedIndex + Delta + Results.Items.Count) Mod Results.Items.Count
                    Results.ScrollIntoView(Results.SelectedItem)
                End If
                e.Handled = True
            Case Key.Enter
                If SearchInput.IsKeyboardFocusWithin OrElse Results.IsKeyboardFocusWithin Then
                    InvokeSelected() : e.Handled = True
                End If
        End Select
    End Sub

    Private Sub ResultsMouseUp(sender As Object, e As MouseButtonEventArgs)
        Dim Origin = TryCast(e.OriginalSource, DependencyObject)
        If Origin Is Nothing Then Return
        Dim Entry = TryCast(ItemsControl.ContainerFromElement(Results, Origin), ListBoxItem)
        If Entry Is Nothing Then Return
        Results.SelectedItem = Entry
        InvokeSelected()
        e.Handled = True
    End Sub

    Private Sub InvokeSelected()
        Dim Selected = TryCast(Results.SelectedItem, ListBoxItem)
        If Selected Is Nothing Then Return
        Dim Id = CStr(Selected.Tag)
        SaveRecent(Id)
        HidePalette()
        RaiseEvent CommandInvoked(Me, New UltraProCommandEventArgs(Id))
    End Sub

    Private Sub LoadRecent()
        RecentIds.Clear()
        Try
            Dim Items = TryCast(UltraJsonStore.ReadObject(IO.Path.Combine(Paths.BaseThenName, "UltraProCommands.json"))("Recent"), JArray)
            If Items Is Nothing Then Return
            For Each Item In Items.Take(6)
                Dim Key = Item.ToString()
                If Commands.Any(Function(Command) Command.Id = Key) AndAlso Not RecentIds.Contains(Key) Then RecentIds.Add(Key)
            Next
        Catch ex As Exception
            Logger.Warn(ex, "读取 Pro 最近命令失败")
        End Try
    End Sub

    Private Sub SaveRecent(Id As String)
        RecentIds.Remove(Id) : RecentIds.Insert(0, Id)
        If RecentIds.Count > 6 Then RecentIds.RemoveRange(6, RecentIds.Count - 6)
        Try
            UltraJsonStore.WriteObject(IO.Path.Combine(Paths.BaseThenName, "UltraProCommands.json"), New JObject From {{"SchemaVersion", 1}, {"Recent", New JArray(RecentIds)}})
        Catch ex As Exception
            Logger.Warn(ex, "保存 Pro 最近命令失败")
        End Try
    End Sub
End Class
