Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.IO
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Threading
Imports MeloongCore
Imports Newtonsoft.Json
Imports PCL

'Lifecycle/callback regression only; never register or pump PCL.Application.Startup.
Module ProLazyLoad
    Private ReadOnly Watch As New Stopwatch
    Private ReadOnly Checks As New List(Of String)
    Private ReadOnly Flags As BindingFlags = BindingFlags.Instance Or BindingFlags.NonPublic
    Private SubscriptionProperty As DependencyProperty
    Private App As System.Windows.Application
    Private Host As Window
    Private Header As TextBlock
    Private Area As Grid
    Private LeftPanel As StackPanel
    Private RightPanel As StackPanel
    Private LeftScroll As ScrollViewer
    Private RightScroll As ScrollViewer
    Private VisibleRow As Border
    Private PendingRow As Border
    Private ReplacedRow As Border
    Private CanceledRow As Border
    Private ReloadRow As Border
    Private Driver As DispatcherTimer
    Private Stage As Integer
    Private StageStart As Double
    Private OutputPath As String
    Private VisibleCalls As Integer
    Private PendingCalls As Integer
    Private OldCalls As Integer
    Private ReplacementCalls As Integer
    Private CanceledCalls As Integer
    Private ReloadCalls As Integer
    Private ThrowCalls As Integer
    Private BuiltRows As Integer
    Private ReentrantCalls As Integer
    Private RapidCalls As Integer
    Private ReadOnly GeometryCalls As New Dictionary(Of String, Integer)
    Private GeometryTarget As MyVirtualizingElement(Of Border)
    Private GeometryExtra As MyVirtualizingElement(Of Border)
    Private SpacerA As Border
    Private SpacerB As Border
    Private GeometryHeight As Double
    Private GeometryAncestor As Border
    Private InnerPanel As StackPanel
    Private InnerScroll As ScrollViewer

    Private Function State(Element As FrameworkElement) As Object
        Return Element.GetValue(SubscriptionProperty)
    End Function
    Private Function StateValue(Element As FrameworkElement, Name As String) As Object
        Dim Current = State(Element)
        If Current Is Nothing Then Throw New InvalidOperationException("Expected pending subscription: " & Name)
        Return Current.GetType().GetField(Name, Flags).GetValue(Current)
    End Function
    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New InvalidOperationException(Message)
        Checks.Add(Message)
    End Sub
    Private Function Row(Text As String) As Border
        Return New Border With {.Height = 40, .Background = Brushes.AliceBlue, .Child = New TextBlock With {.Text = Text, .VerticalAlignment = VerticalAlignment.Center, .Margin = New Thickness(12, 0, 12, 0)}}
    End Function

    Private Function LazyRow(Key As String, Optional BeforeBuild As Action = Nothing) As MyVirtualizingElement(Of Border)
        GeometryCalls(Key) = 0
        Return New MyVirtualizingElement(Of Border)(
            Function()
                GeometryCalls(Key) += 1
                If BeforeBuild IsNot Nothing Then BeforeBuild()
                Return Row(Key)
            End Function) With {.Height = 40}
    End Function

    Private Sub ClearRight()
        RightPanel.Children.Clear()
        RightPanel.RenderTransform = Transform.Identity
        RightScroll.ScrollToHome()
        Host.UpdateLayout()
    End Sub

    <STAThread>
    Sub Main(Args As String())
        Try
            OutputPath = Args(0)
            Dim SubscriptionField = GetType(LazyLoadBehavior).GetField("SubscriptionProperty", BindingFlags.Static Or BindingFlags.NonPublic)
            If SubscriptionField Is Nothing Then Throw New InvalidOperationException("Binary does not contain the lazy-load lifecycle fix")
            SubscriptionProperty = DirectCast(SubscriptionField.GetValue(Nothing), DependencyProperty)
            MeloongCore.Main.Init("PCL-Isolated-Lazy-Load-Fixture")
            ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "fixture-config.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            Settings.Entries("SystemSystemCache").Set(Path.Combine(Paths.Base, "fixture-cache"), Nothing)
            App = New System.Windows.Application With {.ShutdownMode = ShutdownMode.OnExplicitShutdown}
            Check(Not TypeOf System.Windows.Application.Current Is PCL.Application, "fixture uses plain Application without launcher Startup handler")
            Dim Detached = Row("never loaded")
            LazyLoadBehavior.OnFirstEnterScrollViewerViewport(Detached, Sub() Throw New Exception("Detached callback must not run"))
            Check(Not CBool(StateValue(Detached, "LayoutAttached")), "unloaded registration has no global LayoutUpdated subscription")
            LazyLoadBehavior.OnFirstEnterScrollViewerViewport(Detached, Nothing)
            Check(State(Detached) Is Nothing, "clearing a pending action releases its subscription")
            BuildWindow()
            AddHandler App.DispatcherUnhandledException, Sub(sender, e) Fail(e.Exception)
            AddHandler Host.ContentRendered, AddressOf BeginRun
            App.Run(Host)
        Catch ex As Exception
            Fail(ex)
        End Try
    End Sub

    Private Sub BuildWindow()
        Header = New TextBlock With {.Text = "Lazy-load lifecycle regression", .Height = 36, .Margin = New Thickness(12, 4, 12, 0)}
        VisibleRow = Row("initially in viewport") : PendingRow = Row("pending and reparented")
        ReplacedRow = Row("replacement action") : CanceledRow = Row("canceled action")
        LazyLoadBehavior.OnFirstEnterScrollViewerViewport(VisibleRow, Sub() VisibleCalls += 1)
        LazyLoadBehavior.OnFirstEnterScrollViewerViewport(PendingRow, Sub() PendingCalls += 1)
        LazyLoadBehavior.OnFirstEnterScrollViewerViewport(ReplacedRow, Sub() OldCalls += 1)
        LazyLoadBehavior.OnFirstEnterScrollViewerViewport(ReplacedRow, Sub() ReplacementCalls += 1)
        LazyLoadBehavior.OnFirstEnterScrollViewerViewport(CanceledRow, Sub() CanceledCalls += 1)
        LazyLoadBehavior.OnFirstEnterScrollViewerViewport(CanceledRow, Nothing)
        LeftPanel = New StackPanel : RightPanel = New StackPanel
        LeftPanel.Children.Add(VisibleRow) : LeftPanel.Children.Add(New Border With {.Height = 1200}) : LeftPanel.Children.Add(PendingRow)
        RightPanel.Children.Add(New Border With {.Height = 1200}) : RightPanel.Children.Add(ReplacedRow) : RightPanel.Children.Add(CanceledRow)
        LeftScroll = New ScrollViewer With {.Content = LeftPanel, .CanContentScroll = False, .VerticalScrollBarVisibility = ScrollBarVisibility.Hidden}
        RightScroll = New ScrollViewer With {.Content = RightPanel, .CanContentScroll = False, .VerticalScrollBarVisibility = ScrollBarVisibility.Hidden}
        Area = New Grid : Area.ColumnDefinitions.Add(New ColumnDefinition) : Area.ColumnDefinitions.Add(New ColumnDefinition)
        Area.Children.Add(LeftScroll) : Grid.SetColumn(RightScroll, 1) : Area.Children.Add(RightScroll)
        Dim Root As New DockPanel With {.Background = Brushes.White}
        DockPanel.SetDock(Header, Dock.Top) : Root.Children.Add(Header) : Root.Children.Add(Area)
        Host = New Window With {.Title = "PCL isolated lazy-load regression", .Width = 800, .Height = 400, .Content = Root, .WindowStartupLocation = WindowStartupLocation.Manual, .Left = -10000, .Top = 0, .ShowActivated = False, .ShowInTaskbar = False}
        AddHandler Host.Closed, Sub() Fail(New InvalidOperationException("Fixture closed before completion"))
    End Sub

    Private Sub BeginRun(sender As Object, e As EventArgs)
        RemoveHandler Host.ContentRendered, AddressOf BeginRun
        Driver = New DispatcherTimer(DispatcherPriority.Input) With {.Interval = TimeSpan.FromMilliseconds(10)}
        AddHandler Driver.Tick, AddressOf Tick : Watch.Start() : Driver.Start()
    End Sub

    Private Sub NextStage()
        Stage += 1 : StageStart = Watch.Elapsed.TotalMilliseconds
    End Sub

    Private Sub Tick(sender As Object, e As EventArgs)
        Try
            If Watch.Elapsed.TotalSeconds > 15 Then Throw New TimeoutException("Lazy-load test stalled at stage " & Stage)
            If Watch.Elapsed.TotalMilliseconds - StageStart < 120 Then Return
            Select Case Stage
                Case 0
                    Check(VisibleCalls = 1, "initial visible element invokes exactly once without a scroll")
                    Check(State(VisibleRow) Is Nothing, "completed action releases all lifecycle subscription state")
                    Check(PendingCalls = 0 AndAlso ReplacementCalls = 0 AndAlso CanceledCalls = 0, "offscreen pending elements do not initialize early")
                    Check(CBool(StateValue(PendingRow, "LayoutAttached")), "loaded pending element observes layout")
                    Check(Object.ReferenceEquals(StateValue(PendingRow, "Scroll"), LeftScroll), "nearest parent ScrollViewer is cached while loaded")
                    Area.Children.Remove(LeftScroll) : Host.UpdateLayout() : NextStage()
                Case 1
                    Check(Not PendingRow.IsLoaded, "retained page is unloaded")
                    Check(Not CBool(StateValue(PendingRow, "LayoutAttached")), "unloaded pending element detaches global LayoutUpdated")
                    Check(StateValue(PendingRow, "Scroll") Is Nothing, "unload clears cached parent ScrollViewer")
                    For Index = 0 To 3 : Header.Text = "Unrelated retained-page layout " & Index : Host.UpdateLayout() : Next
                    Check(PendingCalls = 0, "unrelated layouts after unload do not invoke pending action")
                    LeftPanel.Children.Remove(PendingRow) : RightPanel.Children.Insert(0, PendingRow) : Host.UpdateLayout() : NextStage()
                Case 2
                    Check(PendingCalls = 1, "reparented pending element initializes in its new visible viewport")
                    Check(State(PendingRow) Is Nothing, "reparent completion releases subscription")
                    RightScroll.ScrollToEnd() : Host.UpdateLayout() : NextStage()
                Case 3
                    Check(OldCalls = 0 AndAlso ReplacementCalls = 1, "replacing a pending action invokes only the replacement")
                    Check(CanceledCalls = 0 AndAlso State(CanceledRow) Is Nothing, "cleared action stays canceled when its element enters viewport")
                    ReloadRow = Row("pending across two unload/reload cycles")
                    LeftPanel.Children.Add(ReloadRow)
                    LazyLoadBehavior.OnFirstEnterScrollViewerViewport(ReloadRow, Sub() ReloadCalls += 1)
                    Area.Children.Add(LeftScroll) : LeftScroll.ScrollToHome() : Host.UpdateLayout() : NextStage()
                Case 4
                    Check(ReloadCalls = 0, "reloaded offscreen element remains pending")
                    Check(CBool(StateValue(ReloadRow, "LayoutAttached")) AndAlso Object.ReferenceEquals(StateValue(ReloadRow, "Scroll"), LeftScroll), "load restores one layout subscription with the current parent")
                    Area.Children.Remove(LeftScroll) : Host.UpdateLayout() : NextStage()
                Case 5
                    Check(Not CBool(StateValue(ReloadRow, "LayoutAttached")), "second unload detaches the same pending subscription")
                    Area.Children.Add(LeftScroll) : LeftScroll.ScrollToEnd() : Host.UpdateLayout() : NextStage()
                Case 6
                    Check(ReloadCalls = 1 AndAlso State(ReloadRow) Is Nothing, "pending action survives reload and completes only once")
                    LeftScroll.ScrollToHome() : Host.UpdateLayout()
                    Check(VisibleCalls = 1, "completed original action does not return on page reload")
                    Try
                        LazyLoadBehavior.OnFirstEnterScrollViewerViewport(VisibleRow,
                            Sub()
                                ThrowCalls += 1
                                Throw New InvalidOperationException("expected fixture callback failure")
                            End Sub)
                        Throw New InvalidOperationException("Expected callback exception did not propagate")
                    Catch ex As InvalidOperationException When ex.Message = "expected fixture callback failure"
                        Check(ThrowCalls = 1 AndAlso State(VisibleRow) Is Nothing, "throwing callback propagates after its subscription is released")
                    End Try
                    Host.UpdateLayout()
                    Check(ThrowCalls = 1, "throwing callback is not retried on later layouts")
                    LazyLoadBehavior.OnFirstEnterScrollViewerViewport(VisibleRow,
                        Sub()
                            ReentrantCalls += 1
                            LazyLoadBehavior.OnFirstEnterScrollViewerViewport(VisibleRow, Sub() ReentrantCalls += 1)
                        End Sub)
                    Check(ReentrantCalls = 2 AndAlso State(VisibleRow) Is Nothing, "callback may register a new action without old cleanup erasing it")
                    Dim RapidRow = Row("same-dispatch reparent")
                    LeftPanel.Children.Add(RapidRow)
                    LazyLoadBehavior.OnFirstEnterScrollViewerViewport(RapidRow, Sub() RapidCalls += 1)
                    Host.UpdateLayout()
                    Check(RapidCalls = 0, "rapid-reparent fixture starts outside its original viewport")
                    LeftPanel.Children.Remove(RapidRow) : RightPanel.Children.Clear() : RightPanel.Children.Add(RapidRow)
                    RightScroll.ScrollToHome() : Host.UpdateLayout() : NextStage()
                Case 7
                    Check(RapidCalls = 1, "same-dispatch move to a new ScrollViewer initializes without another layout nudge")
                    RightPanel.Children.Clear() : RightScroll.ScrollToHome()
                    Dim Placeholder As New MyVirtualizingElement(Of Border)(
                        Function()
                            BuiltRows += 1
                            Return Row("realized replacement")
                        End Function) With {.Height = 40}
                    RightPanel.Children.Add(Placeholder) : Host.UpdateLayout() : NextStage()
                Case 8
                    Check(BuiltRows = 1 AndAlso TypeOf RightPanel.Children(0) Is Border, "real MyVirtualizingElement still replaces its placeholder exactly once")
                    Host.UpdateLayout() : Check(BuiltRows = 1, "later layout does not realize the replaced placeholder again")
                    If Checks.Count <> 28 Then Throw New InvalidOperationException("Original lifecycle assertion sequence changed")
                    ClearRight()
                    SpacerA = New Border With {.Height = 800} : SpacerB = New Border With {.Height = 800}
                    GeometryTarget = LazyRow("reorder") : GeometryExtra = LazyRow("shared")
                    RightPanel.Children.Add(SpacerA) : RightPanel.Children.Add(GeometryTarget) : RightPanel.Children.Add(GeometryExtra) : RightPanel.Children.Add(SpacerB)
                    Host.UpdateLayout() : NextStage()
                Case 9
                    Check(GeometryCalls("reorder") = 0 AndAlso GeometryCalls("shared") = 0, "shared-context targets start outside viewport")
                    Check(Object.ReferenceEquals(StateValue(GeometryTarget, "Context"), StateValue(GeometryExtra, "Context")), "pending elements in one ScrollViewer share the same layout observer")
                    GeometryHeight = RightPanel.RenderSize.Height
                    'The target itself stays parented; only an equal-size sibling changes order.
                    RightPanel.Children.Remove(SpacerA) : RightPanel.Children.Add(SpacerA)
                    Host.UpdateLayout() : NextStage()
                Case 10
                    Check(Math.Abs(RightPanel.RenderSize.Height - GeometryHeight) < 0.1, "same-size reorder preserves total panel height")
                    Check(GeometryCalls("reorder") = 1 AndAlso GeometryCalls("shared") = 1, "same-total-height sibling reorder realizes newly visible targets")
                    Dim ContextProperty = DirectCast(GetType(LazyLoadBehavior).GetField("ScrollContextProperty", BindingFlags.Static Or BindingFlags.NonPublic).GetValue(Nothing), DependencyProperty)
                    Check(RightScroll.GetValue(ContextProperty) Is Nothing, "last completion releases the shared ScrollViewer observer")
                    ClearRight()
                    SpacerA = New Border With {.Height = 800} : SpacerB = New Border With {.Height = 0}
                    GeometryTarget = LazyRow("balanced-height")
                    RightPanel.Children.Add(SpacerA) : RightPanel.Children.Add(GeometryTarget) : RightPanel.Children.Add(SpacerB)
                    Host.UpdateLayout() : NextStage()
                Case 11
                    Check(GeometryCalls("balanced-height") = 0, "balanced-height fixture starts outside viewport")
                    GeometryHeight = RightPanel.RenderSize.Height
                    SpacerA.Height = 0 : SpacerB.Height = 800
                    Host.UpdateLayout() : NextStage()
                Case 12
                    Check(Math.Abs(RightPanel.RenderSize.Height - GeometryHeight) < 0.1, "sibling height exchange preserves total panel height")
                    Check(GeometryCalls("balanced-height") = 1, "sibling height exchange reads current target offset")
                    ClearRight()
                    InnerPanel = New StackPanel : GeometryTarget = LazyRow("ancestor-translation") : InnerPanel.Children.Add(GeometryTarget)
                    GeometryAncestor = New Border With {.Child = InnerPanel, .RenderTransform = New TranslateTransform(0, 800)}
                    RightPanel.Children.Add(GeometryAncestor) : Host.UpdateLayout() : NextStage()
                Case 13
                    Check(GeometryCalls("ancestor-translation") = 0, "translated ancestor does not initialize an offscreen target")
                    DirectCast(GeometryAncestor.RenderTransform, TranslateTransform).Y = 0
                    Header.Text = "Ancestor translation changed" : Host.UpdateLayout() : NextStage()
                Case 14
                    Check(GeometryCalls("ancestor-translation") = 1, "ancestor translation is recomputed on layout")
                    ClearRight()
                    InnerPanel = New StackPanel : InnerPanel.Children.Add(New Border With {.Height = 800})
                    GeometryTarget = LazyRow("nested-scroll") : InnerPanel.Children.Add(GeometryTarget) : InnerPanel.Children.Add(New Border With {.Height = 800})
                    InnerScroll = New ScrollViewer With {.Height = 150, .Content = InnerPanel, .CanContentScroll = False, .VerticalScrollBarVisibility = ScrollBarVisibility.Hidden}
                    RightPanel.Children.Add(InnerScroll) : Host.UpdateLayout() : NextStage()
                Case 15
                    Check(GeometryCalls("nested-scroll") = 0 AndAlso Object.ReferenceEquals(StateValue(GeometryTarget, "Scroll"), InnerScroll), "nested target uses its nearest ScrollViewer")
                    InnerScroll.ScrollToVerticalOffset(600) : Host.UpdateLayout() : NextStage()
                Case 16
                    Check(GeometryCalls("nested-scroll") = 0, "outer viewport cannot initialize a target still outside the inner viewport")
                    InnerScroll.ScrollToVerticalOffset(800) : Host.UpdateLayout() : NextStage()
                Case 17
                    Check(GeometryCalls("nested-scroll") = 1, "inner scrolling realizes its target exactly once")
                    ClearRight()
                    GeometryTarget = LazyRow("placeholder-reparent") : LeftPanel.Children.Add(GeometryTarget)
                    LeftScroll.ScrollToHome() : Host.UpdateLayout() : NextStage()
                Case 18
                    Check(GeometryCalls("placeholder-reparent") = 0, "placeholder reparent fixture starts outside old viewport")
                    LeftPanel.Children.Remove(GeometryTarget) : RightPanel.Children.Add(GeometryTarget)
                    Host.UpdateLayout() : NextStage()
                Case 19
                    Check(GeometryCalls("placeholder-reparent") = 1, "owned placeholder moves between ScrollViewers without stale parent geometry")
                    ClearRight()
                    GeometryTarget = LazyRow("complex-transform")
                    GeometryTarget.RenderTransform = New TranslateTransform(0, 800)
                    GeometryTarget.LayoutTransform = New ScaleTransform(1.1, 1)
                    GeometryTarget.FlowDirection = FlowDirection.RightToLeft
                    RightPanel.Children.Add(GeometryTarget) : Host.UpdateLayout() : NextStage()
                Case 20
                    Check(GeometryCalls("complex-transform") = 0, "render/layout transforms and RTL do not take the simple-offset shortcut")
                    DirectCast(GeometryTarget.RenderTransform, TranslateTransform).Y = 0
                    Header.Text = "Complex geometry changed" : Host.UpdateLayout() : NextStage()
                Case 21
                    Check(GeometryCalls("complex-transform") = 1, "complex transformed RTL target uses correct fallback bounds")
                    ClearRight()
                    InnerPanel = New StackPanel : InnerPanel.Children.Add(New Border With {.Height = 800})
                    GeometryAncestor = New Border With {.Child = InnerPanel}
                    GeometryTarget = LazyRow("callback-ancestor-change",
                        Sub()
                            GeometryAncestor.RenderTransform = New TranslateTransform(0, 800)
                            GeometryAncestor.UpdateLayout()
                        End Sub)
                    GeometryExtra = LazyRow("after-callback")
                    InnerPanel.Children.Add(GeometryTarget) : InnerPanel.Children.Add(GeometryExtra)
                    RightPanel.Children.Add(GeometryAncestor) : Host.UpdateLayout() : NextStage()
                Case 22
                    Check(GeometryCalls("callback-ancestor-change") = 0 AndAlso GeometryCalls("after-callback") = 0, "callback-mutation fixtures start outside viewport")
                    RightScroll.ScrollToEnd() : Host.UpdateLayout() : NextStage()
                Case 23
                    Check(GeometryCalls("callback-ancestor-change") = 1 AndAlso GeometryCalls("after-callback") = 0, "callback ancestor mutation clears same-round parent transform cache")
                    GeometryAncestor.RenderTransform = Transform.Identity
                    Header.Text = "Restored callback ancestor" : Host.UpdateLayout() : NextStage()
                Case 24
                    Check(GeometryCalls("after-callback") = 1, "remaining target realizes after its ancestor returns to viewport")
                    Driver.Stop() : Save(Nothing)
                    Console.WriteLine("PASS " & Checks.Count & " lazy-load lifecycle checks; " & OutputPath)
                    Environment.Exit(0)
            End Select
        Catch ex As Exception
            Fail(ex)
        End Try
    End Sub

    Private Sub Save(Failure As String)
        File.WriteAllText(OutputPath, JsonConvert.SerializeObject(New With {.status = If(Failure Is Nothing, "passed", "failed"), .count = Checks.Count, .originalLifecycleChecks = Math.Min(Checks.Count, 28), .checks = Checks, .failure = Failure}, Formatting.Indented))
    End Sub
    Private Sub Fail(ex As Exception)
        Try
            If Not String.IsNullOrWhiteSpace(OutputPath) Then Save(ex.ToString())
        Catch outputError As Exception
            Console.Error.WriteLine(outputError.Message)
        End Try
        Console.Error.WriteLine(ex.ToString()) : Environment.Exit(1)
    End Sub
End Module
