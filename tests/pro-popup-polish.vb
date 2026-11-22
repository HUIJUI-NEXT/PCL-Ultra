Option Infer On
Imports System
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Collections.Generic
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Controls.Primitives
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports System.Windows.Threading
Imports MeloongCore
Imports PCL

Module ProPopupPolishTest
    Private Checks As Integer
    Private ReadOnly Flags As BindingFlags = BindingFlags.Instance Or BindingFlags.NonPublic
    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New Exception(Message)
        Checks += 1
    End Sub
    Private Sub Pump()
        Dim Frame As New DispatcherFrame
        Dim Timer As New DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(40)}
        AddHandler Timer.Tick, Sub()
                                   Timer.Stop() : Frame.Continue = False
                               End Sub
        Timer.Start() : Dispatcher.PushFrame(Frame)
    End Sub
    Private Function Visuals(Of T As DependencyObject)(Root As DependencyObject) As List(Of T)
        Dim Result As New List(Of T)
        If TypeOf Root Is T Then Result.Add(DirectCast(Root, T))
        For I = 0 To VisualTreeHelper.GetChildrenCount(Root) - 1
            Result.AddRange(Visuals(Of T)(VisualTreeHelper.GetChild(Root, I)))
        Next
        Return Result
    End Function
    Private Sub CheckText(Root As DependencyObject)
        For Each Label As TextBlock In Visuals(Of TextBlock)(Root)
            Dim Ancestor As DependencyObject = Label
            While Ancestor IsNot Nothing
                Dim Element = TryCast(Ancestor, UIElement)
                Check(Element Is Nothing OrElse Element.Effect Is Nothing, "Popup text entered an Effect subtree: " & Label.Text)
                Ancestor = VisualTreeHelper.GetParent(Ancestor)
            End While
        Next
    End Sub
    Private Sub Capture(Item As Visual, DirectoryPath As String, Name As String)
        Dim Source = PresentationSource.FromVisual(Item)
        Check(Source IsNot Nothing, "Popup did not create a real presentation source")
        Dim Root = DirectCast(Source.RootVisual, FrameworkElement)
        Check(Root.ActualWidth > 0 AndAlso Root.ActualHeight > 0, "Popup source was not laid out")
        Dim Bitmap As New RenderTargetBitmap(CInt(Math.Ceiling(Root.ActualWidth)), CInt(Math.Ceiling(Root.ActualHeight)), 96, 96, PixelFormats.Pbgra32)
        Bitmap.Render(Root)
        Dim Encoder As New PngBitmapEncoder : Encoder.Frames.Add(BitmapFrame.Create(Bitmap))
        Using Output = File.Create(Path.Combine(DirectoryPath, Name & ".png"))
            Encoder.Save(Output)
        End Using
    End Sub
    Private Function Press(Target As MenuItem, Key As Key) As Boolean
        Dim Source = PresentationSource.FromVisual(Target)
        Check(Source IsNot Nothing, "Menu keyboard target is not presented")
        Dim Args As New KeyEventArgs(Keyboard.PrimaryDevice, Source, Environment.TickCount, Key) With {.RoutedEvent = Keyboard.KeyDownEvent}
        Target.RaiseEvent(Args) : Pump()
        Return Args.Handled
    End Function
    Private Sub Invoke(Item As MenuItem)
        GetType(MenuItem).GetMethod("OnClick", Flags).Invoke(Item, Nothing)
        Pump()
    End Sub
    <STAThread>
    Sub Main(Args As String())
        Try
            MeloongCore.Main.Init("PCL-Popup-Test")
            Check(Path.GetFullPath(Paths.BaseThenName).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), StringComparison.OrdinalIgnoreCase), "Popup config escaped TEMP executable")
            ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "fixture-settings.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            Dim App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            GetType(System.Windows.Application).GetField("_startupUri", Flags).SetValue(App, Nothing)
            RemoveHandler App.Startup, DirectCast([Delegate].CreateDelegate(GetType(StartupEventHandler), App, App.GetType().GetMethod("Application_Startup", Flags)), StartupEventHandler)
            RemoveHandler App.DispatcherUnhandledException, DirectCast([Delegate].CreateDelegate(GetType(DispatcherUnhandledExceptionEventHandler), App, App.GetType().GetMethod("Application_DispatcherUnhandledException", Flags)), DispatcherUnhandledExceptionEventHandler)
            AddHandler App.DispatcherUnhandledException, Sub(Sender, E)
                                                             Console.Error.WriteLine(E.Exception.ToString()) : Environment.Exit(1)
                                                         End Sub
            UltraMotion.ReducedMotion = True
            Dim Output = Args(0) : Directory.CreateDirectory(Output)
            Dim Anchor As New Button With {.Content = "Isolated popup anchor", .Width = 240, .Height = 44}
            Dim Host As New Window With {.Content = Anchor, .Width = 580, .Height = 650, .Left = -10000, .Top = -10000, .ShowInTaskbar = False, .ShowActivated = False}
            Host.Show() : Host.Activate() : Anchor.Focus() : Pump()
            Dim Clicks As Integer
            For Each Material In {"frost", "porcelain", "graphite"}
                Dim Options = UltraProDesign.WithPreset(New UltraAppearanceOptions, Material)
                Options.CardOpacity = 0
                UltraAppearance.Preview(Options)
                Dim Menu As New ContextMenu With {.PlacementTarget = Anchor, .Placement = PlacementMode.Bottom}
                Dim Action As New MenuItem With {.Header = "打开_测试目录", .InputGestureText = "Ctrl+O"}
                AddHandler Action.Click, Sub() Clicks += 1
                Dim Toggle As New MenuItem With {.Header = "显示测试选项", .IsCheckable = True, .StaysOpenOnClick = True}
                Dim Submenu As New MenuItem With {.Header = "更多操作"}
                Dim SubAction As New MenuItem With {.Header = "这是一个需要完整换行显示的子菜单长说明，不能裁切为不可读的单字或越过屏幕边界。"}
                AddHandler SubAction.Click, Sub() Clicks += 1
                Submenu.Items.Add(SubAction)
                Dim Disabled As New MenuItem With {.Header = "不可用的测试操作", .IsEnabled = False}
                Dim Legacy As New MyMenuItem With {.Header = "兼容菜单项", .Icon = "M 0,0 L 10,0 10,10 0,10 Z"}
                Menu.Items.Add(Action) : Menu.Items.Add(Toggle) : Menu.Items.Add(Submenu) : Menu.Items.Add(New Separator) : Menu.Items.Add(Disabled) : Menu.Items.Add(Legacy)
                Menu.IsOpen = True : Pump()
                Check(Menu.IsLoaded AndAlso Action.IsLoaded, "Context menu did not really load")
                Check(Menu.Opacity = 1 AndAlso DirectCast(Menu.Background, SolidColorBrush).Opacity = 1, "Card transparency made the popup unreadable")
                Check(DirectCast(Action.Foreground, SolidColorBrush).Color = DirectCast(App.Resources("UltraProBrushText"), SolidColorBrush).Color, "Native menu item lost semantic text")
                Check(DirectCast(Disabled.Foreground, SolidColorBrush).Color = DirectCast(App.Resources("UltraProBrushMuted"), SolidColorBrush).Color, "Disabled menu item lost semantic text")
                Check(Action.Template.FindName("MenuItemChrome", Action) IsNot Nothing, "Native menu item did not receive scoped Pro template")
                Legacy.FontSize = 18 : Menu.UpdateLayout() : Pump()
                Dim LegacyHeader = DirectCast(Legacy.Template.FindName("HeaderHost", Legacy), TextBlock)
                Check(LegacyHeader.FontSize = 18 AndAlso LegacyHeader.ActualHeight >= 18, "Legacy menu kept its clipped 16-DIP text slot")
                Legacy.FontSize = 13 : Menu.UpdateLayout() : Pump()
                CheckText(Menu)
                Dim MenuShadows = Visuals(Of MyDropShadow)(Menu)
                Check(MenuShadows.Count = 1 AndAlso MenuShadows(0).Child Is Nothing AndAlso Not MenuShadows(0).IsHitTestVisible, "Context menu shadow contains content or intercepts input")
                Invoke(Toggle)
                Check(Toggle.IsChecked AndAlso Menu.IsOpen, "Native checkable item did not toggle/stay open")
                Check(DirectCast(Toggle.Template.FindName("CheckMark", Toggle), TextBlock).Visibility = Visibility.Visible, "Native checked state was not rendered")
                Toggle.Focus() : Pump()
                Check(Toggle.IsKeyboardFocusWithin, "Menu could not receive real keyboard focus")
                Check(Press(Toggle, Key.Down) AndAlso Submenu.IsKeyboardFocusWithin, "Down arrow did not navigate to the next menu item")
                Press(Submenu, Key.Right)
                Check(Submenu.IsSubmenuOpen, "Right arrow did not open native submenu")
                Dim Popup = DirectCast(Submenu.Template.FindName("PART_Popup", Submenu), Popup)
                Check(Popup.IsOpen AndAlso SubAction.IsLoaded, "Submenu Popup contract was lost")
                CheckText(SubAction)
                Check(SubAction.ActualWidth <= 420 AndAlso SubAction.ActualHeight > 34, "Long submenu content did not wrap within its surface")
                Capture(SubAction, Output, "submenu-" & Material)
                Submenu.IsSubmenuOpen = False : Pump()
                Capture(Action, Output, "context-menu-" & Material)
                For Each Density In {"compact", "comfortable", "spacious"}
                    Options.Density = Density : UltraAppearance.Preview(Options) : Pump()
                    Check(Action.MinHeight = If(Density = "compact", 30, If(Density = "spacious", 40, 34)), "Menu density failed on a loaded menu")
                    Check(Legacy.MinHeight = Action.MinHeight, "Legacy menu density diverged from native menu density")
                Next
                Options.HighContrast = True : UltraAppearance.Preview(Options) : Pump()
                Check(MenuShadows(0).Opacity = 0, "High contrast kept a decorative popup shadow")
                Check(DirectCast(Menu.Background, SolidColorBrush).Opacity = 1, "High contrast popup became translucent")
                Options.HighContrast = False : Options.CardOpacity = 0.94 : UltraAppearance.Preview(Options)
                Menu.IsOpen = False : Pump()
                Dim Tip As New ToolTip With {.PlacementTarget = Anchor, .Content = "长说明支持自动换行：这里保留完整的目录与操作提示，字体和背景应跟随当前主题。This longer tooltip should remain fully readable across light and dark materials without clipping."}
                Tip.IsOpen = True : Pump()
                Check(Tip.IsLoaded AndAlso Tip.ActualWidth <= 361 AndAlso Tip.ActualHeight > 30, "Long tooltip failed width/wrapping")
                Check(DirectCast(Tip.Background, SolidColorBrush).Color = DirectCast(App.Resources("UltraProBrushPopup"), SolidColorBrush).Color, "Tooltip lost its material")
                CheckText(Tip)
                Capture(Tip, Output, "tooltip-" & Material)
                Tip.IsOpen = False : Pump()
                Menu.IsOpen = True : Pump()
                Invoke(Action)
                Check(Not Menu.IsOpen, "Invoked native menu item did not close the menu")
                Dim LongMenu As New ContextMenu With {.PlacementTarget = Anchor}
                For Index = 0 To 39
                    LongMenu.Items.Add(New MenuItem With {.Header = "可滚动菜单项 " & (Index + 1).ToString()})
                Next
                LongMenu.IsOpen = True : Pump()
                Dim LastItem = DirectCast(LongMenu.Items(39), MenuItem)
                LastItem.Focus() : LastItem.BringIntoView() : Pump()
                Dim Scroller = Visuals(Of ScrollViewer)(LongMenu).First()
                Check(Scroller.ScrollableHeight > 0 AndAlso Scroller.VerticalOffset > 0, "Long native menu did not scroll the focused item into view")
                Check(LastItem.IsKeyboardFocused AndAlso LastItem.IsLoaded, "Long menu lost its focused native item")
                LongMenu.IsOpen = False : Pump()
                Console.WriteLine("MATERIAL=" & Material & "; native menu/check/submenu/arrows/wrapping/tooltip passed")
            Next
            Check(Clicks = 3, "Native menu callbacks were duplicated or lost")
            Check(Not App.Windows.Cast(Of Window)().Any(Function(W) TypeOf W Is PCL.FormMain), "Popup fixture started the normal launcher")
            Host.Close() : App.Shutdown()
            Console.WriteLine("PASS compiled popup polish: " & Checks & " checks; compiled BAML, native menu behavior, independent shadow, three materials, density and tooltips")
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString()) : Environment.ExitCode = 1
        End Try
    End Sub
End Module
