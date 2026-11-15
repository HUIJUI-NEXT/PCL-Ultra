''' <summary>默认主页使用所选实例的真实状态，订阅在 Loaded/Unloaded 间有效。</summary>
Public Class UltraHomeCard
    Inherits MyCard

    Private ReadOnly DescriptionText As New TextBlock With {.FontSize = 14, .TextWrapping = TextWrapping.Wrap}
    Private ReadOnly DetailText As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 8, 0, 0), .Opacity = 0.75}
    Private Listening As Boolean

    Public Sub New()
        Margin = New Thickness(0, 0, 0, 15)
        Dim Content As New StackPanel With {.Margin = New Thickness(24, 44, 24, 16)}
        DescriptionText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
        DetailText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
        Content.Children.Add(DescriptionText)
        Content.Children.Add(DetailText)
        Dim Actions As New WrapPanel With {.Margin = New Thickness(0, 16, 0, 0)}
        AddAction(Actions, "下载游戏", FormMain.PageType.Download)
        AddAction(Actions, "选择版本", FormMain.PageType.InstanceSelect)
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
            DescriptionText.Text = "尚未选择 Minecraft 版本。"
            DetailText.Text = "从「下载游戏」安装，或在「选择版本」中选择已有版本。"
        Else
            Title = If(HasError, "所选版本需要检查", "当前游戏版本")
            DescriptionText.Text = InstanceName
            DetailText.Text = If(HasError, If(Info, "请在版本设置中检查游戏文件。"), If(String.IsNullOrWhiteSpace(Info), "版本已选中，可使用左侧启动按钮。", Info & vbCrLf & "可使用左侧启动按钮；启动时会检查 Java、账号和游戏文件。"))
        End If
    End Sub
End Class
