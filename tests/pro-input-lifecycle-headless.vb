Imports System
Imports System.Collections.Generic
Imports System.Collections.ObjectModel
Imports System.Diagnostics
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Data
Imports System.Windows.Markup
Imports MeloongCore
Imports Newtonsoft.Json
Imports PCL

'Detached WPF controls only. Loaded/Unloaded handlers are exercised explicitly;
'the fixture does not claim keyboard focus or visible rendering coverage.
Module InputLifecycleHeadless
    Private ReadOnly Checks As New List(Of String)
    Private ReadOnly Flags As BindingFlags = BindingFlags.Instance Or BindingFlags.NonPublic
    Private App As PCL.Application
    Private Output As String

    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New InvalidOperationException(Message)
        Checks.Add(Message)
    End Sub
    Private Function ReadField(Of T)(Target As Object, Name As String) As T
        Return DirectCast(Target.GetType().GetField(Name, Flags).GetValue(Target), T)
    End Function
    Private Sub Invoke(Target As Object, Name As String, ParamArray Args As Object())
        Target.GetType().GetMethod(Name, Flags).Invoke(Target, Args)
    End Sub
    Private Sub WriteResult(Optional Failure As Exception = Nothing)
        Dim Binary = GetType(MyTextBox).Assembly.Location
        Dim Hash As String
        Using Sha = Security.Cryptography.SHA256.Create()
            Hash = BitConverter.ToString(Sha.ComputeHash(File.ReadAllBytes(Binary))).Replace("-", "")
        End Using
        File.WriteAllText(Output, JsonConvert.SerializeObject(New With {.status = If(Failure Is Nothing, "passed", "failed"), .headless = True, .count = Checks.Count, .checks = Checks, .launcherSha256 = Hash, .launcherVersion = GetType(MyTextBox).Assembly.GetName().Version.ToString(), .failure = If(Failure Is Nothing, Nothing, Failure.ToString())}, Formatting.Indented))
    End Sub
    <STAThread>
    Sub Main(Args As String())
        Try
            Output = Args(0)
            MeloongCore.Main.Init("PCL-Input-Lifecycle-Headless")
            Dim Base = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
            Check(Path.GetFullPath(Paths.BaseThenName).StartsWith(Base, StringComparison.OrdinalIgnoreCase), "configuration stays inside the isolated D-drive fixture")
            ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "fixture-settings.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            GetType(System.Windows.Application).GetField("_startupUri", Flags).SetValue(App, Nothing)
            RemoveHandler App.Startup, DirectCast([Delegate].CreateDelegate(GetType(StartupEventHandler), App, App.GetType().GetMethod("Application_Startup", Flags)), StartupEventHandler)
            RemoveHandler App.DispatcherUnhandledException, DirectCast([Delegate].CreateDelegate(GetType(System.Windows.Threading.DispatcherUnhandledExceptionEventHandler), App, App.GetType().GetMethod("Application_DispatcherUnhandledException", Flags)), System.Windows.Threading.DispatcherUnhandledExceptionEventHandler)
            UltraMotion.ReducedMotion = True
            CheckValidation()
            CheckScrolling()
            Check(App.Windows.Count = 0 AndAlso ModMain.FrmMain Is Nothing, "no WPF window or FormMain was created")
            Check(Process.GetCurrentProcess().MainWindowHandle = IntPtr.Zero, "fixture has no native main window")
            Check(Not ModAnimation.AniRunning, "automatic animation clock was never started")
            WriteResult()
            Console.WriteLine("PASS input lifecycle headless: " & Checks.Count & " checks")
            App.Shutdown()
        Catch ex As Exception
            If Output IsNot Nothing Then WriteResult(ex)
            Console.Error.WriteLine(ex.ToString()) : Environment.ExitCode = 1
        End Try
    End Sub

    Private Sub CheckValidation()
        Dim Box As New MyTextBox With {.HintText = "Search fixture"}
        Box.Style = DirectCast(App.Resources(GetType(MyTextBox)), Style)
        Dim Calls = 0
        AddHandler Box.ValidateChanged, Sub(sender, e) Calls += 1
        Box.ValidateRules = New Collection(Of Validate) From {New ValidateNullOrWhiteSpace()}
        Check(Not Box.IsValidated AndAlso Calls = 0, "pre-template invalid rules update state without firing mounted validation events")
        Check(Box.ApplyTemplate(), "detached input applies the compiled production template")
        Dim ErrorLabel = DirectCast(Box.Template.FindName("labWrong", Box), TextBlock)
        Dim Hint = DirectCast(Box.Template.FindName("labHint", Box), TextBlock)
        Check(Hint.Text = "Search fixture", "hint set before template appears immediately when the template is applied")
        Check(ErrorLabel.Visibility = Visibility.Collapsed AndAlso ErrorLabel.Height = 0, "untouched invalid input keeps the error detail collapsed")
        Box.GetType().GetField("IsTextChanged", Flags).SetValue(Box, True)
        Box.Validate()
        Check(ErrorLabel.Visibility = Visibility.Visible AndAlso ErrorLabel.Height = 21 AndAlso ErrorLabel.Text = Box.ValidateResult, "unchanged invalid result still reveals detail after input")
        Box.ShowValidateResult = False
        Check(ErrorLabel.Visibility = Visibility.Collapsed AndAlso Not Box.IsValidated, "hiding detail preserves the invalid result")
        Box.ShowValidateResult = True
        Check(ErrorLabel.Visibility = Visibility.Visible, "restoring detail immediately reveals the current result")
        Box.ForceShowAsSuccess()
        Check(ErrorLabel.Visibility = Visibility.Collapsed AndAlso Not Box.IsValidated, "force-success presentation never changes validation semantics")
        Box.Text = "valid fixture"
        Check(Box.IsValidated AndAlso Hint.Text = "", "valid text updates validation and clears the placeholder")
        Box.Text = ""
        Box.HintText = "Updated hint"
        Check(Hint.Text = "Updated hint", "changing the hint after template application updates the current label")
        Invoke(Box, "AttachMotion", Box, New RoutedEventArgs(FrameworkElement.LoadedEvent, Box))
        Check(Calls = 1 AndAlso ReadField(Of Boolean)(Box, "MotionSubscribed"), "mount lifecycle publishes the existing result once and subscribes to motion")
        Dim Other As New MyTextBox
        Dim OtherCalls = 0
        AddHandler Other.ValidateChanged, Sub(sender, e) OtherCalls += 1
        Box.ValidateResult = "external error"
        Check(Calls = 2 AndAlso OtherCalls = 0, "validation result events stay scoped to the originating input")
        Dim ValidationAnimation = ReadField(Of String)(Box, "ValidationAnimationName")
        ModAnimation.AniStart(ModAnimation.AaCode(Sub() Throw New InvalidOperationException("unloaded stale validation callback"), 1), ValidationAnimation)
        ModAnimation.AniStart(ModAnimation.AaCode(Sub() Throw New InvalidOperationException("unloaded stale color callback"), 1), "MyTextBox Color " & Box.Uuid)
        Invoke(Box, "DetachMotion", Box, New RoutedEventArgs(FrameworkElement.UnloadedEvent, Box))
        Check(Not ModAnimation.AniIsRun(ValidationAnimation) AndAlso Not ModAnimation.AniIsRun("MyTextBox Color " & Box.Uuid), "unmount cancels validation and color animation groups")
        Check(Not ReadField(Of Boolean)(Box, "MotionSubscribed"), "unmount releases the motion preference subscription")
        Box.ValidateResult = "detached error"
        Check(Calls = 2, "detached inputs do not notify former mounted validation consumers")
        Invoke(Box, "AttachMotion", Box, New RoutedEventArgs(FrameworkElement.LoadedEvent, Box))
        Check(Calls = 3, "remount revalidates and publishes exactly once")
        Box.ValidateRules = Nothing
        Check(Box.ValidateRules IsNot Nothing AndAlso Box.IsValidated, "null rule collection normalizes to a valid empty rule set")
        Invoke(Box, "DetachMotion", Box, New RoutedEventArgs(FrameworkElement.UnloadedEvent, Box))
        Dim Source As New TextBlock With {.Text = "bound"}
        BindingOperations.SetBinding(Box, MyTextBox.ValidateResultProperty, New Binding("Text") With {.Source = Source})
        Box.Validate()
        Check(BindingOperations.IsDataBound(Box, MyTextBox.ValidateResultProperty), "validation preserves an existing dependency-property binding")
        BindingOperations.ClearBinding(Box, MyTextBox.ValidateResultProperty)
        For Index = 0 To 299
            Box.Text = If(Index Mod 2 = 0, "", "typed " & Index)
            Box.Validate()
        Next
        Check(ModAnimation.AniGroups.Count = 0, "rapid detached input allocates no animation groups")
        Dim OldHint = Hint
        Box.Template = DirectCast(XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type TextBox}'><StackPanel><TextBlock x:Name='labHint'/><TextBlock x:Name='labWrong' Height='0'/></StackPanel></ControlTemplate>"), ControlTemplate)
        Box.ApplyTemplate()
        Box.Text = "" : Box.HintText = "Replacement hint"
        Hint = DirectCast(Box.Template.FindName("labHint", Box), TextBlock)
        Check(Not Object.ReferenceEquals(Hint, OldHint) AndAlso Hint.Text = "Replacement hint", "template replacement targets the new hint label")
        Check(OldHint.Text <> "Replacement hint", "template replacement leaves discarded labels untouched")
    End Sub

    Private Sub Layout(Scroll As MyScrollViewer)
        Scroll.Measure(New Size(320, 180))
        Scroll.Arrange(New Rect(0, 0, 320, 180))
        Scroll.UpdateLayout()
    End Sub
    Private Sub Advance(Scroll As MyScrollViewer, Milliseconds As Double)
        GetType(ModAnimation).GetField("AniLastTick", BindingFlags.NonPublic Or BindingFlags.Static).SetValue(Nothing, Long.MaxValue)
        ModAnimation.AniTimer(Milliseconds)
        Layout(Scroll)
    End Sub
    Private Sub CheckScrolling()
        Dim Rows As New StackPanel
        For Index = 0 To 79 : Rows.Children.Add(New Border With {.Height = 40}) : Next
        Dim Inner As New ScrollViewer With {.Height = 80, .Content = New Border With {.Height = 600}, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto}
        Rows.Children.Add(Inner)
        Dim Scroll As New MyScrollViewer With {.Content = Rows, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled}
        Scroll.Style = DirectCast(App.Resources(GetType(MyScrollViewer)), Style)
        Layout(Scroll)
        Check(Scroll.ScrollableHeight > 2800 AndAlso Scroll.ViewportHeight > 0, "detached scrolling uses real measured production content")
        For Index = 1 To 20 : Scroll.PerformVerticalOffsetDelta(12) : Next
        Layout(Scroll)
        Check(Math.Abs(Scroll.VerticalOffset - 240) < 1, "reduced-motion wheel burst preserves all pending distance")
        Check(ModAnimation.AniGroups.Count = 0, "reduced-motion scroll queues no animation groups")
        Scroll.PerformVerticalOffsetDelta(Double.NaN)
        Scroll.PerformVerticalOffsetDelta(Double.PositiveInfinity)
        Layout(Scroll)
        Check(Math.Abs(Scroll.VerticalOffset - 240) < 1, "nonfinite scroll input cannot corrupt the offset")
        Scroll.PerformVerticalOffsetDelta(-10000) : Layout(Scroll)
        Check(Scroll.VerticalOffset = 0, "scroll target clamps to the top")
        Scroll.PerformVerticalOffsetDelta(10000) : Layout(Scroll)
        Check(Math.Abs(Scroll.VerticalOffset - Scroll.ScrollableHeight) < 1, "scroll target clamps to the measured bottom")
        Scroll.ScrollToVerticalOffset(300) : Layout(Scroll)
        Scroll.PerformVerticalOffsetDelta(30) : Layout(Scroll)
        Check(Math.Abs(Scroll.VerticalOffset - 330) < 1, "external scrollbar position becomes the next wheel baseline")
        Scroll.DeltaMult = 0.5
        Scroll.PerformVerticalOffsetDelta(80) : Layout(Scroll)
        Check(Math.Abs(Scroll.VerticalOffset - 370) < 1, "scroll sensitivity applies once per request")
        Scroll.DeltaMult = 1
        UltraMotion.ReducedMotion = False
        If UltraMotion.Enabled Then
            Dim Name = ReadField(Of String)(Scroll, "ScrollAnimationName")
            Scroll.ScrollToVerticalOffset(500) : Layout(Scroll)
            For Index = 1 To 24 : Scroll.PerformVerticalOffsetDelta(10) : Next
            Check(ModAnimation.AniGroups.Count = 1 AndAlso ModAnimation.AniIsRun(Name), "animated wheel burst owns one replaceable group")
            Advance(Scroll, 1000)
            Check(Math.Abs(Scroll.VerticalOffset - 740) < 1 AndAlso Not ModAnimation.AniIsRun(Name), "animated burst reaches the accumulated target and removes its group")
            Scroll.PerformVerticalOffsetDelta(200)
            Advance(Scroll, 35)
            Check(Scroll.VerticalOffset > 740 AndAlso Scroll.VerticalOffset < 940, "manual frame advancement exercises a real intermediate scroll offset")
            Scroll.PerformVerticalOffsetDelta(-200)
            Advance(Scroll, 1000)
            Check(Math.Abs(Scroll.VerticalOffset - 740) < 1, "opposing input redirects from the current frame and returns to the original target")
            Scroll.PerformVerticalOffsetDelta(100)
            Dim NestedEntry = ModAnimation.AniGroups(Name)
            Inner.ScrollToVerticalOffset(90) : Layout(Scroll)
            Check(Inner.VerticalOffset > 0 AndAlso Object.ReferenceEquals(NestedEntry, ModAnimation.AniGroups(Name)), "nested scroll notifications preserve the outer animation owner")
            Advance(Scroll, 1000)
            Check(Math.Abs(Scroll.VerticalOffset - 840) < 1, "nested scrolling does not replace the outer wheel target")
            Scroll.PerformVerticalOffsetDelta(200)
            Scroll.ScrollToVerticalOffset(1000) : Layout(Scroll)
            Check(Not ModAnimation.AniIsRun(Name), "external scrollbar positioning cancels the old animated target")
            Advance(Scroll, 1000)
            Check(Math.Abs(Scroll.VerticalOffset - 1000) < 1, "cancelled animation cannot pull an external position back")
            Scroll.PerformVerticalOffsetDelta(10000)
            Dim Entry = ModAnimation.AniGroups(Name)
            For Index = 1 To 20 : Scroll.PerformVerticalOffsetDelta(100) : Next
            Check(Object.ReferenceEquals(Entry, ModAnimation.AniGroups(Name)), "same-direction input at a queued boundary never restarts its animation")
            Invoke(Scroll, "MyScrollViewer_Unloaded", Scroll, New RoutedEventArgs(FrameworkElement.UnloadedEvent, Scroll))
            Check(Not ModAnimation.AniIsRun(Name), "unloaded scroll container cancels its owned animation")
            Scroll.PerformVerticalOffsetDelta(-80)
            Rows.Children.RemoveAt(Rows.Children.Count - 1) : Layout(Scroll)
            Check(Not ModAnimation.AniIsRun(Name), "content extent change cancels a stale scroll target")
            Scroll.ScrollToVerticalOffset(900) : Layout(Scroll)
            Scroll.PerformVerticalOffsetDelta(200) : Advance(Scroll, 35)
            UltraMotion.ReducedMotion = True
            Advance(Scroll, 35)
            Check(Math.Abs(Scroll.VerticalOffset - 1100) < 1 AndAlso Not ModAnimation.AniIsRun(Name), "disabling motion during a scroll reaches its final target on the next frame")
        Else
            Checks.Add("animated checks skipped because the system disables client-area animation")
        End If
        UltraMotion.ReducedMotion = True
        Check(ModAnimation.AniGroups.Count = 0, "scroll lifecycle leaves no orphaned animation groups")
    End Sub
End Module
