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

Public Class ProbeRow
    Inherits Border
    Public Shared Created As Long
    Public Shared Measures As Long
    Public Shared Arranges As Long
    Public Shared Draws As Long
    Public Sub New(Index As Integer)
        Created += 1
        Height = 42 : Padding = New Thickness(12, 0, 12, 0)
        Background = If(Index Mod 2 = 0, Brushes.WhiteSmoke, Brushes.AliceBlue)
        Child = New TextBlock With {.Text = "Fixed row " & Index.ToString("0000") & "  -  identical visible row data for isolated layout and scrolling", .VerticalAlignment = VerticalAlignment.Center, .FontSize = 14}
    End Sub
    Protected Overrides Function MeasureOverride(Size As Size) As Size
        Measures += 1
        Return MyBase.MeasureOverride(Size)
    End Function
    Protected Overrides Function ArrangeOverride(Size As Size) As Size
        Arranges += 1
        Return MyBase.ArrangeOverride(Size)
    End Function
    Protected Overrides Sub OnRender(Context As DrawingContext)
        Draws += 1
        MyBase.OnRender(Context)
    End Sub
End Class

Public Class ProbePlaceholder
    Inherits MyVirtualizingElement(Of ProbeRow)
    Public Shared Measures As Long
    Public Shared Arranges As Long
    Public Sub New(Index As Integer)
        MyBase.New(Function() New ProbeRow(Index))
        Height = 42
    End Sub
    Protected Overrides Function MeasureOverride(Size As Size) As Size
        Measures += 1
        Return MyBase.MeasureOverride(Size)
    End Function
    Protected Overrides Function ArrangeOverride(Size As Size) As Size
        Arranges += 1
        Return MyBase.ArrangeOverride(Size)
    End Function
End Class

Public Class ProbeStack
    Inherits StackPanel
    Public Shared Measures As Long
    Public Shared Arranges As Long
    Protected Overrides Function MeasureOverride(Size As Size) As Size
        Measures += 1
        Return MyBase.MeasureOverride(Size)
    End Function
    Protected Overrides Function ArrangeOverride(Size As Size) As Size
        Arranges += 1
        Return MyBase.ArrangeOverride(Size)
    End Function
End Class

Public Class PulseRecord
    Public Property Index As Integer
    Public Property InputMs As Double
    Public Property OffsetBefore As Double
    Public Property FirstMoveMs As Nullable(Of Double)
    Public Property FirstPostMoveRenderingMs As Nullable(Of Double)
    Public Property SettledMs As Nullable(Of Double)
    Public Property FirstMoveLastRenderingTime As TimeSpan
    Public Property LayoutsAtStart As Long
    Public Property LayoutsAtEnd As Long
    Public Property RowMeasuresAtStart As Long
    Public Property RowMeasuresAtEnd As Long
    Public Property RowArrangesAtStart As Long
    Public Property RowArrangesAtEnd As Long
End Class

