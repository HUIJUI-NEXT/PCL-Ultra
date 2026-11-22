Option Infer On
Imports System
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Text
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports Newtonsoft.Json.Linq
Imports PCL

Module FontTypographyTest
    Private Count As Integer
    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New Exception(Message)
        Count += 1
    End Sub

    Private Sub Pump(Milliseconds As Integer)
        Dim Frame As New System.Windows.Threading.DispatcherFrame
        Dim Timer As New System.Windows.Threading.DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(Milliseconds)}
        AddHandler Timer.Tick, Sub()
                                   Timer.Stop()
                                   Frame.Continue = False
                               End Sub
        Timer.Start()
        System.Windows.Threading.Dispatcher.PushFrame(Frame)
    End Sub

    Private Sub RenderSample(Path As String, Family As FontFamily, Caption As String, Mode As TextRenderingMode)
        Dim Root As New StackPanel With {.Width = 600, .Height = 650, .Background = Brushes.White}
        Dim Body As New StackPanel With {.Margin = New Thickness(24)}
        Root.Children.Add(Body)
        Body.Children.Add(New TextBlock With {.Text = Caption, .FontFamily = UltraTypography.GetBodyFont("system"), .FontSize = 20, .FontWeight = FontWeights.SemiBold, .Foreground = Brushes.Black, .Margin = New Thickness(0, 0, 0, 8)})
        Body.Children.Add(New TextBlock With {.Text = "WPF / Display / " & Mode.ToString() & " / 96 DPI / 600 x 650", .FontFamily = UltraTypography.GetBodyFont("system"), .FontSize = 12, .Foreground = Brushes.DimGray, .Margin = New Thickness(0, 0, 0, 22)})
        For Each Size As Double In {11.5, 12, 13, 14, 18}
            Body.Children.Add(New TextBlock With {.Text = Size.ToString(Globalization.CultureInfo.InvariantCulture) & " px - Normal / Semibold", .FontFamily = UltraTypography.GetBodyFont("system"), .FontSize = 12, .Foreground = Brushes.DimGray, .Margin = New Thickness(0, 0, 0, 5)})
            For Each Weight As FontWeight In {FontWeights.Normal, FontWeights.SemiBold}
                Dim Label As New TextBlock With {.Text = "启动当前实例 游戏库 下载资源 PCL Ultra 1.21.4", .FontFamily = Family, .FontSize = Size, .FontWeight = Weight, .Foreground = Brushes.Black, .Margin = New Thickness(0, 0, 0, 6)}
                TextOptions.SetTextFormattingMode(Label, TextFormattingMode.Display)
                TextOptions.SetTextRenderingMode(Label, Mode)
                Body.Children.Add(Label)
            Next
            Body.Children.Add(New Border With {.Height = 13})
        Next
        Root.Measure(New Size(600, 650))
        Root.Arrange(New Rect(0, 0, 600, 650))
        Root.UpdateLayout()
        Dim Bitmap As New RenderTargetBitmap(600, 650, 96, 96, PixelFormats.Pbgra32)
        Bitmap.Render(Root)
        Dim Encoder As New PngBitmapEncoder
        Encoder.Frames.Add(BitmapFrame.Create(Bitmap))
        Using Output = File.Create(Path)
            Encoder.Save(Output)
        End Using
        Console.WriteLine("SCREENSHOT=" & Path)
    End Sub

    <STAThread>
    Sub Main(Args As String())
        Try
            MeloongCore.Main.Init("PCL-Font-Test")
            Dim LocalBase = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
            Dim Config = Path.Combine(MeloongCore.Paths.BaseThenName, "UltraAppearance.json")
            Check(Path.GetFullPath(Config).StartsWith(LocalBase, StringComparison.OrdinalIgnoreCase), "Font test configuration escaped isolated output")
            Directory.CreateDirectory(Path.GetDirectoryName(Config))
            Dim Phase = Args(0)
            If Phase.StartsWith("migration-") OrElse Phase = "explicit-3" Then
                Dim Version = Integer.Parse(Phase.Substring(Phase.LastIndexOf("-"c) + 1))
                Dim Json As New JObject(New JProperty("BodyFont", "embedded"), New JProperty("CardOpacity", 0.41), New JProperty("MaterialPreset", "graphite"), New JProperty("Density", "compact"))
                If Version > 0 Then Json("SchemaVersion") = Version
                File.WriteAllText(Config, Json.ToString(), New UTF8Encoding(False))
            ElseIf Phase <> "read" Then
                If File.Exists(Config) Then File.Delete(Config)
            End If
            Dim Before = If(File.Exists(Config), File.ReadAllBytes(Config), Nothing)
            Dim HadSystemSarasa = Fonts.SystemFontFamilies.Any(Function(Family) Family.Source.IndexOf("Sarasa UI SC", StringComparison.OrdinalIgnoreCase) >= 0)
            Dim App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            GetType(System.Windows.Application).GetField("_startupUri", BindingFlags.Instance Or BindingFlags.NonPublic).SetValue(App, Nothing)
            Dim Startup = App.GetType().GetMethod("Application_Startup", BindingFlags.Instance Or BindingFlags.NonPublic)
            RemoveHandler App.Startup, DirectCast([Delegate].CreateDelegate(GetType(StartupEventHandler), App, Startup), StartupEventHandler)
            If Phase = "default" Then
                Check(New UltraAppearanceOptions().BodyFont = "misans", "New options did not default to MiSans")
                Check(UltraAppearance.Normalize(New UltraAppearanceOptions With {.BodyFont = "unknown"}).BodyFont = "misans", "Unknown font did not normalize to the new default")
                For Each Key As Object In New Object() {GetType(TextBlock), "BasedOnTextBlock", GetType(MyTextBox), GetType(PasswordBox), "UltraProComboBoxStyle"}
                    Dim ResourceStyle = TryCast(App.Resources(Key), Style)
                    Check(ResourceStyle IsNot Nothing, "Expected font/input style missing: " & Key.ToString())
                    Dim Element = DirectCast(Activator.CreateInstance(ResourceStyle.TargetType), FrameworkElement)
                    Element.Style = ResourceStyle
                    Check(TextOptions.GetTextRenderingMode(Element) = TextRenderingMode.ClearType, "Body or input style lost ClearType rendering")
                    Check(TextOptions.GetTextFormattingMode(Element) = TextFormattingMode.Ideal, "Body or input style lost ideal formatting")
                Next
                Count += FontGlyphAssertions.AssertMiSans(App)
                Count += FontGlyphAssertions.AssertOriginalMiSansResources()
                Check(UltraAppearance.Current.BodyFont = "misans", "Missing saved font did not use the new default")
                UltraAppearance.ApplyResources()
                Count += FontGlyphAssertions.AssertMiSans(App)
                Check(Not File.Exists(Config), "First-frame font check wrote configuration")
            ElseIf Phase.StartsWith("migration-") OrElse Phase = "explicit-3" Then
                Dim Options = UltraAppearance.Current
                Check(Options.BodyFont = "embedded", "Loading changed an explicitly stored font choice")
                Check(Options.CardOpacity = 0.41 AndAlso Options.MaterialPreset = "graphite" AndAlso Options.Density = "compact", "Font migration changed unrelated appearance values")
                UltraAppearance.ApplyResources()
                Count += If(Options.BodyFont = "system", FontGlyphAssertions.AssertSystem(App), FontGlyphAssertions.AssertEmbedded(App))
                Dim Preview = Options.Copy()
                Preview.BodyFont = If(Options.BodyFont = "system", "embedded", "system")
                UltraAppearance.Preview(Preview)
                UltraAppearance.RevertPreview()
                Check(UltraAppearance.Current.BodyFont = Options.BodyFont, "Revert discarded migrated font default")
                Check(Before.SequenceEqual(File.ReadAllBytes(Config)), "Reading or previewing migrated font wrote to disk")
            ElseIf Phase = "save" Then
                Check(UltraAppearance.Normalize(New UltraAppearanceOptions With {.BodyFont = "embedded"}).BodyFont = "embedded", "Normalize changed explicit embedded selection")
                For Version As Integer = 0 To 3
                    Dim Json As New JObject(New JProperty("SchemaVersion", Version), New JProperty("BodyFont", "embedded"), New JProperty("CardOpacity", 0.41))
                    Dim Snapshot = Json.DeepClone()
                    Check(UltraAppearance.FromStoredJson(Json).BodyFont = "embedded", "Stored embedded preference was changed")
                    Check(JToken.DeepEquals(Json, Snapshot), "Stored migration mutated input JSON")
                    Json("BodyFont") = "system"
                    Check(UltraAppearance.FromStoredJson(Json).BodyFont = "system", "Stored native preference was changed")
                    Json.Remove("BodyFont")
                    Check(UltraAppearance.FromStoredJson(Json).BodyFont = "misans", "Missing stored font did not use the new default")
                    Json("BodyFont") = "unknown"
                    Check(UltraAppearance.FromStoredJson(Json).BodyFont = "misans", "Unknown stored font did not use the new default")
                    Json("BodyFont") = "sarasa-ui"
                    Check(UltraAppearance.FromStoredJson(Json).BodyFont = "sarasa-ui", "Stored Sarasa preference was changed")
                Next
                For Version As Integer = 1 To 3
                    Dim Json As New JObject(New JProperty("Format", "PCL-Ultra-Appearance"), New JProperty("SchemaVersion", Version), New JProperty("BodyFont", "embedded"))
                    Check(UltraAppearanceScheme.Import(Json.ToString(), Nothing).BodyFont = "embedded", "Explicit imported embedded choice was migrated")
                    Json.Remove("BodyFont")
                    Check(UltraAppearanceScheme.Import(Json.ToString(), Nothing).BodyFont = "misans", "Scheme without font did not use new default")
                Next
                Dim Options As New UltraAppearanceOptions With {.BodyFont = "system", .CardOpacity = 0.47}
                UltraAppearance.Preview(Options)
                Dim Native = App.Resources("UltraBodyFont")
                Count += FontGlyphAssertions.AssertSystem(App)
                FontGlyphAssertions.Describe("AFTER native", DirectCast(Native, FontFamily))
                Options.BodyFont = "embedded"
                UltraAppearance.Preview(Options)
                Dim Embedded = App.Resources("UltraBodyFont")
                Count += FontGlyphAssertions.AssertEmbedded(App)
                Check(DirectCast(Embedded, FontFamily).BaseUri IsNot Nothing, "Embedded family lost pack base URI")
                FontGlyphAssertions.Describe("BEFORE embedded", DirectCast(Embedded, FontFamily))
                Options.CardOpacity = 0.63
                UltraAppearance.Preview(Options)
                Check(Object.ReferenceEquals(Embedded, App.Resources("UltraBodyFont")), "Unchanged embedded family was rebuilt")
                Options.BodyFont = "system"
                UltraAppearance.Preview(Options)
                Check(Object.ReferenceEquals(Native, App.Resources("UltraBodyFont")), "Switching back did not reuse native family")
                Options.BodyFont = "embedded"
                UltraAppearance.Preview(Options)
                Check(Object.ReferenceEquals(Embedded, App.Resources("UltraBodyFont")), "Switching back did not reuse embedded family")
                Count += FontGlyphAssertions.AssertEmbedded(App)
                Options.BodyFont = "system"
                UltraAppearance.Preview(Options)
                Check(Not File.Exists(Config), "Font preview wrote config before explicit editor change or save")
                Dim Editor As New UltraAppearanceEditor
                Dim EditorWindow As New Window With {.Width = 600, .Height = 700, .Content = Editor, .WindowStyle = WindowStyle.None, .ShowInTaskbar = False, .Left = -10000, .Top = -10000}
                EditorWindow.Show()
                Pump(35)
                Check(Editor.IsLoaded, "Font editor fixture did not become genuinely loaded")
                Dim Combo = DirectCast(Editor.GetType().GetField("BodyFont", BindingFlags.Instance Or BindingFlags.NonPublic).GetValue(Editor), ComboBox)
                Check(Combo.SelectedIndex = 2, "Editor native font key was mapped to wrong option")
                Combo.SelectedIndex = 3
                Check(UltraAppearance.Current.BodyFont = "embedded", "Editor embedded option did not map to embedded key")
                Count += FontGlyphAssertions.AssertEmbedded(App)
                Combo.SelectedIndex = 1
                Check(UltraAppearance.Current.BodyFont = "sarasa-ui", "Editor Sarasa option did not map to Sarasa key")
                Count += FontGlyphAssertions.AssertSarasa(App)
                Dim Sarasa = DirectCast(App.Resources("UltraBodyFont"), FontFamily)
                Editor.GetType().GetMethod("UndoSession", BindingFlags.Instance Or BindingFlags.NonPublic).Invoke(Editor, Nothing)
                Check(UltraAppearance.Current.BodyFont = "system" AndAlso Combo.SelectedIndex = 2, "Editor session undo did not restore stored native font choice")
                Combo.SelectedIndex = 2
                Check(UltraAppearance.Current.BodyFont = "system", "Editor native option did not map to system key")
                EditorWindow.Close()
                Pump(20)
                Check(JObject.Parse(File.ReadAllText(Config)).Value(Of String)("BodyFont") = "system", "Editor font choice did not persist on unload")
                If Args.Length > 1 AndAlso Args(1) <> "" Then
                    Directory.CreateDirectory(Args(1))
                    RenderSample(Path.Combine(Args(1), "font-before-96.png"), DirectCast(Embedded, FontFamily), "Before - embedded Noto Sans CJK SC", TextRenderingMode.Grayscale)
                    RenderSample(Path.Combine(Args(1), "font-native-96.png"), DirectCast(Native, FontFamily), "Native UI option - Segoe UI + YaHei UI", TextRenderingMode.Auto)
                    RenderSample(Path.Combine(Args(1), "font-after-96.png"), Sarasa, "After - Sarasa UI SC (three real weights)", TextRenderingMode.Auto)
                End If
                UltraAppearance.Save(Options)
                Check(CInt(JObject.Parse(File.ReadAllText(Config))("SchemaVersion")) = 3, "Explicit save did not write schema 3")
                Check(JObject.Parse(UltraAppearanceScheme.Export(Options)).Value(Of Integer)("SchemaVersion") = 3, "Export did not use current schema")
                Dim Persisted = File.ReadAllBytes(Config)
                Options.BodyFont = "sarasa-ui"
                UltraAppearance.Preview(Options)
                UltraAppearance.RevertPreview()
                Check(UltraAppearance.Current.BodyFont = "system" AndAlso Object.ReferenceEquals(Native, App.Resources("UltraBodyFont")), "Preview revert did not restore cached native font")
                Check(Persisted.SequenceEqual(File.ReadAllBytes(Config)), "Font preview/revert changed saved bytes")
            ElseIf Phase = "read" Then
                Check(UltraAppearance.Current.BodyFont = "system" AndAlso UltraAppearance.Current.CardOpacity = 0.63, "Native font did not survive process restart")
                UltraAppearance.ApplyResources()
                Count += FontGlyphAssertions.AssertSystem(App)
                Check(Before.SequenceEqual(File.ReadAllBytes(Config)), "Restart font read modified config")
            Else
                Throw New ArgumentException("Unknown font test phase")
            End If
            Check(Fonts.SystemFontFamilies.Any(Function(Family) Family.Source.IndexOf("Sarasa UI SC", StringComparison.OrdinalIgnoreCase) >= 0) = HadSystemSarasa, "Embedded font use changed installed system font collection")
            Console.WriteLine("PASS typography " & Phase & ": " & Count & " assertions")
            App.Shutdown()
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
End Module
