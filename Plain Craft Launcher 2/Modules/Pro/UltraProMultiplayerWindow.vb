Imports System.Diagnostics
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Threading

''' <summary>EasyTier 联机房间窗口：填写房间参数、启动虚拟局域网、查看日志与联机说明。</summary>
Public Class UltraProMultiplayerWindow
    Inherits Window

    Private ReadOnly NameBox As New MyTextBox()
    Private ReadOnly SecretBox As New MyTextBox()
    Private ReadOnly PeersBox As New MyTextBox()
    Private ReadOnly SubnetBox As New MyTextBox()
    Private ReadOnly PortBox As New MyTextBox()
    Private ReadOnly HostBox As New MyTextBox()
    Private ReadOnly DhcpCheck As New MyCheckBox With {.Text = "自动分配虚拟 IP（DHCP，推荐）", .Margin = New Thickness(0, 6, 0, 0)}
    Private ReadOnly StatusText As New TextBlock()
    Private ReadOnly IpText As New TextBlock()
    Private ReadOnly CoreText As New TextBlock()
    Private ReadOnly LogBox As New TextBox With {.IsReadOnly = True, .AcceptsReturn = True, .FontFamily = New FontFamily("Consolas"), .FontSize = 11.5, .TextWrapping = TextWrapping.NoWrap, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, .MinHeight = 150}
    Private ReadOnly Timer As New DispatcherTimer With {.Interval = TimeSpan.FromSeconds(1)}
    Private ReadOnly LogPathText As New TextBlock With {.FontSize = 11}
    Private LastLog As String = ""

    Public Shared Function ShowFor(Owner As Window) As Boolean?
        Dim Window As New UltraProMultiplayerWindow()
        If Owner IsNot Nothing AndAlso Owner.IsLoaded Then Window.Owner = Owner
        Return Window.ShowDialog()
    End Function

    Public Sub New()
        Title = "联机房间 · EasyTier"
        Width = 820 : Height = 780 : MinWidth = 720 : MinHeight = 640
        WindowStartupLocation = WindowStartupLocation.CenterOwner
        ShowInTaskbar = False
        SetResourceReference(BackgroundProperty, "UltraProBrushCanvas")
        SetResourceReference(ForegroundProperty, "UltraProBrushText")
        Dim Root As New Grid With {.Margin = New Thickness(26, 22, 26, 20)}
        For i = 0 To 4
            Root.RowDefinitions.Add(New RowDefinition With {.Height = If(i = 3, New GridLength(1, GridUnitType.Star), GridLength.Auto)})
        Next
        Root.Children.Add(BuildHeader())
        Dim Status = BuildStatusCard()
        Grid.SetRow(Status, 1)
        Root.Children.Add(Status)
        Dim Form = BuildFormCard()
        Grid.SetRow(Form, 2)
        Root.Children.Add(Form)
        Dim LogCard = BuildLogCard()
        Grid.SetRow(LogCard, 3)
        Root.Children.Add(LogCard)
        Dim Footer = BuildFooter()
        Grid.SetRow(Footer, 4)
        Root.Children.Add(Footer)
        Content = Root
        AddHandler PreviewKeyDown, Sub(sender, e) If e.Key = Key.Escape Then Close()
        AddHandler Timer.Tick, AddressOf Tick
        AddHandler Loaded, AddressOf OnLoaded
        AddHandler Closed, Sub() Timer.Stop()
        Automation.AutomationProperties.SetName(LogBox, "EasyTier 运行日志")
    End Sub

    Private Function BuildHeader() As FrameworkElement
        Dim Block As New StackPanel()
        Block.Children.Add(New TextBlock With {.Text = "把朋友拉进同一个世界", .FontSize = 24, .FontWeight = FontWeights.SemiBold})
        Dim Note As New TextBlock With {
            .Text = "基于 EasyTier 建立点对点虚拟局域网：主机开放单人世界，朋友输入主机虚拟 IP 与端口即可加入。",
            .TextWrapping = TextWrapping.Wrap,
            .Margin = New Thickness(0, 6, 0, 0),
            .FontSize = 12
        }
        Note.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushMuted")
        Block.Children.Add(Note)
        Return Block
    End Function

    Private Function BuildStatusCard() As FrameworkElement
        Dim Card As New Border With {.CornerRadius = New CornerRadius(14), .Padding = New Thickness(18, 14, 18, 14), .BorderThickness = New Thickness(1), .Margin = New Thickness(0, 16, 0, 0)}
        Card.SetResourceReference(Border.BackgroundProperty, "UltraProBrushSurface")
        Card.SetResourceReference(Border.BorderBrushProperty, "UltraProBrushBorder")
        Dim Layout As New Grid()
        Layout.ColumnDefinitions.Add(New ColumnDefinition())
        Layout.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        Dim Lines As New StackPanel()
        StatusText.FontSize = 13 : StatusText.FontWeight = FontWeights.SemiBold
        IpText.FontSize = 12 : IpText.Margin = New Thickness(0, 4, 0, 0)
        CoreText.FontSize = 11 : CoreText.Margin = New Thickness(0, 4, 0, 0) : CoreText.TextTrimming = TextTrimming.CharacterEllipsis
        Lines.Children.Add(StatusText) : Lines.Children.Add(IpText) : Lines.Children.Add(CoreText)
        Layout.Children.Add(Lines)
        Dim Actions As New WrapPanel With {.VerticalAlignment = VerticalAlignment.Center}
        Dim StartButton = MakeButton("启动联机", True)
        Dim StopButton = MakeButton("停止")
        StartButton.Margin = New Thickness(0, 0, 8, 0)
        AddHandler StartButton.Click, AddressOf StartClicked
        AddHandler StopButton.Click, AddressOf StopClicked
        Actions.Children.Add(StartButton) : Actions.Children.Add(StopButton)
        Grid.SetColumn(Actions, 1)
        Layout.Children.Add(Actions)
        Card.Child = Layout
        Return Card
    End Function

    Private Function BuildFormCard() As FrameworkElement
        Dim Card As New Border With {.CornerRadius = New CornerRadius(14), .Padding = New Thickness(18, 14, 18, 12), .BorderThickness = New Thickness(1), .Margin = New Thickness(0, 12, 0, 0)}
        Card.SetResourceReference(Border.BackgroundProperty, "UltraProBrushSurface")
        Card.SetResourceReference(Border.BorderBrushProperty, "UltraProBrushBorder")
        Dim Layout As New Grid()
        Layout.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(104)})
        Layout.ColumnDefinitions.Add(New ColumnDefinition())
        For i = 0 To 5
            Layout.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Next
        AddRow(Layout, 0, "网络名称", NameBox, "同一房间请填写完全相同的名称")
        AddRow(Layout, 1, "网络密码", SecretBox, "用于保护房间，不要告诉房间外的人")
        AddRow(Layout, 2, "共享节点", PeersBox, "多个节点用空格或分号分隔，例如 tcp://public.easytier.cn:11010")
        AddRow(Layout, 3, "固定网段", SubnetBox, "仅在关闭自动分配时生效，例如 10.126.126.0/24")
        Dim Pair As New Grid With {.Margin = New Thickness(0, 6, 0, 0)}
        Pair.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(70)})
        Pair.ColumnDefinitions.Add(New ColumnDefinition())
        Pair.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(70)})
        Pair.ColumnDefinitions.Add(New ColumnDefinition())
        Dim PortLabel = MakeLabel("监听端口")
        Dim HostLabel = MakeLabel("主机名")
        HostLabel.Margin = New Thickness(14, 0, 0, 0)
        PortBox.MinWidth = 90 : HostBox.MinWidth = 120
        Pair.Children.Add(PortLabel)
        Grid.SetColumn(PortBox, 1) : Pair.Children.Add(PortBox)
        Grid.SetColumn(HostLabel, 2) : Pair.Children.Add(HostLabel)
        Grid.SetColumn(HostBox, 3) : Pair.Children.Add(HostBox)
        Grid.SetRow(Pair, 4)
        Grid.SetColumnSpan(Pair, 2)
        Layout.Children.Add(Pair)
        DhcpCheck.SetResourceReference(Control.ForegroundProperty, "UltraProBrushText")
        Grid.SetRow(DhcpCheck, 5)
        Grid.SetColumnSpan(DhcpCheck, 2)
        Layout.Children.Add(DhcpCheck)
        AddHandler DhcpCheck.Change, Sub(sender, user) SubnetBox.IsEnabled = Not DhcpCheck.Checked
        Card.Child = Layout
        Return Card
    End Function

    Private Function BuildLogCard() As FrameworkElement
        Dim Card As New Border With {.CornerRadius = New CornerRadius(14), .Padding = New Thickness(16, 12, 16, 14), .BorderThickness = New Thickness(1), .Margin = New Thickness(0, 12, 0, 0)}
        Card.SetResourceReference(Border.BackgroundProperty, "UltraProBrushSurface")
        Card.SetResourceReference(Border.BorderBrushProperty, "UltraProBrushBorder")
        Dim Layout As New Grid()
        Layout.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Layout.RowDefinitions.Add(New RowDefinition With {.Height = New GridLength(1, GridUnitType.Star)})
        Dim Head As New DockPanel()
        Dim Title As New TextBlock With {.Text = "运行日志", .FontSize = 12, .FontWeight = FontWeights.SemiBold}
        Title.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushText")
        Head.Children.Add(Title)
        LogPathText.Text = "日志文件：" & UltraProMultiplayer.LogPath
        LogPathText.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushMuted")
        DockPanel.SetDock(LogPathText, System.Windows.Controls.Dock.Right)
        Head.Children.Add(LogPathText)
        Layout.Children.Add(Head)
        LogBox.Margin = New Thickness(0, 8, 0, 0)
        LogBox.SetResourceReference(TextBox.BackgroundProperty, "UltraProBrushSurfaceRaised")
        LogBox.SetResourceReference(TextBox.ForegroundProperty, "UltraProBrushMuted")
        LogBox.SetResourceReference(TextBox.BorderBrushProperty, "UltraProBrushBorder")
        Grid.SetRow(LogBox, 1)
        Layout.Children.Add(LogBox)
        Card.Child = Layout
        Return Card
    End Function

    Private Function BuildFooter() As FrameworkElement
        Dim FooterBar As New DockPanel With {.LastChildFill = False, .Margin = New Thickness(0, 14, 0, 0)}
        Dim Download = MakeButton("下载 EasyTier 核心")
        Dim Copy = MakeButton("复制联机信息", True)
        Dim OpenLog = MakeButton("打开日志")
        Dim Save = MakeButton("保存设置")
        Dim CloseButton = MakeButton("关闭")
        For Each Item In {Download, OpenLog, Save}
            Item.Margin = New Thickness(0, 0, 8, 0)
        Next
        AddHandler Download.Click, AddressOf DownloadClicked
        AddHandler Copy.Click, AddressOf CopyClicked
        AddHandler OpenLog.Click, AddressOf OpenLogClicked
        AddHandler Save.Click, AddressOf SaveClicked
        AddHandler CloseButton.Click, Sub() Close()
        FooterBar.Children.Add(Download)
        FooterBar.Children.Add(OpenLog)
        FooterBar.Children.Add(Save)
        DockPanel.SetDock(Copy, System.Windows.Controls.Dock.Right) : FooterBar.Children.Add(Copy)
        DockPanel.SetDock(CloseButton, System.Windows.Controls.Dock.Right) : FooterBar.Children.Add(CloseButton)
        Return FooterBar
    End Function

    Private Shared Sub AddRow(Layout As Grid, Row As Integer, LabelText As String, Box As TextBox, Hint As String)
        Dim Label = MakeLabel(LabelText)
        Label.Margin = New Thickness(0, 10, 10, 0)
        Grid.SetRow(Label, Row)
        Layout.Children.Add(Label)
        Box.Margin = New Thickness(0, 6, 0, 0)
        Box.ToolTip = Hint
        Box.SetResourceReference(TextBox.BackgroundProperty, "UltraProBrushSurfaceRaised")
        Box.SetResourceReference(TextBox.ForegroundProperty, "UltraProBrushText")
        Box.SetResourceReference(TextBox.BorderBrushProperty, "UltraProBrushBorder")
        Grid.SetRow(Box, Row)
        Grid.SetColumn(Box, 1)
        Layout.Children.Add(Box)
    End Sub

    Private Shared Function MakeLabel(Text As String) As TextBlock
        Dim Result As New TextBlock With {.Text = Text, .FontSize = 12, .VerticalAlignment = VerticalAlignment.Center}
        Result.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushMuted")
        Return Result
    End Function

    Private Shared Function MakeButton(Text As String, Optional Primary As Boolean = False) As MyButton
        Dim Result As New MyButton With {.Text = Text, .MinHeight = 34, .MinWidth = 104, .Cursor = Cursors.Hand, .TextPadding = New Thickness(16, 8, 16, 8)}
        If Primary Then Result.ColorType = MyButton.ColorState.Highlight
        Return Result
    End Function

    Private Sub OnLoaded(sender As Object, e As EventArgs)
        Dim Config = UltraProMultiplayer.LoadConfig()
        NameBox.Text = If(Config.NetworkName, "")
        SecretBox.Text = If(Config.NetworkSecret, "")
        PeersBox.Text = If(String.IsNullOrWhiteSpace(Config.Peers), UltraProMultiplayer.DefaultPeer, Config.Peers)
        SubnetBox.Text = If(Config.StaticSubnet, "10.126.126.0/24")
        PortBox.Text = If(Config.ListenPort > 0, Config.ListenPort.ToString(), "11010")
        HostBox.Text = If(Config.Hostname, "")
        DhcpCheck.Checked = Config.UseDhcp
        SubnetBox.IsEnabled = Not Config.UseDhcp
        Timer.Start()
        RefreshStatus()
        EnsureBundledCoreOnLoad(Me, New RoutedEventArgs())
    End Sub

    Private Function ReadConfig() As UltraMultiplayerConfig
        Dim Result As New UltraMultiplayerConfig()
        Result.NetworkName = NameBox.Text.Trim()
        Result.NetworkSecret = SecretBox.Text.Trim()
        Result.Peers = PeersBox.Text.Trim()
        Result.UseDhcp = DhcpCheck.Checked
        Result.StaticSubnet = SubnetBox.Text.Trim()
        Dim Port As Integer
        Result.ListenPort = If(Integer.TryParse(PortBox.Text.Trim(), Port) AndAlso Port > 0, Port, 0)
        Result.Hostname = HostBox.Text.Trim()
        If Result.NetworkName = "" Then Result.NetworkName = "PCL-Ultra-" & Guid.NewGuid().ToString("N").Substring(0, 4).ToUpperInvariant()
        If Result.NetworkSecret = "" Then Result.NetworkSecret = Guid.NewGuid().ToString("N").Substring(0, 10)
        If Result.Peers = "" Then Result.Peers = UltraProMultiplayer.DefaultPeer
        NameBox.Text = Result.NetworkName : SecretBox.Text = Result.NetworkSecret : PeersBox.Text = Result.Peers
        Return Result
    End Function

    Private Sub StartClicked(sender As Object, e As MouseButtonEventArgs)
        Dim Config = ReadConfig()
        UltraProMultiplayer.SaveConfig(Config)
        Select Case UltraProMultiplayer.Start(Config)
            Case MultiplayerStartResult.Started
                RefreshStatus()
            Case MultiplayerStartResult.AlreadyRunning
                MessageBox.Show(Me, "联机核心已经在运行。", "联机房间", MessageBoxButton.OK, MessageBoxImage.Information)
            Case MultiplayerStartResult.CoreMissing
                If MessageBox.Show(Me, "没有找到 easytier-core.exe。是否打开下载页面？", "缺少联机核心", MessageBoxButton.YesNo, MessageBoxImage.Question) = MessageBoxResult.Yes Then
                    OpenPage(UltraProMultiplayer.DownloadPage)
                End If
            Case MultiplayerStartResult.InvalidConfig
                MessageBox.Show(Me, "请填写网络名称与网络密码。", "联机房间", MessageBoxButton.OK, MessageBoxImage.Warning)
            Case Else
                MessageBox.Show(Me, "联机核心没有成功启动。请查看日志；若提示权限不足，请以管理员身份运行启动器。", "联机房间", MessageBoxButton.OK, MessageBoxImage.Warning)
        End Select
        RefreshStatus()
    End Sub

    Private Sub StopClicked(sender As Object, e As MouseButtonEventArgs)
        UltraProMultiplayer.Stop()
        RefreshStatus()
    End Sub

    Private Sub SaveClicked(sender As Object, e As MouseButtonEventArgs)
        UltraProMultiplayer.SaveConfig(ReadConfig())
        MessageBox.Show(Me, "联机设置已保存到本机启动器目录。", "联机房间", MessageBoxButton.OK, MessageBoxImage.Information)
    End Sub

    Private Sub DownloadClicked(sender As Object, e As MouseButtonEventArgs)
        OpenPage(UltraProMultiplayer.DownloadPage)
    End Sub

    Private Sub CopyClicked(sender As Object, e As MouseButtonEventArgs)
        Try
            Clipboard.SetText(UltraProMultiplayer.BuildShareText(ReadConfig()))
            MessageBox.Show(Me, "联机信息已复制，可以发给朋友。", "联机房间", MessageBoxButton.OK, MessageBoxImage.Information)
        Catch ex As Exception
            MessageBox.Show(Me, "复制失败：" & ex.Message, "联机房间", MessageBoxButton.OK, MessageBoxImage.Warning)
        End Try
    End Sub

    Private Sub OpenLogClicked(sender As Object, e As MouseButtonEventArgs)
        Try
            Dim Folder = IO.Path.GetDirectoryName(UltraProMultiplayer.LogPath)
            IO.Directory.CreateDirectory(Folder)
            Process.Start("explorer.exe", """" & Folder & """")
        Catch ex As Exception
            MessageBox.Show(Me, "无法打开日志目录：" & ex.Message, "联机房间", MessageBoxButton.OK, MessageBoxImage.Warning)
        End Try
    End Sub

    Private Shared Sub OpenPage(Url As String)
        Try
            Process.Start(New ProcessStartInfo(Url) With {.UseShellExecute = True})
        Catch ex As Exception
            Logger.Warn("无法打开链接：" & ex.Message)
        End Try
    End Sub

    Private Sub Tick(sender As Object, e As EventArgs)
        RefreshStatus()
        Dim Text = UltraProMultiplayer.RecentLog(120)
        If Text <> LastLog Then
            LastLog = Text
            LogBox.Text = If(Text = "", "（等待启动；日志会显示核心输出的连接信息）", Text)
            LogBox.ScrollToEnd()
        End If
    End Sub

    Private Sub EnsureBundledCoreOnLoad(sender As Object, e As RoutedEventArgs)
        If UltraProMultiplayer.FindCore() <> "" Then Return
        StatusText.Text = "状态：正在解压内置 EasyTier 核心…"
        System.Threading.Tasks.Task.Run(Function() UltraProMultiplayer.EnsureBundledCore()).ContinueWith(
            Sub(Finished)
                Dispatcher.BeginInvoke(New Action(Sub() RefreshStatus()))
            End Sub)
    End Sub

    Private Sub RefreshStatus()
        Dim Core = UltraProMultiplayer.FindCore()
        Dim Running = UltraProMultiplayer.IsRunning
        If Core = "" Then
            StatusText.Text = "状态：未安装 EasyTier 核心"
            CoreText.Text = "将 easytier-core.exe 放到启动器目录或 EasyTier 子目录，或使用下方按钮下载。"
        ElseIf Running Then
            StatusText.Text = "状态：联机核心运行中"
            CoreText.Text = "核心：" & Core
        Else
            StatusText.Text = "状态：已停止"
            CoreText.Text = "核心：" & Core
        End If
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, If(Running, "UltraProBrushAccent", "UltraProBrushText"))
        IpText.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushMuted")
        CoreText.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushMuted")
        Dim Ip = UltraProMultiplayer.DetectedIp()
        IpText.Text = If(Ip = "", "虚拟 IP：启动后在日志中确认", "虚拟 IP：" & Ip & "（朋友用它加端口连接）")
    End Sub
End Class
