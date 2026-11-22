Imports System
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Interop
Imports MeloongCore
Imports PCL

Module ProCommandCenterTest
    Private Count As Integer
    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New Exception(Message)
        Count += 1
    End Sub
    <STAThread>
    Sub Main()
        Try
            MeloongCore.Main.Init("PCL-Pro-Command-Test")
            Check(Path.GetFullPath(Paths.BaseThenName).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), StringComparison.OrdinalIgnoreCase), "Config escaped isolated test directory")
            Dim App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            UltraMotion.ReducedMotion = True
            Check(UltraProCommandPalette.Commands.Length = 35, "Expected complete command catalog")
            Check(UltraProCommandPalette.Commands.Select(Function(c) c.Id).Distinct().Count() = 35, "Duplicate command IDs")
            Check(UltraProCommandPalette.Search("LiBrArY").Single().Id = "library", "Case insensitive search")
            Check(UltraProCommandPalette.Search("material frost").Single().Id = "frost", "Multi-term intersection")
            Check(UltraProCommandPalette.Search("游戏库").Any(Function(c) c.Id = "library"), "Chinese search")
            Check(Not UltraProCommandPalette.Search("no-such-command-fixture").Any(), "Search empty result")
            Check(UltraProCommandPalette.Search("", {"graphite", "library"}).Take(2).Select(Function(c) c.Id).SequenceEqual({"graphite", "library"}), "Recent command order")
            Dim Flags = BindingFlags.Instance Or BindingFlags.NonPublic
            For Each Material In {"frost", "porcelain", "graphite"}
                UltraAppearance.Preview(UltraProDesign.WithPreset(UltraAppearance.Current, Material))
                For Each Viewport As Size In {New Size(420, 480), New Size(860, 444), New Size(1180, 700)}
                    Dim Palette As New UltraProCommandPalette
                    Palette.ShowPalette()
                    Palette.Measure(Viewport) : Palette.Arrange(New Rect(New Point(0, 0), Viewport)) : Palette.UpdateLayout()
                    Dim Card = DirectCast(Palette.GetType().GetField("Card", Flags).GetValue(Palette), Border)
                    Dim Bounds = Card.TransformToAncestor(Palette).TransformBounds(New Rect(0, 0, Card.ActualWidth, Card.ActualHeight))
                    Check(Bounds.Left >= 0 AndAlso Bounds.Right <= Viewport.Width + 1, "Palette horizontal clipping " & Material)
                    Check(Bounds.Top >= 0 AndAlso Bounds.Bottom <= Viewport.Height + 1, "Palette vertical clipping " & Material)
                    Palette.HidePalette()
                Next
            Next
            Dim Subject As New UltraProCommandPalette
            Dim Input = DirectCast(Subject.GetType().GetField("SearchInput", Flags).GetValue(Subject), TextBox)
            Dim Results = DirectCast(Subject.GetType().GetField("Results", Flags).GetValue(Subject), ListBox)
            Dim Invoked As Integer = 0
            Dim LastId As String = Nothing
            AddHandler Subject.CommandInvoked, Sub(sender, e)
                                                   Invoked += 1 : LastId = e.CommandId
                                               End Sub
            Subject.ShowPalette()
            Input.Text = "no-such-command-fixture"
            Subject.GetType().GetMethod("InvokeSelected", Flags).Invoke(Subject, Nothing)
            Check(Invoked = 0 AndAlso Subject.IsOpen, "Empty result unexpectedly executed or closed")
            Input.Text = "library"
            Check(Results.Items.Count = 1, "Search UI did not rebuild")
            Subject.GetType().GetMethod("InvokeSelected", Flags).Invoke(Subject, Nothing)
            Check(Invoked = 1 AndAlso LastId = "library" AndAlso Not Subject.IsOpen, "Command did not execute exactly once")
            Check(File.Exists(Path.Combine(Paths.BaseThenName, "UltraProCommands.json")), "Recent command was not saved")
            Subject.ShowPalette()
            Check(CStr(DirectCast(Results.Items(0), ListBoxItem).Tag) = "library", "Recent command not restored")
            Using Source As New HwndSource(0, 0, 0, 0, 0, "Command key fixture", IntPtr.Zero)
                Dim Down As New KeyEventArgs(Keyboard.PrimaryDevice, Source, 0, Key.Down)
                Down.RoutedEvent = Keyboard.PreviewKeyDownEvent
                Subject.GetType().GetMethod("PaletteKeyDown", Flags).Invoke(Subject, {Subject, Down})
                Check(Down.Handled AndAlso Results.SelectedIndex = 1, "Arrow selection failed")
                Dim Escape As New KeyEventArgs(Keyboard.PrimaryDevice, Source, 0, Key.Escape)
                Escape.RoutedEvent = Keyboard.PreviewKeyDownEvent
                Subject.GetType().GetMethod("PaletteKeyDown", Flags).Invoke(Subject, {Subject, Escape})
                Check(Escape.Handled AndAlso Not Subject.IsOpen AndAlso Invoked = 1, "Escape did not close safely")
            End Using
            App.Shutdown()
            Console.WriteLine("PASS: " & Count & " isolated command catalog, search, layout, recent-history and keyboard checks.")
        Catch ex As Exception
            Console.Error.WriteLine(ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
End Module