Module ScrollProbe
    Private ReadOnly Watch As New Stopwatch
    Private ReadOnly Process As Process = Process.GetCurrentProcess()
    Private ReadOnly Phases As New List(Of Object)
    Private ReadOnly Pulses As New List(Of PulseRecord)
    Private ReadOnly Intervals As New List(Of Double)
    Private ReadOnly NudgeLayoutDurations As New List(Of Double)
    Private ReadOnly Checks As New List(Of String)
    Private App As System.Windows.Application
    Private Host As Window
    Private Header As TextBlock
    Private Area As Grid
    Private Scroll As MyScrollViewer
    Private RowsPanel As ProbeStack
    Private Driver As DispatcherTimer
    Private OutputPath As String
    Private Scenario As String
    Private RowCount As Integer
    Private ScrollName As String
    Private Stage As Integer
    Private StageStartMs As Double
    Private PhaseStartMs As Double
    Private CpuStart As TimeSpan
    Private Layouts As Long
    Private LayoutStart As Long
    Private RowMeasureStart As Long
    Private RowArrangeStart As Long
    Private PlaceholderMeasureStart As Long
    Private PlaceholderArrangeStart As Long
    Private StackMeasureStart As Long
    Private StackArrangeStart As Long
    Private HandlesStart As Integer
    Private ObserverCallbacks As Integer
    Private NudgeCount As Integer
    Private AcceptedInputs As Integer
    Private CurrentPulse As PulseRecord
    Private LastRendering As Nullable(Of TimeSpan)
    Private LastSettledMs As Double
    Private HiddenSamples As Integer
    Private BuildMs As Double
    Private InitialContentRenderedMs As Double
    Private InitialRowMeasures As Long
    Private InitialRowArranges As Long

    <STAThread>
    Sub Main(Args As String())
        Try
            OutputPath = Args(0) : Scenario = Args(1) : RowCount = Integer.Parse(Args(2), Globalization.CultureInfo.InvariantCulture)
            MeloongCore.Main.Init("PCL-Isolated-Scroll-Probe")
            ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "fixture-config.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            Settings.Entries("SystemSystemCache").Set(Path.Combine(Paths.Base, "fixture-cache"), Nothing)
            App = New System.Windows.Application With {.ShutdownMode = ShutdownMode.OnExplicitShutdown}
            App.Resources("ColorBrush3") = Brushes.SteelBlue : App.Resources("ColorBrush4") = Brushes.SlateBlue
            UltraMotion.ReducedMotion = False : UltraMotion.Intensity = 1
            AddHandler App.DispatcherUnhandledException, Sub(sender, e) Fail(e.Exception)
            Watch.Start() : BuildWindow() : BuildMs = Watch.Elapsed.TotalMilliseconds
            AddHandler Host.ContentRendered, AddressOf BeginRun
            App.Run(Host)
        Catch ex As Exception
            Fail(ex)
        End Try
    End Sub

    Private Sub Check(Value As Boolean, Text As String)
        If Not Value Then Throw New InvalidOperationException(Text)
        Checks.Add(Text)
    End Sub

    Private Sub BuildWindow()
        Header = New TextBlock With {.Height = 36, .Margin = New Thickness(16, 4, 16, 0), .FontSize = 14, .Text = Scenario & " / " & RowCount & " fixed rows"}
        RowsPanel = New ProbeStack
        For Index = 0 To RowCount - 1
            If Scenario = "placeholder" Then
                RowsPanel.Children.Add(New ProbePlaceholder(Index))
            Else
                Dim Row As New ProbeRow(Index)
                If Scenario = "observer" Then LazyLoadBehavior.OnFirstEnterScrollViewerViewport(Row, Sub() ObserverCallbacks += 1)
                RowsPanel.Children.Add(Row)
            End If
        Next
        Scroll = New MyScrollViewer With {.Content = RowsPanel, .CanContentScroll = False, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled}
        Dim Callback = GetType(MyScrollViewer).GetMethod("MyScrollViewer_IsVisibleChanged", BindingFlags.NonPublic Or BindingFlags.Instance)
        RemoveHandler Scroll.IsVisibleChanged, DirectCast([Delegate].CreateDelegate(GetType(DependencyPropertyChangedEventHandler), Scroll, Callback), DependencyPropertyChangedEventHandler)
        ScrollName = CStr(GetType(MyScrollViewer).GetField("ScrollAnimationName", BindingFlags.NonPublic Or BindingFlags.Instance).GetValue(Scroll))
        Dim AssemblyName = GetType(MyScrollViewer).Assembly.GetName().Name
        Scroll.Template = DirectCast(XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:local='clr-namespace:PCL;assembly=" & AssemblyName & "' TargetType='{x:Type local:MyScrollViewer}'><Grid><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='10'/></Grid.ColumnDefinitions><ScrollContentPresenter x:Name='PART_ScrollContentPresenter' CanContentScroll='{TemplateBinding CanContentScroll}' Content='{TemplateBinding Content}'/><local:MyScrollBar x:Name='PART_VerticalScrollBar' Grid.Column='1' Minimum='0' Maximum='{TemplateBinding ScrollableHeight}' ViewportSize='{TemplateBinding ViewportHeight}' Value='{Binding VerticalOffset,Mode=OneWay,RelativeSource={RelativeSource TemplatedParent}}' Visibility='{TemplateBinding ComputedVerticalScrollBarVisibility}'/></Grid></ControlTemplate>"), ControlTemplate)
        AddHandler Scroll.ScrollChanged, AddressOf OnScrollChanged
        Area = New Grid : Area.Children.Add(Scroll)
        Dim Root As New DockPanel With {.Background = Brushes.White}
        DockPanel.SetDock(Header, Dock.Top) : Root.Children.Add(Header) : Root.Children.Add(Area)
        Host = New Window With {.Title = "PCL isolated scroll/layout probe - keep visible", .Width = 900, .Height = 700, .WindowStyle = WindowStyle.None, .ResizeMode = ResizeMode.NoResize, .WindowStartupLocation = WindowStartupLocation.CenterScreen, .UseLayoutRounding = True, .Content = Root}
        AddHandler Host.LayoutUpdated, Sub() Layouts += 1
        AddHandler Host.Closed, Sub() Fail(New InvalidOperationException("Probe window closed before completion"))
    End Sub

    Private Sub BeginRun(sender As Object, e As EventArgs)
        RemoveHandler Host.ContentRendered, AddressOf BeginRun
        InitialContentRenderedMs = Watch.Elapsed.TotalMilliseconds
        InitialRowMeasures = ProbeRow.Measures : InitialRowArranges = ProbeRow.Arranges
        Check(Scroll.ScrollableHeight > 3000, "fixed rows have a real scroll extent")
        Check(RowsPanel.Children.Count = RowCount, "initial child count matches fixed data")
        ModAnimation.AniStart()
        AddHandler CompositionTarget.Rendering, AddressOf OnRendering
        Scroll.ScrollToVerticalOffset(500) : Scroll.UpdateLayout()
        StageStartMs = Watch.Elapsed.TotalMilliseconds
        Driver = New DispatcherTimer(DispatcherPriority.Input) With {.Interval = TimeSpan.FromMilliseconds(8)}
        AddHandler Driver.Tick, AddressOf Tick : Driver.Start()
    End Sub

    Private Sub OnRendering(sender As Object, e As EventArgs)
        Dim Time = DirectCast(e, RenderingEventArgs).RenderingTime
        If LastRendering.HasValue AndAlso Time > LastRendering.Value Then Intervals.Add((Time - LastRendering.Value).TotalMilliseconds)
        If CurrentPulse IsNot Nothing AndAlso CurrentPulse.FirstMoveMs.HasValue AndAlso Not CurrentPulse.FirstPostMoveRenderingMs.HasValue AndAlso Time > CurrentPulse.FirstMoveLastRenderingTime Then CurrentPulse.FirstPostMoveRenderingMs = Watch.Elapsed.TotalMilliseconds
        If Not LastRendering.HasValue OrElse Time > LastRendering.Value Then LastRendering = Time
    End Sub

    Private Sub OnScrollChanged(sender As Object, e As ScrollChangedEventArgs)
        If CurrentPulse IsNot Nothing AndAlso Not CurrentPulse.FirstMoveMs.HasValue AndAlso Math.Abs(Scroll.VerticalOffset - CurrentPulse.OffsetBefore) > 0.1 Then
            CurrentPulse.FirstMoveMs = Watch.Elapsed.TotalMilliseconds
            CurrentPulse.FirstMoveLastRenderingTime = If(LastRendering, TimeSpan.Zero)
        End If
    End Sub

    Private Sub StartPhase()
        PhaseStartMs = Watch.Elapsed.TotalMilliseconds : StageStartMs = PhaseStartMs : NudgeCount = 0
        Process.Refresh() : CpuStart = Process.TotalProcessorTime : HandlesStart = Process.HandleCount
        LayoutStart = Layouts : RowMeasureStart = ProbeRow.Measures : RowArrangeStart = ProbeRow.Arranges
        PlaceholderMeasureStart = ProbePlaceholder.Measures : PlaceholderArrangeStart = ProbePlaceholder.Arranges
        StackMeasureStart = ProbeStack.Measures : StackArrangeStart = ProbeStack.Arranges
        Intervals.Clear() : NudgeLayoutDurations.Clear() : LastRendering = Nothing
    End Sub

    Private Sub EndPhase(Name As String)
        Process.Refresh()
        Dim Values = Intervals.OrderBy(Function(Value) Value).ToArray()
        Dim Median = Percentile(Values, 0.5)
        Dim NudgeValues = NudgeLayoutDurations.OrderBy(Function(Value) Value).ToArray()
        Dim Result = New With {.name = Name, .elapsedMs = Watch.Elapsed.TotalMilliseconds - PhaseStartMs, .cpuMs = (Process.TotalProcessorTime - CpuStart).TotalMilliseconds,
            .layoutUpdatedEvents = Layouts - LayoutStart, .rowMeasures = ProbeRow.Measures - RowMeasureStart, .rowArranges = ProbeRow.Arranges - RowArrangeStart,
            .placeholderMeasures = ProbePlaceholder.Measures - PlaceholderMeasureStart, .placeholderArranges = ProbePlaceholder.Arranges - PlaceholderArrangeStart,
            .stackMeasures = ProbeStack.Measures - StackMeasureStart, .stackArranges = ProbeStack.Arranges - StackArrangeStart,
            .rowObjectsCreated = ProbeRow.Created, .observerCallbacks = ObserverCallbacks, .pendingObserverCallbacks = If(Scenario = "observer", RowCount - ObserverCallbacks, 0),
            .renderCount = Values.Length, .renderP50Ms = Median, .renderP95Ms = Percentile(Values, 0.95), .renderP99Ms = Percentile(Values, 0.99), .renderMaxMs = If(Values.Length = 0, 0, Values.Last()),
            .renderOver25Ms = Values.Count(Function(Value) Value > 25), .renderOver50Ms = Values.Count(Function(Value) Value > 50), .renderOverTwiceOwnMedian = Values.Count(Function(Value) Value > 2 * Median),
            .nudgeLayoutP50Ms = Percentile(NudgeValues, 0.5), .nudgeLayoutP95Ms = Percentile(NudgeValues, 0.95), .rawNudgeLayoutMs = NudgeLayoutDurations.ToArray(),
            .handlesStart = HandlesStart, .handlesEnd = Process.HandleCount, .rawRenderingIntervalsMs = Intervals.ToArray()}
        Phases.Add(Result)
        Console.WriteLine(Scenario & " " & RowCount & " / " & Name & ": CPU=" & Result.cpuMs.ToString("0.0") & "ms, layouts=" & Result.layoutUpdatedEvents & ", row measures/arranges=" & Result.rowMeasures & "/" & Result.rowArranges & ", render p95=" & Result.renderP95Ms.ToString("0.00") & "ms")
    End Sub

    Private Sub Nudge(Text As String)
        Dim Start = Watch.Elapsed.TotalMilliseconds
        Header.Text = Text
        'Explicit layout service time isolates handler/measure cost from timer scheduling.
        'Wheel latency remains measured through the normal asynchronous production path.
        Host.UpdateLayout()
        NudgeLayoutDurations.Add(Watch.Elapsed.TotalMilliseconds - Start)
    End Sub

    Private Sub Tick(sender As Object, e As EventArgs)
        Try
            Dim NowMs = Watch.Elapsed.TotalMilliseconds
            If NowMs > 25000 Then Throw New TimeoutException("Probe timed out at stage " & Stage)
            If Not Host.IsVisible OrElse Host.WindowState = WindowState.Minimized Then HiddenSamples += 1
            Select Case Stage
                Case 0
                    If NowMs - StageStartMs < 600 Then Return
                    Stage = 1 : StartPhase()
                Case 1
                    If NudgeCount < 30 AndAlso NowMs - StageStartMs >= NudgeCount * 40 Then
                        Nudge("Unrelated header layout " & NudgeCount)
                        NudgeCount += 1
                    ElseIf NudgeCount = 30 AndAlso NowMs - StageStartMs >= 1300 Then
                        EndPhase("unrelated-layout-loaded") : Stage = 2 : StartPhase() : LastSettledMs = NowMs - 100
                    End If
                Case 2
                    If CurrentPulse IsNot Nothing Then
                        If Not AniIsRun(ScrollName) AndAlso Math.Abs(Scroll.VerticalOffset - CurrentPulse.OffsetBefore - 120) < 0.75 AndAlso CurrentPulse.FirstPostMoveRenderingMs.HasValue Then
                            CurrentPulse.SettledMs = NowMs : CurrentPulse.LayoutsAtEnd = Layouts
                            CurrentPulse.RowMeasuresAtEnd = ProbeRow.Measures : CurrentPulse.RowArrangesAtEnd = ProbeRow.Arranges
                            Pulses.Add(CurrentPulse) : CurrentPulse = Nothing : LastSettledMs = NowMs
                        End If
                    ElseIf Pulses.Count < 12 AndAlso NowMs - LastSettledMs >= 60 Then
                        CurrentPulse = New PulseRecord With {.Index = Pulses.Count, .InputMs = NowMs, .OffsetBefore = Scroll.VerticalOffset, .LayoutsAtStart = Layouts, .RowMeasuresAtStart = ProbeRow.Measures, .RowArrangesAtStart = ProbeRow.Arranges}
                        Dim Wheel As New MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120) With {.RoutedEvent = UIElement.PreviewMouseWheelEvent}
                        Scroll.RaiseEvent(Wheel)
                        If Wheel.Handled Then AcceptedInputs += 1
                    ElseIf Pulses.Count = 12 Then
                        EndPhase("twelve-separated-wheel-inputs")
                        Check(AcceptedInputs = 12, "all twelve routed wheel inputs were handled")
                        Check(Math.Abs(Scroll.VerticalOffset - 1940) < 1, "all twelve wheel deltas reached their final offset")
                        Check(Pulses.All(Function(Pulse) Pulse.FirstMoveMs.HasValue AndAlso Pulse.FirstPostMoveRenderingMs.HasValue), "every input received a scroll change and later Rendering opportunity")
                        Area.Children.Remove(Scroll) : Host.UpdateLayout()
                        Stage = 3 : StageStartMs = NowMs
                    End If
                Case 3
                    If NowMs - StageStartMs < 300 Then Return
                    Check(Not Scroll.IsVisible AndAlso Not Scroll.IsLoaded, "retained list is unloaded from the visible window")
                    Stage = 4 : StartPhase()
                Case 4
                    If NudgeCount < 30 AndAlso NowMs - StageStartMs >= NudgeCount * 40 Then
                        Nudge("Header after retained page unload " & NudgeCount)
                        NudgeCount += 1
                    ElseIf NudgeCount = 30 AndAlso NowMs - StageStartMs >= 1300 Then
                        EndPhase("unrelated-layout-retained-unloaded")
                        Check(Not AniIsRun(ScrollName), "unloaded scroll has no active animation group")
                        Check(HiddenSamples = 0, "measurement window stayed visible and unminimized")
                        Driver.Stop() : RemoveHandler CompositionTarget.Rendering, AddressOf OnRendering
                        Save(Nothing)
                        Console.WriteLine("PASS " & Checks.Count & " checks; " & OutputPath)
                        Environment.Exit(0)
                    End If
            End Select
        Catch ex As Exception
            Fail(ex)
        End Try
    End Sub

    Private Function Percentile(Values As Double(), Fraction As Double) As Double
        If Values.Length = 0 Then Return 0
        Return Values(Math.Max(0, Math.Min(Values.Length - 1, CInt(Math.Ceiling(Values.Length * Fraction)) - 1)))
    End Function

    Private Sub Save(Failure As String)
        Dim Latencies = Pulses.Select(Function(Pulse) Pulse.FirstMoveMs.GetValueOrDefault() - Pulse.InputMs).OrderBy(Function(Value) Value).ToArray()
        Dim RenderLatencies = Pulses.Select(Function(Pulse) Pulse.FirstPostMoveRenderingMs.GetValueOrDefault() - Pulse.InputMs).OrderBy(Function(Value) Value).ToArray()
        Dim Result = New With {.status = If(Failure Is Nothing, "passed", "failed"), .failure = Failure, .utc = DateTime.UtcNow.ToString("o"), .scenario = Scenario, .rows = RowCount,
            .buildVisualTreeMs = BuildMs, .initialContentRenderedMs = InitialContentRenderedMs, .initialRowMeasures = InitialRowMeasures, .initialRowArranges = InitialRowArranges,
            .inputToFirstScrollP50Ms = Percentile(Latencies, 0.5), .inputToFirstScrollP95Ms = Percentile(Latencies, 0.95), .inputToPostMoveRenderingP50Ms = Percentile(RenderLatencies, 0.5), .inputToPostMoveRenderingP95Ms = Percentile(RenderLatencies, 0.95),
            .clientWidth = DirectCast(Host.Content, FrameworkElement).ActualWidth, .clientHeight = DirectCast(Host.Content, FrameworkElement).ActualHeight, .renderingTier = RenderCapability.Tier >> 16,
            .acceptedInputs = AcceptedInputs, .hiddenSamples = HiddenSamples, .finalOffset = Scroll.VerticalOffset, .checks = Checks, .phases = Phases, .pulses = Pulses,
            .limitations = New String() {"Software-routed input to ScrollChanged/Rendering callbacks; not hardware input-to-photon", "Rendering gap counts are scheduling proxies, not confirmed display-present frame drops", "Unloaded list is intentionally retained to model cached pages; no forced GC or user settings/game data are used"}}
        File.WriteAllText(OutputPath, JsonConvert.SerializeObject(Result, Formatting.Indented))
    End Sub

    Private Sub Fail(ex As Exception)
        Try
            If Host IsNot Nothing AndAlso Scroll IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(OutputPath) Then Save(ex.ToString())
        Catch outputError As Exception
            Console.Error.WriteLine("Could not save failure: " & outputError.Message)
        End Try
        Console.Error.WriteLine(ex.ToString()) : Environment.Exit(1)
    End Sub
End Module
