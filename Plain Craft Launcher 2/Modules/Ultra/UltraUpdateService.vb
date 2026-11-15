Option Strict On

Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Globalization
Imports System.Net
Imports System.Net.Http
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows

''' <summary>
''' 官方公开 Release 的只读检查器。启动检查 + 10 分钟轮询，不使用 Token，
''' 不下载或执行安装包；用户确认后只打开固定组织、仓库的正式发布页面。
''' </summary>
Public Module UltraUpdateService
    Private ReadOnly StateLock As New Object()
    Private _timer As System.Threading.Timer
    Private _running As Boolean
    Private _stopped As Boolean
    Private _checking As Boolean
    Private _presenting As Boolean
    Private _lastAttemptUtc As DateTimeOffset = DateTimeOffset.MinValue
    Private _retryAfterUtc As DateTimeOffset = DateTimeOffset.MinValue
    Private _deferredRelease As UltraReleaseInfo
    Private _deferredManual As Boolean

    ''' <summary>可从后台初始化线程调用；重复调用不会建立多个定时器。</summary>
    Public Sub Start()
        SyncLock StateLock
            If _running OrElse _stopped Then Return
            _running = True
            _lastAttemptUtc = ReadTime("UltraUpdateLastCheckUtc")
            _retryAfterUtc = ReadTime("UltraUpdateRetryAfterUtc")
            AddHandler UltraIntroductionService.IntroductionClosed, AddressOf OnIntroductionClosed
            _timer = New System.Threading.Timer(Sub(state) QueueCheck(False), Nothing,
                                                 UltraReleasePolicy.AutomaticInterval, UltraReleasePolicy.AutomaticInterval)
        End SyncLock
        Dispatch(Sub()
                     Dim app = System.Windows.Application.Current
                     If app IsNot Nothing Then AddHandler app.Exit, AddressOf OnApplicationExit
                     ' 排队介绍在前，但 HTTP 工作不等待介绍关闭，也不会阻塞介绍出现。
                     UltraIntroductionService.ShowFirstRunIntroduction()
                     QueueCheck(False)
                 End Sub)
    End Sub

    ''' <summary>供关于页调用。手动检查绕过跳过版本/稍后提醒，但仍受请求节流限制。</summary>
    Public Sub CheckNow()
        QueueCheck(True)
    End Sub

    Public Sub [Stop]()
        SyncLock StateLock
            _stopped = True
            _running = False
            If _timer IsNot Nothing Then _timer.Dispose()
            _timer = Nothing
            _deferredRelease = Nothing
        End SyncLock
        RemoveHandler UltraIntroductionService.IntroductionClosed, AddressOf OnIntroductionClosed
    End Sub

    Private Sub OnApplicationExit(sender As Object, e As ExitEventArgs)
        [Stop]()
    End Sub

    Private Sub QueueCheck(manual As Boolean)
        Try
            QueueCheckCore(manual)
        Catch ex As Exception
            Logger.Info("安排 PCL Ultra 更新检查失败：" & ex.GetType().Name)
            If manual Then Dispatch(Sub() Hint("暂时无法检查更新，请稍后重试。"))
        End Try
    End Sub

    Private Sub QueueCheckCore(manual As Boolean)
        Dim notice As String = Nothing
        Dim startRequest As Boolean = False
        SyncLock StateLock
            If _stopped Then Return
            If _checking OrElse _presenting Then
                notice = "正在检查更新或已有更新提示，请稍候。"
            ElseIf Not manual AndAlso Not Settings.Get(Of Boolean)("UltraUpdateEnabled") Then
                Return
            ElseIf Not UltraReleasePolicy.CanCheck(DateTimeOffset.UtcNow, _lastAttemptUtc, _retryAfterUtc, manual) Then
                notice = If(DateTimeOffset.UtcNow < _retryAfterUtc, "更新服务暂不可用，已安排稍后重试。", "更新检查过于频繁，请稍后再试。")
            Else
                _checking = True
                _lastAttemptUtc = DateTimeOffset.UtcNow
                WriteTime("UltraUpdateLastCheckUtc", _lastAttemptUtc)
                startRequest = True
            End If
        End SyncLock
        If Not startRequest Then
            If manual Then Dispatch(Sub() Hint(notice))
            Return
        End If
        If manual Then Dispatch(Sub() Hint("正在检查 PCL Ultra 更新……"))
        ' Task 自己处理异常；不占用 UI Dispatcher，也不阻塞介绍的确认。
        Task.Run(Async Function() As Task
                     Await CheckCoreAsync(manual).ConfigureAwait(False)
                 End Function)
    End Sub

    Private Async Function CheckCoreAsync(manual As Boolean) As Task
        Dim release As UltraReleaseInfo = Nothing
        Dim failed As Boolean = False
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
                    ' 默认 ResponseContentRead：总超时同时覆盖响应头和正文，限制正文至 1 MiB。
                    Using response = Await client.GetAsync(UltraReleasePolicy.LatestApiUrl).ConfigureAwait(False)
                        If CInt(response.StatusCode) = 403 OrElse CInt(response.StatusCode) = 429 OrElse CInt(response.StatusCode) = 503 Then
                            ApplyBackoff(response)
                        End If
                        response.EnsureSuccessStatusCode()
                        Dim json = Await response.Content.ReadAsStringAsync().ConfigureAwait(False)
                        If Not UltraReleasePolicy.TryReadRelease(json, release) Then Throw New InvalidOperationException("发布响应未通过正式版及官方仓库校验。")
                    End Using
                End Using
            End Using
            SyncLock StateLock
                _retryAfterUtc = DateTimeOffset.MinValue
                WriteTime("UltraUpdateRetryAfterUtc", _retryAfterUtc)
            End SyncLock
        Catch ex As Exception
            failed = True
            ' 自动检查只记日志。网络失败不是启动失败，也不显示错误弹窗。
            Logger.Info("PCL Ultra 更新检查暂不可用：" & ex.GetType().Name)
        Finally
            SyncLock StateLock
                _checking = False
            End SyncLock
        End Try
        If failed Then
            If manual Then Dispatch(Sub() Hint("暂时无法检查更新，请检查网络或代理后重试。"))
        Else
            Dispatch(Sub() PresentResult(release, manual))
        End If
    End Function

    Private Sub ApplyBackoff(response As HttpResponseMessage)
        Dim now = DateTimeOffset.UtcNow
        Dim until = now.AddMinutes(15)
        Dim retry = response.Headers.RetryAfter
        If retry IsNot Nothing Then
            If retry.Delta.HasValue Then until = now.Add(retry.Delta.Value)
            If retry.Date.HasValue Then until = retry.Date.Value
        End If
        Dim values As IEnumerable(Of String) = Nothing
        If response.Headers.TryGetValues("X-RateLimit-Reset", values) Then
            For Each value In values
                Dim unixSeconds As Long
                If Long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, unixSeconds) AndAlso unixSeconds >= 0 AndAlso unixSeconds <= 253402300799L Then
                    Dim reset = DateTimeOffset.FromUnixTimeSeconds(unixSeconds)
                    If reset > until Then until = reset
                End If
                Exit For
            Next
        End If
        If until < now.Add(UltraReleasePolicy.ManualInterval) Then until = now.Add(UltraReleasePolicy.ManualInterval)
        If until > now.AddDays(1) Then until = now.AddDays(1)
        SyncLock StateLock
            _retryAfterUtc = until
            WriteTime("UltraUpdateRetryAfterUtc", until)
        End SyncLock
    End Sub

    Private Sub PresentResult(release As UltraReleaseInfo, manual As Boolean)
        SyncLock StateLock
            If _stopped OrElse _presenting Then Return
        End SyncLock
        Dim current As UltraReleaseVersion = Nothing
        If Not UltraReleaseVersion.TryParse(VersionBaseName, current) Then
            Logger.Info("PCL Ultra 当前版本格式无法比较，略过更新提示。")
            If manual Then Hint("当前构建没有可比较的版本号，请查看官方发布页。")
            Return
        End If
        If release Is Nothing Then Return
        If release.Version.CompareTo(current) <= 0 Then
            If manual Then Hint("当前版本已是最新正式版，或比最新公开正式版更新。")
            Return
        End If
        If Not UltraReleasePolicy.ShouldPrompt(release, VersionBaseName, manual,
                Settings.Get(Of String)("UltraUpdateSkippedVersion"), Settings.Get(Of String)("UltraUpdateLastPromptVersion"),
                ReadTime("UltraUpdateRemindAfterUtc"), DateTimeOffset.UtcNow) Then Return
        If UltraIntroductionService.IsShowing Then
            ' 等介绍确认后提示，不在介绍上面再压一个更新对话框。
            SyncLock StateLock
                _deferredRelease = release
                _deferredManual = manual
            End SyncLock
            Return
        End If
        SyncLock StateLock
            If _stopped OrElse _presenting Then Return
            _presenting = True
        End SyncLock
        Try
            Dim choice = MyMsgBox("发现新版本 " & release.Tag & "（当前 " & VersionBaseName & "）。" & vbCrLf &
                                  "打开官方 GitHub 发布页查看更新说明和下载文件？" & vbCrLf &
                                  "选择稍后将在 24 小时后再次提醒；跳过此版仍会检查后续新版本。",
                                  "PCL Ultra 有更新", "查看更新", "稍后提醒", "跳过此版", ForceWait:=True)
            If choice < 1 OrElse choice > 3 Then Return
            Dim key = release.Version.ToString()
            Settings.Set("UltraUpdateLastPromptVersion", key)
            Select Case choice
                Case 1
                    ' 同版自动提示一次；手动检查始终可以重新打开。
                    WriteTime("UltraUpdateRemindAfterUtc", DateTimeOffset.MaxValue)
                    OpenReleasePage(release)
                Case 2
                    WriteTime("UltraUpdateRemindAfterUtc", DateTimeOffset.UtcNow.Add(UltraReleasePolicy.RemindLaterInterval))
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
        End Try
    End Sub

    Private Sub OnIntroductionClosed()
        Dim pending As UltraReleaseInfo
        Dim manual As Boolean
        SyncLock StateLock
            pending = _deferredRelease
            manual = _deferredManual
            _deferredRelease = Nothing
            _deferredManual = False
        End SyncLock
        If pending IsNot Nothing Then Dispatch(Sub() PresentResult(pending, manual))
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

    Private Function ReadTime(key As String) As DateTimeOffset
        Dim result As DateTimeOffset
        If DateTimeOffset.TryParse(Settings.Get(Of String)(key), CultureInfo.InvariantCulture, DateTimeStyles.None, result) Then Return result
        Return DateTimeOffset.MinValue
    End Function

    Private Sub WriteTime(key As String, value As DateTimeOffset)
        Settings.Set(key, value.ToString("O", CultureInfo.InvariantCulture))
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
