Option Infer On
Imports System
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Collections.Generic
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports System.Windows.Threading
Imports MeloongCore
Imports PCL

Module ProDensityTest
    Private Checks As Integer
    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New Exception(Message)
        Checks += 1
    End Sub
    Private Sub Pump()
        Dim Frame As New DispatcherFrame
        Dim Timer As New DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(30)}
        AddHandler Timer.Tick, Sub()
                                   Timer.Stop() : Frame.Continue = False
                               End Sub
        Timer.Start() : Dispatcher.PushFrame(Frame)
    End Sub
    Private Sub Capture(Root As FrameworkElement, Target As String)
        Dim Bitmap As New RenderTargetBitmap(CInt(Math.Ceiling(Root.ActualWidth)), CInt(Math.Ceiling(Root.ActualHeight)), 96, 96, PixelFormats.Pbgra32)
        Bitmap.Render(Root)
        Dim Encoder As New PngBitmapEncoder
        Encoder.Frames.Add(BitmapFrame.Create(Bitmap))
        Using Stream = File.Create(Target)
            Encoder.Save(Stream)
        End Using
    End Sub
    Private Sub CheckButtons(Node As DependencyObject, Root As FrameworkElement)
        Dim Action = TryCast(Node, UltraProActionButton)
        If Action IsNot Nothing AndAlso Action.IsVisible Then
            Dim Caption = DirectCast(Action.Content, StackPanel).Children.OfType(Of TextBlock)().Last()
            Check(Caption.ActualHeight + Action.Padding.Top + Action.Padding.Bottom + Action.BorderThickness.Top + Action.BorderThickness.Bottom <= Action.ActualHeight + 1, "Action caption/padding clipped: " & Action.Text)
            Check(DirectCast(Action.Content, StackPanel).DesiredSize.Width + Action.Padding.Left + Action.Padding.Right + Action.BorderThickness.Left + Action.BorderThickness.Right <= Action.ActualWidth + 1, "Action label clipped horizontally: " & Action.Text)
            Dim Bounds = Action.TransformToAncestor(Root).TransformBounds(New Rect(Action.RenderSize))
            Check(Bounds.Left >= -1 AndAlso Bounds.Right <= Root.ActualWidth + 1, "Action escaped horizontal viewport: " & Action.Text)
            Check(Action.IsArrangeValid AndAlso Action.ActualWidth > 0, "Action layout was not realized")
        End If
        For I = 0 To VisualTreeHelper.GetChildrenCount(Node) - 1
            CheckButtons(VisualTreeHelper.GetChild(Node, I), Root)
        Next
    End Sub
    <STAThread>
    Sub Main(Args As String())
        Try
            MeloongCore.Main.Init("PCL-Density-Test")
            Check(Path.GetFullPath(Paths.BaseThenName).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), StringComparison.OrdinalIgnoreCase), "Density config escaped isolated fixture")
            ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "fixture-settings.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            Dim App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            Dim Flags = BindingFlags.Instance Or BindingFlags.NonPublic
            GetType(System.Windows.Application).GetField("_startupUri", Flags).SetValue(App, Nothing)
            RemoveHandler App.Startup, DirectCast([Delegate].CreateDelegate(GetType(StartupEventHandler), App, App.GetType().GetMethod("Application_Startup", Flags)), StartupEventHandler)
            RemoveHandler App.DispatcherUnhandledException, DirectCast([Delegate].CreateDelegate(GetType(DispatcherUnhandledExceptionEventHandler), App, App.GetType().GetMethod("Application_DispatcherUnhandledException", Flags)), DispatcherUnhandledExceptionEventHandler)
            AddHandler App.DispatcherUnhandledException, Sub(Sender, E)
                                                             Console.Error.WriteLine(E.Exception.ToString())
                                                             Environment.Exit(1)
                                                         End Sub
            UltraMotion.ReducedMotion = True
            Dim Home As New PageLaunchRight
            Dim Canvas As New Grid
            Canvas.SetResourceReference(Panel.BackgroundProperty, "UltraProBrushCanvas")
            Canvas.Children.Add(Home)
            Dim Host As New Window With {.Width = 1180, .Height = 760, .WindowStyle = WindowStyle.None, .ResizeMode = ResizeMode.NoResize, .ShowInTaskbar = False, .Left = -10000, .Top = -10000, .Content = Canvas}
            Host.SetResourceReference(Window.BackgroundProperty, "UltraProBrushCanvas")
            Host.Show() : Pump()
            Dim Main = DirectCast(Home.FindName("PanMain"), StackPanel)
            Dim Welcome = DirectCast(Home.FindName("CardProWelcome"), MyCard)
            Dim Session = DirectCast(Home.FindName("PanProSession"), MyCard)
            Dim Launch = DirectCast(Home.FindName("BtnProLaunch"), UltraProActionButton)
            Dim Quick = DirectCast(Home.FindName("PanProQuickActions"), System.Windows.Controls.Primitives.UniformGrid)
            Dim Heights As New List(Of Double)
            Dim Instance As New ModMinecraft.McInstance(Path.Combine(Path.GetTempPath(), "pcl-density-nonexistent", "versions", "长名称测试 Minecraft Fabric 世界")) With {.State = ModMinecraft.McInstance.McInstanceState.Error, .Info = "隔离测试实例，未读取任何游戏目录。", .Logo = "pack://application:,,,/images/Blocks/Grass.png"}
            Dim Tile As New UltraProInstanceTile(Instance, False, "需要检查")
            Dim CompactTile As New UltraProInstanceTile(Instance, True, "需要检查")
            'DynamicResource invalidation is evaluated in a real resource tree.
            'Host just the tiles, never PageSelectRight.Loaded or the game scanner.
            Dim TilePanel As New StackPanel
            TilePanel.Children.Add(Tile) : TilePanel.Children.Add(CompactTile)
            Dim TileHost As New Window With {.Width = 560, .Height = 700, .ShowInTaskbar = False, .Left = -10000, .Top = -10000, .Content = New ScrollViewer With {.Content = TilePanel}}
            TileHost.Show() : Pump()
            Dim Navigation As New UltraProNavigationRail
            Dim NavigationHost As New Window With {.Width = 174, .Height = 760, .ShowInTaskbar = False, .Left = -10000, .Top = -10000, .Content = Navigation}
            NavigationHost.Show() : Pump()
            Dim Rows = DirectCast(GetType(UltraProNavigationRail).GetField("Rows", Flags).GetValue(Navigation), System.Collections.IEnumerable)
            Dim NavigationButtons = Rows.Cast(Of Object)().Select(Function(Row) DirectCast(Row.GetType().GetField("Button").GetValue(Row), System.Windows.Controls.Primitives.ToggleButton)).ToList()
            Dim NavigationClicks As Integer
            AddHandler Navigation.ItemSelected, Sub(Sender, Index) NavigationClicks += 1
            NavigationHost.Activate() : NavigationButtons(1).Focus() : Pump()
            Check(NavigationButtons(1).IsKeyboardFocused, "Navigation fixture failed to focus a native entry")
            Dim EnterDown As New KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(NavigationButtons(1)), Environment.TickCount, Key.Enter) With {.RoutedEvent = Keyboard.KeyDownEvent}
            NavigationButtons(1).RaiseEvent(EnterDown)
            NavigationButtons(1).RaiseEvent(New KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(NavigationButtons(1)), Environment.TickCount, Key.Enter) With {.RoutedEvent = Keyboard.KeyUpEvent})
            Check(NavigationClicks = 1 AndAlso Navigation.SelectedIndex = 1, "Navigation Enter help does not match actual keyboard behavior")
            Dim Output = If(Args.Length > 0, Args(0), "")
            If Output <> "" Then Directory.CreateDirectory(Output)
            For Each Density In {"compact", "comfortable", "spacious"}
                Dim Scale = If(Density = "compact", 0.8, If(Density = "spacious", 1.2, 1.0))
                UltraAppearance.Preview(New UltraAppearanceOptions With {.Density = Density})
                Host.UpdateLayout() : TileHost.UpdateLayout() : Pump() : Host.UpdateLayout() : TileHost.UpdateLayout()
                Check(Home.IsLoaded AndAlso Launch.IsLoaded, "Test must measure the same genuinely loaded home")
                Check(Math.Abs(Main.Margin.Left - Math.Round(25 * Scale)) < 0.01, "Loaded home page padding did not follow density")
                Check(Math.Abs(Launch.ActualHeight - If(Density = "compact", 34, If(Density = "spacious", 44, 38))) < 0.01, "Loaded action actual height did not follow density")
                Check(DirectCast(Welcome.Children.OfType(Of StackPanel)().First(), StackPanel).Margin = New Thickness(Math.Round(20 * Scale)), "Hero content padding did not follow density")
                Check(Tile.IsLoaded AndAlso CompactTile.IsLoaded, "Library tiles must be in a live resource tree")
                Navigation.Expanded = True : NavigationHost.UpdateLayout() : Pump()
                For Each Row In Rows
                    Dim Button = DirectCast(Row.GetType().GetField("Button").GetValue(Row), System.Windows.Controls.Primitives.ToggleButton)
                    Check(Button.ActualHeight = If(Density = "compact", 42, If(Density = "spacious", 52, 46)), "Expanded navigation did not follow density")
                    Check(Button.IsLoaded AndAlso Button.IsArrangeValid, "Navigation density must be tested while loaded")
                Next
                Navigation.Expanded = False : NavigationHost.UpdateLayout() : Pump()
                For Each Row In Rows
                    Dim Button = DirectCast(Row.GetType().GetField("Button").GetValue(Row), System.Windows.Controls.Primitives.ToggleButton)
                    Check(Button.ActualHeight = If(Density = "compact", 58, If(Density = "spacious", 68, 62)), "Compact navigation did not follow density")
                Next
                Check(Tile.Padding = New Thickness(Math.Round(18 * Scale)), "Library card padding did not follow density")
                Check(CompactTile.Padding = New Thickness(Math.Round(10 * Scale)), "Library row padding did not follow density")
                Check(Welcome.Margin.Right = Math.Round(15 * Scale) AndAlso Session.Margin.Top = 0, "Wide hero gutter did not follow density")
                CheckButtons(Home, Home)
                Heights.Add(Welcome.ActualHeight)
                Console.WriteLine("DENSITY=" & Density & "; welcome=" & Welcome.ActualHeight & "; action=" & Launch.ActualHeight & "; tile=" & Tile.ActualHeight & "; row=" & CompactTile.ActualHeight)
                For Each Width As Double In {420, 860, 1180}
                    Host.Width = Width : Pump() : Host.UpdateLayout()
                    Dim Hero = DirectCast(Home.FindName("PanProHero"), Grid)
                    Dim Stacked = Hero.ActualWidth < 760
                    Check(Grid.GetRow(Session) = If(Stacked, 1, 0), "Hero failed responsive stack")
                    Check(Welcome.Margin.Right = If(Stacked, 0, Math.Round(15 * Scale)), "Responsive hero trailing gap stale after resize")
                    Check(Session.Margin.Top = If(Stacked, Math.Round(15 * Scale), 0), "Responsive hero top gap stale after resize")
                    Check(Quick.Columns >= 1 AndAlso Quick.Columns <= 3, "Quick actions columns invalid")
                    CheckButtons(Home, Home)
                    If Output <> "" Then Capture(Canvas, Path.Combine(Output, "home-density-" & Density & "-" & Width.ToString() & ".png"))
                Next
            Next
            Check(Heights(0) < Heights(1) AndAlso Heights(1) < Heights(2), "Density changed resources without changing actual hero height")
            Check(Not App.Windows.Cast(Of Window)().Any(Function(W) TypeOf W Is PCL.FormMain), "Fixture started normal launcher")
            Host.Close() : TileHost.Close() : NavigationHost.Close() : App.Shutdown()
            Console.WriteLine("PASS live density: " & Checks & " assertions; same loaded home, actual button/card size, library padding, responsive gutters")
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString()) : Environment.ExitCode = 1
        End Try
    End Sub
End Module
