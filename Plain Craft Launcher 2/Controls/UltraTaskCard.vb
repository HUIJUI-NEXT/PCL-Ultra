''' <summary>任务中心的展示卡片；只读取 Loader 状态，取消由页面转发给原业务 API。</summary>
Public Class UltraTaskCard
    Inherits MyCard

    Public Event CancelRequested As EventHandler
    Private ReadOnly Rows As New Grid With {.Margin = New Thickness(0, 8, 0, 0)}
    Private ReadOnly Indicators As New List(Of TextBlock)
    Private ReadOnly Labels As New List(Of TextBlock)
    Private ReadOnly StepBars As New List(Of ProgressBar)
    Private ReadOnly TaskTitle As New TextBlock With {.FontSize = 15, .FontWeight = FontWeights.SemiBold, .TextWrapping = TextWrapping.Wrap}
    Private ReadOnly StateText As New TextBlock With {.FontSize = 11.5}
    Private ReadOnly StateBadge As New Border With {.CornerRadius = New CornerRadius(6), .Padding = New Thickness(8, 4, 8, 4), .HorizontalAlignment = HorizontalAlignment.Left}
    Private ReadOnly ProgressText As New TextBlock With {.FontSize = 12, .FontWeight = FontWeights.SemiBold}
    Private ReadOnly StepSummary As New TextBlock With {.FontSize = 11.5}
    Private ReadOnly MainProgress As New ProgressBar With {.Minimum = 0, .Maximum = 100, .Height = 5, .BorderThickness = New Thickness(0), .Margin = New Thickness(0, 10, 0, 10)}
    Private ReadOnly ActionButton As New MyButton With {.Text = "取消任务", .Height = 32, .MinWidth = 90, .Margin = New Thickness(16, 0, 0, 0), .VerticalAlignment = VerticalAlignment.Top}
    Private ReadOnly DetailToggle As New MyButton With {.Text = "收起步骤", .Height = 28, .MinWidth = 116}
    Private ReadOnly CopyButton As New MyButton With {.Text = "复制错误详情", .Height = 30, .MinWidth = 114, .Margin = New Thickness(0, 10, 0, 0), .HorizontalAlignment = HorizontalAlignment.Left, .Visibility = Visibility.Collapsed}
    Private ShowingError As Boolean
    Private StepsExpanded As Boolean = True
    Private ErrorExpanded As Boolean
    Private LastError As String

    Public Sub New()
        Margin = New Thickness(0, 0, 0, 14)
        HasMouseAnimation = False
        ShowTitleChrome = False
        MainTextBlock.Visibility = Visibility.Collapsed
        Dim Content As New StackPanel With {.Margin = New Thickness(22, 18, 22, 18)}
        Children.Add(Content)
        Dim Header As New Grid
        Header.ColumnDefinitions.Add(New ColumnDefinition)
        Header.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        Dim HeaderText As New StackPanel
        TaskTitle.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
        HeaderText.Children.Add(TaskTitle)
        StateBadge.Child = StateText
        StateBadge.Margin = New Thickness(0, 8, 0, 0)
        HeaderText.Children.Add(StateBadge)
        Header.Children.Add(HeaderText)
        Grid.SetColumn(ActionButton, 1) : Header.Children.Add(ActionButton)
        Content.Children.Add(Header)
        Dim ProgressHeader As New Grid With {.Margin = New Thickness(0, 14, 0, 0)}
        ProgressHeader.ColumnDefinitions.Add(New ColumnDefinition)
        ProgressHeader.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        StepSummary.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
        ProgressText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush2")
        ProgressHeader.Children.Add(StepSummary)
        Grid.SetColumn(ProgressText, 1) : ProgressHeader.Children.Add(ProgressText)
        Content.Children.Add(ProgressHeader)
        MainProgress.SetResourceReference(Control.BackgroundProperty, "ColorBrush7")
        MainProgress.SetResourceReference(Control.ForegroundProperty, "ColorBrush3")
        Content.Children.Add(MainProgress)
        Dim DetailsHeader As New Grid
        DetailsHeader.ColumnDefinitions.Add(New ColumnDefinition)
        DetailsHeader.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        Dim Caption As New TextBlock With {.Text = "执行详情", .FontSize = 11.5, .VerticalAlignment = VerticalAlignment.Center}
        Caption.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
        DetailsHeader.Children.Add(Caption)
        Grid.SetColumn(DetailToggle, 1) : DetailsHeader.Children.Add(DetailToggle)
        Content.Children.Add(DetailsHeader)
        Rows.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(52)})
        Rows.ColumnDefinitions.Add(New ColumnDefinition)
        Content.Children.Add(Rows)
        Content.Children.Add(CopyButton)
        AddHandler ActionButton.Click, Sub(sender, e) RaiseEvent CancelRequested(Me, EventArgs.Empty)
        AddHandler DetailToggle.Click, AddressOf ToggleDetails
        AddHandler CopyButton.Click, Sub(sender, e)
                                         If String.IsNullOrEmpty(LastError) Then Return
                                         ClipboardSet(LastError, False)
                                         Hint("已复制错误详情", HintType.Green)
                                     End Sub
    End Sub

    Public Shared Function HasKnownProgress(Value As Double) As Boolean
        Return Not Double.IsNaN(Value) AndAlso Not Double.IsInfinity(Value) AndAlso Value >= 0 AndAlso Value <= 1
    End Function

    Private Sub ToggleDetails(sender As Object, e As MouseButtonEventArgs)
        If ShowingError Then
            ErrorExpanded = Not ErrorExpanded
            If Rows.Children.Count > 0 Then DirectCast(Rows.Children(0), TextBlock).MaxHeight = If(ErrorExpanded, Double.PositiveInfinity, 96)
            DetailToggle.Text = If(ErrorExpanded, "收起错误详情", "展开错误详情")
        Else
            StepsExpanded = Not StepsExpanded
            Rows.Visibility = If(StepsExpanded, Visibility.Visible, Visibility.Collapsed)
            DetailToggle.Text = If(StepsExpanded, "收起步骤", "展开步骤")
        End If
        TriggerForceResize()
    End Sub

    Public Sub UpdateTask(Loader As LoaderBase, Tasks As IList(Of LoaderBase))
        If Loader Is Nothing Then Return
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() UpdateTask(Loader, Tasks)))
            Return
        End If
        If Tasks Is Nothing Then Tasks = New List(Of LoaderBase)
        Title = Loader.Name
        If TaskTitle.Text <> Loader.Name Then TaskTitle.Text = Loader.Name
        Automation.AutomationProperties.SetName(Me, Loader.Name)
        Dim Failed = Loader.State = LoadState.Failed
        Dim Status As String
        Select Case Loader.State
            Case LoadState.Loading : Status = "正在进行"
            Case LoadState.Waiting : Status = "等待开始"
            Case LoadState.Failed : Status = "需要处理"
            Case LoadState.Finished : Status = "已完成"
            Case LoadState.Canceled : Status = "已取消"
            Case Else : Status = "准备中"
        End Select
        StateText.Text = Status
        StateText.SetResourceReference(TextBlock.ForegroundProperty, If(Failed, "ColorBrushRedDark", "ColorBrush2"))
        StateBadge.SetResourceReference(Border.BackgroundProperty, If(Failed, "ColorBrushRedBack", "ColorBrush7"))
        ActionButton.Text = If(Failed OrElse Loader.State = LoadState.Finished OrElse Loader.State = LoadState.Canceled, "关闭详情", "取消任务")
        ActionButton.ToolTip = If(Failed, "关闭这条错误记录，不会重新下载", "通过原任务接口取消当前任务")
        Dim Progress = Loader.Progress
        'LoaderBase 对失败/取消返回 1；这只是终止状态，不应显示为已完成 100%。
        Dim Known = HasKnownProgress(Progress) AndAlso Not Failed AndAlso Loader.State <> LoadState.Canceled
        MainProgress.Value = If(Known, Progress * 100, 0)
        MainProgress.SetResourceReference(Control.ForegroundProperty, If(Failed, "ColorBrushRedDark", "ColorBrush3"))
        ProgressText.Text = If(Failed, "未完成", If(Loader.State = LoadState.Canceled, "已取消", If(Known, Math.Floor(Progress * 100).ToString() & "%", "进度暂不可用")))
        Dim Done = Tasks.Where(Function(Task) Task.State = LoadState.Finished).Count()
        StepSummary.Text = If(Failed, "任务未完成 · 可查看并复制错误详情", If(Tasks.Count = 0, Status, Done & " / " & Tasks.Count & " 个步骤完成"))
        If Failed Then
            ShowFailure(If(Loader.Error Is Nothing, "任务失败，但未提供错误详情。", Loader.Error.GetDisplay(True)))
            Return
        End If
        CopyButton.Visibility = Visibility.Collapsed
        DetailToggle.Visibility = If(Tasks.Count > 0, Visibility.Visible, Visibility.Collapsed)
        If ShowingError OrElse Indicators.Count <> Tasks.Count Then
            ShowingError = False
            LastError = Nothing
            Rows.Children.Clear() : Rows.RowDefinitions.Clear()
            Indicators.Clear() : Labels.Clear() : StepBars.Clear()
            For i = 0 To Tasks.Count - 1
                Rows.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
                Dim Indicator As New TextBlock With {.HorizontalAlignment = HorizontalAlignment.Left, .Margin = New Thickness(0, 9, 0, 9), .FontSize = 11.5}
                Dim StepLayout As New StackPanel With {.Margin = New Thickness(0, 7, 0, 7)}
                Dim Label As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .FontSize = 12}
                Label.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
                Dim Bar As New ProgressBar With {.Minimum = 0, .Maximum = 100, .Height = 3, .Margin = New Thickness(0, 6, 0, 0), .BorderThickness = New Thickness(0)}
                Bar.SetResourceReference(Control.BackgroundProperty, "ColorBrush7")
                Bar.SetResourceReference(Control.ForegroundProperty, "ColorBrush3")
                StepLayout.Children.Add(Label) : StepLayout.Children.Add(Bar)
                Grid.SetRow(Indicator, i) : Grid.SetRow(StepLayout, i) : Grid.SetColumn(StepLayout, 1)
                Rows.Children.Add(Indicator) : Rows.Children.Add(StepLayout)
                Indicators.Add(Indicator) : Labels.Add(Label) : StepBars.Add(Bar)
            Next
        End If
        Rows.Visibility = If(StepsExpanded, Visibility.Visible, Visibility.Collapsed)
        DetailToggle.Text = If(StepsExpanded, "收起步骤", "展开步骤")
        For i = 0 To Tasks.Count - 1
            Dim Task = Tasks(i)
            If Labels(i).Text <> Task.Name Then Labels(i).Text = Task.Name
            Dim StepProgress = Task.Progress
            StepBars(i).Value = If(HasKnownProgress(StepProgress), StepProgress * 100, 0)
            StepBars(i).Visibility = If(Task.State = LoadState.Loading AndAlso HasKnownProgress(StepProgress), Visibility.Visible, Visibility.Collapsed)
            Indicators(i).SetResourceReference(TextBlock.ForegroundProperty, If(Task.State = LoadState.Failed, "ColorBrushRedDark", "ColorBrush2"))
            Labels(i).ToolTip = If(Task.State = LoadState.Failed AndAlso Task.Error IsNot Nothing, Task.Error.GetDisplay(True), Nothing)
            Select Case Task.State
                Case LoadState.Loading : Indicators(i).Text = If(HasKnownProgress(StepProgress), Math.Floor(StepProgress * 100).ToString() & "%", "进行中")
                Case LoadState.Finished : Indicators(i).Text = "完成"
                Case LoadState.Failed : Indicators(i).Text = "失败"
                Case LoadState.Canceled : Indicators(i).Text = "取消"
                Case Else : Indicators(i).Text = "等待"
            End Select
        Next
    End Sub

    Private Sub ShowFailure(Message As String)
        If Not ShowingError Then
            Rows.Children.Clear() : Rows.RowDefinitions.Clear()
            Dim Detail As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .ToolTip = "可展开阅读完整详情，或使用下方按钮复制", .MaxHeight = If(ErrorExpanded, Double.PositiveInfinity, 96), .FontSize = 12}
            Detail.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
            Grid.SetColumnSpan(Detail, 2)
            Rows.Children.Add(Detail)
            ShowingError = True
        End If
        If LastError <> Message Then
            DirectCast(Rows.Children(0), TextBlock).Text = Message
            LastError = Message
        End If
        Rows.Visibility = Visibility.Visible
        DetailToggle.Visibility = Visibility.Visible
        DetailToggle.Text = If(ErrorExpanded, "收起错误详情", "展开错误详情")
        CopyButton.Visibility = Visibility.Visible
    End Sub
End Class
