Public Class PageSpeedRight
    Private ProFilter As Integer
    Private LastSummary As String

    Private Sub Init() Handles Me.Loaded
        PanBack.ScrollToHome()
        RefreshProTaskSummary()
    End Sub

    Private Sub FilterAll(sender As Object, e As MouseButtonEventArgs) Handles BtnTaskAll.Click
        SetTaskFilter(0)
    End Sub
    Private Sub FilterRunning(sender As Object, e As MouseButtonEventArgs) Handles BtnTaskRunning.Click
        SetTaskFilter(1)
    End Sub
    Private Sub FilterFailed(sender As Object, e As MouseButtonEventArgs) Handles BtnTaskFailed.Click
        SetTaskFilter(2)
    End Sub
    Private Sub FilterWaiting(sender As Object, e As MouseButtonEventArgs) Handles BtnTaskWaiting.Click
        SetTaskFilter(3)
    End Sub
    Private Sub ResetFilters(sender As Object, e As MouseButtonEventArgs) Handles BtnTaskReset.Click
        ProFilter = 0
        TextTaskSearch.Text = ""
        RefreshProTaskSummary()
    End Sub
    Private Sub SearchChanged(sender As Object, e As TextChangedEventArgs) Handles TextTaskSearch.TextChanged
        If PanMain IsNot Nothing Then RefreshProTaskSummary()
    End Sub

    Public Sub SetTaskFilter(Filter As Integer)
        ProFilter = Math.Max(0, Math.Min(3, Filter))
        RefreshProTaskSummary()
    End Sub

    Public Shared Function MatchesTask(Task As LoaderBase, Filter As Integer, Query As String) As Boolean
        If Task Is Nothing Then Return False
        Dim StateMatches = Filter = 0 OrElse (Filter = 1 AndAlso Task.State = LoadState.Loading) OrElse
            (Filter = 2 AndAlso Task.State = LoadState.Failed) OrElse (Filter = 3 AndAlso Task.State = LoadState.Waiting)
        Return StateMatches AndAlso If(Task.Name, "").IndexOf(If(Query, "").Trim(), StringComparison.OrdinalIgnoreCase) >= 0
    End Function

    Private Shared Sub Put(Label As TextBlock, Value As String)
        If Label IsNot Nothing AndAlso Label.Text <> Value Then Label.Text = Value
    End Sub

    Public Sub RefreshProTaskSummary()
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(AddressOf RefreshProTaskSummary))
            Return
        End If
        If PanMain Is Nothing OrElse TextTaskSearch Is Nothing Then Return
        Dim Running As Integer, Waiting As Integer, Failed As Integer, VisibleCount As Integer, Total As Integer
        Dim ProgressTotal As Double, KnownProgress As Integer, ActiveCount As Integer
        For Each Card As FrameworkElement In PanMain.Children
            Dim Task = TryCast(Card.Tag, LoaderBase)
            If Task Is Nothing Then Continue For
            Total += 1
            Select Case Task.State
                Case LoadState.Loading : Running += 1
                Case LoadState.Waiting : Waiting += 1
                Case LoadState.Failed : Failed += 1
            End Select
            If Task.State = LoadState.Loading OrElse Task.State = LoadState.Waiting Then
                ActiveCount += 1
                Dim Progress = Task.Progress
                If Not Double.IsNaN(Progress) AndAlso Not Double.IsInfinity(Progress) AndAlso Progress >= 0 AndAlso Progress <= 1 Then
                    ProgressTotal += Progress
                    KnownProgress += 1
                End If
            End If
            Dim Show = MatchesTask(Task, ProFilter, TextTaskSearch.Text)
            Dim DesiredVisibility = If(Show, Visibility.Visible, Visibility.Collapsed)
            If Card.Visibility <> DesiredVisibility Then Card.Visibility = DesiredVisibility
            If Show Then VisibleCount += 1
        Next
        Dim Summary = Running & " 个进行中 · " & Waiting & " 个等待中 · " & Failed & " 个需要处理"
        If Summary <> LastSummary Then
            LabProTaskSummary.Text = Summary
            LastSummary = Summary
        End If
        Put(LabTaskTotal, Total & " 个任务")
        Put(LabTaskRunning, Running.ToString()) : Put(LabTaskWaiting, Waiting.ToString()) : Put(LabTaskFailed, Failed.ToString())
        Put(LabTaskSpeed, StringUtils.FormatByteSize(Math.Max(0, NetManager.Speed)) & "/s")
        Put(LabTransferDetail, Math.Max(0, NetManager.FileRemain) & " 个剩余文件")
        ProQueueProgress.IsIndeterminate = ActiveCount > 0 AndAlso KnownProgress <> ActiveCount AndAlso UltraMotion.Enabled
        ProQueueProgress.Value = If(ActiveCount > 0 AndAlso KnownProgress = ActiveCount, ProgressTotal / ActiveCount * 100, 0)
        Dim QueueText As String = "队列空闲"
        If ActiveCount > 0 Then QueueText = If(KnownProgress <> ActiveCount, "正在准备任务 · 进度暂不可用", "队列进度（按任务平均） " & Math.Floor(ProgressTotal / ActiveCount * 100) & "%")
        Put(LabQueueProgress, QueueText)
        Put(LabTaskResults, "显示 " & VisibleCount & " / " & Total & " 个任务 · 完成或取消后自动移出队列")
        PanProTaskEmpty.Visibility = If(VisibleCount = 0, Visibility.Visible, Visibility.Collapsed)
        Put(LabTaskEmptyTitle, If(Total = 0, "一切就绪，当前没有任务", "当前筛选下没有任务"))
        Put(LabTaskEmptyDetail, If(Total = 0, "从发现页安装游戏或下载资源后，可在这里查看实际进度。失败详情会保留到你关闭。", "可以切换状态或清空搜索，查看队列中的其他任务。"))
        BtnTaskReset.IsEnabled = ProFilter <> 0 OrElse TextTaskSearch.Text.Length > 0
        BtnTaskAll.ColorType = If(ProFilter = 0, MyButton.ColorState.Highlight, MyButton.ColorState.Normal)
        BtnTaskRunning.ColorType = If(ProFilter = 1, MyButton.ColorState.Highlight, MyButton.ColorState.Normal)
        BtnTaskFailed.ColorType = If(ProFilter = 2, MyButton.ColorState.Highlight, MyButton.ColorState.Normal)
        BtnTaskWaiting.ColorType = If(ProFilter = 3, MyButton.ColorState.Highlight, MyButton.ColorState.Normal)
    End Sub
End Class