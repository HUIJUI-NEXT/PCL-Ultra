Imports System
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports MeloongCore
Imports Newtonsoft.Json.Linq
Imports PCL

Module ProTaskDiscoveryTest
    Private Count As Integer
    Private ReadOnly Flags As BindingFlags = BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic
    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New Exception(Message)
        Count += 1
    End Sub
    Private Function Field(Of T)(Target As Object, Name As String) As T
        Return DirectCast(Target.GetType().GetField(Name, Flags).GetValue(Target), T)
    End Function
    Private Function Named(Of T)(Page As FrameworkElement, Name As String) As T
        Return DirectCast(Page.FindName(Name), T)
    End Function
    Private Function TaskFixture(Name As String, State As ModBase.LoadState, Progress As Double) As ModLoader.LoaderTask(Of String, String)
        Dim Task As New ModLoader.LoaderTask(Of String, String)(Name, Nothing)
        GetType(ModLoader.LoaderBase).GetField("_State", Flags).SetValue(Task, State)
        Task.Progress = Progress
        Return Task
    End Function
    Private Sub Layout(Page As FrameworkElement, Width As Integer, Height As Integer)
        Page.Measure(New Size(Width, Height))
        Page.Arrange(New Rect(0, 0, Width, Height))
        Page.UpdateLayout()
        Check(Not Double.IsNaN(Page.DesiredSize.Width) AndAlso Page.DesiredSize.Width <= Width + 1, "Page overflow at " & Width)
    End Sub
    Private Sub InitializeVisuals(Node As DependencyObject)
        Dim Element = TryCast(Node, FrameworkElement)
        If Element IsNot Nothing Then Node = MyVirtualizingElement.TryInit(Element)
        If TypeOf Node Is MyCard Then
            Dim Title = DirectCast(Node, MyCard).MainTextBlock
        End If
        Dim Children As New System.Collections.Generic.List(Of DependencyObject)
        For Index = 0 To VisualTreeHelper.GetChildrenCount(Node) - 1
            Children.Add(VisualTreeHelper.GetChild(Node, Index))
        Next
        For Each Child In Children
            InitializeVisuals(Child)
        Next
    End Sub
    Private Sub Save(Page As FrameworkElement, PathName As String, Width As Integer, Height As Integer)
        If String.IsNullOrWhiteSpace(PathName) Then Return
        InitializeVisuals(Page)
        Dim Host As New Border With {.Background = New SolidColorBrush(Color.FromRgb(234, 240, 248)), .Child = Page}
        Layout(Host, Width, Height)
        Dim Bitmap As New RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32)
        Bitmap.Render(Host)
        Dim Encoder As New PngBitmapEncoder
        Encoder.Frames.Add(BitmapFrame.Create(Bitmap))
        Using Stream = File.Create(PathName)
            Encoder.Save(Stream)
        End Using
        Host.Child = Nothing
        Console.WriteLine("Rendered: " & PathName)
    End Sub

    <STAThread>
    Sub Main(Args As String())
        Try
            MeloongCore.Main.Init("PCL-Pro-Task-Discovery-Fixture")
            ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "core-config.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            Settings.Entries("SystemSystemCache").Set(Path.Combine(Paths.Base, "isolated-cache"), Nothing)
            Dim App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            UltraMotion.ReducedMotion = True
            UltraAppearance.ApplyResources()
            Check(Not UltraTaskCard.HasKnownProgress(Double.NaN), "NaN progress accepted")
            Check(Not UltraTaskCard.HasKnownProgress(Double.PositiveInfinity), "Infinite progress accepted")
            Check(Not UltraTaskCard.HasKnownProgress(-1), "Unknown sentinel accepted as percentage")
            Check(UltraTaskCard.HasKnownProgress(0) AndAlso UltraTaskCard.HasKnownProgress(1), "Progress endpoints rejected")
            Dim Running = TaskFixture("Install Fabric Adventure", ModBase.LoadState.Loading, 0.42)
            Dim Waiting = TaskFixture("Download resource pack", ModBase.LoadState.Waiting, 0)
            Dim Failed = TaskFixture("Failed fixture", ModBase.LoadState.Failed, 0.5)
            Failed.Error = New Exception("Fixture network failure; no request was sent")
            Dim Card As New UltraTaskCard With {.Tag = Running}
            Card.UpdateTask(Running, {Running}.Cast(Of ModLoader.LoaderBase)().ToList())
            Check(Not Card.ShowTitleChrome AndAlso Card.Title = Running.Name, "Task card title chrome was not hidden or title metadata was lost")
            Check(Field(Of MyButton)(Card, "DetailToggle").MinWidth >= 112, "Task detail toggle too narrow for full error caption")
            Check(Field(Of TextBlock)(Card, "ProgressText").Text = "42%", "Real task progress not shown")
            Check(Field(Of Grid)(Card, "Rows").Children.Count = 2, "Task step not rendered")
            Dim Requests As Integer
            AddHandler Card.CancelRequested, Sub(sender, e) Requests += 1
            Dim Action = Field(Of MyButton)(Card, "ActionButton")
            Dim MouseArgs As New System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            Action.GetType().GetMethod("InvokeClick", Flags).Invoke(Action, {MouseArgs})
            Check(Requests = 1 AndAlso Running.State = ModBase.LoadState.Loading, "Presentation card cancelled a loader directly")
            Card.UpdateTask(Failed, {Failed}.Cast(Of ModLoader.LoaderBase)().ToList())
            Check(Field(Of Grid)(Card, "Rows").Children.Count = 1, "Failure detail row missing")
            Check(Field(Of TextBlock)(Card, "ProgressText").Text = "未完成", "Failed task misleadingly reported 100 percent")
            Check(Field(Of MyButton)(Card, "CopyButton").Visibility = Visibility.Visible, "Explicit copy action missing")
            Check(Field(Of MyButton)(Card, "ActionButton").Text = "关闭详情", "Failed task close action unclear")
            Card.UpdateTask(Running, {Running}.Cast(Of ModLoader.LoaderBase)().ToList())
            Check(Field(Of Grid)(Card, "Rows").Children.Count = 2 AndAlso Field(Of MyButton)(Card, "CopyButton").Visibility = Visibility.Collapsed, "Retry did not restore task steps")
            Dim TaskPage As New PageSpeedRight
            Dim Panel = Named(Of StackPanel)(TaskPage, "PanMain")
            For Each Item In {Running, Waiting, Failed}
                Dim ItemCard As New UltraTaskCard With {.Tag = Item}
                ItemCard.UpdateTask(Item, {Item}.Cast(Of ModLoader.LoaderBase)().ToList()) : Panel.Children.Add(ItemCard)
            Next
            TaskPage.RefreshProTaskSummary()
            Check(Named(Of TextBlock)(TaskPage, "LabTaskRunning").Text = "1", "Running overview count incorrect")
            Check(Named(Of TextBlock)(TaskPage, "LabTaskWaiting").Text = "1", "Waiting overview count incorrect")
            Check(Named(Of TextBlock)(TaskPage, "LabTaskFailed").Text = "1", "Failure overview count incorrect")
            TaskPage.SetTaskFilter(3)
            Check(Panel.Children.Cast(Of FrameworkElement)().Count(Function(Item) Item.Visibility = Visibility.Visible) = 1, "Waiting filter incorrect")
            TaskPage.SetTaskFilter(2)
            Check(Panel.Children.Cast(Of FrameworkElement)().Single(Function(Item) Item.Visibility = Visibility.Visible).Tag Is Failed, "Failure filter incorrect")
            Named(Of TextBox)(TaskPage, "TextTaskSearch").Text = "no-such-task"
            Check(Named(Of Border)(TaskPage, "PanProTaskEmpty").Visibility = Visibility.Visible, "Filtered task empty state missing")
            Check(Panel.Children.Count = 3 AndAlso Running.State = ModBase.LoadState.Loading, "Filtering mutated actual tasks")
            TaskPage.SetTaskFilter(0) : Named(Of TextBox)(TaskPage, "TextTaskSearch").Text = ""
            For Each Width In {560, 900}
                Layout(TaskPage, Width, 740)
            Next
            Dim PreviousTaskPage = ModMain.FrmSpeedRight
            Dim HistoryPage As New PageSpeedRight
            ModMain.FrmSpeedRight = HistoryPage
            Dim HistoryPanel = Named(Of StackPanel)(HistoryPage, "PanMain")
            Dim TaskController As New PageSpeedLeft
            UltraProTaskHistory.RecordFailure(Failed)
            Check(UltraProTaskHistory.SnapshotFailures().Contains(Failed), "Failure lost before the task page opened")
            TaskController.RefreshTaskQueue()
            Check(HistoryPanel.Children.Count = 1 AndAlso DirectCast(HistoryPanel.Children(0), FrameworkElement).Tag Is Failed, "First task-page visit did not restore failure")
            TaskController.TaskRemove(Failed)
            Check(Not UltraProTaskHistory.SnapshotFailures().Contains(Failed), "Closing a failure did not dismiss history")
            TaskController.RefreshTaskQueue()
            Check(HistoryPanel.Children.Count = 0, "Dismissed failure reappeared on refresh")
            Dim Retried = TaskFixture("Retried history fixture", ModBase.LoadState.Failed, 0)
            UltraProTaskHistory.RecordFailure(Retried)
            TaskController.RefreshTaskQueue()
            Check(HistoryPanel.Children.Count = 1, "Retry history fixture was not restored")
            GetType(ModLoader.LoaderBase).GetField("_State", Flags).SetValue(Retried, ModBase.LoadState.Loading)
            TaskController.RefreshTaskQueue()
            Check(HistoryPanel.Children.Count = 0 AndAlso Not UltraProTaskHistory.SnapshotFailures().Contains(Retried), "State-changed failure was retained")
            Dim ClosedBeforeOpen = TaskFixture("Closed before opening", ModBase.LoadState.Failed, 0)
            UltraProTaskHistory.RecordFailure(ClosedBeforeOpen)
            TaskController.TaskRemove(ClosedBeforeOpen)
            Check(Not UltraProTaskHistory.SnapshotFailures().Contains(ClosedBeforeOpen), "Failure without a card could not be dismissed")
            For Index = 0 To UltraProTaskHistory.Capacity
                UltraProTaskHistory.RecordFailure(TaskFixture("Capacity fixture " & Index, ModBase.LoadState.Failed, 0))
            Next
            Check(UltraProTaskHistory.SnapshotFailures().Length = UltraProTaskHistory.Capacity, "History capacity was exceeded")
            TaskController.RefreshTaskQueue()
            Check(HistoryPanel.Children.Count = UltraProTaskHistory.Capacity, "History capacity did not bound visible failure cards")
            For Each Item In UltraProTaskHistory.SnapshotFailures()
                UltraProTaskHistory.Dismiss(Item)
            Next
            TaskController.RefreshTaskQueue()
            Check(HistoryPanel.Children.Count = 0, "Dismissed/evicted history cards were not reclaimed")
            ModMain.FrmSpeedRight = PreviousTaskPage
            Check(PageDownloadInstall.MatchesProVersion("1.21.4", "正式版", "1.21 release", "全部版本"), "Version multi-term search incorrect")
            Check(PageDownloadInstall.MatchesProVersion("25w10a", "预览版", "SNAPSHOT", "全部版本"), "Snapshot alias search incorrect")
            Check(Not PageDownloadInstall.MatchesProVersion("1.21.4", "正式版", "", "预览版"), "Channel filter ignored")
            'Use the real compiled page type (cross-assembly WPF subclasses do not
            'share its BAML namescope). Keep both constructor-time remote loaders
            'in inert in-memory states before constructing the page.
            GetType(PCL.ModDownloadLib).GetField("IsForgeRecommendedRefreshed", BindingFlags.Static Or BindingFlags.NonPublic).SetValue(Nothing, True)
            GetType(ModLoader.LoaderBase).GetField("_State", Flags).SetValue(ModDownload.DlClientListLoader, ModBase.LoadState.Loading)
            Dim Install As New PageDownloadInstall
            Named(Of Grid)(Install, "PanAllBack").Visibility = Visibility.Visible
            Named(Of MyCard)(Install, "PanLoad").Visibility = Visibility.Collapsed
            Install.MinecraftVersions = JArray.Parse("[{ 'id':'1.21.4','type':'release','releaseTime':'2025-01-01T10:00:00Z','url':'https://fixture.invalid/release' },{ 'id':'1.20.1','type':'release','releaseTime':'2024-01-01T10:00:00Z','url':'https://fixture.invalid/old-release' },{ 'id':'25w10a','type':'snapshot','releaseTime':'2025-03-05T10:00:00Z','url':'https://fixture.invalid/snapshot' },{ 'id':'b1.7.3','type':'old_beta','releaseTime':'2011-07-08T10:00:00Z','url':'https://fixture.invalid/beta' },{ 'id':'20w14∞','type':'special','releaseTime':'2020-04-01T10:00:00Z','url':'https://fixture.invalid/special' }]")
            Install.ShowMinecraftVersionList()
            Check(Named(Of TextBlock)(Install, "LabProVersionCount").Text.Contains("5 / 5"), "Full version count incorrect")
            Named(Of TextBox)(Install, "TextProVersionSearch").Text = "1.21"
            Check(Named(Of TextBlock)(Install, "LabProVersionCount").Text.Contains("1 / 5"), "Local version search not applied")
            Named(Of ComboBox)(Install, "ComboProVersionChannel").SelectedIndex = 2
            Check(Named(Of Border)(Install, "PanProVersionEmpty").Visibility = Visibility.Visible, "Version filter empty state missing")
            Named(Of TextBox)(Install, "TextProVersionSearch").Text = ""
            Check(Named(Of TextBlock)(Install, "LabProVersionCount").Text.Contains("1 / 5"), "Snapshot-only list failed without a release")
            Named(Of ComboBox)(Install, "ComboProVersionChannel").SelectedIndex = 3
            Check(Named(Of TextBlock)(Install, "LabProVersionCount").Text.Contains("1 / 5"), "Ancient-only list failed without a release/snapshot")
            Check(Install.MinecraftVersions.Count = 5, "Filtering discarded original version metadata")
            Named(Of ComboBox)(Install, "ComboProVersionChannel").SelectedIndex = 0
            Dim ComponentOrder = Named(Of StackPanel)(Install, "PanSelect").Children.OfType(Of MyCard)().Select(Function(Item) Item.Name).Where(Function(Name) {"CardFabric", "CardNeoForge", "CardForge", "CardLiteLoader", "CardOptiFine", "CardFabricApi", "CardOptiFabric"}.Contains(Name)).ToArray()
            Check(ComponentOrder.SequenceEqual({"CardFabric", "CardNeoForge", "CardForge", "CardLiteLoader", "CardOptiFine", "CardFabricApi", "CardOptiFabric"}), "Component groups lost expected controls/order")
            For Each Width In {560, 900}
                Layout(Install, Width, 760)
                Dim FilterBox = Named(Of ComboBox)(Install, "ComboProVersionChannel")
                Dim Bounds = FilterBox.TransformToAncestor(Install).TransformBounds(New Rect(0, 0, FilterBox.ActualWidth, FilterBox.ActualHeight))
                Check(Bounds.Left >= 0 AndAlso Bounds.Right <= Width + 1, "Version filters clipped at " & Width)
            Next
            If Args.Length > 0 AndAlso Not String.IsNullOrWhiteSpace(Args(0)) Then
                Directory.CreateDirectory(Args(0))
                Save(TaskPage, Path.Combine(Args(0), "overhaul-tasks-900.png"), 900, 820)
                TaskPage.SetTaskFilter(2)
                Save(TaskPage, Path.Combine(Args(0), "overhaul-tasks-failure-900.png"), 900, 740)
                TaskPage.SetTaskFilter(0)
                Named(Of TextBox)(TaskPage, "TextTaskSearch").Text = "no-such-task"
                Save(TaskPage, Path.Combine(Args(0), "overhaul-tasks-empty-560.png"), 560, 740)
                Save(Install, Path.Combine(Args(0), "overhaul-discovery-install-900.png"), 900, 820)
            End If
            App.Shutdown()
            Console.WriteLine("PASS: " & Count & " isolated task state, filtering, version discovery, grouping and layout checks; no download/install/startup executed.")
        Catch ex As Exception
            Console.Error.WriteLine(ex.ToString()) : Environment.ExitCode = 1
        End Try
    End Sub
End Module
