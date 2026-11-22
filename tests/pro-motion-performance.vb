Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Markup
Imports System.Windows.Media
Imports System.Windows.Threading
Imports MeloongCore
Imports Newtonsoft.Json
Imports PCL

'This fixture pumps a plain WPF Application, never PCL.Application or FormMain.
'Every run has its own executable directory/configuration and terminates its own process.
Module ProMotionPerformance
    Private ReadOnly Watch As New Stopwatch
    Private ReadOnly CurrentProcess As Process = Process.GetCurrentProcess()
    Private ReadOnly Samples As New List(Of Dictionary(Of String, Object))
    Private ReadOnly Checks As New List(Of String)
    Private ReadOnly FrameIntervals As New List(Of Double)
    Private App As System.Windows.Application
    Private Host As Window
    Private Scroll As MyScrollViewer
    Private Header As TextBlock
    Private CatalogHost As WrapPanel
    Private Driver As DispatcherTimer
    Private Phase As Integer = -1
    Private PhaseStart As Double
    Private PreviousFrame As Nullable(Of TimeSpan)
    Private CpuStart As TimeSpan
    Private HandlesStart As Integer
    Private PeakHandles As Integer
    Private PeakGroups As Integer
    Private PeakAnonymousGroups As Integer
    Private WheelEvents As Integer
    Private CatalogPlays As Integer
    Private DriverTicks As Integer
    Private EngineCallbacks As Integer
    Private DispatcherOperations As Integer
    Private ExpectedWheel As Integer
    Private HiddenSamples As Integer
    Private LastCatalogBatch As Integer
    Private OutputPath As String
    Private Label As String
    Private RunNumber As Integer
    Private WindowMode As String
    Private FunctionalStage As Integer
    Private StageStart As Double
    Private DelayedCalled As Boolean
    Private MinimizedCalled As Boolean
    Private WorkerCalled As Boolean
    Private InitialThreads As Integer
    Private MaxThreads As Integer
    Private ReadOnly Names As String() = {"warmup", "idle-before", "wheel-burst", "catalog", "idle-after"}
    Private ReadOnly Durations As Double() = {1.5, 3, 6, 6, 3}

    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New InvalidOperationException(Message)
        Checks.Add(Message)
    End Sub

    <STAThread>
    Sub Main(Args As String())
        Try
            OutputPath = Args(0) : Label = Args(1) : RunNumber = Integer.Parse(Args(2), Globalization.CultureInfo.InvariantCulture) : WindowMode = Args(3)
            MeloongCore.Main.Init("PCL-Isolated-Motion-Fixture")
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
            AddHandler App.DispatcherUnhandledException,
                Sub(sender, e)
                    Console.Error.WriteLine(e.Exception.ToString())
                    Environment.Exit(1)
                End Sub
            AddHandler Host.ContentRendered, AddressOf BeginRun
            App.Run(Host)
        Catch ex As Exception
            Console.Error.WriteLine(ex.ToString())
            Environment.Exit(1)
        End Try
    End Sub

    Private Sub BuildWindow()
        Header = New TextBlock With {.Margin = New Thickness(18, 12, 18, 12), .FontSize = 15, .Foreground = Brushes.DarkSlateGray}
        Dim Rows As New StackPanel
        For Index = 0 To 239
            Dim Row As New Border With {.Height = 48, .Margin = New Thickness(6, 3, 6, 3), .Padding = New Thickness(14, 0, 14, 0), .CornerRadius = New CornerRadius(6), .Background = New SolidColorBrush(If(Index Mod 2 = 0, Color.FromRgb(235, 241, 249), Color.FromRgb(246, 248, 252)))}
            Row.Child = New TextBlock With {.Text = "Isolated scrolling row " & Index.ToString("000") & "   -   actual WPF layout and text", .VerticalAlignment = VerticalAlignment.Center, .FontSize = 14}
            Rows.Children.Add(Row)
        Next
        Scroll = New MyScrollViewer With {.Content = Rows, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, .Margin = New Thickness(12, 0, 12, 12)}
        'Detach only the launcher back-to-top visibility callback in both binaries.
        'The benchmark has no FormMain; scroll/engine/wheel handlers are unmodified.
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
        Host = New Window With {.Title = "PCL isolated motion measurement - keep visible", .Width = 900, .Height = 700, .WindowStyle = WindowStyle.None, .WindowStartupLocation = WindowStartupLocation.CenterScreen, .Content = Root, .UseLayoutRounding = True}
        If WindowMode = "Layered" Then
            Host.WindowStyle = WindowStyle.None : Host.AllowsTransparency = True
        End If
        AddHandler Host.Closed, Sub() Environment.Exit(2)
    End Sub

    Private Sub BeginRun(sender As Object, e As EventArgs)
        RemoveHandler Host.ContentRendered, AddressOf BeginRun
        Check(Scroll.ScrollableHeight > 10000, "real scroll content has measurable extent")
        ModAnimation.AniStart()
        InitialThreads = CurrentProcess.Threads.Count : MaxThreads = InitialThreads
        AddHandler CompositionTarget.Rendering, AddressOf OnRendering
        AddHandler App.Dispatcher.Hooks.OperationCompleted, AddressOf OnOperationCompleted
        Driver = New DispatcherTimer(DispatcherPriority.Input) With {.Interval = TimeSpan.FromMilliseconds(8)}
        AddHandler Driver.Tick, AddressOf Tick
        Watch.Start() : StartPhase(0) : Driver.Start()
    End Sub

    Private Sub OnOperationCompleted(sender As Object, e As DispatcherHookEventArgs)
        DispatcherOperations += 1
    End Sub

    Private Sub OnRendering(sender As Object, e As EventArgs)
        Dim Time = DirectCast(e, RenderingEventArgs).RenderingTime
        If PreviousFrame.HasValue AndAlso Time > PreviousFrame.Value Then FrameIntervals.Add((Time - PreviousFrame.Value).TotalMilliseconds)
        If Not PreviousFrame.HasValue OrElse Time > PreviousFrame.Value Then PreviousFrame = Time
    End Sub

    Private Sub StartPhase(Index As Integer)
        Phase = Index : Header.Text = Label & " / run " & RunNumber & " / " & Names(Phase)
        PhaseStart = Watch.Elapsed.TotalSeconds : PreviousFrame = Nothing : FrameIntervals.Clear()
        DriverTicks = 0 : EngineCallbacks = 0 : DispatcherOperations = 0 : WheelEvents = 0 : CatalogPlays = 0 : ExpectedWheel = 0 : LastCatalogBatch = -1 : HiddenSamples = 0
        Dim Current = CurrentProcess : Current.Refresh()
        CpuStart = Current.TotalProcessorTime : HandlesStart = Current.HandleCount : PeakHandles = HandlesStart : PeakGroups = ModAnimation.AniGroups.Count
        PeakAnonymousGroups = CountAnonymousGroups()
        Scroll.Visibility = If(Index = 3, Visibility.Collapsed, Visibility.Visible)
        CatalogHost.Visibility = If(Index = 3, Visibility.Visible, Visibility.Collapsed)
        If Index = 2 Then
            Scroll.ScrollToVerticalOffset(2000) : Scroll.UpdateLayout()
            AniStart(AaDouble(Sub(Value As Object) EngineCallbacks += 1, 1, 6000), "fixture-engine-counter")
        End If
    End Sub

    Private Sub Tick(sender As Object, e As EventArgs)
        Try
            If Phase >= Names.Length Then
                FunctionalChecks()
                Return
            End If
            Dim Elapsed = Watch.Elapsed.TotalSeconds - PhaseStart
            DriverTicks += 1
            If Not Host.IsVisible OrElse Host.WindowState = WindowState.Minimized Then HiddenSamples += 1
            If Phase = 2 Then
                Dim Due = Math.Min(600, CInt(Math.Floor(Elapsed * 120)))
                Do While ExpectedWheel < Due
                    Dim Delta = If((ExpectedWheel \ 120) Mod 2 = 0, -30, 30)
                    Dim Wheel As New MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, Delta) With {.RoutedEvent = UIElement.PreviewMouseWheelEvent}
                    Scroll.RaiseEvent(Wheel)
                    If Wheel.Handled Then WheelEvents += 1
                    ExpectedWheel += 1
                Loop
            ElseIf Phase = 3 AndAlso Elapsed < 5 Then
                Dim Batch = CInt(Math.Floor(Elapsed * 8))
                If Batch <> LastCatalogBatch Then
                    LastCatalogBatch = Batch
                    For Index = 0 To CatalogHost.Children.Count - 1
                        UltraMotionCatalog.Play(DirectCast(CatalogHost.Children(Index), FrameworkElement), (Batch * 7 + Index) Mod UltraMotionCatalog.Count, Index Mod 4 * 10)
                        CatalogPlays += 1
                    Next
                End If
            End If
            PeakGroups = Math.Max(PeakGroups, ModAnimation.AniGroups.Count)
            PeakAnonymousGroups = Math.Max(PeakAnonymousGroups, CountAnonymousGroups())
            If DriverTicks Mod 30 = 0 Then
                Dim Current = CurrentProcess : Current.Refresh()
                PeakHandles = Math.Max(PeakHandles, Current.HandleCount) : MaxThreads = Math.Max(MaxThreads, Current.Threads.Count)
            End If
            If Elapsed >= Durations(Phase) Then
                EndPhase(Elapsed)
                If Phase + 1 < Names.Length Then
                    StartPhase(Phase + 1)
                Else
                    SaveResult(Nothing, False)
                    Phase = Names.Length : StageStart = Watch.Elapsed.TotalSeconds : FunctionalStage = 0
                    Header.Text = "Checking scroll, animation sequencing and motion preferences"
                    Scroll.ScrollToVerticalOffset(2000) : Scroll.UpdateLayout()
                End If
            End If
        Catch ex As Exception
            If Samples.Count > 0 Then SaveResult(ex.ToString(), False)
            Console.Error.WriteLine(ex.ToString()) : Environment.Exit(1)
        End Try
    End Sub

    Private Function CountAnonymousGroups() As Integer
        Dim Count As Integer
        For Each Name In ModAnimation.AniGroups.Keys
            Dim Identifier As Long
            If Long.TryParse(Name, Identifier) Then Count += 1
        Next
        Return Count
    End Function

    Private Sub EndPhase(Elapsed As Double)
        Dim Current = CurrentProcess : Current.Refresh()
        Dim Sorted = FrameIntervals.OrderBy(Function(Value) Value).ToArray()
        Samples.Add(New Dictionary(Of String, Object) From {
            {"phase", Names(Phase)}, {"elapsedSeconds", Elapsed}, {"renderIntervals", Sorted.Length},
            {"renderP50Ms", Percentile(Sorted, 0.5)}, {"renderP95Ms", Percentile(Sorted, 0.95)}, {"renderP99Ms", Percentile(Sorted, 0.99)}, {"renderMaxMs", If(Sorted.Length = 0, 0, Sorted.Last())},
            {"renderOver25Ms", Sorted.Count(Function(Value) Value > 25)}, {"renderOver50Ms", Sorted.Count(Function(Value) Value > 50)},
            {"cpuMilliseconds", (Current.TotalProcessorTime - CpuStart).TotalMilliseconds}, {"cpuPercentOneLogicalCore", (Current.TotalProcessorTime - CpuStart).TotalMilliseconds / (Elapsed * 10)},
            {"handlesStart", HandlesStart}, {"handlesEnd", Current.HandleCount}, {"handlesPeak", PeakHandles}, {"activeGroupPeak", PeakGroups}, {"anonymousGroupPeak", PeakAnonymousGroups}, {"activeGroupsEnd", ModAnimation.AniGroups.Count},
            {"wheelEvents", WheelEvents}, {"catalogPlays", CatalogPlays}, {"driverTicks", DriverTicks}, {"dispatcherOperations", DispatcherOperations}, {"engineCallbacks", EngineCallbacks}, {"hiddenDriverSamples", HiddenSamples}, {"finalVerticalOffset", Scroll.VerticalOffset},
            {"rawRenderingIntervalsMs", FrameIntervals.ToArray()}
        })
        Console.WriteLine(Names(Phase) & ": Rendering p95=" & Percentile(Sorted, 0.95).ToString("0.00") & "ms, CPU=" & (Current.TotalProcessorTime - CpuStart).TotalMilliseconds.ToString("0") & "ms, groups peak=" & PeakGroups)
    End Sub

    Private Function Percentile(Values As Double(), Fraction As Double) As Double
        If Values.Length = 0 Then Return 0
        Return Values(Math.Min(Values.Length - 1, CInt(Math.Ceiling(Values.Length * Fraction)) - 1))
    End Function

    Private Sub FunctionalChecks()
        Dim Elapsed = Watch.Elapsed.TotalSeconds - StageStart
        Select Case FunctionalStage
            Case 0
                For Index = 1 To 8 : Scroll.PerformVerticalOffsetDelta(25) : Next
                FunctionalStage = 1 : StageStart = Watch.Elapsed.TotalSeconds
            Case 1
                If Elapsed < 0.6 Then Return
                Check(Math.Abs(Scroll.VerticalOffset - 2200) < 2, "burst preserves accumulated scroll distance")
                Scroll.ScrollToVerticalOffset(4000) : Scroll.UpdateLayout()
                Scroll.PerformVerticalOffsetDelta(-150)
                FunctionalStage = 2 : StageStart = Watch.Elapsed.TotalSeconds
            Case 2
                If Elapsed < 0.6 Then Return
                Check(Math.Abs(Scroll.VerticalOffset - 3850) < 2, "external scrollbar offset is honored")
                UltraMotion.ReducedMotion = True
                Scroll.PerformVerticalOffsetDelta(120)
                Dim Target = DirectCast(CatalogHost.Children(0), FrameworkElement)
                UltraMotionCatalog.Play(Target, 61)
                Check(Target.Opacity = 1 AndAlso Target.RenderTransform.Value.IsIdentity, "catalog reduced motion preserves final visible state")
                FunctionalStage = 3 : StageStart = Watch.Elapsed.TotalSeconds
            Case 3
                If Elapsed < 0.25 Then Return
                Check(Math.Abs(Scroll.VerticalOffset - 3970) < 2, "reduced motion scroll reaches final offset")
                UltraMotion.ReducedMotion = False
                AniStart({AaCode(Sub() DelayedCalled = True, 100), AaCode(Sub() Check(DelayedCalled, "after callback follows delayed callback"), , True)}, "fixture-sequence")
                FunctionalStage = 4 : StageStart = Watch.Elapsed.TotalSeconds
            Case 4
                If Elapsed < 0.4 Then Return
                Check(DelayedCalled AndAlso Not AniIsRun("fixture-sequence"), "delayed group completes and is removed")
                Host.WindowState = WindowState.Minimized
                AniStart(AaCode(Sub() MinimizedCalled = True, 100), "fixture-minimized")
                FunctionalStage = 5 : StageStart = Watch.Elapsed.TotalSeconds
            Case 5
                If Elapsed < 0.4 Then Return
                Host.WindowState = WindowState.Normal
                Check(MinimizedCalled, "delayed callback completes while window is minimized")
                Dim Worker As New System.Threading.Thread(Sub() AniStart(AaCode(Sub() WorkerCalled = True, 60), "fixture-worker")) With {.IsBackground = True}
                Worker.Start()
                FunctionalStage = 6 : StageStart = Watch.Elapsed.TotalSeconds
            Case 6
                If Elapsed < 0.4 Then Return
                Check(WorkerCalled, "background scheduling completes on UI cadence")
                Check(Samples.Single(Function(Sample) CStr(Sample("phase")) = "wheel-burst")("wheelEvents").Equals(600), "all 600 wheel events passed through the production preview handler")
                Check(Samples.All(Function(Sample) CInt(Sample("hiddenDriverSamples")) = 0), "measurement window remained visible and unminimized")
                Check(Samples.Where(Function(Sample) CStr(Sample("phase")) <> "warmup").All(Function(Sample) CInt(Sample("renderIntervals")) > 10), "each measured phase received real Rendering events")
                Driver.Stop() : RemoveHandler CompositionTarget.Rendering, AddressOf OnRendering
                SaveResult(Nothing, True)
                Console.WriteLine("PASS " & Checks.Count & " checks; saved " & OutputPath)
                Environment.Exit(0)
        End Select
    End Sub

    Private Sub SaveResult(Failure As String, FunctionalPassed As Boolean)
        Dim EngineState = ModAnimation.AniGroups.Select(
            Function(Pair) New With {.name = Pair.Key, .animations = Pair.Value.Data.Select(Function(Animation) New With {.timeFinished = Animation.TimeFinished, .timeTotal = Animation.TimeTotal, .after = Animation.IsAfter}).ToArray()}).ToArray()
        Dim Result = New With {
                    .label = Label, .windowMode = WindowMode, .run = RunNumber, .utc = DateTime.UtcNow.ToString("o"), .assemblyVersion = GetType(MyScrollViewer).Assembly.GetName().Version.ToString(),
                    .environment = New With {.os = Environment.OSVersion.VersionString, .logicalProcessors = Environment.ProcessorCount, .wpfRenderingTier = RenderCapability.Tier >> 16, .clientAreaAnimation = SystemParameters.ClientAreaAnimation, .systemHighContrast = SystemParameters.HighContrast, .initialThreads = InitialThreads, .maxThreads = MaxThreads, .windowWidth = Host.ActualWidth, .windowHeight = Host.ActualHeight, .clientWidth = DirectCast(Host.Content, FrameworkElement).ActualWidth, .clientHeight = DirectCast(Host.Content, FrameworkElement).ActualHeight},
                    .adaptations = New String() {"Plain System.Windows.Application with local default-only settings cache; no PCL.Application or FormMain startup", "Detached launcher-only IsVisibleChanged back-to-top callback in both binaries; production wheel/scroll handlers remain attached", "Actual CompositionTarget.Rendering.RenderingTime intervals, deduplicated; visible window, no render-to-bitmap FPS inference", "Rendering callbacks describe WPF frame opportunities, not hardware presents or input-to-photon latency"},
                    .measurementComplete = Samples.Count = Names.Length, .functionalStatus = If(FunctionalPassed, "passed", If(Failure Is Nothing, "pending", "failed")), .failure = Failure,
                    .checks = Checks, .samples = Samples, .remainingEngineGroups = EngineState
                }
        File.WriteAllText(OutputPath, JsonConvert.SerializeObject(Result, Formatting.Indented))
    End Sub
End Module
