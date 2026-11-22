Option Strict On

Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Globalization
Imports System.Net
Imports System.Net.Http
Imports System.Threading.Tasks
Imports System.Windows

Public NotInheritable Class UltraUpdateStatus
    Public ReadOnly AutomaticEnabled As Boolean
    Public ReadOnly Activity As String
    Public ReadOnly LastCompletedUtc As DateTimeOffset?
    Public ReadOnly LastResult As String
    Public ReadOnly RetryAfterUtc As DateTimeOffset?

    Friend Sub New(automaticEnabled As Boolean, activity As String, lastCompletedUtc As DateTimeOffset?,
                   lastResult As String, retryAfterUtc As DateTimeOffset?)
        Me.AutomaticEnabled = automaticEnabled
        Me.Activity = activity
        Me.LastCompletedUtc = lastCompletedUtc
        Me.LastResult = lastResult
        Me.RetryAfterUtc = retryAfterUtc
    End Sub
End Class

''' <summary>只读查询官方 GitHub 正式版。用户确认后打开经校验的发布页。</summary>
Public Module UltraUpdateService
    Private ReadOnly StateLock As New Object()
    Private ReadOnly CheckClock As New Stopwatch()
    Private _clockBaseUtc As DateTimeOffset
    Private _timer As System.Threading.Timer
    Private _running As Boolean
    Private _stopped As Boolean
    Private _checking As Boolean
    Private _manualRequested As Boolean
    Private _presenting As Boolean
    Private _lastAttemptUtc As DateTimeOffset = DateTimeOffset.MinValue
    Private _retryAfterUtc As DateTimeOffset = DateTimeOffset.MinValue
    Private _lastCompletedUtc As DateTimeOffset?
    Private _lastResult As String = "本次运行尚未检查。"
    Private _notice As String = ""
    Private _pendingRelease As UltraReleaseInfo
    Private _pendingManual As Boolean

    ''' <summary>在 UI 线程通知订阅者读取最新快照。</summary>
    Public Event StatusChanged()

    ''' <summary>可从后台初始化线程调用，重复调用使用同一个定时器。</summary>
    Public Sub Start()
        SyncLock StateLock
            If _running OrElse _stopped Then Return
            InitializeTiming()
            AddHandler UltraIntroductionService.IntroductionClosed, AddressOf OnIntroductionClosed
            _timer = New System.Threading.Timer(Sub(state) QueueCheck(False), Nothing,
                                                 UltraReleasePolicy.AutomaticInterval, UltraReleasePolicy.AutomaticInterval)
            _running = True
        End SyncLock
        Dispatch(Sub()
                     Dim app = System.Windows.Application.Current
                     If app IsNot Nothing Then AddHandler app.Exit, AddressOf OnApplicationExit
                     UltraIntroductionService.ShowFirstRunIntroduction()
                     QueueCheck(False)
                 End Sub)
    End Sub

    Public Sub CheckNow()
        QueueCheck(True)
    End Sub

    Public Sub SetAutomaticEnabled(enabled As Boolean)
        SyncLock StateLock
            If _stopped OrElse Settings.Get(Of Boolean)("UltraUpdateEnabled") = enabled Then Return
            Settings.Set("UltraUpdateEnabled", enabled)
            If Not enabled AndAlso Not _pendingManual Then _pendingRelease = Nothing
        End SyncLock
        NotifyStatusChanged()
    End Sub

    Public Function GetStatus() As UltraUpdateStatus
        SyncLock StateLock
            InitializeTiming()
            Dim activity = _notice
            If _checking Then
                activity = If(_manualRequested, "正在检查更新…", "正在自动检查更新…")
            ElseIf _presenting Then
                activity = "正在显示更新提示。"
            ElseIf _pendingRelease IsNot Nothing Then
                activity = "功能介绍关闭后将显示更新提示。"
            End If
            Dim remaining = _retryAfterUtc - ThrottleTime()
            Dim retry As DateTimeOffset? = Nothing
            If remaining > TimeSpan.Zero Then retry = AddBounded(DateTimeOffset.UtcNow, remaining)
            Return New UltraUpdateStatus(Settings.Get(Of Boolean)("UltraUpdateEnabled"), activity,
                                         _lastCompletedUtc, _lastResult, retry)
        End SyncLock
    End Function

    Public Sub [Stop]()
        SyncLock StateLock
            _stopped = True
            _running = False
            If _timer IsNot Nothing Then _timer.Dispose()
            _timer = Nothing
            _pendingRelease = Nothing
        End SyncLock
        RemoveHandler UltraIntroductionService.IntroductionClosed, AddressOf OnIntroductionClosed
    End Sub

    Private Sub OnApplicationExit(sender As Object, e As ExitEventArgs)
        [Stop]()
    End Sub

    ' 进程内用单调时钟计算间隔，跨进程继续使用原 UTC 设置键。
    ' 这两个时钟方法只在持有 StateLock 时调用。
    Private Sub InitializeTiming()
        If CheckClock.IsRunning Then Return
        _clockBaseUtc = DateTimeOffset.UtcNow
        Dim savedAttempt = ReadTime("UltraUpdateLastCheckUtc")
        Dim savedRetry = ReadTime("UltraUpdateRetryAfterUtc")
        Dim retryDelay = UltraReleasePolicy.ResumeRetryDelay(_clockBaseUtc, savedAttempt, savedRetry)
        _lastAttemptUtc = If(savedAttempt > _clockBaseUtc, DateTimeOffset.MinValue, savedAttempt)
        _retryAfterUtc = If(retryDelay > TimeSpan.Zero, AddBounded(_clockBaseUtc, retryDelay), DateTimeOffset.MinValue)
        If savedRetry <> _retryAfterUtc Then WriteTime("UltraUpdateRetryAfterUtc", _retryAfterUtc)
        If savedAttempt > _clockBaseUtc Then WriteTime("UltraUpdateLastCheckUtc", _lastAttemptUtc)
        CheckClock.Start()
    End Sub

    Private Function ThrottleTime() As DateTimeOffset
        Return AddBounded(_clockBaseUtc, CheckClock.Elapsed)
    End Function

    Private Sub QueueCheck(manual As Boolean)
        Dim feedback As String = Nothing
        Dim startRequest As Boolean = False
        Try
            SyncLock StateLock
                If _stopped OrElse _presenting Then Return
                If Not manual AndAlso Not Settings.Get(Of Boolean)("UltraUpdateEnabled") Then Return
                If _checking Then
                    If Not manual OrElse _manualRequested Then Return
                    _manualRequested = True
                    feedback = "将使用正在进行的更新检查结果。"
                ElseIf _pendingRelease IsNot Nothing Then
                    If Not manual OrElse _pendingManual Then Return
                    _pendingManual = True
                    feedback = "功能介绍关闭后将显示更新提示。"
                Else
                    InitializeTiming()
                    Dim now = ThrottleTime()
                    If Not UltraReleasePolicy.CanCheck(now, _lastAttemptUtc, _retryAfterUtc, manual) Then
                        If Not manual Then Return
                        If now < _retryAfterUtc Then
                            Dim retryLocal = AddBounded(DateTimeOffset.UtcNow, _retryAfterUtc - now).ToLocalTime()
                            feedback = $"更新服务暂时限制请求，可在 {retryLocal:G} 后重试。"
                        Else
                            Dim remaining = UltraReleasePolicy.ManualInterval - (now - _lastAttemptUtc)
                            Dim retryLocal = AddBounded(DateTimeOffset.UtcNow, remaining).ToLocalTime()
                            feedback = $"上次检查间隔不足，可在 {retryLocal:T} 后重试。"
                        End If
                        _notice = feedback
                    Else
                        WriteTime("UltraUpdateLastCheckUtc", DateTimeOffset.UtcNow)
                        _lastAttemptUtc = now
                        _timer?.Change(UltraReleasePolicy.AutomaticInterval, UltraReleasePolicy.AutomaticInterval)
                        _checking = True
                        _manualRequested = manual
                        _notice = ""
                        startRequest = True
                        If manual Then feedback = "正在检查 PCL Ultra 更新…"
                    End If
                End If
            End SyncLock
        Catch ex As Exception
            Logger.Info("安排 PCL Ultra 更新检查失败：" & ex.GetType().Name)
            If manual Then Dispatch(Sub() Hint("暂时无法检查更新，请稍后重试。"))
            Return
        End Try
        NotifyStatusChanged()
        If feedback IsNot Nothing Then Dispatch(Sub() Hint(feedback))
        If startRequest Then Task.Run(Function() CheckCoreAsync())
    End Sub

    Private Async Function CheckCoreAsync() As Task
        Dim release As UltraReleaseInfo = Nothing
        Dim failure As String = Nothing
        Dim retryDelay As TimeSpan? = Nothing
        Try
            Using handler As New HttpClientHandler With {
                .AllowAutoRedirect = False,
                .UseDefaultCredentials = False,
                .UseProxy = True,
                .Proxy = WebRequest.DefaultWebProxy
            }
                Using client As New HttpClient(handler)
                    client.Timeout = TimeSpan.FromSeconds(10)
                    client.MaxResponseContentBufferSize = 1024 * 1024
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("PCL-Ultra-UpdateChecker/1.0")
                    client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json")
                    ' 默认缓冲模式使超时和大小上限同时覆盖响应头与正文。
                    Using response = Await client.GetAsync(UltraReleasePolicy.LatestApiUrl).ConfigureAwait(False)
                        Select Case CInt(response.StatusCode)
                            Case 403, 429, 503
                                retryDelay = ReadRetryDelay(response, DateTimeOffset.UtcNow)
                                failure = $"更新服务暂不可用（HTTP {CInt(response.StatusCode)}）。"
                            Case 404
                                failure = "官方接口暂未提供可访问的正式发布（HTTP 404）。"
                            Case Else
                                response.EnsureSuccessStatusCode()
                                Dim json = Await response.Content.ReadAsStringAsync().ConfigureAwait(False)
                                If Not UltraReleasePolicy.TryReadRelease(json, release) Then
                                    failure = "官方接口的响应未通过正式版或发布地址校验。"
                                End If
                        End Select
                    End Using
                End Using
            End Using
        Catch ex As Exception
            Logger.Info("PCL Ultra 更新检查暂不可用：" & ex.GetType().Name)
            failure = "暂时无法检查更新，请检查网络或代理后重试。"
        End Try
        ' 在 UI 接收结果之前继续接受手动合并请求，包括 HTTP 已返回的阶段。
        Dispatch(Sub() CompleteCheck(release, failure, retryDelay))
    End Function

    Private Function ReadRetryDelay(response As HttpResponseMessage, now As DateTimeOffset) As TimeSpan
        Dim requested = UltraReleasePolicy.DefaultRetryDelay
        Dim retry = response.Headers.RetryAfter
        If retry IsNot Nothing Then
            If retry.Delta.HasValue Then requested = retry.Delta.Value
            If retry.Date.HasValue Then requested = retry.Date.Value - now
        End If
        Dim values As IEnumerable(Of String) = Nothing
        If response.Headers.TryGetValues("X-RateLimit-Reset", values) Then
            For Each value In values
                Dim unixSeconds As Long
                If Long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, unixSeconds) AndAlso
                   unixSeconds >= 0 AndAlso unixSeconds <= 253402300799L Then
                    Dim resetDelay = DateTimeOffset.FromUnixTimeSeconds(unixSeconds) - now
                    If resetDelay > requested Then requested = resetDelay
                    Exit For
                End If
            Next
        End If
        Return UltraReleasePolicy.BoundRetryDelay(requested)
    End Function

    Private Sub CompleteCheck(release As UltraReleaseInfo, failure As String, retryDelay As TimeSpan?)
        Dim manual As Boolean
        Dim shouldPresent As Boolean = False
        Dim result = If(failure, DescribeRelease(release))
        SyncLock StateLock
            If _stopped Then Return
            manual = _manualRequested
            _manualRequested = False
            _checking = False
            _notice = ""
            _lastCompletedUtc = DateTimeOffset.UtcNow
            _lastResult = result
            If retryDelay.HasValue Then
                _retryAfterUtc = AddBounded(ThrottleTime(), retryDelay.Value)
                WriteTime("UltraUpdateRetryAfterUtc", AddBounded(DateTimeOffset.UtcNow, retryDelay.Value))
            ElseIf _retryAfterUtc <> DateTimeOffset.MinValue Then
                _retryAfterUtc = DateTimeOffset.MinValue
                WriteTime("UltraUpdateRetryAfterUtc", _retryAfterUtc)
            End If
            If release IsNot Nothing AndAlso failure Is Nothing AndAlso
               (manual OrElse Settings.Get(Of Boolean)("UltraUpdateEnabled")) Then
                shouldPresent = UltraReleasePolicy.ShouldPrompt(release, UltraVersion.Number, manual,
                    Settings.Get(Of String)("UltraUpdateSkippedVersion"), Settings.Get(Of String)("UltraUpdateLastPromptVersion"),
                    ReadTime("UltraUpdateRemindAfterUtc"), DateTimeOffset.UtcNow)
                If shouldPresent Then
                    _pendingRelease = release
                    _pendingManual = manual
                End If
            End If
        End SyncLock
        NotifyStatusChanged()
        If shouldPresent Then
            PresentPendingRelease()
        ElseIf manual Then
            Hint(result)
        End If
    End Sub

    Private Function DescribeRelease(release As UltraReleaseInfo) As String
        Select Case UltraReleasePolicy.CompareRelease(release, UltraVersion.Number)
            Case UltraReleaseComparison.UpdateAvailable
                Return $"发现正式版 {release.Tag}，当前为 {UltraVersion.Number}。"
            Case UltraReleaseComparison.UpToDate
                Return $"当前已是最新正式版 {release.Tag}。"
            Case UltraReleaseComparison.LocalVersionNewer
                Return $"当前版本 {UltraVersion.Number} 高于公开正式版 {release.Tag}。"
            Case Else
                Return "当前构建没有可比较的语义版本号，请查看官方发布页。"
        End Select
    End Function

    Private Sub PresentPendingRelease()
        Dim release As UltraReleaseInfo
        SyncLock StateLock
            If _stopped OrElse _presenting OrElse _pendingRelease Is Nothing OrElse UltraIntroductionService.IsShowing Then Return
            release = _pendingRelease
            _pendingRelease = Nothing
            _pendingManual = False
            _presenting = True
        End SyncLock
        NotifyStatusChanged()
        Try
            Dim choice = MyMsgBox(DescribeRelease(release) & vbCrLf &
                                  "打开官方 GitHub 发布页查看更新说明和下载文件？" & vbCrLf &
                                  "选择稍后将在 24 小时后再次提醒，跳过此版后仍会检查后续正式版。",
                                  "PCL Ultra 有更新", "查看更新", "稍后提醒", "跳过此版", ForceWait:=True)
            If choice < 1 OrElse choice > 3 Then Return
            Dim key = release.Version.ToString()
            Settings.Set("UltraUpdateLastPromptVersion", key)
            Select Case choice
                Case 1
                    WriteTime("UltraUpdateRemindAfterUtc", DateTimeOffset.MaxValue)
                    OpenReleasePage(release)
                Case 2
                    WriteTime("UltraUpdateRemindAfterUtc", AddBounded(DateTimeOffset.UtcNow, UltraReleasePolicy.RemindLaterInterval))
                Case 3
                    Settings.Set("UltraUpdateSkippedVersion", key)
                    WriteTime("UltraUpdateRemindAfterUtc", DateTimeOffset.MaxValue)
            End Select
        Catch ex As Exception
            Logger.Warn(ex, "显示 PCL Ultra 更新提示失败")
        Finally
            SyncLock StateLock
                _presenting = False
            End SyncLock
            NotifyStatusChanged()
        End Try
    End Sub

    Private Sub OnIntroductionClosed()
        Dispatch(AddressOf PresentPendingRelease)
    End Sub

    Private Sub OpenReleasePage(release As UltraReleaseInfo)
        Dim safeUrl As Uri = Nothing
        If Not UltraReleasePolicy.TryOfficialReleaseUrl(release.PageUrl.AbsoluteUri, release.Tag, safeUrl) Then Return
        Try
            Process.Start(New ProcessStartInfo(safeUrl.AbsoluteUri) With {.UseShellExecute = True})
        Catch ex As Exception
            Logger.Warn(ex, "打开官方发布页失败")
            Hint("无法打开浏览器，请从关于页访问官方仓库。")
        End Try
    End Sub

    Private Function AddBounded(time As DateTimeOffset, positiveDelay As TimeSpan) As DateTimeOffset
        If positiveDelay > DateTimeOffset.MaxValue - time Then Return DateTimeOffset.MaxValue
        Return time.Add(positiveDelay)
    End Function

    Private Function ReadTime(key As String) As DateTimeOffset
        Dim result As DateTimeOffset
        If DateTimeOffset.TryParse(Settings.Get(Of String)(key), CultureInfo.InvariantCulture, DateTimeStyles.None, result) Then Return result.ToUniversalTime()
        Return DateTimeOffset.MinValue
    End Function

    Private Sub WriteTime(key As String, value As DateTimeOffset)
        Settings.Set(key, value.ToString("O", CultureInfo.InvariantCulture))
    End Sub

    Private Sub NotifyStatusChanged()
        Dispatch(Sub() RaiseEvent StatusChanged())
    End Sub

    Private Sub Dispatch(action As Action)
        Dim app = System.Windows.Application.Current
        If app Is Nothing OrElse app.Dispatcher.HasShutdownStarted OrElse app.Dispatcher.HasShutdownFinished Then Return
        app.Dispatcher.BeginInvoke(New Action(Sub()
                                                 SyncLock StateLock
                                                     If _stopped Then Return
                                                 End SyncLock
                                                 Try
                                                     action()
                                                 Catch ex As Exception
                                                     Logger.Info("PCL Ultra 更新界面处理失败：" & ex.GetType().Name)
                                                 End Try
                                             End Sub))
    End Sub
End Module
