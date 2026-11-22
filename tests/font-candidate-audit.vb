Option Infer On
Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.IO
Imports System.Linq
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports Newtonsoft.Json
Imports PCL

Module FontCandidateAudit
    Private ReadOnly Families As New Dictionary(Of String, FontFamily)
    Private ReadOnly Captions As New Dictionary(Of String, String) From {{"native", "Native UI"}, {"noto", "Noto Sans CJK SC Regular"}, {"sarasa-ui", "Sarasa UI SC - original hinted TTF"}}
    Private ReadOnly Sizes As Double() = {11.5, 12, 13, 14}
    Private ReadOnly Weights As FontWeight() = {FontWeights.Normal, FontWeights.SemiBold, FontWeights.Bold}

    Private Function Specimen(Key As String, Dark As Boolean) As StackPanel
        Dim Foreground As Brush = If(Dark, New SolidColorBrush(Color.FromRgb(234, 241, 250)), Brushes.Black)
        Dim Muted As Brush = If(Dark, New SolidColorBrush(Color.FromRgb(175, 189, 208)), Brushes.DimGray)
        Dim Panel As New StackPanel With {.Width = 520, .Height = 650, .Background = If(Dark, New SolidColorBrush(Color.FromRgb(27, 34, 45)), Brushes.White), .UseLayoutRounding = True, .SnapsToDevicePixels = True}
        Dim Body As New StackPanel With {.Margin = New Thickness(20)}
        Panel.Children.Add(Body)
        Body.Children.Add(New TextBlock With {.Text = Captions(Key), .FontFamily = Families("native"), .FontSize = 18, .FontWeight = FontWeights.SemiBold, .Foreground = Foreground, .TextWrapping = TextWrapping.Wrap, .Height = 54})
        Body.Children.Add(New TextBlock With {.Text = "WPF / Display / Auto / 96 DPI - Regular, SemiBold, Bold", .FontFamily = Families("native"), .FontSize = 11.5, .Foreground = Muted, .Margin = New Thickness(0, 0, 0, 22)})
        For Each Size In Sizes
            Body.Children.Add(New TextBlock With {.Text = Size.ToString(Globalization.CultureInfo.InvariantCulture) & " px", .FontFamily = Families("native"), .FontSize = 12, .Foreground = Muted, .Margin = New Thickness(0, 0, 0, 5)})
            For Each Weight In Weights
                Dim Label As New TextBlock With {.Text = "启动当前实例 游戏库 下载资源 PCL Ultra 1.21.4", .FontFamily = Families(Key), .FontSize = Size, .FontWeight = Weight, .Foreground = Foreground, .Margin = New Thickness(0, 0, 0, 7), .UseLayoutRounding = True, .SnapsToDevicePixels = True}
                TextOptions.SetTextFormattingMode(Label, TextFormattingMode.Display)
                TextOptions.SetTextRenderingMode(Label, TextRenderingMode.Auto)
                Body.Children.Add(Label)
            Next
            Body.Children.Add(New Border With {.Height = 12})
        Next
        Return Panel
    End Function

    Private Sub Save(Element As FrameworkElement, Path As String, Width As Integer, Height As Integer)
        Element.Measure(New Size(Width, Height))
        Element.Arrange(New Rect(0, 0, Width, Height))
        Element.UpdateLayout()
        Dim Bitmap As New RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32)
        Bitmap.Render(Element)
        Dim Encoder As New PngBitmapEncoder
        Encoder.Frames.Add(BitmapFrame.Create(Bitmap))
        Using Stream = File.Create(Path)
            Encoder.Save(Stream)
        End Using
        Console.WriteLine("SCREENSHOT=" & Path)
    End Sub

    Private Function Benchmark(Key As String, Index As Integer) As Object
        For Warmup As Integer = 0 To 11
            FontGlyphAssertions.RenderRuns(Families(Key), "启动当前实例 PCL Ultra 1.21.4", 13, Weights(Warmup Mod 3))
        Next
        GC.Collect() : GC.WaitForPendingFinalizers()
        Dim Process = Diagnostics.Process.GetCurrentProcess()
        Process.Refresh()
        Dim CpuStart = Process.TotalProcessorTime
        Dim Watch = Stopwatch.StartNew()
        For Iteration As Integer = 0 To 49
            FontGlyphAssertions.RenderRuns(Families(Key), "启动当前实例 游戏库 下载资源 PCL Ultra 1.21.4", Sizes(Iteration Mod Sizes.Length), Weights(Iteration Mod 3))
        Next
        Watch.Stop() : Process.Refresh()
        Return New With {.font = Key, .order = Index, .iterations = 50, .processCpuMs = (Process.TotalProcessorTime - CpuStart).TotalMilliseconds, .wallMs = Watch.Elapsed.TotalMilliseconds}
    End Function

    <STAThread>
    Sub Main(Args As String())
        Try
            Dim CandidateRoot = Path.GetFullPath(Args(0)) & Path.DirectorySeparatorChar
            Dim Output = Args(1)
            Directory.CreateDirectory(Output)
            Dim App As New System.Windows.Application With {.ShutdownMode = ShutdownMode.OnExplicitShutdown}
            Families.Add("native", UltraTypography.GetBodyFont("system"))
            Families.Add("noto", UltraTypography.GetBodyFont("embedded"))
            Dim Candidate = Fonts.GetFontFamilies(New Uri(CandidateRoot)).FirstOrDefault(Function(Family) Family.FamilyNames.Values.Any(Function(Name) Name.IndexOf("Sarasa UI SC", StringComparison.OrdinalIgnoreCase) >= 0))
            If Candidate Is Nothing Then Throw New Exception("Original Sarasa UI SC family not found in candidate folder")
            Families.Add("sarasa-ui", Candidate)
            Dim Records As New List(Of Object)
            Dim Checks As Integer
            For Each Pair In Families
                For Each Size In Sizes
                    For Each Weight In Weights
                        Dim SampleText = "启动当前实例 游戏库 下载资源 PCL Ultra ABC abc 0123456789 · " & Char.ConvertFromUtf32(&H201C) & "UI" & Char.ConvertFromUtf32(&H201D)
                        For Each Run In FontGlyphAssertions.RenderRuns(Pair.Value, SampleText, Size, Weight)
                            Dim Glyph = Run.GlyphTypeface
                            If Pair.Key = "sarasa-ui" Then
                                If Not Glyph.FontUri.IsFile OrElse Not Path.GetFullPath(Glyph.FontUri.LocalPath).StartsWith(CandidateRoot, StringComparison.OrdinalIgnoreCase) Then Throw New Exception("Sarasa candidate silently fell back to " & Glyph.FontUri.ToString())
                                If Glyph.StyleSimulations <> StyleSimulations.None Then Throw New Exception("Sarasa candidate used synthetic weight")
                                If Glyph.Weight.ToOpenTypeWeight() <> Weight.ToOpenTypeWeight() Then Throw New Exception("Sarasa physical weight mismatch: requested=" & Weight.ToOpenTypeWeight() & "; actual=" & Glyph.Weight.ToOpenTypeWeight() & "; simulation=" & Glyph.StyleSimulations.ToString() & "; font=" & Glyph.FontUri.ToString())
                                If Math.Abs(Glyph.AdvanceWidths(Glyph.CharacterToGlyphMap(105)) - Glyph.AdvanceWidths(Glyph.CharacterToGlyphMap(87))) < 0.01 Then Throw New Exception("Candidate is monospaced rather than UI")
                                Checks += 4
                            End If
                            Records.Add(New With {.font = Pair.Key, .size = Size, .requestedWeight = Weight.ToString(), .actualWeight = Glyph.Weight.ToOpenTypeWeight(), .text = New String(Run.Characters.ToArray()), .family = Glyph.FamilyNames.Values.Distinct().ToArray(), .face = Glyph.FaceNames.Values.Distinct().ToArray(), .uri = Glyph.FontUri.ToString(), .simulation = Glyph.StyleSimulations.ToString(), .embeddingRights = Glyph.EmbeddingRights.ToString()})
                        Next
                    Next
                Next
            Next
            For Each Dark As Boolean In {False, True}
                Dim Suffix = If(Dark, "graphite", "white")
                Dim Comparison As New Grid With {.Width = 1560, .Height = 650}
                Dim Column As Integer
                For Each Key In New String() {"native", "noto", "sarasa-ui"}
                    Comparison.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(520)})
                    Dim Panel = Specimen(Key, Dark)
                    Grid.SetColumn(Panel, Column) : Comparison.Children.Add(Panel)
                    Save(Specimen(Key, Dark), Path.Combine(Output, "font-" & Key & "-" & Suffix & ".png"), 520, 650)
                    Column += 1
                Next
                Save(Comparison, Path.Combine(Output, "font-comparison-" & Suffix & ".png"), 1560, 650)
            Next
            Dim Samples As New List(Of Object)
            If Args.Length > 2 AndAlso Args(2) = "benchmark" Then
                Dim Order As Integer
                For Round As Integer = 1 To 3
                    For Each Key In New String() {"native", "sarasa-ui", "noto", "noto", "sarasa-ui", "native"}
                        Samples.Add(Benchmark(Key, Order)) : Order += 1
                    Next
                Next
            End If
            File.WriteAllText(Path.Combine(Output, "font-candidate-audit.json"), JsonConvert.SerializeObject(New With {.checks = Checks, .glyphRuns = Records, .warmLayoutRenderSamples = Samples, .benchmarkMeaning = "Process CPU and wall time for matched warm WPF layout/RTB batches; not presentation FPS, cold startup, or embedded-resource memory."}, Formatting.Indented))
            Console.WriteLine("PASS candidate audit: " & Checks & " physical Sarasa glyph/weight/proportional checks; samples=" & Samples.Count)
            App.Shutdown()
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
End Module
