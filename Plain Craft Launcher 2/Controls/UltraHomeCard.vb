''' <summary>默认主页使用所选实例的真实状态，订阅在 Loaded/Unloaded 间有效。</summary>
Public Class UltraHomeCard
    Inherits MyCard

    Private ReadOnly DescriptionText As New TextBlock With {.FontSize = 24, .FontWeight = FontWeights.SemiBold, .TextWrapping = TextWrapping.Wrap}
    Private ReadOnly DetailText As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 10, 0, 0)}
    Private ReadOnly PrimaryAction As MyButton
    Private Listening As Boolean

    Public Sub New()
        Margin = New Thickness(0, 0, 0, 15)
        Dim Content As New StackPanel With {.Margin = New Thickness(24, 44, 24, 16)}
        '此控件也可出现在传统浅色自定义主页，沿用 MyCard 的配套文字画刷。
        DescriptionText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
        DetailText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
        DetailText.Opacity = 0.75
        Content.Children.Add(DescriptionText)
        Content.Children.Add(DetailText)
        Dim Actions As New WrapPanel With {.Margin = New Thickness(0, 16, 0, 0)}
        PrimaryAction = New MyButton With {.Text = "打开游戏库", .Height = 36, .MinWidth = 120, .ColorType = MyButton.ColorState.Highlight, .Margin = New Thickness(0, 0, 8, 8)}
        AddHandler PrimaryAction.Click,
            Sub(sender, e)
                If McInstanceSelected Is Nothing Then
                    FrmMain?.PageChange(FormMain.PageType.InstanceSelect)
                ElseIf McInstanceSelected.State = McInstance.McInstanceState.Error Then
                    PageInstanceOverall.OpenInstanceFolder(McInstanceSelected)
                ElseIf McLaunchLoader.State <> LoadState.Loading Then
                    FrmLaunchLeft?.LaunchButtonClick()
                End If
            End Sub
        Actions.Children.Add(PrimaryAction)
        AddAction(Actions, "安装游戏", FormMain.PageType.Download)
        AddAction(Actions, "切换实例", FormMain.PageType.InstanceSelect)
        AddAction(Actions, "启动设置", FormMain.PageType.Setup)
        AddAction(Actions, "Ultra 面板", FormMain.PageType.Ultra)
        Content.Children.Add(Actions)
        Children.Add(Content)
        AddHandler Loaded, AddressOf Attach
        AddHandler Unloaded, AddressOf Detach
    End Sub

    Private Sub AddAction(Host As Panel, Caption As String, Target As FormMain.PageType)
        Dim Button As New MyButton With {.Text = Caption, .Height = 34, .MinWidth = 120, .Margin = New Thickness(0, 0, 8, 8)}
        AddHandler Button.Click, Sub(sender, e) FrmMain?.PageChange(Target)
        Host.Children.Add(Button)
    End Sub

    Private Sub Attach(sender As Object, e As RoutedEventArgs)
        If Not Listening Then
            AddHandler SelectedInstanceChanged, AddressOf SelectionChanged
            Listening = True
        End If
        RefreshSelection()
    End Sub

    Private Sub Detach(sender As Object, e As RoutedEventArgs)
        If Not Listening Then Return
        RemoveHandler SelectedInstanceChanged, AddressOf SelectionChanged
        Listening = False
    End Sub

    Private Sub SelectionChanged(sender As Object, e As EventArgs)
        If Dispatcher.CheckAccess() Then
            RefreshSelection()
        Else
            Dispatcher.BeginInvoke(New Action(AddressOf RefreshSelection))
        End If
    End Sub

    Private Sub RefreshSelection()
        Dim Instance = McInstanceSelected
        SetState(Instance?.Name, Instance?.Info, Instance IsNot Nothing AndAlso Instance.State = McInstance.McInstanceState.Error)
    End Sub

    Public Sub SetState(InstanceName As String, Info As String, HasError As Boolean)
        If String.IsNullOrWhiteSpace(InstanceName) Then
            Title = "开始使用 PCL Ultra"
            DescriptionText.Text = "下一段冒险，从这里开始。"
            DetailText.Text = "还没有选中 Minecraft 实例。打开游戏库选择已有版本，或安装一个新版本。"
            PrimaryAction.Text = "打开游戏库"
        Else
            Title = If(HasError, "所选实例需要检查", "当前游戏实例")
            DescriptionText.Text = InstanceName
            DetailText.Text = If(HasError, If(String.IsNullOrWhiteSpace(Info), "请打开实例目录检查游戏文件。", Info), If(String.IsNullOrWhiteSpace(Info), "实例已选中。启动时会检查 Java、账号和游戏文件。", Info & vbCrLf & "启动时会检查 Java、账号和游戏文件。"))
            PrimaryAction.Text = If(HasError, "检查实例目录", "启动当前实例")
        End If
    End Sub
End Class
