Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.IO
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Controls.Primitives
Imports System.Windows.Media
Imports System.Windows.Media.Animation
Imports System.Windows.Media.Imaging
Imports MeloongCore
Imports Newtonsoft.Json
Imports PCL

Module ResourceControlsHeadless
    Private ReadOnly Checks As New List(Of String)
    Private ReadOnly Failures As New List(Of String)
    Private ReadOnly Flags As BindingFlags = BindingFlags.Instance Or BindingFlags.NonPublic
    Private App As PCL.Application
    Private Output As String
    Private Sub Check(Value As Boolean, Message As String)
        If Value Then Checks.Add(Message) Else Failures.Add(Message)
    End Sub
    Private Function Field(Of T)(Target As Object, Name As String) As T
        Return DirectCast(Target.GetType().GetField(Name, Flags).GetValue(Target), T)
    End Function
    Private Sub SetField(Target As Object, Name As String, Value As Object)
        Target.GetType().GetField(Name, Flags).SetValue(Target, Value)
    End Sub
    Private Sub Invoke(Target As Object, Name As String, ParamArray Args As Object())
        Target.GetType().GetMethod(Name, Flags).Invoke(Target, Args)
    End Sub
    Private Sub Layout(Control As FrameworkElement, Width As Double, Height As Double)
        Dim Styled = TryCast(Control, Control)
        If Styled IsNot Nothing AndAlso Styled.Style Is Nothing AndAlso App.Resources.Contains(Styled.GetType()) Then Styled.Style = DirectCast(App.Resources(Styled.GetType()), Style)
        Control.Measure(New Size(Width, Height)) : Control.Arrange(New Rect(0, 0, Width, Height)) : Control.UpdateLayout()
    End Sub
    Private Sub SaveResult(Optional Failure As Exception = Nothing)
        Dim Hash As String
        Using Sha = Security.Cryptography.SHA256.Create()
            Hash = BitConverter.ToString(Sha.ComputeHash(File.ReadAllBytes(GetType(MyListItem).Assembly.Location))).Replace("-", "")
        End Using
        File.WriteAllText(Path.Combine(Output, "resource-controls.json"), JsonConvert.SerializeObject(New With {.status = If(Failure Is Nothing AndAlso Failures.Count = 0, "passed", "failed"), .headless = True, .count = Checks.Count, .checks = Checks, .failures = Failures, .launcherVersion = GetType(MyListItem).Assembly.GetName().Version.ToString(), .launcherSha256 = Hash, .failure = If(Failure Is Nothing, Nothing, Failure.ToString())}, Formatting.Indented))
    End Sub
    <STAThread>
    Sub Main(Args As String())
        Try
            Output = Args(0) : Directory.CreateDirectory(Output)
            MeloongCore.Main.Init("PCL-Resource-Headless-Fixture")
            Check(Path.GetFullPath(Paths.BaseThenName).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), StringComparison.OrdinalIgnoreCase), "configuration remains inside isolated fixture")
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
            For Each Theme In New String() {"frost", "graphite", "porcelain"}
                For Each Opacity In New Double() {0, 1}
                    Dim Options As New UltraAppearanceOptions With {.MaterialPreset = Theme, .CardOpacity = Opacity}
                    UltraProDesign.Apply(App, Options) : UltraProLegacyTheme.Apply(App, Options)
                    CheckCombos(Theme & "/opacity=" & Opacity)
                Next
                For Each Width In New Double() {420, 680} : CheckResources(Theme, Width) : Next
            Next
            CheckListTransforms()
            CheckResourceLifecycle()
            Check(App.Windows.Count = 0 AndAlso ModMain.FrmMain Is Nothing AndAlso Process.GetCurrentProcess().MainWindowHandle = IntPtr.Zero, "no WPF Window, native main window or FormMain was created")
            Check(Not ModAnimation.AniRunning AndAlso ModAnimation.AniGroups.Count = 0, "fixture leaves no running engine or orphaned animation groups")
            SaveResult()
            Console.WriteLine("Resource controls headless: " & Checks.Count & " passed; " & Failures.Count & " failed")
            For Each Failure In Failures : Console.WriteLine("FAIL " & Failure) : Next
            Environment.ExitCode = If(Failures.Count = 0, 0, 1)
            App.Shutdown()
        Catch ex As Exception
            If Output IsNot Nothing Then SaveResult(ex)
            Console.Error.WriteLine(ex.ToString()) : Environment.ExitCode = 2
        End Try
    End Sub
    Private Sub CheckCombos(Label As String)
        For Each Custom In New Boolean() {False, True}
            For Each Editable In New Boolean() {False, True}
                Dim Combo As ComboBox = If(Custom, DirectCast(New MyComboBox(), ComboBox), New ComboBox())
                Combo.IsEditable = Editable : Combo.Items.Add("First") : Combo.Items.Add("Selected 中文") : Combo.SelectedIndex = 1
                Layout(Combo, 280, 36)
                Dim Drop = DirectCast(Combo.Template.FindName("dropDownBorder", Combo), Border)
                Dim Brush = DirectCast(Drop.Background, SolidColorBrush)
                Dim Context = Label & "/custom=" & Custom & "/editable=" & Editable
                Check(Brush.Color.A = 255 AndAlso Brush.Opacity = 1 AndAlso Drop.Opacity = 1, Context & ": popup background stays opaque")
                Check(Drop.CornerRadius.TopLeft >= 8 AndAlso Drop.MinWidth >= 279, Context & ": popup preserves rounded chrome and control width")
                Dim Popup = DirectCast(Combo.Template.FindName("PART_Popup", Combo), Popup)
                Check(Not Popup.IsOpen, Context & ": popup remains unopened")
                If Custom Then
                    Dim C = DirectCast(Combo, MyComboBox)
                    SetField(C, "IsMouseDown", True) : C.IsEnabled = False
                    Check(Not Field(Of Boolean)(C, "IsMouseDown"), Context & ": disabling cancels a pending press")
                    C.IsEnabled = True
                    Invoke(C, "AttachMotion", C, New RoutedEventArgs(FrameworkElement.LoadedEvent, C))
                    Check(Popup.PopupAnimation = PopupAnimation.None, Context & ": reduced motion disables popup animation")
                    SetField(C, "IsMouseDown", True)
                    Invoke(C, "DetachMotion", C, New RoutedEventArgs(FrameworkElement.UnloadedEvent, C))
                    Check(Not Field(Of Boolean)(C, "MotionSubscribed") AndAlso Not Field(Of Boolean)(C, "IsMouseDown"), Context & ": unmount releases motion preference subscription and pending press")
                End If
            Next
        Next
    End Sub
    Private Sub CheckResources(Theme As String, Width As Double)
        Dim Stack As New StackPanel
        For Index = 0 To 2
            Dim Item As New MyResourceItem With {.Title = If(Index = 0, "极长的中文资源标题用于验证省略号与副标题仍能保持可读 · 光影与生存增强整合包", "Long English Resource Title With Many Words For Adventure Performance And Rendering Improvements"), .SubTitle = If(Index = 2, "VeryLongOriginalProjectTitleThatShouldBeTrimmed", "Original English Name 原项目名"), .Description = "跨版本性能与视觉增强。A detailed description that should ellipsize inside the available row."}
            Item.Tags = New List(Of String) From {"优化", "科技", "客户端"}
            DirectCast(Item.FindName("LabVersion"), TextBlock).Text = "1.21.4"
            DirectCast(Item.FindName("LabDownload"), TextBlock).Text = "128 万"
            DirectCast(Item.FindName("LabTime"), TextBlock).Text = "3 天前"
            DirectCast(Item.FindName("LabSource"), TextBlock).Text = "Modrinth"
            Stack.Children.Add(Item)
        Next
        Dim Surface As New Border With {.Background = DirectCast(App.Resources("UltraProBrushCanvas"), Brush), .Child = Stack}
        Layout(Surface, Width, 216)
        For Each Item As MyResourceItem In Stack.Children
            Dim Main = DirectCast(Item.FindName("LabTitle"), TextBlock)
            Dim SubTitle = DirectCast(Item.FindName("LabTitleRaw"), TextBlock)
            Dim Info = DirectCast(Item.FindName("LabInfo"), TextBlock)
            Dim MainOrigin = Main.TransformToAncestor(Item).Transform(New Point())
            Dim SubOrigin = SubTitle.TransformToAncestor(Item).Transform(New Point())
            Dim InfoOrigin = Info.TransformToAncestor(Item).Transform(New Point())
            Dim Label = Theme & "/width=" & Width & "/row=" & Stack.Children.IndexOf(Item)
            Check(Main.ActualWidth > 120 AndAlso MainOrigin.X + Main.ActualWidth <= SubOrigin.X + 0.1, Label & ": long title keeps usable space without overlapping subtitle")
            Check(SubTitle.ActualWidth <= 136 AndAlso SubOrigin.X + SubTitle.ActualWidth <= Width - 7, Label & ": original title is constrained within row")
            Check(Info.ActualWidth > 100 AndAlso InfoOrigin.X + Info.ActualWidth <= Width - 7, Label & ": description fits beside tags")
            Check(Main.TextTrimming = TextTrimming.CharacterEllipsis AndAlso SubTitle.TextTrimming = TextTrimming.CharacterEllipsis, Label & ": both titles retain character ellipsis")
        Next
        Dim Bitmap As New RenderTargetBitmap(CInt(Width), 216, 96, 96, PixelFormats.Pbgra32)
        Bitmap.Render(Surface)
        Dim Encoder As New PngBitmapEncoder : Encoder.Frames.Add(BitmapFrame.Create(Bitmap))
        Using Stream = File.Create(Path.Combine(Output, "resources-" & Theme & "-" & Width & ".png")) : Encoder.Save(Stream) : End Using
    End Sub
    Private Sub CheckListTransforms()
        For Each ScaleEnabled In New Boolean() {False, True}
            For Index = 0 To 5
                Dim Item As New MyListItem With {.Title = "External transform fixture", .IsScaleAnimationEnabled = ScaleEnabled}
                Dim Transform As Transform
                Select Case Index
                    Case 0 : Transform = New TranslateTransform(12, 6)
                    Case 1 : Transform = New ScaleTransform(0.8, 1.2, 10, 5)
                    Case 2 : Transform = New TransformGroup With {.Children = New TransformCollection From {New ScaleTransform(0.9, 0.9), New TranslateTransform(8, 2)}}
                    Case 3 : Transform = New TranslateTransform(0, 0)
                    Case 4
                        Transform = New ScaleTransform(0.85, 1.1)
                        Transform.Freeze()
                    Case Else
                        Dim Animated = New ScaleTransform(0.85, 1.1)
                        Animated.BeginAnimation(ScaleTransform.ScaleXProperty, New DoubleAnimation(0.85, 0.85, TimeSpan.FromSeconds(20)))
                        Transform = Animated
                End Select
                Item.RenderTransform = Transform
                Dim Matrix = Transform.Value
                Item.RefreshColor(Item, EventArgs.Empty)
                Check(Object.ReferenceEquals(Transform, Item.RenderTransform) AndAlso Item.RenderTransform.Value = Matrix, "list preserves external transform " & Index & "/scale-enabled=" & ScaleEnabled)
                Item.IsEnabled = False : Item.IsEnabled = True
                Check(Object.ReferenceEquals(Transform, Item.RenderTransform) AndAlso Item.RenderTransform.Value = Matrix, "enabled changes preserve external transform " & Index & "/scale-enabled=" & ScaleEnabled)
                Invoke(Item, "MotionChanged", Item, EventArgs.Empty)
                Check(Object.ReferenceEquals(Transform, Item.RenderTransform) AndAlso Item.RenderTransform.Value = Matrix, "motion changes preserve external transform " & Index & "/scale-enabled=" & ScaleEnabled)
            Next
        Next
        Dim Owned As New MyListItem With {.Title = "Owned transform fixture"}
        Dim OwnedScale = DirectCast(Owned.RenderTransform, ScaleTransform)
        Owned.RefreshColor(Owned, EventArgs.Empty)
        Check(Object.ReferenceEquals(OwnedScale, Owned.RenderTransform), "list retains its original XAML scale for its own interactions")
        OwnedScale.Freeze()
        Invoke(Owned, "MotionChanged", Owned, EventArgs.Empty)
        Dim ThawedScale = DirectCast(Owned.RenderTransform, ScaleTransform)
        Check(Not ThawedScale.IsFrozen AndAlso Not Object.ReferenceEquals(OwnedScale, ThawedScale) AndAlso ThawedScale.Value.IsIdentity, "frozen owned scale is cloned into an editable identity transform")
        Invoke(Owned, "MotionChanged", Owned, EventArgs.Empty)
        Check(Object.ReferenceEquals(ThawedScale, Owned.RenderTransform), "owned scale clone is reused across motion changes")
        Dim List As New MyListItem With {.Title = "Cancel press"}
        List.ButtonStack = New Border With {.IsHitTestVisible = False}
        SetField(List, "IsMouseDown", True)
        List.IsEnabled = False
        Check(Not Field(Of Boolean)(List, "IsMouseDown"), "disabling a list item cancels its pending press")
        Check(List.ButtonStack.IsHitTestVisible, "disabling a list item restores child button hit testing")
    End Sub
    Private Sub CheckResourceLifecycle()
        Dim Item As New MyResourceItem With {.Title = "Lifecycle fixture"}
        Invoke(Item, "AttachHover", Item, New RoutedEventArgs(FrameworkElement.LoadedEvent, Item))
        Check(Field(Of Boolean)(Item, "MotionSubscribed"), "resource mount subscribes to motion preferences")
        SetField(Item, "HoverOpacity", 0.75) : SetField(Item, "IsMouseDown", True) : Item.RectBack.Opacity = 0.75
        Item.CanInteraction = False
        Check(Not Field(Of Boolean)(Item, "IsMouseDown") AndAlso Item.RectBack.Opacity = 0, "disabling resource interaction clears press and hover")
        Item.CanInteraction = True
        SetField(Item, "HoverOpacity", 0.75) : SetField(Item, "IsMouseDown", True) : Item.RectBack.Opacity = 0.75
        Item.IsEnabled = False
        Check(Not Field(Of Boolean)(Item, "IsMouseDown") AndAlso Item.RectBack.Opacity = 0, "disabling resource clears press and hover")
        Item.IsEnabled = True
        Item.RectBack.BeginAnimation(UIElement.OpacityProperty, New DoubleAnimation(0.5, TimeSpan.FromSeconds(20)))
        Invoke(Item, "MotionChanged", Item, EventArgs.Empty)
        Check(Not Item.RectBack.HasAnimatedProperties AndAlso Item.RectBack.Opacity = 0, "reduced motion cancels a resource hover animation at its final state")
        Item.RectBack.BeginAnimation(UIElement.OpacityProperty, New DoubleAnimation(0.5, TimeSpan.FromSeconds(20)))
        SetField(Item, "IsMouseDown", True)
        Invoke(Item, "ResetHover", Item, New RoutedEventArgs(FrameworkElement.UnloadedEvent, Item))
        Check(Not Field(Of Boolean)(Item, "MotionSubscribed") AndAlso Not Field(Of Boolean)(Item, "IsMouseDown") AndAlso Not Item.RectBack.HasAnimatedProperties AndAlso Item.RectBack.Opacity = 0, "resource unmount releases subscription, press and animated hover")
        Check(Item.RenderTransform.Value.IsIdentity, "resource hover never scales the text or layout")
    End Sub
End Module
