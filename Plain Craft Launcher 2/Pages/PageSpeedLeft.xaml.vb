Public Class PageSpeedLeft
    Private Const WatcherInterval As Integer = 300
    Private ReadOnly MonitorTimer As New Threading.DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(WatcherInterval)}
    Private ReadOnly RightCards As New Dictionary(Of LoaderBase, UltraTaskCard)
    Private IsLoad As Boolean

    Private Sub Page_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If Not IsLoad Then
            IsLoad = True
            AddHandler MonitorTimer.Tick, AddressOf Watcher
            If Not ModeDebug Then
                For i = 12 To 15
                    RowDefinitions(i).Height = New GridLength(0)
                Next
            End If
        End If
        MonitorTimer.Start()
        Watcher()
        TryReturnToHome()
    End Sub

    Private Sub Page_Unloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        MonitorTimer.Stop()
    End Sub

    Private Sub Watcher()
        If FrmMain Is Nothing OrElse FrmMain.PageCurrent <> FormMain.PageType.TaskManager Then Return
        Try
            Dim Tasks = LoaderTaskbar.ToList().Where(Function(l) l.Show).ToList()
            Dim RawPercent As Double = If(Tasks.Count = 0, 1, Tasks.Average(Function(l) l.Progress))
            If Double.IsNaN(RawPercent) OrElse Double.IsInfinity(RawPercent) Then RawPercent = 0
            LabProgress.Text = Math.Max(0, Math.Min(1, RawPercent)).ToString("P2")
            LabSpeed.Text = StringUtils.FormatByteSize(NetManager.Speed) & "/s"
            LabFile.Text = Math.Max(0, NetManager.FileRemain).ToString()
            LabThread.Text = NetTaskThreadCount & " / " & NetTaskThreadLimit
            For Each Loader In Tasks
                TaskRefresh(Loader)
            Next
            ' 完成或已移出任务队列的卡片也必须回收；失败卡片保留到用户关闭。
            For Each Loader In RightCards.Keys.ToList()
                If Loader.State = LoadState.Finished OrElse Loader.State = LoadState.Canceled OrElse (Not Tasks.Contains(Loader) AndAlso Loader.State <> LoadState.Failed) Then TaskRemove(Loader)
            Next
        Catch ex As Exception
            Logger.Warn(ex, "刷新任务管理显示失败")
        End Try
    End Sub

    Public Sub TaskRefresh(Loader As LoaderBase)
        If Loader Is Nothing OrElse Not Loader.Show Then Return
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() TaskRefresh(Loader)))
            Return
        End If
        If FrmSpeedRight?.PanMain Is Nothing Then Return
        If Loader.State = LoadState.Finished OrElse Loader.State = LoadState.Canceled Then
            TaskRemove(Loader)
            Return
        End If
        Try
            Dim Children As List(Of LoaderBase) = CType(Loader, Object).GetLoaderList()
            Dim Card As UltraTaskCard = Nothing
            If Not RightCards.TryGetValue(Loader, Card) Then
                Card = New UltraTaskCard
                AddHandler Card.CancelRequested, Sub(sender, e)
                                                     LoaderTaskbar.Remove(Loader)
                                                     TaskRemove(Loader)
                                                     RunInThread(Sub() Loader.Cancel())
                                                 End Sub
                Card.UpdateTask(Loader, Children)
                FrmSpeedRight.PanMain.Children.Insert(0, Card)
                RightCards.Add(Loader, Card)
                Logger.Info($"新建任务管理卡片：{Loader.Name}")
            Else
                Card.UpdateTask(Loader, Children)
            End If
        Catch ex As Exception
            Logger.Warn(ex, $"更新任务管理卡片失败：{Loader.Name}")
        End Try
    End Sub

    Public Sub TaskRemove(Loader As Object)
        Dim Task = TryCast(Loader, LoaderBase)
        If Task Is Nothing Then Return
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() TaskRemove(Task)))
            Return
        End If
        Dim Card As UltraTaskCard = Nothing
        If Not RightCards.TryGetValue(Task, Card) Then Return
        RightCards.Remove(Task)
        Dim Parent = TryCast(Card.Parent, Panel)
        If Parent IsNot Nothing Then Parent.Children.Remove(Card)
        TryReturnToHome()
    End Sub

    Private Sub TryReturnToHome()
        If FrmMain Is Nothing OrElse FrmSpeedRight?.PanMain Is Nothing Then Return
        If FrmSpeedRight.PanMain.Children.Count = 0 AndAlso Not LoaderTaskbar.Any(Function(l) l.Show AndAlso (l.State = LoadState.Loading OrElse l.State = LoadState.Waiting)) AndAlso FrmMain.PageCurrent = FormMain.PageType.TaskManager Then FrmMain.PageBack()
    End Sub
End Class
