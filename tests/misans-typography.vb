Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Text
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports MeloongCore
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq
Imports PCL

'No Window, Show, DispatcherFrame or Application.Run: glyph drawing is offscreen only.
Module MiSansTypographyHeadless
    Private ReadOnly Checks As New List(Of String)
    Private ReadOnly Flags As BindingFlags=BindingFlags.Instance Or BindingFlags.NonPublic
    Private App As PCL.Application
    Private ConfigPath As String, Phase As String, Output As String
    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New InvalidOperationException(Message)
        Checks.Add(Message)
    End Sub
    Private Function HashFile(FilePath As String) As String
        Using Stream=File.OpenRead(FilePath), Hash=Security.Cryptography.SHA256.Create()
            Return BitConverter.ToString(Hash.ComputeHash(Stream)).Replace("-","")
        End Using
    End Function
    Private Sub WriteResult(Optional Failure As Exception=Nothing)
        Dim Binary=GetType(UltraTypography).Assembly.Location
        File.WriteAllText(Path.Combine(Output,Phase & ".json"),JsonConvert.SerializeObject(New With {.status=If(Failure Is Nothing,"passed","failed"),.phase=Phase,.headless=True,.count=Checks.Count,.checks=Checks,.launcherSha256=HashFile(Binary),.failure=If(Failure Is Nothing,Nothing,Failure.ToString())},Formatting.Indented),New UTF8Encoding(False))
    End Sub
    Private Sub AssertNoWindows()
        Check(App.Windows.Count=0 AndAlso ModMain.FrmMain Is Nothing,"no WPF Window or launcher FormMain was created")
        Check(Process.GetCurrentProcess().MainWindowHandle=IntPtr.Zero,"process has no native main window")
    End Sub
    <STAThread>
    Sub Main(Args As String())
        Try
            Phase=Args(0) : Output=Args(1) : Directory.CreateDirectory(Output)
            MeloongCore.Main.Init("PCL-MiSans-Headless-Fixture")
            Dim Base=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
            ConfigPath=Path.Combine(Paths.BaseThenName,"UltraAppearance.json")
            Check(Path.GetFullPath(ConfigPath).StartsWith(Base,StringComparison.OrdinalIgnoreCase),"all configuration remains inside unique D-drive fixture")
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath))
            ConfigProviders.Default=New JsonConfigProvider(Path.Combine(Paths.BaseThenName,"fixture-settings.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source=Settings.Sources.Instance Then Continue For
                Entry.Source=Settings.Sources.Normal : Entry.Encrypted=False : Entry.OnChanged=Nothing
                Entry.Set(Entry.DefaultValue,Nothing)
            Next
            If Phase="default" AndAlso File.Exists(ConfigPath) Then Throw New InvalidOperationException("Default phase requires a fresh fixture")
            App=DirectCast(Activator.CreateInstance(GetType(PCL.Application),True),PCL.Application)
            App.InitializeComponent()
            GetType(System.Windows.Application).GetField("_startupUri",Flags).SetValue(App,Nothing)
            RemoveHandler App.Startup,DirectCast([Delegate].CreateDelegate(GetType(StartupEventHandler),App,App.GetType().GetMethod("Application_Startup",Flags)),StartupEventHandler)
            RemoveHandler App.DispatcherUnhandledException,DirectCast([Delegate].CreateDelegate(GetType(System.Windows.Threading.DispatcherUnhandledExceptionEventHandler),App,App.GetType().GetMethod("Application_DispatcherUnhandledException",Flags)),System.Windows.Threading.DispatcherUnhandledExceptionEventHandler)
            AssertNoWindows()
            Select Case Phase
                Case "default" : CheckDefault()
                Case "pure" : CheckPureFunctions()
                Case "editor" : CheckDetachedEditor()
                Case Else
                    If Phase.StartsWith("save-",StringComparison.Ordinal) Then
                        SavePreference(Phase.Substring(5))
                    ElseIf Phase.StartsWith("read-",StringComparison.Ordinal) Then
                        ReadPreference(Phase.Substring(5))
                    Else
                        Throw New ArgumentException("Unknown headless phase")
                    End If
            End Select
            AssertNoWindows() : WriteResult()
            Console.WriteLine("PASS MiSans headless " & Phase & ": " & Checks.Count & " checks")
            App.Shutdown()
        Catch ex As Exception
            If Output IsNot Nothing AndAlso Phase IsNot Nothing Then WriteResult(ex)
            Console.Error.WriteLine(ex.ToString()) : Environment.ExitCode=1
        End Try
    End Sub
    Private Sub CheckDefault()
        Check(UltraTypography.DefaultBodyFontKey="misans" AndAlso New UltraAppearanceOptions().BodyFont="misans","new installs default to misans")
        Check(UltraAppearance.SchemaVersion=3,"font addition keeps schema 3")
        Check(DirectCast(App.Resources("UltraBodyFont"),FontFamily).Source=UltraTypography.MiSansFontSource,"initial compiled BAML body resource is MiSans before applying preferences")
        Check(UltraAppearance.Current.BodyFont="misans","missing saved font loads MiSans")
        Dim NativeTextBoxStyle=TryCast(App.Resources(GetType(TextBox)),Style)
        Check(NativeTextBoxStyle IsNot Nothing,"native TextBox has a shared font/rendering style")
        Dim NativeTextBox=DirectCast(Activator.CreateInstance(GetType(TextBox)),TextBox)
        NativeTextBox.Style=NativeTextBoxStyle
        Check(NativeTextBox.FontFamily.Source=UltraTypography.MiSansFontSource,"native TextBox resolves the global MiSans resource")
        Check(TextOptions.GetTextFormattingMode(NativeTextBox)=TextFormattingMode.Ideal AndAlso TextOptions.GetTextRenderingMode(NativeTextBox)=TextRenderingMode.ClearType,"native TextBox uses Ideal formatting and ClearType rendering")
        Check(NativeTextBox.UseLayoutRounding AndAlso NativeTextBox.SnapsToDevicePixels,"native TextBox enables layout rounding and pixel snapping")
        UltraAppearance.ApplyResources()
        Check(Object.ReferenceEquals(App.Resources("UltraBodyFont"),UltraTypography.GetBodyFont("misans")),"body resource uses cached MiSans family")
        Checks.AddRange(Enumerable.Repeat("MiSans packaged glyph family/physical weight/simulation assertions",FontGlyphAssertions.AssertMiSans(App)))
        Checks.AddRange(Enumerable.Repeat("MiSans original packaged resource SHA assertions",FontGlyphAssertions.AssertOriginalMiSansResources()))
        Checks.AddRange(Enumerable.Repeat("retained Sarasa original resource SHA assertions",FontGlyphAssertions.AssertOriginalSarasaResources()))
        Check(Not File.Exists(ConfigPath),"reading/applying first-frame font does not save preferences")
    End Sub
    Private Sub CheckPureFunctions()
        For Each Key As String In New String(){"misans","system","embedded","sarasa-ui"}
            Check(UltraAppearance.Normalize(New UltraAppearanceOptions With {.BodyFont=Key}).BodyFont=Key,"normalize preserves explicit " & Key)
            Check(Object.ReferenceEquals(UltraTypography.GetBodyFont(Key),UltraTypography.GetBodyFont(Key)),"family cache remains stable for " & Key)
        Next
        For Each Invalid As String In New String(){Nothing,"","unknown-font"}
            Check(UltraAppearance.Normalize(New UltraAppearanceOptions With {.BodyFont=Invalid}).BodyFont="misans","invalid stored key normalizes to MiSans")
            Check(Object.ReferenceEquals(UltraTypography.GetBodyFont(Invalid),UltraTypography.GetBodyFont("misans")),"unknown helper key returns default MiSans family")
        Next
        For Version=0 To 3
            For Each Key As String In New String(){"misans","system","embedded","sarasa-ui",Nothing,"unknown-font"}
                Dim Json As New JObject(New JProperty("CardOpacity",0.41),New JProperty("TitleOpacity",0.83),New JProperty("CardShadow",0.38),New JProperty("CardBorder",0.73),New JProperty("MaterialPreset","graphite"),New JProperty("Density","compact"),New JProperty("CustomAccent","#123456"))
                If Version>0 Then Json("SchemaVersion")=Version
                If Key IsNot Nothing Then Json("BodyFont")=Key
                Dim Before=Json.DeepClone()
                Dim Value=UltraAppearance.FromStoredJson(Json)
                Dim Expected=If(Key Is Nothing OrElse Key="unknown-font","misans",Key)
                Check(Value.BodyFont=Expected,"schema " & Version & " preserves/falls back correctly for " & If(Key,"missing"))
                Check(Value.CardOpacity=0.41 AndAlso Value.TitleOpacity=0.83 AndAlso Value.CardShadow=0.38 AndAlso Value.CardBorder=0.73 AndAlso Value.MaterialPreset="graphite" AndAlso Value.Density="compact" AndAlso Value.CustomAccent="#123456","font migration preserves unrelated fields")
                Check(JToken.DeepEquals(Before,Json),"font migration leaves input JSON unchanged")
            Next
        Next
        For Version=1 To 3
            For Each Key As String In New String(){"misans","system","embedded","sarasa-ui",Nothing}
                Dim Json As New JObject(New JProperty("Format","PCL-Ultra-Appearance"),New JProperty("SchemaVersion",Version),New JProperty("CardOpacity",0.57))
                If Key IsNot Nothing Then Json("BodyFont")=Key
                Dim Imported=UltraAppearanceScheme.Import(Json.ToString(),New UltraAppearanceOptions With {.WallpaperPath="fixture-only.png"})
                Check(Imported.BodyFont=If(Key,"misans") AndAlso Imported.CardOpacity=0.57 AndAlso Imported.WallpaperPath="fixture-only.png","scheme " & Version & " retains explicit font and unrelated values")
                Dim Exported=JObject.Parse(UltraAppearanceScheme.Export(Imported))
                Check(Exported.Value(Of String)("BodyFont")=If(Key,"misans") AndAlso Exported.Value(Of Integer)("SchemaVersion")=3 AndAlso Exported("WallpaperPath") Is Nothing,"scheme export preserves font/schema and path boundary")
            Next
        Next
        Check(Not File.Exists(ConfigPath),"pure migration/import/export checks never save preferences")
    End Sub
    Private Sub CheckDetachedEditor()
        Dim Before As Byte()=If(File.Exists(ConfigPath),File.ReadAllBytes(ConfigPath),Nothing)
        Dim Options As New UltraAppearanceOptions With {.BodyFont="system",.CardOpacity=0.42,.MaterialPreset="graphite",.Density="spacious"}
        UltraAppearance.Preview(Options)
        Dim Editor As New UltraAppearanceEditor
        Check(Not Editor.IsLoaded,"editor remains detached and never Loaded")
        Editor.GetType().GetMethod("LoadValues",Flags).Invoke(Editor,Nothing)
        Dim Combo=DirectCast(Editor.GetType().GetField("BodyFont",Flags).GetValue(Editor),ComboBox)
        Dim Keys=DirectCast(Editor.GetType().GetField("FontKeys",BindingFlags.Static Or BindingFlags.NonPublic).GetValue(Nothing),String())
        Check(Keys.SequenceEqual(New String(){"misans","sarasa-ui","system","embedded"}) AndAlso Combo.Items.Count=4,"editor presents MiSans first and retains the three previous choices")
        Check(Combo.Items(0).ToString().Contains("MiSans") AndAlso Combo.SelectedIndex=2,"editor default label and existing system selection map correctly")
        For Index=0 To Keys.Length-1
            Combo.SelectedIndex=Index
            Editor.GetType().GetMethod("ReadControls",Flags).Invoke(Editor,Nothing)
            Dim Draft=DirectCast(Editor.GetType().GetField("Draft",Flags).GetValue(Editor),UltraAppearanceOptions)
            Check(Draft.BodyFont=Keys(Index),"detached editor key mapping: " & Keys(Index))
            Check(Draft.CardOpacity=0.42 AndAlso Draft.MaterialPreset="graphite" AndAlso Draft.Density="spacious","font choice retains unrelated editor fields")
        Next
        Check(UltraAppearance.Current.BodyFont="system","detached selector events do not preview/save settings")
        Check(If(Before Is Nothing,Not File.Exists(ConfigPath),File.Exists(ConfigPath) AndAlso Before.SequenceEqual(File.ReadAllBytes(ConfigPath))),"detached editor never changes persisted bytes")
        UltraAppearance.RevertPreview()
    End Sub
    Private Sub SavePreference(Key As String)
        Dim Value As New UltraAppearanceOptions With {.BodyFont=Key,.CardOpacity=0.43,.TitleOpacity=0.87,.MaterialPreset="graphite",.Density="spacious",.CustomAccent="#123456"}
        UltraAppearance.Save(Value)
        Dim Saved=JObject.Parse(File.ReadAllText(ConfigPath))
        Check(Saved.Value(Of String)("BodyFont")=Key AndAlso Saved.Value(Of Integer)("SchemaVersion")=3,"explicit save retains " & Key & " at schema 3")
        Check(UltraAppearance.Current.CardOpacity=0.43 AndAlso UltraAppearance.Current.TitleOpacity=0.87 AndAlso UltraAppearance.Current.MaterialPreset="graphite" AndAlso UltraAppearance.Current.Density="spacious","saving font preserves unrelated values")
    End Sub
    Private Sub ReadPreference(Key As String)
        Dim Before=File.ReadAllBytes(ConfigPath)
        Dim Value=UltraAppearance.Current
        Check(Value.BodyFont=Key AndAlso Value.CardOpacity=0.43 AndAlso Value.TitleOpacity=0.87 AndAlso Value.MaterialPreset="graphite" AndAlso Value.Density="spacious" AndAlso Value.CustomAccent="#123456","independent process reload retains " & Key & " and unrelated values")
        UltraAppearance.ApplyResources()
        Check(Object.ReferenceEquals(App.Resources("UltraBodyFont"),UltraTypography.GetBodyFont(Key)),"restart applies cached " & Key & " family")
        Dim Count As Integer
        Select Case Key
            Case "misans" : Count=FontGlyphAssertions.AssertMiSans(App)
            Case "sarasa-ui" : Count=FontGlyphAssertions.AssertSarasa(App)
            Case "embedded" : Count=FontGlyphAssertions.AssertEmbedded(App)
            Case "system" : Count=FontGlyphAssertions.AssertSystem(App)
        End Select
        Checks.AddRange(Enumerable.Repeat("restart actual packaged/native glyph assertions: " & Key,Count))
        Check(Before.SequenceEqual(File.ReadAllBytes(ConfigPath)),"restart font read does not rewrite saved bytes")
    End Sub
End Module
