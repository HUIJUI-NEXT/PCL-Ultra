Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.IO
Imports System.Reflection
Imports System.Threading
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Markup
Imports System.Windows.Media
Imports System.Windows.Threading
Imports MeloongCore
Imports Newtonsoft.Json
Imports PCL

'Functional regression only: no benchmark, screenshot FPS, launcher startup or real configuration.
'Use a plain Application so the PCL.Application Startup handler is never registered or pumped.
Module ProMotionEngine
    Private ReadOnly Watch As New Stopwatch
    Private ReadOnly Checks As New List(Of String)
    Private App As System.Windows.Application
    Private Host As Window
    Private Scroll As MyScrollViewer
    Private Header As TextBlock
    Private CatalogHost As WrapPanel
    Private Driver As DispatcherTimer
    Private OutputPath As String
    Private FunctionalStage As Integer
    Private StageStart As Double
    Private WorkerCalled As Boolean
    Private OldCallback As Boolean
    Private NewCallback As Boolean
    Private ReentrantCallback As Boolean
    Private StaleCallback As Boolean
    Private StaleCancelledCallback As Boolean
    Private WorkerError As Exception
    Private WorkerThread As Thread
    Private ReadOnly WorkerCompleted As New ManualResetEventSlim(False)
    Private WorkerPhase As Integer
    Private WorkerQueryFound As Boolean
    Private WorkerStartReturnedAt As Double
    Private WorkerStopReturnedAt As Double
    Private WorkerLaunchedAt As Double
    Private WorkerFinishedAt As Double
    Private WorkerCompletionObservedAt As Double
    Private WorkerCallbackDeadlineObserved As Boolean
    Private Const WorkerCompletionLimitSeconds As Double = 2
    Private Const WorkerCallbackDelayMilliseconds As Integer = 5000
    Private ExternalTransform As Transform
    Private CatalogTransform As Transform
    Private TestTarget As FrameworkElement
    Private ReadOnly AnimationFlags As BindingFlags = BindingFlags.Static Or BindingFlags.NonPublic

    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New InvalidOperationException(Message)
        Checks.Add(Message)
    End Sub

    Private Function ScrollGroupName() As String
        Return CStr(GetType(MyScrollViewer).GetField("ScrollAnimationName", BindingFlags.Instance Or BindingFlags.NonPublic).GetValue(Scroll))
    End Function

    Private Sub CheckIdle()
        Check(ModAnimation.AniGroups.Count = 0, "all animation groups were reclaimed")
        Check(Not CBool(GetType(ModAnimation).GetField("AniFrameSubscribed", AnimationFlags).GetValue(Nothing)), "idle engine has no Rendering subscription")
        Dim Fallback = DirectCast(GetType(ModAnimation).GetField("AniFrameFallback", AnimationFlags).GetValue(Nothing), DispatcherTimer)
        Check(Not Fallback.IsEnabled, "idle fallback timer is stopped")
    End Sub

    <STAThread>
    Sub Main(Args As String())
        Try
            If Args.Length <> 1 Then Throw New ArgumentException("Expected one output JSON path")
            OutputPath = Args(0)
            MeloongCore.Main.Init("PCL-Isolated-Motion-Engine-Fixture")
            ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "fixture-config.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            Settings.Entries("SystemSystemCache").Set(Path.Combine(Paths.Base, "fixture-cache"), Nothing)
            App = New System.Windows.Application With {.ShutdownMode = ShutdownMode.OnExplicitShutdown}
            App.Resources("ColorBrush3") = New SolidColorBrush(Color.FromRgb(63, 108, 158))
            App.Resources("ColorBrush4") = New SolidColorBrush(Color.FromRgb(87, 126, 172))
            UltraMotion.ReducedMotion = False : UltraMotion.Intensity = 1
            BuildWindow()
            AddHandler App.DispatcherUnhandledException, Sub(sender, e) Fail(e.Exception)
            AddHandler Host.ContentRendered, AddressOf BeginRun
            App.Run(Host)
        Catch ex As Exception
            Fail(ex)
        End Try
    End Sub

    Private Sub Fail(ex As Exception)
        Try
            If Not String.IsNullOrWhiteSpace(OutputPath) Then File.WriteAllText(OutputPath, JsonConvert.SerializeObject(New With {.status = "failed", .checks = Checks, .count = Checks.Count, .worker = WorkerDiagnostic(), .failure = ex.ToString()}, Formatting.Indented))
        Catch outputError As Exception
            Console.Error.WriteLine("Could not write failure result: " & outputError.Message)
        End Try
        Console.Error.WriteLine(ex.ToString())
        Environment.Exit(1)
    End Sub

    Private Function WorkerDiagnostic() As Object
        Return New With {.phase = Volatile.Read(WorkerPhase), .completed = WorkerCompleted.IsSet,
            .isAlive = WorkerThread IsNot Nothing AndAlso WorkerThread.IsAlive,
            .threadState = If(WorkerThread Is Nothing, Nothing, WorkerThread.ThreadState.ToString()),
            .called = WorkerCalled, .queryFound = WorkerQueryFound,
            .error = If(WorkerError Is Nothing, Nothing, WorkerError.ToString()),
            .startReturnedAtSeconds = WorkerStartReturnedAt, .stopReturnedAtSeconds = WorkerStopReturnedAt,
            .launchedAtSeconds = WorkerLaunchedAt, .finishedAtSeconds = WorkerFinishedAt,
            .completionObservedAtSeconds = WorkerCompletionObservedAt,
            .completionLimitSeconds = WorkerCompletionLimitSeconds, .callbackDelayMilliseconds = WorkerCallbackDelayMilliseconds,
            .callbackDeadlineObserved = WorkerCallbackDeadlineObserved,
            .fixtureStage = FunctionalStage, .stageElapsedSeconds = Watch.Elapsed.TotalSeconds - StageStart}
    End Function

    Private Sub BuildWindow()
        Header = New TextBlock With {.Margin = New Thickness(18, 12, 18, 12), .FontSize = 15, .Foreground = Brushes.DarkSlateGray}
        Dim Rows As New StackPanel
        For Index = 0 To 239
            Dim Row As New Border With {.Height = 48, .Margin = New Thickness(6, 3, 6, 3), .Padding = New Thickness(14, 0, 14, 0), .CornerRadius = New CornerRadius(6), .Background = New SolidColorBrush(If(Index Mod 2 = 0, Color.FromRgb(235, 241, 249), Color.FromRgb(246, 248, 252)))}
            Row.Child = New TextBlock With {.Text = "Isolated scrolling row " & Index.ToString("000") & "   -   actual WPF layout and text", .VerticalAlignment = VerticalAlignment.Center, .FontSize = 14}
            Rows.Children.Add(Row)
        Next
        Scroll = New MyScrollViewer With {.Content = Rows, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, .Margin = New Thickness(12, 0, 12, 12)}
        'Detach only the launcher back-to-top visibility callback in this standalone fixture.
        'There is no FormMain; the production scroll and wheel handlers remain attached.
        Dim Callback = GetType(MyScrollViewer).GetMethod("MyScrollViewer_IsVisibleChanged", BindingFlags.NonPublic Or BindingFlags.Instance)
        Dim Handler = DirectCast([Delegate].CreateDelegate(GetType(DependencyPropertyChangedEventHandler), Scroll, Callback), DependencyPropertyChangedEventHandler)
        RemoveHandler Scroll.IsVisibleChanged, Handler
        Dim AssemblyName = GetType(MyScrollViewer).Assembly.GetName().Name
        Dim TemplateXaml = "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:local='clr-namespace:PCL;assembly=" & AssemblyName & "' TargetType='{x:Type local:MyScrollViewer}'><Grid><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='10'/></Grid.ColumnDefinitions><ScrollContentPresenter x:Name='PART_ScrollContentPresenter' CanContentScroll='{TemplateBinding CanContentScroll}' Content='{TemplateBinding Content}' ContentTemplate='{TemplateBinding ContentTemplate}'/><local:MyScrollBar x:Name='PART_VerticalScrollBar' Grid.Column='1' Minimum='0' Maximum='{TemplateBinding ScrollableHeight}' ViewportSize='{TemplateBinding ViewportHeight}' Value='{Binding VerticalOffset,Mode=OneWay,RelativeSource={RelativeSource TemplatedParent}}' Visibility='{TemplateBinding ComputedVerticalScrollBarVisibility}'/></Grid></ControlTemplate>"
        Scroll.Template = DirectCast(XamlReader.Parse(TemplateXaml), ControlTemplate)
        CatalogHost = New WrapPanel With {.Margin = New Thickness(18), .Visibility = Visibility.Collapsed}
        For Index = 0 To 35
            CatalogHost.Children.Add(New Border With {.Width = 120, .Height = 70, .Margin = New Thickness(6), .CornerRadius = New CornerRadius(9), .Background = New SolidColorBrush(Color.FromRgb(CByte(70 + Index Mod 3 * 20), CByte(120 + Index Mod 4 * 12), CByte(180 + Index Mod 3 * 15))), .Child = New TextBlock With {.Text = "Motion " & Index, .Foreground = Brushes.White, .HorizontalAlignment = HorizontalAlignment.Center, .VerticalAlignment = VerticalAlignment.Center}})
        Next
        Dim Root As New DockPanel With {.Background = Brushes.White, .LastChildFill = True}
        DockPanel.SetDock(Header, Dock.Top) : Root.Children.Add(Header)
        Dim Area As New Grid : Area.Children.Add(Scroll) : Area.Children.Add(CatalogHost) : Root.Children.Add(Area)
        Host = New Window With {.Title = "PCL isolated motion engine regression", .Width = 900, .Height = 700, .WindowStartupLocation = WindowStartupLocation.CenterScreen, .Content = Root, .UseLayoutRounding = True}
        AddHandler Host.Closed, Sub() Fail(New InvalidOperationException("Fixture window closed before checks completed"))
    End Sub

    Private Sub BeginRun(sender As Object, e As EventArgs)
        RemoveHandler Host.ContentRendered, AddressOf BeginRun
        Check(Scroll.ScrollableHeight > 10000, "real scroll content has measurable extent")
        ModAnimation.AniStart()
        Header.Text = "Checking scroll targets, animation lifecycle and completion ownership"
        Driver = New DispatcherTimer(DispatcherPriority.Input) With {.Interval = TimeSpan.FromMilliseconds(8)}
        AddHandler Driver.Tick, AddressOf Tick
        Watch.Start() : StageStart = 0 : FunctionalStage = 0 : Driver.Start()
    End Sub

    Private Sub Tick(sender As Object, e As EventArgs)
        Try
            If Watch.Elapsed.TotalSeconds > 20 Then Throw New TimeoutException("Motion engine fixture timed out at stage " & FunctionalStage)
            FunctionalChecks()
        Catch ex As Exception
            Fail(ex)
        End Try
    End Sub

    Private Sub FunctionalChecks()
        Dim Elapsed = Watch.Elapsed.TotalSeconds - StageStart
        Select Case FunctionalStage
            Case 0
                If Elapsed < 0.3 Then Return
                CheckIdle()
                Scroll.ScrollToVerticalOffset(2000) : Scroll.UpdateLayout()
                For Index = 1 To 8 : Scroll.PerformVerticalOffsetDelta(25) : Next
                Check(AniIsRun(ScrollGroupName()), "burst has one named per-viewer scroll group")
                Check(ModAnimation.AniGroups.Count = 1, "burst does not create anonymous concurrent groups")
                FunctionalStage = 1 : StageStart = Watch.Elapsed.TotalSeconds
            Case 1
                If Elapsed < 0.5 Then Return
                Check(Math.Abs(Scroll.VerticalOffset - 2200) < 2, "named burst preserves accumulated distance")
                Scroll.PerformVerticalOffsetDelta(900)
                FunctionalStage = 2 : StageStart = Watch.Elapsed.TotalSeconds
            Case 2
                If Elapsed < 0.04 Then Return
                Scroll.ScrollToVerticalOffset(4000) : Scroll.UpdateLayout()
                Check(Not AniIsRun(ScrollGroupName()), "external scrollbar cancels an active old destination")
                FunctionalStage = 3 : StageStart = Watch.Elapsed.TotalSeconds
            Case 3
                If Elapsed < 0.3 Then Return
                Check(Math.Abs(Scroll.VerticalOffset - 4000) < 2, "old destination does not pull external scrollbar back")
                UltraMotion.ReducedMotion = True
                For Index = 1 To 8 : Scroll.PerformVerticalOffsetDelta(25) : Next
                Scroll.UpdateLayout()
                Check(Math.Abs(Scroll.VerticalOffset - 4200) < 2, "reduced-motion synchronous burst retains every delta")
                Check(Not AniIsRun(ScrollGroupName()), "reduced-motion scroll allocates no animation group")
                Scroll.PerformVerticalOffsetDelta(100000) : Scroll.PerformVerticalOffsetDelta(-120) : Scroll.UpdateLayout()
                Check(Math.Abs(Scroll.VerticalOffset - (Scroll.ScrollableHeight - 120)) < 2, "boundary clamp permits immediate reverse input")
                UltraMotion.ReducedMotion = False : UltraMotion.Intensity = 0
                Scroll.PerformVerticalOffsetDelta(-100) : Scroll.UpdateLayout()
                Check(Not AniIsRun(ScrollGroupName()), "zero intensity scroll reaches final state without a group")
                UltraMotion.Intensity = 1
                AniStart(AaCode(Sub() OldCallback = True, 200), "edge-replace")
                Dim LastTick = GetType(ModAnimation).GetField("AniLastTick", AnimationFlags)
                Dim Mark = CLng(LastTick.GetValue(Nothing)) - 25
                LastTick.SetValue(Nothing, Mark)
                AniStart(AaCode(Sub() NewCallback = True, 60), "edge-replace")
                Check(CLng(LastTick.GetValue(Nothing)) = Mark, "active named replacement preserves last tick without RefreshTime")
                AniStart(AaCode(Sub() ReentrantCallback = True, 100), "edge-refresh", True)
                Check(CLng(LastTick.GetValue(Nothing)) >= Mark + 20, "explicit RefreshTime refreshes the engine clock")
                AniStop("edge-refresh")
                FunctionalStage = 4 : StageStart = Watch.Elapsed.TotalSeconds
            Case 4
                If Elapsed < 0.3 Then Return
                Check(NewCallback AndAlso Not OldCallback, "same-name replacement discards only the old callback")
                AniStart({AaCode(Sub() AniStart(AaCode(Sub() ReentrantCallback = True, 30), "edge-reentrant"), 30), AaCode(Sub() StaleCallback = True, 30)}, "edge-reentrant")
                AniStart({AaCode(Sub() AniStop("edge-cancel"), 30), AaCode(Sub() StaleCancelledCallback = True, 30)}, "edge-cancel")
                FunctionalStage = 5 : StageStart = Watch.Elapsed.TotalSeconds
            Case 5
                If Elapsed < 0.2 Then Return
                Check(ReentrantCallback AndAlso Not AniIsRun("edge-reentrant"), "callback may replace its own named group")
                Check(Not StaleCallback, "same-name callback replacement suppresses remaining old actions")
                Check(Not StaleCancelledCallback, "callback cancellation suppresses remaining old actions")
                WorkerCompleted.Reset()
                WorkerThread = New Thread(
                    Sub()
                        Try
                            Interlocked.Exchange(WorkerPhase, 1)
                            AniStart(AaCode(Sub() WorkerCalled = True, WorkerCallbackDelayMilliseconds), "edge-worker")
                            WorkerStartReturnedAt = Watch.Elapsed.TotalSeconds
                            Interlocked.Exchange(WorkerPhase, 2)
                            WorkerQueryFound = AniIsRun("edge-worker")
                            If Not WorkerQueryFound Then Throw New Exception("Worker query missed scheduled group")
                            Interlocked.Exchange(WorkerPhase, 3)
                            AniStop("edge-worker")
                            WorkerStopReturnedAt = Watch.Elapsed.TotalSeconds
                            Interlocked.Exchange(WorkerPhase, 4)
                        Catch ex As Exception
                            WorkerError = ex
                        Finally
                            WorkerFinishedAt = Watch.Elapsed.TotalSeconds
                            WorkerCompleted.Set()
                        End Try
                    End Sub) With {.IsBackground = True}
                WorkerLaunchedAt = Watch.Elapsed.TotalSeconds
                FunctionalStage = 6 : StageStart = WorkerLaunchedAt
                WorkerThread.Start()
            Case 6
                'Never wait/join on the UI thread: the worker synchronously invokes this Dispatcher.
                'Acquire the completion signal and observe the actual thread exit before asserting.
                If Not WorkerCompleted.IsSet OrElse WorkerThread.IsAlive Then
                    If Elapsed >= WorkerCompletionLimitSeconds Then Throw New TimeoutException("Background start/query/stop worker did not complete within 2 seconds; " & JsonConvert.SerializeObject(WorkerDiagnostic()))
                    Return
                End If
                WorkerCompletionObservedAt = Watch.Elapsed.TotalSeconds
                If WorkerFinishedAt - WorkerLaunchedAt > WorkerCompletionLimitSeconds Then Throw New TimeoutException("Background start/query/stop worker completed after its 2-second deadline; " & JsonConvert.SerializeObject(WorkerDiagnostic()))
                If WorkerError IsNot Nothing Then Throw New InvalidOperationException("Background start/query/stop worker failed", WorkerError)
                Check(WorkerError Is Nothing AndAlso WorkerQueryFound AndAlso Not WorkerCalled AndAlso Not AniIsRun("edge-worker"), "background start/query/stop is serialized without deadlock")
                CatalogHost.Visibility = Visibility.Visible : Scroll.Visibility = Visibility.Collapsed : Host.UpdateLayout()
                TestTarget = DirectCast(CatalogHost.Children(0), FrameworkElement)
                UltraMotionCatalog.Play(TestTarget, 0)
                Check(Object.ReferenceEquals(TestTarget.RenderTransform, Transform.Identity), "pure fade creates no transform")
                For Style = 1 To 11
                    UltraMotionCatalog.Play(TestTarget, Style * 10)
                    Check(Not TypeOf TestTarget.RenderTransform Is TransformGroup, "catalog style " & Style & " uses a single transform")
                Next
                UltraMotionCatalog.Play(TestTarget, 0)
                FunctionalStage = 7 : StageStart = Watch.Elapsed.TotalSeconds
            Case 7
                If Elapsed < 0.06 Then Return
                UltraMotionCatalog.Play(TestTarget, 69)
                CatalogTransform = TestTarget.RenderTransform
                FunctionalStage = 8 : StageStart = Watch.Elapsed.TotalSeconds
            Case 8
                If Elapsed < 0.2 Then Return
                Check(Object.ReferenceEquals(TestTarget.RenderTransform, CatalogTransform), "old fade completion cannot clear a newer scale play")
                ExternalTransform = New TranslateTransform(3, 4)
                TestTarget.RenderTransform = ExternalTransform
                FunctionalStage = 9 : StageStart = Watch.Elapsed.TotalSeconds
            Case 9
                If Elapsed < 0.4 Then Return
                Check(Object.ReferenceEquals(TestTarget.RenderTransform, ExternalTransform), "catalog completion preserves an external exit transform")
                UltraMotionCatalog.Play(TestTarget, 110)
                FunctionalStage = 10 : StageStart = Watch.Elapsed.TotalSeconds
            Case 10
                If Elapsed < 0.4 Then Return
                Check(Object.ReferenceEquals(TestTarget.RenderTransform, Transform.Identity) AndAlso TestTarget.Opacity = 1, "completed catalog releases transform and opacity clock")
                CatalogHost.Visibility = Visibility.Collapsed : Scroll.Visibility = Visibility.Visible : Host.UpdateLayout()
                Scroll.PerformVerticalOffsetDelta(-500)
                Dim Parent = DirectCast(VisualTreeHelper.GetParent(Scroll), Grid)
                Parent.Children.Remove(Scroll) : Host.UpdateLayout()
                FunctionalStage = 11 : StageStart = Watch.Elapsed.TotalSeconds
            Case 11
                If Elapsed < 0.3 Then Return
                'The callback is deliberately later than the deadlock bound. Keep pumping past its
                'original deadline too, so a late queued callback cannot produce a false green.
                If Watch.Elapsed.TotalSeconds - WorkerStartReturnedAt < WorkerCallbackDelayMilliseconds / 1000.0 + 0.1 Then Return
                WorkerCallbackDeadlineObserved = True
                If WorkerCalled Then Throw New InvalidOperationException("Cancelled background callback ran after AniStop and its original deadline")
                Check(Not AniIsRun(ScrollGroupName()), "unload stops the per-viewer scroll group")
                CheckIdle()
                Driver.Stop()
                File.WriteAllText(OutputPath, JsonConvert.SerializeObject(New With {.status = "passed", .checks = Checks, .count = Checks.Count, .worker = WorkerDiagnostic()}, Formatting.Indented))
                Console.WriteLine("PASS " & Checks.Count & " motion engine checks; saved " & OutputPath)
                Environment.Exit(0)
        End Select
    End Sub
End Module
