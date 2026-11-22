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
        RefreshTaskQueue()
    End Sub

    ''' <summary>刷新当前任务和有界会话失败记录；不创建或重启任务。</summary>
    Public Sub RefreshTaskQueue()
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(AddressOf RefreshTaskQueue))
            Return
        End If
        Try
            Dim Tasks = LoaderTaskbar.ToList().Concat(UltraProTaskHistory.SnapshotFailures()).Distinct().Where(Function(l) l.Show).ToList()
            Dim Active = Tasks.Where(Function(l) l.State = LoadState.Loading OrElse l.State = LoadState.Waiting).ToList()
            Dim Known = Active.Where(Function(l) UltraTaskCard.HasKnownProgress(l.Progress)).ToList()
            LabProgress.Text = If(Active.Count = 0, "空闲", If(Known.Count <> Active.Count, "计算中", Known.Average(Function(l) l.Progress).ToString("P1")))
            LabSpeed.Text = StringUtils.FormatByteSize(NetManager.Speed) & "/s"
            LabFile.Text = Math.Max(0, NetManager.FileRemain).ToString()
            LabThread.Text = NetTaskThreadCount & " / " & NetTaskThreadLimit
            For Each Loader In Tasks
                TaskRefresh(Loader)
            Next
            '失败记录关闭、状态改变或从有界历史淘汰后，也回收对应卡片。
            For Each Loader In RightCards.Keys.ToList()
                If Loader.State = LoadState.Finished OrElse Loader.State = LoadState.Canceled OrElse Not Tasks.Contains(Loader) Then TaskRemove(Loader)
            Next
            FrmSpeedRight?.RefreshProTaskSummary()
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
            Dim Children As List(Of LoaderBase)
            If GeneralUtils.IsGenericInstanceOf(Loader, GetType(LoaderCombo(Of ))) Then
                Children = CType(Loader, Object).GetLoaderList()
            Else
                Children = New List(Of LoaderBase) From {Loader}
            End If
            Dim Card As UltraTaskCard = Nothing
            If Not RightCards.TryGetValue(Loader, Card) Then
                Card = New UltraTaskCard With {.Tag = Loader}
                AddHandler Card.CancelRequested, Sub(sender, e)
                                                     Dim ShouldCancel = Loader.State = LoadState.Loading OrElse Loader.State = LoadState.Waiting
                                                     LoaderTaskbar.Remove(Loader)
                                                     TaskRemove(Loader)
                                                     If ShouldCancel Then
                                                         RunInThread(Sub()
                                                                         Try
                                                                             Loader.Cancel()
                                                                         Catch ex As Exception
                                                                             Logger.Warn(ex, "取消任务失败：" & Loader.Name)
                                                                         End Try
                                                                     End Sub)
                                                     End If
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
        '也处理尚未创建卡片的记录，防止关闭/重试后下次打开再次出现。
        UltraProTaskHistory.Dismiss(Task)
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
        If FrmSpeedRight?.PanMain Is Nothing Then Return
        FrmSpeedRight.RefreshProTaskSummary()
    End Sub
End Class
