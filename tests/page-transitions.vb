Option Infer On
Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Threading
Imports MeloongCore
Imports PCL

Module PageTransitionsTest
    Private Checks As Integer
    Private Host As Window
    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New Exception(Message)
        Checks += 1
    End Sub

    Private Sub Pump(Milliseconds As Integer)
        Dim Frame As New DispatcherFrame
        Dim Timer As New DispatcherTimer(DispatcherPriority.Background) With {.Interval = TimeSpan.FromMilliseconds(Milliseconds)}
        AddHandler Timer.Tick, Sub()
                                   Timer.Stop()
                                   Frame.Continue = False
                               End Sub
        Timer.Start()
        Dispatcher.PushFrame(Frame)
    End Sub

    Private Sub ShowContent(Content As FrameworkElement)
        Host.Content = Content
        Host.UpdateLayout()
        Pump(35)
        Check(Content.IsLoaded AndAlso Content.IsVisible, "Transition fixture did not load a real visible WPF visual")
    End Sub

    Private Function NewCard() As MyCard
        Return New MyCard With {.Height = 36, .HasMouseAnimation = False, .UseAnimation = False, .ShowTitleChrome = False, .Margin = New Thickness(4, 2, 4, 2)}
    End Function

    Private Sub CheckRightClean(Page As MyPageRight, Cards As IEnumerable(Of MyCard))
        Check(Page.PageState = MyPageRight.PageStates.Empty, "Force exit retained page state")
        Check(Not AniIsRun("PageRight PageChange " & Page.PageUuid), "Force exit retained native transition group")
        For Each Card In Cards
            Check(Not Card.HasAnimatedProperties, "Force exit retained WPF card clock")
            Check(Card.RenderTransform Is Nothing OrElse Card.RenderTransform.Value.IsIdentity, "Force exit retained card transform")
            Check(Card.IsHitTestVisible AndAlso Card.Opacity = 1, "Force exit retained disabled or transparent card")
        Next
    End Sub

    Private Sub CheckRight()
        Dim Page As New MyPageRight
        Dim Panel As New StackPanel
        Dim Cards As New List(Of MyCard)
        For Index As Integer = 0 To 11
            Dim Card = NewCard()
            Cards.Add(Card) : Panel.Children.Add(Card)
        Next
        Page.Child = Panel
        ShowContent(Page)
        Page.PageOnEnter()
        For Index As Integer = 0 To Cards.Count - 1
            Check(Cards(Index).HasAnimatedProperties = (Index < 8), "Visible card cap did not stop WPF clocks at card nine")
        Next
        Pump(340)
        Check(Page.PageState = MyPageRight.PageStates.ContentStay, "Enter animation never reached ContentStay")
        For Each Card In Cards
            Check(Not Card.HasAnimatedProperties AndAlso Card.RenderTransform.Value.IsIdentity, "Completed entrance retained WPF clock or transform")
            Check(Card.Opacity = 1 AndAlso Card.IsHitTestVisible, "Completed entrance retained hidden or disabled card")
        Next
        For Index As Integer = 0 To 4
            Page.PageOnExit()
            Page.PageOnForceExit()
            CheckRightClean(Page, Cards)
            Page.PageOnEnter()
            Page.PageOnExit()
            Page.PageOnForceExit()
            CheckRightClean(Page, Cards)
        Next
        Pump(340)
        CheckRightClean(Page, Cards)

        Dim ViewportPage As New MyPageRight
        Dim Canvas As New Canvas With {.ClipToBounds = True}
        Dim ViewportCards As New List(Of MyCard)
        For Index As Integer = 0 To 12
            Dim Card = NewCard()
            Card.Width = 640
            Canvas.SetLeft(Card, 10)
            Canvas.SetTop(Card, If(Index < 4, 900 + Index * 45, (Index - 4) * 48))
            ViewportCards.Add(Card) : Canvas.Children.Add(Card)
        Next
        ViewportPage.Child = Canvas
        ShowContent(ViewportPage)
        ViewportPage.PageOnEnter()
        For Index As Integer = 0 To ViewportCards.Count - 1
            Check(ViewportCards(Index).HasAnimatedProperties = (Index >= 4 AndAlso Index < 12), "Viewport filter animated offscreen card or counted it toward cap")
            If Index < 4 OrElse Index = 12 Then Check(ViewportCards(Index).Opacity = 1 AndAlso ViewportCards(Index).RenderTransform.Value.IsIdentity, "Skipped card retained a transition state")
        Next
        ViewportPage.PageOnExit()
        ViewportPage.PageOnForceExit()
        CheckRightClean(ViewportPage, ViewportCards)
        Pump(340)
        CheckRightClean(ViewportPage, ViewportCards)
    End Sub

    Private Sub CheckLeftItems(Items As IEnumerable(Of MyListItem))
        For Each Item In Items
            Check(Item.RenderTransform Is Nothing OrElse Item.RenderTransform.Value.IsIdentity, "Left page retained item transform")
            Check(Item.IsMouseOverAnimationEnabled, "Left page retained disabled hover animation")
            Check(Item.IsHitTestVisible AndAlso Not Item.HasAnimatedProperties, "Left page retained hit-test or WPF-clock state")
        Next
    End Sub

    Private Sub CheckLeft()
        Dim Simple As New MyPageLeft
        Simple.Children.Add(New TextBlock With {.Text = "Simple left page"})
        ShowContent(Simple)
        Simple.TriggerShowAnimation()
        Check(TypeOf Simple.RenderTransform Is TranslateTransform, "Simple left entrance reverted to whole-page scale")
        Pump(300)
        Check(Simple.RenderTransform.Value.IsIdentity AndAlso Math.Abs(Simple.Opacity - 1) < 0.001, "Simple left entrance did not settle: opacity=" & Simple.Opacity.ToString("R") & " transform=" & Simple.RenderTransform.ToString())
        Simple.TriggerHideAnimation()
        Pump(210)
        Check(Simple.RenderTransform.Value.IsIdentity AndAlso Math.Abs(Simple.Opacity) < 0.001, "Simple left hide did not release transform: opacity=" & Simple.Opacity.ToString("R") & " transform=" & Simple.RenderTransform.ToString())
        Simple.Opacity = 1
        Simple.TriggerShowAnimation()
        Pump(20)
        Simple.TriggerHideAnimation()
        Simple.Opacity = 1
        Simple.TriggerShowAnimation()
        Pump(300)
        Check(Simple.RenderTransform.Value.IsIdentity AndAlso Math.Abs(Simple.Opacity - 1) < 0.001, "Rapid simple left transition did not settle: opacity=" & Simple.Opacity.ToString("R") & " transform=" & Simple.RenderTransform.ToString())

        Dim Page As New MyPageLeft With {.AnimatedControl = "AnimatedItems"}
        NameScope.SetNameScope(Page, New NameScope)
        Dim Panel As New StackPanel With {.Name = "AnimatedItems"}
        Page.RegisterName("AnimatedItems", Panel)
        Page.Children.Add(Panel)
        Dim Items As New List(Of MyListItem)
        For Index As Integer = 0 To 13
            Dim Item As New MyListItem With {.Title = "Isolated item " & Index, .Height = 28}
            Items.Add(Item) : Panel.Children.Add(Item)
        Next
        ShowContent(Page)
        Page.TriggerShowAnimation()
        For Index As Integer = 0 To Items.Count - 1
            Check(TypeOf Items(Index).RenderTransform Is ScaleTransform AndAlso Items(Index).RenderTransform.Value.IsIdentity, "Left page replaced list item's owned scale with page transform")
            Check(Items(Index).Opacity = If(Index < 10, 0, 1), "Left item entrance cap was not ten")
            Check(Items(Index).IsMouseOverAnimationEnabled = (Index >= 10), "Left capped item hover state is incorrect")
        Next
        Pump(340)
        CheckLeftItems(Items)
        Page.TriggerShowAnimation()
        Pump(20)
        Page.TriggerHideAnimation()
        Pump(220)
        CheckLeftItems(Items)
        Page.Opacity = 1
        Page.TriggerShowAnimation()
        Pump(20)
        UltraMotion.ReducedMotion = True
        Page.TriggerHideAnimation()
        CheckLeftItems(Items)
        UltraMotion.ReducedMotion = False
        Page.Opacity = 1
        Page.TriggerShowAnimation()
        Pump(20)
        ShowContent(New Border)
        CheckLeftItems(Items)
        Dim Uuid = CInt(Page.GetType().GetField("Uuid", BindingFlags.Instance Or BindingFlags.NonPublic).GetValue(Page))
        Check(Not AniIsRun("PageLeft PageChange " & Uuid), "Unloaded left page retained native animation group")
        Pump(300)
        CheckLeftItems(Items)
    End Sub

    Private Sub CheckListItemTransformOwnership()
        Dim Item As New MyListItem With {.Title = "Transform ownership", .Height = 42}
        Dim Panel As New StackPanel
        Panel.Children.Add(Item)
        ShowContent(Panel)
        Dim State = Item.GetType().GetField("StateLast", BindingFlags.Instance Or BindingFlags.NonPublic)
        Dim External As New TranslateTransform(7, 5)
        Item.RenderTransform = External
        State.SetValue(Item, Nothing)
        Item.RefreshColor(Item, EventArgs.Empty)
        Check(Object.ReferenceEquals(Item.RenderTransform, External), "Animated list color stole external translation")
        Pump(260)
        Check(Object.ReferenceEquals(Item.RenderTransform, External) AndAlso External.X = 7 AndAlso External.Y = 5, "List hover clock overwrote external transform")
        UltraMotion.ReducedMotion = True
        Check(Object.ReferenceEquals(Item.RenderTransform, External), "Reduced-motion list color stole external owner")
        UltraMotion.ReducedMotion = False
        Check(Object.ReferenceEquals(Item.RenderTransform, External), "Reenabled list motion stole external owner")
        Dim Owned As New ScaleTransform(0.9, 0.9)
        Item.RenderTransform = Owned
        State.SetValue(Item, Nothing)
        Item.RefreshColor(Item, EventArgs.Empty)
        Dim Replacement As New TranslateTransform(11, 4)
        Item.RenderTransform = Replacement
        Pump(640)
        Check(Object.ReferenceEquals(Item.RenderTransform, Replacement) AndAlso Replacement.X = 11 AndAlso Replacement.Y = 4, "Already queued list scale reclaimed a newer owner")
        Item.RenderTransform = Transform.Identity
        UltraMotion.ReducedMotion = True
        Check(TypeOf Item.RenderTransform Is ScaleTransform AndAlso Item.RenderTransform.Value.IsIdentity, "List item did not recover its scale from an idle matrix")
        Dim Frozen As New ScaleTransform(1, 1)
        Frozen.Freeze()
        Item.RenderTransform = Frozen
        State.SetValue(Item, Nothing)
        Item.RefreshColor(Item, EventArgs.Empty)
        Check(Not Object.ReferenceEquals(Item.RenderTransform, Frozen) AndAlso Not Item.RenderTransform.IsFrozen, "List item tried to mutate a frozen scale")
        UltraMotion.ReducedMotion = False
    End Sub

    <STAThread>
    Sub Main()
        Try
            MeloongCore.Main.Init("PCL-Page-Transition-Test")
            Check(Path.GetFullPath(Paths.BaseThenName).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), StringComparison.OrdinalIgnoreCase), "Transition configuration escaped isolated executable")
            ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "fixture-settings.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            Settings.Set("SystemDebugAnim", 9)
            Settings.Set("UltraMotionPreset", 10)
            Dim App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            'The public setter rejects Nothing; clear only this isolated fixture's queued navigation.
            GetType(System.Windows.Application).GetField("_startupUri", BindingFlags.Instance Or BindingFlags.NonPublic).SetValue(App, Nothing)
            Dim Flags = BindingFlags.Instance Or BindingFlags.NonPublic
            RemoveHandler App.Startup, DirectCast([Delegate].CreateDelegate(GetType(StartupEventHandler), App, App.GetType().GetMethod("Application_Startup", Flags)), StartupEventHandler)
            RemoveHandler App.DispatcherUnhandledException, DirectCast([Delegate].CreateDelegate(GetType(DispatcherUnhandledExceptionEventHandler), App, App.GetType().GetMethod("Application_DispatcherUnhandledException", Flags)), DispatcherUnhandledExceptionEventHandler)
            AddHandler App.DispatcherUnhandledException, Sub(Sender, E)
                                                             Console.Error.WriteLine(E.Exception.ToString())
                                                             Environment.Exit(1)
                                                         End Sub
            UltraMotion.ReducedMotion = False : UltraMotion.Intensity = 1
            Check(UltraMotion.Enabled, "Real-animation transition test requires system client animations and no high contrast")
            Host = New Window With {.Width = 700, .Height = 600, .WindowStyle = WindowStyle.None, .ResizeMode = ResizeMode.NoResize, .ShowInTaskbar = False, .Left = -10000, .Top = -10000, .Background = Brushes.White}
            Host.Show()
            Pump(30)
            ModAnimation.AniStart()
            CheckRight()
            CheckLeft()
            CheckListItemTransformOwnership()
            Check(Not App.Windows.Cast(Of Window)().Any(Function(Window) TypeOf Window Is PCL.FormMain), "Transition fixture started real launcher")
            Host.Close()
            App.Shutdown()
            Console.WriteLine("PASS real page transitions: " & Checks & " assertions; motion enabled, card viewport/cap, clock cleanup, rapid replacement, left hover/unload state")
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
End Module
