Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Controls.Primitives
Imports System.Windows.Documents
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports System.Windows.Shapes
Imports System.Windows.Threading
Imports MeloongCore
Imports Newtonsoft.Json
Imports PCL

'Real WPF controls and focus in an isolated process. Never runs PCL startup.
Module ProInputPolish
    Private ReadOnly Checks As New List(Of String)
    Private ReadOnly Failures As New List(Of String)
    Private ReadOnly Observations As New List(Of Object)
    Private ReadOnly Flags As BindingFlags = BindingFlags.Instance Or BindingFlags.NonPublic Or BindingFlags.Public
    Private App As PCL.Application
    Private Host As Window
    Private Panel As StackPanel
    Private CheckBox As MyCheckBox
    Private RadioA As MyRadioBox
    Private RadioB As MyRadioBox
    Private Combo As MyComboBox
    Private TextInput As MyTextBox
    Private Anchor As MyButton
    Private OutputPath As String
    Private Baseline As Boolean
    Private ScreenshotsOnly As Boolean

    Private Sub Check(Value As Boolean, Message As String)
        Observations.Add(New With {.passed = Value, .message = Message})
        If Value Then Checks.Add(Message) Else Failures.Add(Message)
    End Sub
    Private Sub Require(Value As Boolean, Message As String)
        If Not Value Then Throw New InvalidOperationException(Message)
        Checks.Add(Message)
    End Sub
    Private Function Field(Of T)(Target As Object, Name As String) As T
        Return DirectCast(Target.GetType().GetField(Name, Flags).GetValue(Target), T)
    End Function
    Private Sub SetField(Target As Object, Name As String, Value As Object)
        Target.GetType().GetField(Name, Flags).SetValue(Target, Value)
    End Sub
    Private Sub Pump(Optional Milliseconds As Integer = 45)
        Dim Frame As New DispatcherFrame
        Dim Timer As New DispatcherTimer(DispatcherPriority.Background) With {.Interval = TimeSpan.FromMilliseconds(Milliseconds)}
        AddHandler Timer.Tick, Sub()
                                   Timer.Stop() : Frame.Continue = False
                               End Sub
        Timer.Start() : Dispatcher.PushFrame(Frame)
    End Sub
    Private Sub Focus(Target As UIElement)
        Host.Activate() : Target.Focus() : Keyboard.Focus(Target) : Pump()
        Require(Target.IsKeyboardFocusWithin, "real keyboard focus: " & Target.GetType().Name)
    End Sub
    Private Sub KeyEvent(Target As UIElement, Key As Key, Optional Up As Boolean = False)
        Dim Args As New KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(Target), Environment.TickCount, Key)
        Args.RoutedEvent = If(Up, Keyboard.KeyUpEvent, Keyboard.KeyDownEvent)
        Target.RaiseEvent(Args) : Pump()
    End Sub
    Private Sub MouseEvent(Target As UIElement, Optional Up As Boolean = False)
        Dim Args As New MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        Args.RoutedEvent = If(Up, UIElement.MouseLeftButtonUpEvent, UIElement.MouseLeftButtonDownEvent)
        Target.RaiseEvent(Args)
        If Up Then Pump()
    End Sub
    Private Sub SaveResult(Optional [Error] As Exception = Nothing)
        Dim Status = If([Error] IsNot Nothing, "error", If(Baseline, "baseline", If(Failures.Count = 0, "passed", "failed")))
        Dim BinaryPath = GetType(MyCheckBox).Assembly.Location
        Dim BinaryHash As String
        Using Hash = Security.Cryptography.SHA256.Create()
            BinaryHash = BitConverter.ToString(Hash.ComputeHash(File.ReadAllBytes(BinaryPath))).Replace("-", "")
        End Using
        File.WriteAllText(OutputPath, JsonConvert.SerializeObject(New With {.status = Status, .count = Checks.Count, .checks = Checks, .failures = Failures, .observations = Observations, .launcher = New With {.path = BinaryPath, .modifiedUtc = File.GetLastWriteTimeUtc(BinaryPath), .sha256 = BinaryHash}, .failure = If([Error] Is Nothing, Nothing, [Error].ToString())}, Formatting.Indented))
        Console.WriteLine(Status & ": " & Checks.Count & " checks; " & Failures.Count & " failed observations")
    End Sub
    <STAThread>
    Sub Main(Args As String())
        Try
            OutputPath = Args(0) : Baseline = Args.Length > 1 AndAlso Args(1) = "baseline"
            ScreenshotsOnly = Args.Length > 1 AndAlso Args(1) = "screenshots"
            MeloongCore.Main.Init("PCL-Isolated-Input-Polish-Fixture")
            Dim LocalBase = IO.Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
            Require(IO.Path.GetFullPath(Paths.BaseThenName).StartsWith(LocalBase, StringComparison.OrdinalIgnoreCase), "configuration remains inside unique TEMP executable directory")
            ConfigProviders.Default = New JsonConfigProvider(IO.Path.Combine(Paths.BaseThenName, "fixture-settings.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            GetType(System.Windows.Application).GetField("_startupUri", Flags).SetValue(App, Nothing)
            RemoveHandler App.Startup, DirectCast([Delegate].CreateDelegate(GetType(StartupEventHandler), App, App.GetType().GetMethod("Application_Startup", Flags)), StartupEventHandler)
            RemoveHandler App.DispatcherUnhandledException, DirectCast([Delegate].CreateDelegate(GetType(DispatcherUnhandledExceptionEventHandler), App, App.GetType().GetMethod("Application_DispatcherUnhandledException", Flags)), DispatcherUnhandledExceptionEventHandler)
            App.ShutdownMode = ShutdownMode.OnExplicitShutdown
            AddHandler App.DispatcherUnhandledException, Sub(sender, e) Throw New InvalidOperationException("Fixture dispatcher failure", e.Exception)
            UltraMotion.ReducedMotion = True
            BuildWindow()
            Host.Show() : Host.UpdateLayout() : Pump(90)
            ModAnimation.AniStart()
            Require(CheckBox.IsLoaded AndAlso RadioA.IsLoaded AndAlso Combo.IsLoaded, "real WPF window loaded input controls")
            Require(ModMain.FrmMain Is Nothing AndAlso App.Windows.Count = 1, "launcher startup never created FormMain or another window")
            If ScreenshotsOnly Then
                CaptureThemeScreenshots()
            Else
                RunChecks()
                If Not Baseline Then
                    CheckCancellation()
                    CheckRadioGroups()
                    CheckEventContracts()
                    CheckMotionCancellation()
                    CheckThemesAndMotion()
                End If
            End If
            Require(ModMain.FrmMain Is Nothing AndAlso App.Windows.Count = 1, "launcher stayed inactive throughout all pumped fixture checks")
            SaveResult()
            Host.Close() : App.Shutdown()
            Environment.ExitCode = If(Baseline OrElse Failures.Count = 0, 0, 1)
        Catch ex As Exception
            If OutputPath IsNot Nothing Then SaveResult(ex)
            Console.Error.WriteLine(ex.ToString()) : Environment.Exit(2)
        End Try
    End Sub
    Private Sub BuildWindow()
        Panel = New StackPanel With {.Margin = New Thickness(24)}
        Anchor = New MyButton With {.Text = "Focus anchor", .Height = 30, .Margin = New Thickness(0, 0, 0, 12)}
        CheckBox = New MyCheckBox With {.Text = "Keyboard checkbox", .Height = 30, .Margin = New Thickness(0, 0, 0, 12)}
        RadioA = New MyRadioBox With {.Text = "Keyboard radio A", .Height = 30}
        RadioB = New MyRadioBox With {.Text = "Keyboard radio B", .Height = 30, .Margin = New Thickness(0, 0, 0, 12)}
        Combo = New MyComboBox With {.IsEditable = True, .Width = 300, .Height = 34, .HorizontalAlignment = HorizontalAlignment.Left}
        Combo.Items.Add("First") : Combo.Items.Add("Second")
        TextInput = New MyTextBox With {.Width = 300, .Margin = New Thickness(0, 12, 0, 0), .HorizontalAlignment = HorizontalAlignment.Left, .HintText = "Validation input"}
        For Each Item As UIElement In New UIElement() {Anchor, CheckBox, RadioA, RadioB, Combo, TextInput} : Panel.Children.Add(Item) : Next
        Host = New Window With {.Title = "PCL isolated input polish", .Content = Panel, .Width = 480, .Height = 420, .Left = -10000, .Top = -10000, .ShowInTaskbar = False, .UseLayoutRounding = True}
        Host.SetResourceReference(Window.BackgroundProperty, "UltraProBrushCanvas")
    End Sub
    Private Sub RunChecks()
        Focus(Anchor)
        Dim CheckBorder = DirectCast(CheckBox.FindName("ShapeBorder"), Border)
        Dim RadioBorder = DirectCast(RadioA.FindName("ShapeBorder"), Ellipse)
        Dim IdleCheck = CheckBorder.BorderBrush.ToString() & "/" & CheckBorder.BorderThickness.ToString()
        Dim IdleRadio = RadioBorder.Stroke.ToString() & "/" & RadioBorder.StrokeThickness.ToString()
        Focus(CheckBox)
        Check(CheckBorder.BorderBrush.ToString() & "/" & CheckBorder.BorderThickness.ToString() <> IdleCheck, "checkbox keyboard focus is visibly distinct from idle")
        Dim Changes As Integer
        AddHandler CheckBox.Change, Sub(sender, user) If user Then Changes += 1
        KeyEvent(CheckBox, Key.Space)
        Check(Not CheckBox.Checked, "checkbox Space keydown does not commit early")
        KeyEvent(CheckBox, Key.Space, True)
        Check(CheckBox.Checked AndAlso Changes = 1, "checkbox Space keyup toggles once as user input")
        CheckBox.Checked = False
        Focus(RadioA)
        Check(RadioBorder.Stroke.ToString() & "/" & RadioBorder.StrokeThickness.ToString() <> IdleRadio, "radio keyboard focus is visibly distinct from idle")
        KeyEvent(RadioA, Key.Space) : KeyEvent(RadioA, Key.Space, True)
        Check(RadioA.Checked, "radio Space selects focused option")
        KeyEvent(RadioA, Key.Down)
        Check(RadioB.Checked AndAlso Not RadioA.Checked AndAlso RadioB.IsKeyboardFocusWithin, "radio Down selects and focuses next sibling exclusively")
        CheckBox.Checked = False : MouseEvent(CheckBox)
        Require(Field(Of Boolean)(CheckBox, "MouseDowned"), "checkbox real mouse-down handler entered pressed state")
        CheckBox.IsEnabled = False : Pump()
        Check(Not Field(Of Boolean)(CheckBox, "MouseDowned"), "disabling checkbox cancels a pending mouse press")
        CheckBox.IsEnabled = True : MouseEvent(CheckBox, True)
        Check(Not CheckBox.Checked, "re-enabled checkbox ignores release from a cancelled mouse press")
        RadioA.Checked = False : RadioB.Checked = False : MouseEvent(RadioA)
        Require(Field(Of Boolean)(RadioA, "MouseDowned"), "radio real mouse-down handler entered pressed state")
        RadioA.IsEnabled = False : Pump()
        Check(Not Field(Of Boolean)(RadioA, "MouseDowned"), "disabling radio cancels a pending mouse press")
        RadioA.IsEnabled = True : MouseEvent(RadioA, True)
        Check(Not RadioA.Checked, "re-enabled radio ignores release from a cancelled mouse press")
        Check(Not ModAnimation.AniIsRun("MyCheckBox Scale " & CheckBox.Uuid) AndAlso Not ModAnimation.AniIsRun("MyRadioBox Border " & RadioA.Uuid), "reduced-motion checkbox and radio interactions allocate no scale animation")
        Dim Editor = DirectCast(Combo.Template.FindName("PART_EditableTextBox", Combo), MyTextBox)
        Focus(Editor)
        Combo.Text = "read-only fixture" : Combo.IsReadOnly = True : Pump()
        Check(Editor.IsReadOnly, "editable ComboBox forwards IsReadOnly to its editor")
        Editor.CaretIndex = Editor.Text.Length
        EditingCommands.Backspace.Execute(Nothing, Editor) : Pump()
        Check(Combo.Text = "read-only fixture", "read-only ComboBox rejects actual Backspace edit command")
        Combo.IsReadOnly = False : Pump()
        Editor.CaretIndex = Editor.Text.Length
        EditingCommands.Backspace.Execute(Nothing, Editor) : Pump()
        Check(Combo.Text = "read-only fixtur", "editable ComboBox still accepts Backspace after leaving read-only")
    End Sub

    Private Function Checked(Target As FrameworkElement) As Boolean
        Return If(TypeOf Target Is MyCheckBox, DirectCast(Target, MyCheckBox).Checked, DirectCast(Target, MyRadioBox).Checked)
    End Function
    Private Sub SetChecked(Target As FrameworkElement, Value As Boolean)
        If TypeOf Target Is MyCheckBox Then
            DirectCast(Target, MyCheckBox).Checked = Value
        Else
            DirectCast(Target, MyRadioBox).Checked = Value
        End If
    End Sub
    Private Function SubscriptionCount(Target As Object) As Integer
        Dim Backing = GetType(UltraMotion).GetField("MotionPreferenceChangedEvent", BindingFlags.Static Or BindingFlags.NonPublic)
        Require(Backing IsNot Nothing, "motion event backing is available for subscription audit")
        Dim Handlers = TryCast(Backing.GetValue(Nothing), MulticastDelegate)
        Dim Count As Integer
        If Handlers IsNot Nothing Then
            For Each Handler In Handlers.GetInvocationList()
                If Handler.Target Is Target Then Count += 1
            Next
        End If
        Return Count
    End Function
    Private Sub CheckCancellation()
        Focus(Anchor)
        Anchor.MoveFocus(New TraversalRequest(FocusNavigationDirection.Next)) : Pump()
        Check(CheckBox.IsKeyboardFocusWithin, "native forward focus traversal reaches checkbox")
        CheckBox.MoveFocus(New TraversalRequest(FocusNavigationDirection.Next)) : Pump()
        Check(RadioA.IsKeyboardFocusWithin, "native forward focus traversal reaches first radio")
        RadioA.MoveFocus(New TraversalRequest(FocusNavigationDirection.Previous)) : Pump()
        Check(CheckBox.IsKeyboardFocusWithin, "native backward focus traversal returns to checkbox")
        For Each Target As FrameworkElement In New FrameworkElement() {CheckBox, RadioA}
            Dim Name = Target.GetType().Name
            SetChecked(Target, False) : Focus(Target)
            KeyEvent(Target, Key.Space) : KeyEvent(Target, Key.Space)
            Check(Field(Of Boolean)(Target, "IsKeyboardDown") AndAlso Not Checked(Target), Name & " repeated Space-down stays pending")
            KeyEvent(Target, Key.Space, True) : KeyEvent(Target, Key.Space, True)
            Check(Checked(Target), Name & " duplicate Space-up does not toggle again")
            SetChecked(Target, False)
            KeyEvent(Target, Key.Space) : Focus(Anchor) : KeyEvent(Target, Key.Space, True)
            Check(Not Checked(Target) AndAlso Not Field(Of Boolean)(Target, "IsKeyboardDown"), Name & " focus loss cancels pending Space")
            Focus(Target) : KeyEvent(Target, Key.Space) : KeyEvent(Target, Key.Escape) : KeyEvent(Target, Key.Space, True)
            Check(Not Checked(Target) AndAlso Not Field(Of Boolean)(Target, "IsKeyboardDown"), Name & " Escape cancels pending Space")
            KeyEvent(Target, Key.Space) : Target.IsEnabled = False : Pump()
            Check(Not Field(Of Boolean)(Target, "IsKeyboardDown"), Name & " disabling clears keyboard pressed state")
            KeyEvent(Target, Key.Enter) : KeyEvent(Target, Key.Space, True)
            Check(Not Checked(Target), Name & " disabled key events never commit")
            Target.IsEnabled = True : Focus(Target)
            KeyEvent(Target, Key.Space)
            Dim Index = Panel.Children.IndexOf(Target)
            Panel.Children.Remove(Target) : Pump()
            Check(Not Target.IsLoaded AndAlso Not Field(Of Boolean)(Target, "IsKeyboardDown") AndAlso Not Field(Of Boolean)(Target, "MouseDowned"), Name & " actual unload clears both pending input paths")
            Check(Not Field(Of Boolean)(Target, "MotionSubscribed") AndAlso SubscriptionCount(Target) = 0, Name & " unload detaches global motion callback")
            Panel.Children.Insert(Index, Target) : Pump()
            Target.RaiseEvent(New RoutedEventArgs(FrameworkElement.LoadedEvent))
            Target.RaiseEvent(New RoutedEventArgs(FrameworkElement.LoadedEvent))
            Check(SubscriptionCount(Target) = 1, Name & " reload and duplicate Loaded keep exactly one motion callback")
            Focus(Target) : KeyEvent(Target, Key.Space, True)
            Check(Not Checked(Target), Name & " stale release after reload does not commit")
            KeyEvent(Target, Key.Enter)
            Check(Checked(Target), Name & " Enter activates after reload")
            SetChecked(Target, False)
        Next
    End Sub
    Private Sub CheckButtonFocusResilience()
        'WPF can re-evaluate keyboard focus onto the scroll host shortly after a button is pressed;
        'that must not abort the press, or every button inside a scroll page silently stops clicking.
        Dim Inner As New MyButton With {.Text = "Scroll press", .Height = 30}
        Dim Handler = GetType(MyButton).GetMethod("Button_FocusChanged", Flags)
        Require(Handler IsNot Nothing, "button focus handler is reachable for the scroll-page regression")
        SetField(Inner, "IsMouseDown", True)
        Handler.Invoke(Inner, New Object() {Nothing, New KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, Environment.TickCount, Inner, Anchor)})
        Check(Field(Of Boolean)(Inner, "IsMouseDown"), "focus moving to the scroll host keeps a pressed button alive")
        SetField(Inner, "IsMouseDown", False)
        SetField(Inner, "IsKeyboardDown", True)
        Handler.Invoke(Inner, New Object() {Nothing, New KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, Environment.TickCount, Inner, Anchor)})
        Check(Not Field(Of Boolean)(Inner, "IsKeyboardDown"), "focus loss still cancels a pending Space press")
    End Sub

    Private Sub CheckRadioGroups()
        Dim Disabled As New MyRadioBox With {.Text = "Disabled sibling", .IsEnabled = False}
        Dim Hidden As New MyRadioBox With {.Text = "Hidden sibling", .Visibility = Visibility.Collapsed}
        Dim Last As New MyRadioBox With {.Text = "Last sibling", .Height = 26}
        Dim Nested As New MyRadioBox With {.Text = "Separate nested group", .Height = 26}
        Dim NestedPanel As New StackPanel
        NestedPanel.Children.Add(Nested)
        Dim InsertIndex = Panel.Children.IndexOf(RadioB)
        Panel.Children.Insert(InsertIndex, Disabled) : Panel.Children.Insert(InsertIndex + 1, Hidden)
        Panel.Children.Add(Last) : Panel.Children.Add(NestedPanel) : Pump()
        RadioB.IsEnabled = False : Nested.Checked = True : RadioA.Checked = True
        Focus(RadioA) : KeyEvent(RadioA, Key.Down)
        Check(Last.Checked AndAlso Last.IsKeyboardFocusWithin AndAlso Not RadioA.Checked AndAlso Not Disabled.Checked AndAlso Not Hidden.Checked AndAlso Not RadioB.Checked, "radio Down skips disabled and hidden siblings")
        Check(Nested.Checked, "radio navigation preserves separately nested group")
        KeyEvent(Last, Key.Right)
        Check(RadioA.Checked AndAlso RadioA.IsKeyboardFocusWithin AndAlso Not Last.Checked, "radio Right wraps to first eligible sibling")
        KeyEvent(RadioA, Key.Up)
        Check(Last.Checked AndAlso Last.IsKeyboardFocusWithin AndAlso Not RadioA.Checked, "radio Up wraps to last eligible sibling")
        KeyEvent(Last, Key.Left)
        Check(RadioA.Checked AndAlso RadioA.IsKeyboardFocusWithin AndAlso Not Last.Checked, "radio Left moves backward within actual group")
        Panel.Children.Remove(Disabled) : Panel.Children.Remove(Hidden) : Panel.Children.Remove(Last) : Panel.Children.Remove(NestedPanel)
        RadioB.IsEnabled = True : Pump()
    End Sub
    Private Sub CheckEventContracts()
        Dim Order As New List(Of String)
        CheckBox.Checked = False
        Dim CheckPreview As MyCheckBox.PreviewChangeEventHandler = Sub(sender, e) Order.Add("preview:" & e.RaiseByMouse.ToString())
        Dim CheckChange As MyCheckBox.ChangeEventHandler = Sub(sender, user) Order.Add("change:" & user.ToString())
        AddHandler CheckBox.PreviewChange, CheckPreview : AddHandler CheckBox.Change, CheckChange
        Focus(CheckBox) : KeyEvent(CheckBox, Key.Space) : KeyEvent(CheckBox, Key.Space, True)
        Check(String.Join(",", Order) = "preview:True,change:True", "checkbox keyboard preserves preview/change ordering and user flag")
        RemoveHandler CheckBox.PreviewChange, CheckPreview : RemoveHandler CheckBox.Change, CheckChange
        CheckBox.Checked = False
        Dim CancelCheck As MyCheckBox.PreviewChangeEventHandler = Sub(sender, e) e.Handled = True
        AddHandler CheckBox.PreviewChange, CancelCheck
        KeyEvent(CheckBox, Key.Space) : KeyEvent(CheckBox, Key.Space, True)
        Check(Not CheckBox.Checked, "checkbox preview cancellation still rejects keyboard activation")
        RemoveHandler CheckBox.PreviewChange, CancelCheck
        RadioA.Checked = False : RadioB.Checked = False : Order.Clear()
        Dim RadioPreview As MyRadioBox.PreviewCheckEventHandler = Sub(sender, e) Order.Add("preview")
        Dim RadioChangePreview As MyRadioBox.PreviewChangeEventHandler = Sub(sender, e) Order.Add("changing")
        Dim RadioCheck As IMyRadio.CheckEventHandler = Sub(sender, e) Order.Add("check")
        Dim RadioChanged As IMyRadio.ChangedEventHandler = Sub(sender, e) Order.Add("changed")
        AddHandler RadioA.PreviewCheck, RadioPreview : AddHandler RadioA.PreviewChange, RadioChangePreview
        AddHandler RadioA.Check, RadioCheck : AddHandler RadioA.Changed, RadioChanged
        Focus(RadioA) : KeyEvent(RadioA, Key.Space) : KeyEvent(RadioA, Key.Space, True)
        Check(String.Join(",", Order) = "preview,changing,check,changed", "radio keyboard preserves existing preview/check/changed ordering")
        RemoveHandler RadioA.PreviewCheck, RadioPreview : RemoveHandler RadioA.PreviewChange, RadioChangePreview
        RemoveHandler RadioA.Check, RadioCheck : RemoveHandler RadioA.Changed, RadioChanged
        Dim CancelRadio As MyRadioBox.PreviewCheckEventHandler = Sub(sender, e) e.Handled = True
        AddHandler RadioB.PreviewCheck, CancelRadio
        KeyEvent(RadioA, Key.Down)
        Check(RadioA.Checked AndAlso Not RadioB.Checked, "radio arrow selection honors PreviewCheck cancellation")
        RemoveHandler RadioB.PreviewCheck, CancelRadio
        Focus(RadioA)
        Dim CancelledPrechecked As Integer, ExtraChanges As Integer
        Dim CancelPrechecked As MyRadioBox.PreviewCheckEventHandler = Sub(sender, e)
                                                                       CancelledPrechecked += 1 : e.Handled = True
                                                                   End Sub
        Dim UnexpectedChange As IMyRadio.ChangedEventHandler = Sub(sender, e) ExtraChanges += 1
        AddHandler RadioA.PreviewCheck, CancelPrechecked : AddHandler RadioA.Changed, UnexpectedChange
        KeyEvent(RadioA, Key.Enter)
        Check(RadioA.Checked AndAlso CancelledPrechecked = 1 AndAlso ExtraChanges = 0, "prechecked radio cancellation raises only existing preview without a new Changed event")
        RemoveHandler RadioA.PreviewCheck, CancelPrechecked : RemoveHandler RadioA.Changed, UnexpectedChange
        CheckButtonFocusResilience()
    End Sub
    Private Sub CheckMotionCancellation()
        UltraMotion.ReducedMotion = False : Pump(200)
        For Each Target As FrameworkElement In New FrameworkElement() {CheckBox, RadioA}
            SetChecked(Target, False) : Pump(400) : Focus(Target)
            KeyEvent(Target, Key.Space)
            UltraMotion.ReducedMotion = True : Pump()
            Check(Not Field(Of Boolean)(Target, "IsKeyboardDown") AndAlso Not Checked(Target), Target.GetType().Name & " switching to reduced motion cancels pending Space")
            KeyEvent(Target, Key.Space, True)
            Check(Not Checked(Target), Target.GetType().Name & " stale release after motion preference change does not commit")
            UltraMotion.ReducedMotion = False : SetChecked(Target, True) : Pump(25)
            Dim Index = Panel.Children.IndexOf(Target)
            Panel.Children.Remove(Target) : Pump(35)
            Panel.Children.Insert(Index, Target) : Pump(120)
            If TypeOf Target Is MyCheckBox Then
                Dim Tick = DirectCast(Target.FindName("ShapeCheck"), Shapes.Path)
                Check(Math.Abs(DirectCast(Tick.RenderTransform, ScaleTransform).ScaleX - 1) < 0.001, "checkbox reload settles a checked glyph after interrupted animation")
            Else
                Dim Dot = DirectCast(Target.FindName("ShapeDot"), Ellipse)
                Check(Math.Abs(Dot.Width - 9) < 0.001 AndAlso Dot.Opacity > 0.999, "radio reload settles a checked dot after interrupted animation")
            End If
            SetChecked(Target, False) : Pump(450)
        Next
        UltraMotion.ReducedMotion = True
    End Sub
    Private Sub Screenshot(Name As String)
        Host.UpdateLayout() : Pump()
        Dim Bitmap As New RenderTargetBitmap(CInt(Host.ActualWidth), CInt(Host.ActualHeight), 96, 96, PixelFormats.Pbgra32)
        Bitmap.Render(Host)
        Dim Cropped As New CroppedBitmap(Bitmap, New Int32Rect(0, 0, Math.Min(Bitmap.PixelWidth, CInt(Panel.ActualWidth + 48)), Math.Min(Bitmap.PixelHeight, CInt(Panel.ActualHeight + 48))))
        Dim Encoder As New PngBitmapEncoder
        Encoder.Frames.Add(BitmapFrame.Create(Cropped))
        Using Stream = File.Create(IO.Path.Combine(IO.Path.GetDirectoryName(OutputPath), Name & ".png"))
            Encoder.Save(Stream)
        End Using
    End Sub
    Private Sub CaptureThemeScreenshots()
        Combo.IsReadOnly = True : Combo.Text = "Read-only sample"
        For Each Theme In {"frost", "graphite", "porcelain"}
            Dim Options As New UltraAppearanceOptions With {.MaterialPreset = Theme}
            UltraProDesign.Apply(App, Options) : UltraProLegacyTheme.Apply(App, Options)
            Focus(CheckBox) : Screenshot("focus-checkbox-" & Theme)
            Focus(RadioA) : Screenshot("focus-radio-" & Theme)
        Next
    End Sub
    Private Sub CheckThemesAndMotion()
        For Each Theme In {"frost", "graphite", "porcelain"}
            Dim Options As New UltraAppearanceOptions With {.MaterialPreset = Theme}
            UltraProDesign.Apply(App, Options) : UltraProLegacyTheme.Apply(App, Options)
            For Each Reduced In {True, False}
                UltraMotion.ReducedMotion = Reduced : Pump(420)
                Dim Prefix = Theme & If(Reduced, " reduced: ", " animated: ")
                For Each Target As FrameworkElement In New FrameworkElement() {CheckBox, RadioA}
                    SetChecked(Target, False) : Focus(Anchor) : Pump(450)
                    Dim Width = Target.ActualWidth, Height = Target.ActualHeight
                    Focus(Target) : Pump(220)
                    Dim Border = TryCast(Target.FindName("ShapeBorder"), Border)
                    Dim Shape = TryCast(Target.FindName("ShapeBorder"), Ellipse)
                    Check(If(Border IsNot Nothing, Border.BorderThickness.Left = 2, Shape.StrokeThickness = 2), Prefix & Target.GetType().Name & " uses thin focus outline")
                    Check(Target.ActualWidth = Width AndAlso Target.ActualHeight = Height, Prefix & Target.GetType().Name & " focus preserves measured dimensions")
                    KeyEvent(Target, Key.Space) : KeyEvent(Target, Key.Space, True) : Pump(650)
                    Check(Checked(Target), Prefix & Target.GetType().Name & " commits Space")
                    Target.IsEnabled = False : Pump(260)
                    Dim Muted = DirectCast(App.Resources("ColorBrushGray5"), SolidColorBrush).Color
                    Dim Brush = If(Border IsNot Nothing, Border.BorderBrush, Shape.Stroke)
                    Check(DirectCast(Brush, SolidColorBrush).Color = Muted, Prefix & Target.GetType().Name & " disabled outline remains muted")
                    Target.IsEnabled = True : SetChecked(Target, False) : Pump(450)
                Next
                If Reduced Then
                    Focus(CheckBox) : Screenshot("focus-checkbox-" & Theme)
                    Focus(RadioA) : Screenshot("focus-radio-" & Theme)
                End If
            Next
        Next
        UltraMotion.ReducedMotion = True
    End Sub
End Module
