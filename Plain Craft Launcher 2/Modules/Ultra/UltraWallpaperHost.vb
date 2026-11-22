Imports System.IO
Imports System.Windows.Media.Imaging

''' <summary>独立背景层；不承载动态XAML或用户交互。</summary>
Public Class UltraWallpaperHost
    Inherits Grid
    Private ReadOnly Still As New Image
    Private ReadOnly Outgoing As New Image With {.Opacity = 1, .IsHitTestVisible = False, .Visibility = Visibility.Collapsed}
    Private Video As MediaElement
    Private ReadOnly Shade As New Border With {.Background = Brushes.Black}
    Private OwnerWindow As Window
    Private Attached As Boolean
    Private SourcePath As String = Nothing
    Private Options As UltraAppearanceOptions
    Private PlayingVideo As Boolean
    Private VideoOpened As Boolean
    Private Gif As UltraGifFrames
    Private GifIndex As Integer
    Private DecodeCancellation As Threading.CancellationTokenSource
    Private LoadGeneration As Integer
    Private ReadOnly GifTimer As New Threading.DispatcherTimer(Threading.DispatcherPriority.Render)
    Private Const GifTickMilliseconds As Double = 1000.0 / 60.0
    Private GifFrameCarry As Double
    Private Shared ReadOnly DecodeGate As New Threading.SemaphoreSlim(1, 1)

    Private Shared Async Function DecodeAsync(Of T)(Factory As Func(Of T), Token As Threading.CancellationToken) As System.Threading.Tasks.Task(Of T)
        Await DecodeGate.WaitAsync(Token).ConfigureAwait(False)
        Try
            Token.ThrowIfCancellationRequested()
            Return Await System.Threading.Tasks.Task.Run(Factory, Token).ConfigureAwait(False)
        Finally
            DecodeGate.Release()
        End Try
    End Function

    Private Sub ClearMedia()
        LoadGeneration += 1
        If DecodeCancellation IsNot Nothing Then DecodeCancellation.Cancel()
        DecodeCancellation = Nothing
        GifTimer.Stop()
        Gif = Nothing
        GifIndex = 0
        GifFrameCarry = 0
        PlayingVideo = False
        VideoOpened = False
        If Video IsNot Nothing Then
            Dim Previous = Video
            Video = Nothing
            Previous.Close()
            Previous.Source = Nothing
            Children.Remove(Previous)
        End If
        Still.Source = Nothing
        Outgoing.BeginAnimation(OpacityProperty, Nothing)
        Outgoing.Source = Nothing
        Outgoing.Visibility = Visibility.Collapsed
        Outgoing.Opacity = 1
        Still.BeginAnimation(OpacityProperty, Nothing)
        Still.Opacity = 1
    End Sub

    Public Sub New()
        IsHitTestVisible = False
        ClipToBounds = True
        Background = New SolidColorBrush(Color.FromRgb(25, 29, 38))
        Children.Add(Outgoing)
        Children.Add(Still)
        Children.Add(Shade)
        GifTimer.Interval = TimeSpan.FromMilliseconds(GifTickMilliseconds)
        AddHandler GifTimer.Tick, Sub(sender, e)
                                      If Gif Is Nothing OrElse Gif.Frames.Count = 0 Then Return
                                      GifFrameCarry += GifTickMilliseconds
                                      Dim FrameDelay = Math.Max(10.0, Gif.Delays(GifIndex))
                                      Dim Advanced = False
                                      Do While GifFrameCarry >= FrameDelay
                                          GifFrameCarry -= FrameDelay
                                          GifIndex = (GifIndex + 1) Mod Gif.Frames.Count
                                          FrameDelay = Math.Max(10.0, Gif.Delays(GifIndex))
                                          Advanced = True
                                      Loop
                                      If Advanced Then Still.Source = Gif.Frames(GifIndex)
                                  End Sub
        AddHandler Loaded, AddressOf Attach
        AddHandler Unloaded, AddressOf Detach
        AddHandler IsVisibleChanged, Sub(sender, e) UpdatePlayback()
    End Sub

    Private Sub Attach(sender As Object, e As RoutedEventArgs)
        If Attached Then Return
        Attached = True
        OwnerWindow = Window.GetWindow(Me)
        AddHandler UltraAppearance.Changed, AddressOf Reload
        AddHandler MinecraftRunningChanged, AddressOf UpdatePlayback
        AddHandler UltraMotion.MotionPreferenceChanged, AddressOf UpdatePlayback
        AddHandler UltraWallpaperStatus.PlaybackChanged, AddressOf UpdatePlayback
        If OwnerWindow IsNot Nothing Then
            AddHandler OwnerWindow.StateChanged, AddressOf UpdatePlayback
            AddHandler OwnerWindow.Activated, AddressOf UpdatePlayback
            AddHandler OwnerWindow.Deactivated, AddressOf UpdatePlayback
        End If
        AddHandler SystemParameters.StaticPropertyChanged, AddressOf SystemPreferenceChanged
        Reload(Me, EventArgs.Empty)
    End Sub

    Private Sub Detach(sender As Object, e As RoutedEventArgs)
        If Not Attached Then Return
        Attached = False
        RemoveHandler UltraAppearance.Changed, AddressOf Reload
        RemoveHandler MinecraftRunningChanged, AddressOf UpdatePlayback
        RemoveHandler UltraMotion.MotionPreferenceChanged, AddressOf UpdatePlayback
        RemoveHandler UltraWallpaperStatus.PlaybackChanged, AddressOf UpdatePlayback
        If OwnerWindow IsNot Nothing Then
            RemoveHandler OwnerWindow.StateChanged, AddressOf UpdatePlayback
            RemoveHandler OwnerWindow.Activated, AddressOf UpdatePlayback
            RemoveHandler OwnerWindow.Deactivated, AddressOf UpdatePlayback
        End If
        RemoveHandler SystemParameters.StaticPropertyChanged, AddressOf SystemPreferenceChanged
        ClearMedia()
        SourcePath = Nothing
        OwnerWindow = Nothing
    End Sub

    Private Async Sub Reload(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dim PendingReload = Dispatcher.BeginInvoke(New Action(Sub() Reload(sender, e)))
            Return
        End If
        If Not TypeOf Threading.SynchronizationContext.Current Is System.Windows.Threading.DispatcherSynchronizationContext Then
            Dim PreviousContext = Threading.SynchronizationContext.Current
            Try
                Threading.SynchronizationContext.SetSynchronizationContext(New System.Windows.Threading.DispatcherSynchronizationContext(Dispatcher))
                Reload(sender, e)
            Finally
                Threading.SynchronizationContext.SetSynchronizationContext(PreviousContext)
            End Try
            Return
        End If
        If Not Attached Then Return
        Options = UltraAppearance.Current
        Dim Fit = CType([Enum].Parse(GetType(Stretch), Options.WallpaperFit), Stretch)
        Still.Stretch = Fit
        Outgoing.Stretch = Fit
        If Video IsNot Nothing Then
            Video.Stretch = Fit
            Video.Volume = Options.WallpaperVolume
        End If
        Shade.Opacity = Options.WallpaperShade
        If SourcePath = Options.WallpaperPath Then
            UpdatePlayback()
            Return
        End If
        ClearMedia()
        SourcePath = Options.WallpaperPath
        Visibility = If(String.IsNullOrWhiteSpace(SourcePath), Visibility.Collapsed, Visibility.Visible)
        If String.IsNullOrWhiteSpace(SourcePath) Then
            UltraWallpaperStatus.Report("默认背景")
            Return
        End If
        UltraWallpaperStatus.Report("正在加载壁纸……")
        LoadGeneration += 1
        Dim Generation = LoadGeneration
        Dim Cancellation As New Threading.CancellationTokenSource
        DecodeCancellation = Cancellation
        Try
            If Not File.Exists(SourcePath) Then Throw New FileNotFoundException("壁纸文件不存在。")
            Select Case Path.GetExtension(SourcePath).ToLowerInvariant()
                Case ".png", ".jpg", ".jpeg"
                    Dim FilePath = SourcePath
                    Dim Bitmap = Await DecodeAsync(Function() UltraWallpaperImage.Load(FilePath, Cancellation.Token), Cancellation.Token)
                    If Cancellation.IsCancellationRequested OrElse Not Attached OrElse Generation <> LoadGeneration OrElse Not Object.ReferenceEquals(DecodeCancellation, Cancellation) Then Return
                    ShowImage(Bitmap)
                    UltraWallpaperStatus.Report("静态壁纸已加载")
                Case ".gif"
                    Dim FilePath = SourcePath
                    Dim Frames = Await DecodeAsync(Function() UltraGifFrames.Load(FilePath, Cancellation.Token), Cancellation.Token)
                    If Cancellation.IsCancellationRequested OrElse Not Attached OrElse Generation <> LoadGeneration OrElse Not Object.ReferenceEquals(DecodeCancellation, Cancellation) Then Return
                    Gif = Frames
                    GifIndex = 0
                    If Gif.Frames.Count = 0 Then Throw New InvalidDataException("GIF没有可显示帧。")
                    ShowImage(Gif.Frames(0))
                    GifTimer.Interval = TimeSpan.FromMilliseconds(Gif.Delays(0))
                    UpdatePlayback()
                Case ".mp4"
                    OpenVideo(SourcePath, Generation, Fit)
                Case Else
                    Throw New NotSupportedException("该壁纸格式尚未接入播放。")
            End Select
        Catch ex As OperationCanceledException
            '换壁纸或卸载期间的解码取消，不影响下一张壁纸。
        Catch ex As Exception
            If Cancellation.IsCancellationRequested Then Return
            ClearMedia()
            Visibility = Visibility.Collapsed
            SourcePath = Nothing
            UltraWallpaperStatus.Report("加载失败：" & ex.Message)
            Logger.Warn(ex, "加载壁纸失败，使用默认背景")
        Finally
            '只清空自己的活动引用；每轮始终释放自己持有的CTS。
            If Object.ReferenceEquals(DecodeCancellation, Cancellation) Then DecodeCancellation = Nothing
            Cancellation.Dispose()
        End Try
    End Sub

    ''' <summary>新画面淡入、旧画面淡出；减少动画或首帧时直接切换，避免额外绘制。</summary>
    Private Sub ShowImage(Bitmap As ImageSource, Optional Animate As Boolean = True)
        If Bitmap Is Nothing Then Return
        If Animate AndAlso UltraMotion.Enabled AndAlso Still.Source IsNot Nothing AndAlso Not Object.ReferenceEquals(Still.Source, Bitmap) Then
            Dim FadeGeneration = LoadGeneration
            Outgoing.BeginAnimation(OpacityProperty, Nothing)
            Outgoing.Source = Still.Source
            Outgoing.Opacity = 1
            Outgoing.Visibility = Visibility.Visible
            Still.BeginAnimation(OpacityProperty, Nothing)
            Still.Opacity = 0
            Still.Source = Bitmap
            UltraMotion.ApplyOpacity(Still, 1, 360)
            Dim FadeOut = UltraMotion.Fade(0, 360)
            AddHandler FadeOut.Completed, Sub(sender, e)
                                              If FadeGeneration <> LoadGeneration Then Return
                                              Outgoing.Source = Nothing
                                              Outgoing.Visibility = Visibility.Collapsed
                                              Outgoing.Opacity = 1
                                          End Sub
            Outgoing.BeginAnimation(OpacityProperty, FadeOut)
        Else
            Outgoing.BeginAnimation(OpacityProperty, Nothing)
            Outgoing.Source = Nothing
            Outgoing.Visibility = Visibility.Collapsed
            Outgoing.Opacity = 1
            Still.BeginAnimation(OpacityProperty, Nothing)
            Still.Opacity = 1
            Still.Source = Bitmap
        End If
    End Sub

    Private Sub OpenVideo(FilePath As String, Generation As Integer, Fit As Stretch)
        Using Input As New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
            Dim Header(11) As Byte
            If Input.Read(Header, 0, Header.Length) <> Header.Length OrElse System.Text.Encoding.ASCII.GetString(Header, 4, 4) <> "ftyp" Then Throw New InvalidDataException("无效或不受支持的MP4文件头。")
        End Using
        Dim Player As New MediaElement With {.LoadedBehavior = MediaState.Manual, .UnloadedBehavior = MediaState.Manual, .Volume = Options.WallpaperVolume, .Stretch = Fit, .Opacity = If(UltraMotion.Enabled, 0, 1)}
        Video = Player
        PlayingVideo = True
        Children.Insert(1, Player)
        AddHandler Player.MediaOpened, Sub(sender, e)
                                          If Not Attached OrElse Generation <> LoadGeneration OrElse Not Object.ReferenceEquals(Video, Player) Then Return
                                          VideoOpened = True
                                          UltraMotion.ApplyOpacity(Player, 1, 360)
                                          UpdatePlayback()
                                      End Sub
        AddHandler Player.MediaEnded, Sub(sender, e)
                                         If Generation <> LoadGeneration OrElse Not Object.ReferenceEquals(Video, Player) Then Return
                                         Player.Position = TimeSpan.Zero
                                         UpdatePlayback()
                                     End Sub
        AddHandler Player.MediaFailed, Sub(sender, e)
                                          e.Handled = True
                                          If Generation <> LoadGeneration OrElse Not Object.ReferenceEquals(Video, Player) Then Return
                                          '等媒体事件返回后释放原生播放器，避免在失败回调内重入Close。
                                          PlayingVideo = False
                                          VideoOpened = False
                                          Visibility = Visibility.Collapsed
                                          UltraWallpaperStatus.Report("视频解码失败，已恢复默认背景；请使用系统支持的H.264 MP4。")
                                          Dispatcher.BeginInvoke(New Action(Sub()
                                                                               If Generation <> LoadGeneration OrElse Not Object.ReferenceEquals(Video, Player) Then Return
                                                                               ClearMedia()
                                                                               SourcePath = Nothing
                                                                           End Sub))
                                      End Sub
        Player.Source = New Uri(Path.GetFullPath(FilePath))
        UpdatePlayback()
    End Sub

    Private Sub UpdatePlayback(Optional sender As Object = Nothing, Optional e As EventArgs = Nothing)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() UpdatePlayback(sender, e)))
            Return
        End If
        If Not Attached OrElse Options Is Nothing Then Return
        Dim Pause = UltraWallpaperStatus.ManuallyPaused OrElse OwnerWindow Is Nothing OrElse OwnerWindow.WindowState = WindowState.Minimized OrElse (Options.PauseWhenInactive AndAlso Not OwnerWindow.IsActive) OrElse UltraMotion.ReducedMotion OrElse (Options.PauseDuringGame AndAlso HasRunningMinecraft) OrElse (Options.PauseOnBattery AndAlso SystemParameters.PowerLineStatus = PowerLineStatus.Offline)
        If Pause Then
            If PlayingVideo Then Video.Pause()
            GifTimer.Stop()
        Else
            If PlayingVideo Then Video.Play()
            If Gif IsNot Nothing AndAlso Gif.Frames.Count > 1 Then
                GifFrameCarry = 0
                If Not GifTimer.IsEnabled Then GifTimer.Start()
            End If
        End If
        If PlayingVideo AndAlso VideoOpened Then
            UltraWallpaperStatus.Report(If(Pause, "动态壁纸已暂停", "动态壁纸播放中"))
        ElseIf Gif IsNot Nothing AndAlso Gif.Frames.Count > 1 Then
            UltraWallpaperStatus.Report(If(Pause, "动态壁纸已暂停", "动态壁纸播放中"))
        ElseIf Gif IsNot Nothing Then
            UltraWallpaperStatus.Report("单帧GIF已加载")
        End If
    End Sub
    Private Sub SystemPreferenceChanged(sender As Object, e As ComponentModel.PropertyChangedEventArgs)
        If e.PropertyName = NameOf(SystemParameters.PowerLineStatus) Then UpdatePlayback()
    End Sub
End Class
