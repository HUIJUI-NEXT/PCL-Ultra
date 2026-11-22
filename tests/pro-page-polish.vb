Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports System.Windows.Threading
Imports System.Xml
Imports MeloongCore
Imports Newtonsoft.Json
Imports PCL

' Source page visuals are parsed into base controls from the isolated built assembly.
' Removing x:Class deliberately prevents page business constructors and Loaded handlers.
Module ProPagePolish
    Private ReadOnly Checks As New List(Of String)
    Private ReadOnly Failures As New List(Of String)
    Private ReadOnly Observations As New List(Of Object)
    Private ReadOnly Metrics As New List(Of Object)
    Private OutputDirectory As String
    Private SourceDirectory As String
    Private Baseline As Boolean
    Private VerifyCompiledPages As Boolean
    Private TaskMinimumOnly As Boolean
    Private CompiledOnly As Boolean
    Private Detached As Boolean
    Private App As System.Windows.Application
    Private Const XamlNamespace As String = "http://schemas.microsoft.com/winfx/2006/xaml"

    Private Sub Check(Value As Boolean, Message As String)
        Observations.Add(New With {.passed = Value, .message = Message})
        If Value Then Checks.Add(Message) Else Failures.Add(Message)
    End Sub
    Private Sub Require(Value As Boolean, Message As String)
        If Not Value Then Throw New InvalidOperationException(Message)
        Checks.Add(Message)
    End Sub
    Private Sub Pump()
        Dim Frame As New DispatcherFrame
        Dim Timer As New DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(45)}
        AddHandler Timer.Tick, Sub()
                                   Timer.Stop() : Frame.Continue = False
                               End Sub
        Timer.Start() : Dispatcher.PushFrame(Frame)
    End Sub
    Private Sub Isolate()
        MeloongCore.Main.Init("PCL-Isolated-Page-Polish-Fixture")
        Dim LocalBase = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
        Require(Path.GetFullPath(Paths.BaseThenName).StartsWith(LocalBase, StringComparison.OrdinalIgnoreCase), "configuration remains in unique TEMP executable directory")
        ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "fixture-settings.json"))
        For Each Entry In Settings.Entries.Values
            If Entry.Source = Settings.Sources.Instance Then Continue For
            Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
            Entry.Set(Entry.DefaultValue, Nothing)
        Next
        Settings.Entries("SystemSystemCache").Set(Path.Combine(Paths.Base, "isolated-cache"), Nothing)
    End Sub
    Private Function QualifiedXaml(Text As String) As String
        Return Text.Replace("clr-namespace:PCL""", "clr-namespace:PCL;assembly=PCL Ultra""").Replace("clr-namespace:PCL.Controls.Behaviors""", "clr-namespace:PCL.Controls.Behaviors;assembly=PCL Ultra""")
    End Function
    Private Function LoadResources() As ResourceDictionary
        Dim Source As New XmlDocument : Source.Load(Path.Combine(SourceDirectory, "Application.xaml"))
        Dim Node = Source.SelectSingleNode("//*[local-name()='Application.Resources']/*[local-name()='ResourceDictionary']")
        Dim Document As New XmlDocument
        Dim Root = Document.CreateElement("ResourceDictionary", "http://schemas.microsoft.com/winfx/2006/xaml/presentation")
        Document.AppendChild(Root)
        For Each Attribute As XmlAttribute In Source.DocumentElement.Attributes
            If Attribute.Prefix = "xmlns" OrElse Attribute.Name = "xmlns" Then Root.SetAttribute(Attribute.Name, Attribute.Value)
        Next
        For Each Child As XmlNode In Node.ChildNodes
            Root.AppendChild(Document.ImportNode(Child, True))
        Next
        For Each Child As XmlNode In Root.ChildNodes
            Dim Element = TryCast(Child, XmlElement)
            If Element IsNot Nothing Then Element.RemoveAttribute("Name", XamlNamespace)
        Next
        Return DirectCast(System.Windows.Markup.XamlReader.Parse(QualifiedXaml(Root.OuterXml)), ResourceDictionary)
    End Function
    Private Function LoadVisual(Name As String) As FrameworkElement
        Dim Document As New XmlDocument : Document.Load(Path.Combine(SourceDirectory, Name & ".xaml"))
        Require(Document.DocumentElement.HasAttribute("Class", XamlNamespace), Name & ": original page class found before visual-only parse")
        Document.DocumentElement.RemoveAttribute("Class", XamlNamespace)
        Dim Result = DirectCast(System.Windows.Markup.XamlReader.Parse(QualifiedXaml(Document.OuterXml)), FrameworkElement)
        Require(Result.GetType() Is GetType(MyPageRight) OrElse Result.GetType() Is GetType(MyScrollViewer), Name & ": only base visual root constructed")
        Return Result
    End Function
    Private Function Named(Of T As Class)(Page As FrameworkElement, Name As String) As T
        Dim Result = TryCast(Page.FindName(Name), T)
        Require(Result IsNot Nothing, "named control preserved: " & Name)
        Return Result
    End Function
    Private Function Visuals(Of T As DependencyObject)(Root As DependencyObject) As IEnumerable(Of T)
        Dim Found As New List(Of T)
        If TypeOf Root Is T Then Found.Add(DirectCast(Root, T))
        For Index = 0 To VisualTreeHelper.GetChildrenCount(Root) - 1
            Found.AddRange(Visuals(Of T)(VisualTreeHelper.GetChild(Root, Index)))
        Next
        Return Found
    End Function
    Private Function Host(Page As FrameworkElement, Width As Double, Optional Height As Double = 800) As Window
        Dim Result As New Window With {.Title = "Isolated page visual regression", .Width = Width, .Height = Height, .WindowStyle = WindowStyle.None, .ShowInTaskbar = False, .ShowActivated = False, .Content = Page}
        Result.SetResourceReference(Control.BackgroundProperty, "UltraProBrushCanvas")
        UltraProWindowChrome.Configure(Result)
        Result.Show() : Pump() : Result.UpdateLayout()
        Return Result
    End Function
    Private Sub Prepare(Name As String, Page As FrameworkElement)
        Dim Load = TryCast(Page.FindName("PanLoad"), FrameworkElement)
        If Load IsNot Nothing Then Load.Visibility = Visibility.Collapsed
        If Name = "mods" Then
            Named(Of FrameworkElement)(Page, "PanAllBack").Visibility = Visibility.Visible
            Named(Of FrameworkElement)(Page, "PanEmpty").Visibility = Visibility.Visible
            Named(Of FrameworkElement)(Page, "PanListBack").Visibility = Visibility.Collapsed
            Named(Of FrameworkElement)(Page, "PanBack").Visibility = Visibility.Collapsed
        ElseIf Name = "resources" Then
            Named(Of FrameworkElement)(Page, "BtnSearchInstallModPack").Visibility = Visibility.Visible
            Named(Of FrameworkElement)(Page, "PanContent").Visibility = Visibility.Collapsed
        End If
        For Each Loading In Visuals(Of MyLoading)(Page)
            Loading.AutoRun = False
        Next
        For Each Card In Visuals(Of MyCard)(Page)
            Card.UseAnimation = False
        Next
    End Sub
    Private Function Bounds(Page As FrameworkElement, Element As FrameworkElement) As Rect
        Return Element.TransformToAncestor(Page).TransformBounds(New Rect(0, 0, Element.ActualWidth, Element.ActualHeight))
    End Function
    Private Function Ancestor(Of T As DependencyObject)(Element As DependencyObject) As T
        Dim Current = VisualTreeHelper.GetParent(Element)
        While Current IsNot Nothing
            If TypeOf Current Is T Then Return DirectCast(Current, T)
            Current = VisualTreeHelper.GetParent(Current)
        End While
        Return Nothing
    End Function
    Private Sub CheckInside(Page As FrameworkElement, Name As String, Label As String)
        Dim Element = Named(Of FrameworkElement)(Page, Name)
        If Name.StartsWith("BtnHint", StringComparison.Ordinal) OrElse Name = "BtnDownload" OrElse Name = "BtnVersion" OrElse Name = "PanProTaskEmpty" OrElse Name.StartsWith("LabTaskEmpty", StringComparison.Ordinal) Then
            ' An empty-state action may legitimately be below the viewport, but native
            ' BringIntoView must make it fully reachable at narrow widths.
            Element.BringIntoView()
            If Not Detached Then Pump()
            Page.UpdateLayout()
        End If
        Dim Box = Bounds(Page, Element)
        Check(Element.ActualWidth > 0 AndAlso Element.ActualHeight > 0, Label & "/" & Name & ": measured")
        Check(Box.Left >= -1 AndAlso Box.Right <= Page.ActualWidth + 1, Label & "/" & Name & ": fits page width")
        Check(Box.Top >= -1 AndAlso Box.Bottom <= Page.ActualHeight + 1, Label & "/" & Name & ": fits page height")
        If Name.StartsWith("BtnHint", StringComparison.Ordinal) OrElse Name = "BtnDownload" OrElse Name = "BtnVersion" Then
            Dim CardName = If(Name.StartsWith("BtnHint", StringComparison.Ordinal), "PanEmpty", "PanMain")
            Dim Card = Named(Of MyCard)(Page, CardName)
            Dim Body = Card.Children.OfType(Of FrameworkElement)().Last()
            Dim BodyBox = Bounds(Page, Body)
            Check(Box.Left >= BodyBox.Left - 1 AndAlso Box.Right <= BodyBox.Right + 1, Label & "/" & Name & ": fits empty card content width")
        End If
        Metrics.Add(New With {.label = Label, .name = Name, .x = Box.Left, .y = Box.Top, .width = Box.Width, .height = Box.Height})
    End Sub
    Private Sub CheckHeight(Page As FrameworkElement, Name As String, Expected As Double, Label As String)
        Dim Button = Named(Of MyButton)(Page, Name)
        Check(Math.Abs(Button.ActualHeight - Expected) < 1.1, Label & "/" & Name & ": follows action density " & Expected)
        CheckInside(Page, Name, Label)
    End Sub
    Private Sub CheckPage(Name As String, Page As FrameworkElement, Label As String, ExpectedHeight As Double)
        If Name = "tasks" Then
            For Each ControlName In {"BtnTaskAll", "BtnTaskRunning", "BtnTaskWaiting", "BtnTaskFailed", "BtnTaskReset"}
                CheckHeight(Page, ControlName, ExpectedHeight, Label)
            Next
            Dim Grid = DirectCast(DirectCast(Page, MyPageRight).Child, Grid)
            Check(Grid.Margin = DirectCast(App.Resources("UltraProPagePadding"), Thickness), Label & ": page padding follows density")
            Dim Search = Named(Of TextBox)(Page, "TextTaskSearch")
            Dim SearchBorder = DirectCast(VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(Search)), Border)
            Check(Math.Abs(SearchBorder.ActualHeight - ExpectedHeight) < 1.1, Label & ": search and reset share action height")
            Dim Stats = DirectCast(Grid.Children(1), Border)
            Check(Stats.Padding = DirectCast(App.Resources("UltraProContentPadding"), Thickness), Label & ": stats padding follows density")
            CheckInside(Page, "TextTaskSearch", Label)
            CheckInside(Page, "PanProTaskEmpty", Label)
            CheckInside(Page, "LabTaskEmptyTitle", Label)
            CheckInside(Page, "LabTaskEmptyDetail", Label)
        ElseIf Name = "mods" Then
            For Each ControlName In {"BtnManageOpen", "BtnManageInstall", "BtnManageDownload", "BtnManageSelectAll", "BtnExportManifest", "BtnProModBatch", "BtnHintDownload", "BtnHintInstall", "BtnHintOpen"}
                CheckHeight(Page, ControlName, ExpectedHeight, Label)
            Next
            Check(TypeOf VisualTreeHelper.GetParent(Named(Of MyButton)(Page, "BtnHintOpen")) Is WrapPanel, Label & ": empty actions use native wrapping")
            Dim Empty = Named(Of MyCard)(Page, "PanEmpty")
            Dim Scroll = Ancestor(Of MyScrollViewer)(Empty)
            If Scroll IsNot Nothing Then
                Empty.Visibility = Visibility.Collapsed
                Dim Binding = System.Windows.Data.BindingOperations.GetBindingExpression(Scroll, UIElement.VisibilityProperty)
                Require(Binding IsNot Nothing, Label & ": empty scroll visibility bound to original card")
                Binding.UpdateTarget()
                Check(Scroll.Visibility = Visibility.Collapsed, Label & ": empty scroll cannot intercept normal list input")
                Empty.Visibility = Visibility.Visible : Binding.UpdateTarget()
            Else
                Check(False, Label & ": empty state provides native vertical scrolling")
            End If
        ElseIf Name = "mods-disabled" Then
            For Each ControlName In {"BtnDownload", "BtnVersion"}
                CheckHeight(Page, ControlName, ExpectedHeight, Label)
            Next
            Check(TypeOf VisualTreeHelper.GetParent(Named(Of MyButton)(Page, "BtnDownload")) Is WrapPanel, Label & ": unavailable actions use native wrapping")
        ElseIf Name = "resources" Then
            For Each ControlName In {"BtnSearchRun", "BtnSearchReset", "BtnSearchInstallModPack"}
                CheckHeight(Page, ControlName, ExpectedHeight, Label)
            Next
            For Each ControlName In {"TextSearchName", "TextSearchVersion", "ComboSearchSource", "ComboSearchTag"}
                CheckInside(Page, ControlName, Label)
            Next
        End If
        For Each Button In Visuals(Of MyButton)(Page).Where(Function(Item) Item.IsVisible)
            For Each ButtonLabel In Visuals(Of TextBlock)(Button)
                Check(ButtonLabel.DesiredSize.Height <= Button.ActualHeight + 1, Label & ": action text is not vertically clipped: " & Button.Name)
            Next
        Next
    End Sub
    Private Sub CheckTaskMinimum()
        For Each Material In {"frost", "graphite"}
            Dim Page = LoadVisual("tasks") : Prepare("tasks", Page)
            Dim Target = Host(Page, 680, 536)
            Try
                For Each Density In {"compact", "comfortable", "spacious"}
                    UltraAppearance.Preview(UltraProDesign.WithPreset(New UltraAppearanceOptions With {.Density = Density}, Material))
                    Pump() : Target.UpdateLayout()
                    Dim Label = "tasks-minimum-" & Material & "-" & Density & "-680x536"
                    Capture(Target, Label & "-header")
                    CheckPage("tasks", Page, Label, If(Density = "compact", 34.0, If(Density = "spacious", 44.0, 38.0)))
                    Capture(Target, Label & "-empty")
                Next
            Finally
                Target.Close() : Pump()
            End Try
        Next
    End Sub
    Private Sub CheckModShortViewport()
        Dim Options = UltraProDesign.WithPreset(New UltraAppearanceOptions With {.Density = "spacious", .HighContrast = True}, "graphite")
        UltraAppearance.Preview(Options)
        Dim Page = LoadVisual("mods") : Prepare("mods", Page)
        Dim Heading = Named(Of TextBlock)(Page, "LabProModsContext")
        Heading.Text = "用于验证窄宽下长实例名称的离线测试实例 · Forge Fabric NeoForge 模组兼容性工作区 · 模组"
        Dim Target = Host(Page, 420, 536)
        Try
            CheckPage("mods", Page, "mods-short-high-contrast-spacious-420x536", 44)
            Check(Heading.TextTrimming = TextTrimming.CharacterEllipsis AndAlso Object.Equals(Heading.ToolTip, Heading.Text), "long instance heading retains its full name in a tooltip")
            Dim Scroll = Ancestor(Of MyScrollViewer)(Named(Of MyCard)(Page, "PanEmpty"))
            Require(Scroll IsNot Nothing AndAlso Scroll.ScrollableHeight > 0, "short Mod viewport exposes native empty-state vertical scrolling")
            Capture(Target, "mods-short-high-contrast-spacious-420x536")
        Finally
            Target.Close() : Pump()
        End Try
    End Sub
    Private Sub CheckCompiledPages()
        ' These are the actual BAML-backed classes. They remain disconnected from
        ' any HwndSource: no Show, Dispatcher frame or business Loaded can occur.
        Detached = True
        Try
            For Each Density In {"compact", "comfortable", "spacious"}
                UltraAppearance.Preview(UltraProDesign.WithPreset(New UltraAppearanceOptions With {.Density = Density}, "graphite"))
                For Each Name In {"tasks", "mods", "mods-disabled", "resources"}
                    Dim Page As FrameworkElement
                    Select Case Name
                        Case "tasks" : Page = New PageSpeedRight
                        Case "mods" : Page = New PageInstanceMod
                        Case "mods-disabled" : Page = New PageInstanceModDisabled
                        Case Else : Page = New PageResource
                    End Select
                    Dim LoadedCount As Integer
                    AddHandler Page.Loaded, Sub() LoadedCount += 1
                    Dim Document As New XmlDocument : Document.Load(Path.Combine(SourceDirectory, Name & ".xaml"))
                    For Each Node As XmlElement In Document.SelectNodes("//*[@*[local-name()='Name']]")
                        Dim ControlName = Node.GetAttribute("Name", XamlNamespace)
                        If ControlName.Length = 0 Then ControlName = Node.GetAttribute("Name")
                        Dim NamedObject = Page.FindName(ControlName)
                        Require(NamedObject IsNot Nothing, Name & ": compiled BAML name resolves: " & ControlName)
                        Dim Flags = BindingFlags.Instance Or BindingFlags.NonPublic Or BindingFlags.Public
                        Dim [Property] = Page.GetType().GetProperty(ControlName, Flags)
                        Dim Field = Page.GetType().GetField(ControlName, Flags)
                        Dim Wired = If([Property] IsNot Nothing, [Property].GetValue(Page, Nothing), If(Field IsNot Nothing, Field.GetValue(Page), Nothing))
                        Check(Object.ReferenceEquals(Wired, NamedObject), Name & ": generated named member matches BAML: " & ControlName)
                    Next
                    Prepare(Name, Page)
                    Dim Sizes As New List(Of Size) From {New Size(420, 800), New Size(760, 800)}
                    If Name = "tasks" Then Sizes.Add(New Size(680, 536))
                    If Name = "mods" Then Sizes.Add(New Size(420, 536))
                    For Each Size In Sizes
                        Page.Measure(Size) : Page.Arrange(New Rect(New Point(), Size)) : Page.UpdateLayout()
                        Dim Height = If(Density = "compact", 34.0, If(Density = "spacious", 44.0, 38.0))
                        CheckPage(Name, Page, "compiled-" & Name & "-" & Density & "-" & Size.Width & "x" & Size.Height, Height)
                    Next
                    Require(LoadedCount = 0 AndAlso Not Page.IsLoaded AndAlso PresentationSource.FromVisual(Page) Is Nothing, Name & ": compiled constructor and layout stayed detached without Loaded")
                    Require(Visuals(Of FrameworkElement)(Page).All(Function(Item) Not Item.IsLoaded), Name & ": no compiled descendant received Loaded")
                    If TypeOf Page Is PageResource Then Require(DirectCast(Page, PageResource).Loader.State.ToString() = "Waiting", "compiled resources did not start a network search")
                Next
            Next
            Require(LocalResourceLoaders.LocalResourceLoader.State.ToString() = "Waiting", "compiled mods did not start an instance scan")
        Finally
            Detached = False
        End Try
    End Sub
    Private Sub Capture(Target As Window, Name As String)
        Target.UpdateLayout() : Pump()
        Dim Width = CInt(Math.Ceiling(Target.ActualWidth)), Height = CInt(Math.Ceiling(Target.ActualHeight))
        Dim Bitmap As New RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32)
        Bitmap.Render(Target)
        Dim Encoder As New PngBitmapEncoder : Encoder.Frames.Add(BitmapFrame.Create(Bitmap))
        Dim DirectoryPath = Path.Combine(OutputDirectory, "screenshots")
        Directory.CreateDirectory(DirectoryPath)
        Using Stream = File.Create(Path.Combine(DirectoryPath, Name & ".png"))
            Encoder.Save(Stream)
        End Using
        Dim Pixels(Width * Height * 4 - 1) As Byte
        Bitmap.CopyPixels(Pixels, Width * 4, 0)
        Dim Low = 255, High = 0
        For Index = 0 To Pixels.Length - 4 Step 316
            Dim Light = (CInt(Pixels(Index)) + CInt(Pixels(Index + 1)) + CInt(Pixels(Index + 2))) \ 3
            Low = Math.Min(Low, Light) : High = Math.Max(High, Light)
        Next
        Require(High - Low >= 20, Name & ": rendered screenshot contains visible content")
    End Sub
    Private Sub Save(Optional ErrorValue As Exception = Nothing)
        Directory.CreateDirectory(OutputDirectory)
        File.WriteAllText(Path.Combine(OutputDirectory, "pro-page-polish.json"), JsonConvert.SerializeObject(New With {
            .status = If(ErrorValue IsNot Nothing, "error", If(Baseline, "baseline", If(Failures.Count = 0, "passed", "failed"))),
            .method = "isolated built base controls/source visual markup; optional real BAML constructors stay detached without Loaded or startup",
            .compiledPages = VerifyCompiledPages,
            .checks = Checks.Count, .failures = Failures, .observations = Observations, .metrics = Metrics,
            .error = If(ErrorValue Is Nothing, Nothing, ErrorValue.ToString())}, Newtonsoft.Json.Formatting.Indented))
    End Sub
    <STAThread>
    Public Function Main(Args As String()) As Integer
        Try
            OutputDirectory = Args(0) : SourceDirectory = Args(1) : Baseline = Args.Length > 2 AndAlso Args(2) = "baseline"
            VerifyCompiledPages = Args.Length > 3 AndAlso Args(3) = "compiled"
            TaskMinimumOnly = Args.Length > 4 AndAlso Args(4) = "minimum"
            CompiledOnly = Args.Length > 4 AndAlso Args(4) = "compiled-only"
            Isolate()
            App = New System.Windows.Application With {.ShutdownMode = ShutdownMode.OnExplicitShutdown}
            Require(App.GetType() Is GetType(System.Windows.Application) AndAlso App.StartupUri Is Nothing, "plain WPF Application; no launcher StartupUri")
            App.Resources = LoadResources()
            UltraMotion.ReducedMotion = True
            If Not TaskMinimumOnly AndAlso Not CompiledOnly Then
            For Each Material In {"frost", "graphite"}
                For Each PageName In {"tasks", "mods", "mods-disabled", "resources"}
                    For Each Width In {420.0, 760.0}
                        Dim Page = LoadVisual(PageName) : Prepare(PageName, Page)
                        Dim Target = Host(Page, Width)
                        Try
                            For Each Density In {"compact", "comfortable", "spacious"}
                                Dim Options = UltraProDesign.WithPreset(New UltraAppearanceOptions With {.Density = Density, .CardOpacity = 1}, Material)
                                UltraAppearance.Preview(Options) : Pump() : Target.UpdateLayout()
                                Dim Label = PageName & "-" & Material & "-" & Density & "-" & Width
                                Dim ActionHeight = If(Density = "compact", 34.0, If(Density = "spacious", 44.0, 38.0))
                                CheckPage(PageName, Page, Label, ActionHeight)
                                If Density = "comfortable" OrElse Width = 420 Then Capture(Target, Label)
                            Next
                        Finally
                            Target.Close() : Pump()
                        End Try
                    Next
                Next
            Next
            End If
            If Not CompiledOnly Then
                CheckTaskMinimum()
                CheckModShortViewport()
            End If
            If VerifyCompiledPages Then CheckCompiledPages()
            Require(App.Windows.Cast(Of Window)().All(Function(Item) Not TypeOf Item Is FormMain), "no FormMain window constructed")
            Save() : App.Shutdown()
            Console.WriteLine(If(Baseline, "BASELINE", "VERIFY") & " page polish: " & Checks.Count & " passed checks; " & Failures.Count & " failed observations.")
            Return If(Baseline OrElse Failures.Count = 0, 0, 1)
        Catch Ex As Exception
            Save(Ex) : Console.Error.WriteLine(Ex.ToString())
            Return 1
        End Try
    End Function
End Module
