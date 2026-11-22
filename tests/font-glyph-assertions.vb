Option Infer On
Imports System
Imports System.Collections.Generic
Imports System.Linq
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Markup
Imports System.Windows.Media
Imports System.Windows.Media.Imaging

Public Module FontGlyphAssertions
    Public Function RenderRuns(Family As FontFamily, Text As String, Size As Double, Weight As FontWeight) As List(Of GlyphRun)
        Dim Label As New TextBlock With {.Text = Text, .FontFamily = Family, .FontSize = Size, .FontWeight = Weight, .Language = XmlLanguage.GetLanguage("zh-CN"), .Foreground = Brushes.Black, .UseLayoutRounding = True, .SnapsToDevicePixels = True}
        TextOptions.SetTextFormattingMode(Label, TextFormattingMode.Display)
        TextOptions.SetTextRenderingMode(Label, TextRenderingMode.Auto)
        Label.Measure(New Size(1400, 100))
        Label.Arrange(New Rect(0, 0, 1400, 100))
        Label.UpdateLayout()
        Dim Bitmap As New RenderTargetBitmap(1400, 100, 96, 96, PixelFormats.Pbgra32)
        Bitmap.Render(Label)
        Dim Result As New List(Of GlyphRun)
        Collect(VisualTreeHelper.GetDrawing(Label), Result)
        If Result.Count = 0 Then Throw New Exception("TextBlock rendered no glyph runs")
        Return Result
    End Function

    Private Sub Collect(Drawing As Drawing, Result As List(Of GlyphRun))
        Dim Text = TryCast(Drawing, GlyphRunDrawing)
        If Text IsNot Nothing Then Result.Add(Text.GlyphRun)
        Dim Group = TryCast(Drawing, DrawingGroup)
        If Group IsNot Nothing Then
            For Each Child In Group.Children
                Collect(Child, Result)
            Next
        End If
    End Sub

    Public Function AssertSystem(App As Application) As Integer
        Dim Count As Integer
        Dim Family = DirectCast(App.Resources("UltraBodyFont"), FontFamily)
        For Each Size As Double In {11.5, 12, 13, 14}
            For Each Weight As FontWeight In {FontWeights.Normal, FontWeights.SemiBold}
                For Each Chinese As Boolean In {True, False}
                    For Each Run In RenderRuns(Family, If(Chinese, "启动当前实例游戏库下载资源", "PCL Ultra Fabric 1.21.4 ABC abc 0123456789"), Size, Weight)
                        Dim Names = String.Join(";", Run.GlyphTypeface.FamilyNames.Values)
                        Dim Correct = If(Chinese, Names.Contains("Microsoft YaHei UI"), Names.Contains("Segoe UI"))
                        If Not Correct Then Throw New Exception("Unexpected actual native glyph family: " & Names & " " & Run.GlyphTypeface.FontUri.ToString())
                        Dim Uri = Run.GlyphTypeface.FontUri.ToString().ToLowerInvariant()
                        Dim CorrectFile = If(Chinese, Uri.Contains("/msyh.ttc") OrElse Uri.Contains("/msyhbd.ttc"), Uri.Contains("/seguivar.ttf") OrElse Uri.Contains("/segoeui.ttf") OrElse Uri.Contains("/seguisb.ttf"))
                        If Not Run.GlyphTypeface.FontUri.IsFile OrElse Not CorrectFile Then Throw New Exception("Native UI glyph came from unexpected file: " & Uri)
                        If Run.GlyphTypeface.StyleSimulations <> StyleSimulations.None Then Throw New Exception("Native UI text used simulated weight: " & Names)
                        Count += 3
                    Next
                Next
            Next
        Next
        Return Count
    End Function

    Public Function AssertEmbedded(App As Application) As Integer
        Dim Count As Integer
        Dim Family = DirectCast(App.Resources("UltraBodyFont"), FontFamily)
        For Each Size As Double In {11.5, 12, 13, 14}
            For Each Text As String In {"启动当前实例游戏库下载资源", "PCL Ultra Fabric 1.21.4 ABC abc 0123456789"}
                For Each Run In RenderRuns(Family, Text, Size, FontWeights.Normal)
                    If Not Run.GlyphTypeface.FamilyNames.Values.Any(Function(Name) Name.Contains("Noto Sans CJK SC")) Then Throw New Exception("Embedded setting silently fell back to " & Run.GlyphTypeface.FontUri.ToString())
                    If Not Run.GlyphTypeface.FontUri.ToString().ToLowerInvariant().Contains("notosanscjksc-regular.otf") Then Throw New Exception("Embedded setting did not render packaged font")
                    If Run.GlyphTypeface.StyleSimulations <> StyleSimulations.None Then Throw New Exception("Embedded Regular unexpectedly used simulated weight")
                    Count += 3
                Next
            Next
        Next
        Return Count
    End Function

    Public Function AssertSarasa(App As Application) As Integer
        Dim Count As Integer
        Dim Family = DirectCast(App.Resources("UltraBodyFont"), FontFamily)
        For Each Size As Double In {11.5, 12, 13, 14}
            For Each Weight As FontWeight In {FontWeights.Normal, FontWeights.SemiBold, FontWeights.Bold}
                Dim Face = If(Weight = FontWeights.Normal, "Regular", If(Weight = FontWeights.SemiBold, "SemiBold", "Bold"))
                For Each Text As String In {"启动当前实例游戏库下载资源", "PCL Ultra Fabric 1.21.4 ABC abc 0123456789"}
                    For Each Run In RenderRuns(Family, Text, Size, Weight)
                        Dim Glyph = Run.GlyphTypeface
                        If Not Glyph.FamilyNames.Values.Any(Function(Name) Name.IndexOf("Sarasa UI SC", StringComparison.OrdinalIgnoreCase) >= 0) Then Throw New Exception("Sarasa body silently fell back to " & Glyph.FontUri.ToString())
                        If Not Glyph.FontUri.ToString().ToLowerInvariant().Contains("/resources/fonts/sarasa/sarasauisc-" & Face.ToLowerInvariant() & ".ttf") OrElse Glyph.FontUri.Scheme <> "pack" Then Throw New Exception("Sarasa did not render the original packaged physical weight")
                        If Glyph.Weight.ToOpenTypeWeight() <> Weight.ToOpenTypeWeight() OrElse Glyph.StyleSimulations <> StyleSimulations.None Then Throw New Exception("Sarasa used substituted or simulated weight")
                        Count += 3
                    Next
                Next
            Next
        Next
        Return Count
    End Function

    Public Function AssertMiSans(App As Application) As Integer
        Dim Count As Integer
        Dim Family = DirectCast(App.Resources("UltraBodyFont"), FontFamily)
        For Each Size As Double In {11.5, 12, 13, 14}
            For Each Weight As FontWeight In {FontWeights.Normal, FontWeights.SemiBold, FontWeights.Bold}
                For Each Text As String In {"启动当前实例游戏库下载资源", "PCL Ultra Fabric 1.21.4 ABC abc 0123456789"}
                    For Each Run In RenderRuns(Family, Text, Size, Weight)
                        Dim Glyph = Run.GlyphTypeface
                        Dim Names = String.Join(";", Glyph.FamilyNames.Values)
                        Dim Uri = Glyph.FontUri.ToString()
                        If Names.IndexOf("MiSans", StringComparison.OrdinalIgnoreCase) < 0 Then Throw New Exception("MiSans body silently fell back to " & Uri & " (" & Names & ")")
                        If Glyph.FontUri.Scheme <> "pack" OrElse Not Uri.IndexOf("/resources/fonts/misans/", StringComparison.OrdinalIgnoreCase) >= 0 Then Throw New Exception("MiSans text did not render a packaged face: " & Uri)
                        If Not System.Text.RegularExpressions.Regex.IsMatch(Uri, "MiSans-(Regular|Medium|Demibold|Bold)\.ttf", System.Text.RegularExpressions.RegexOptions.IgnoreCase) Then Throw New Exception("Unexpected MiSans source face: " & Uri)
                        If Glyph.StyleSimulations <> StyleSimulations.None Then Throw New Exception("MiSans used a simulated font style: " & Uri)
                        Console.WriteLine("MISANS_GLYPH size=" & Size.ToString(Globalization.CultureInfo.InvariantCulture) & " requested=" & Weight.ToString() & " actual=" & Uri & " weight=" & Glyph.Weight.ToOpenTypeWeight().ToString(Globalization.CultureInfo.InvariantCulture))
                        Count += 1
                    Next
                Next
            Next
        Next
        Return Count
    End Function

    Public Function AssertOriginalMiSansResources() As Integer
        Dim Files As New Dictionary(Of String, String) From {
            {"MiSans-Regular.ttf", "9c120f0a849bc0aa5048daae2a3c0f6eecd828b5b33fce682a9622833f5feea6"},
            {"MiSans-Medium.ttf", "b03e98374e971594b0b7a9706d0704241f76e1b88556cdda79c5039ef8a638d1"},
            {"MiSans-Demibold.ttf", "209bc982dda59dc05f6dda1c6145b91dea8fd24a28f903fe7f009313b06dc8e3"},
            {"MiSans-Bold.ttf", "d0c1d327952ed935e86fb78a97a6c182b44f2c2b08777326786b1f8b26d1fe1e"}}
        For Each File In Files
            Dim Resource = Application.GetResourceStream(New Uri("pack://application:,,,/PCL Ultra;component/Resources/Fonts/MiSans/" & File.Key))
            If Resource Is Nothing Then Throw New Exception("Original packaged MiSans file is missing: " & File.Key)
            Using Stream = Resource.Stream, Hash = System.Security.Cryptography.SHA256.Create()
                Dim Actual = BitConverter.ToString(Hash.ComputeHash(Stream)).Replace("-", "").ToLowerInvariant()
                If Actual <> File.Value Then Throw New Exception("Packaged MiSans bytes differ from reviewed official original: " & File.Key)
                Console.WriteLine("RESOURCE " & File.Key & " sha256=" & Actual)
            End Using
        Next
        Return Files.Count
    End Function

    Public Function AssertOriginalSarasaResources() As Integer
        Dim Files As New Dictionary(Of String, String) From {
            {"SarasaUiSC-Regular.ttf", "a50953ae631ba84ca5902b1c46463ce83068a37ea721131c025136e59174b68f"},
            {"SarasaUiSC-SemiBold.ttf", "608443658d77bc8eb41fdb42db1cbdfadc46392a32aa6b75c575a7c8135dbc5c"},
            {"SarasaUiSC-Bold.ttf", "d1e3628a5d78a2b15c8b4f361872cb2ec7df3f73bd14aabb1565a817684596ad"}}
        For Each File In Files
            Dim Resource = Application.GetResourceStream(New Uri("pack://application:,,,/PCL Ultra;component/Resources/Fonts/Sarasa/" & File.Key))
            If Resource Is Nothing Then Throw New Exception("Original packaged Sarasa file is missing")
            Using Stream = Resource.Stream, Hash = System.Security.Cryptography.SHA256.Create()
                Dim Actual = BitConverter.ToString(Hash.ComputeHash(Stream)).Replace("-", "").ToLowerInvariant()
                If Actual <> File.Value Then Throw New Exception("Packaged Sarasa bytes differ from official original: " & File.Key)
                Console.WriteLine("RESOURCE " & File.Key & " sha256=" & Actual)
            End Using
        Next
        Return Files.Count
    End Function

    Public Sub Describe(Label As String, Family As FontFamily)
        For Each Weight As FontWeight In {FontWeights.Normal, FontWeights.SemiBold}
            For Each Run In RenderRuns(Family, "启动游戏库 PCL Ultra 1.21.4", 13, Weight)
                Console.WriteLine("GLYPH " & Label & " " & Weight.ToString() & " | " & New String(Run.Characters.ToArray()) & " | " & Run.GlyphTypeface.FontUri.ToString() & " | " & Run.GlyphTypeface.StyleSimulations.ToString())
            Next
        Next
    End Sub
End Module
