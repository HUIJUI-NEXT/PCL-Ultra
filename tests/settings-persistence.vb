Imports System
Imports System.Reflection
Imports System.Windows
Imports PCL

Module SettingsPersistenceTest
    <STAThread>
    Sub Main(Args As String())
        Try
            MeloongCore.Main.Init("PCL")
            Dim App As PCL.Application = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent()
            If Args(0) = "write" Then
                ModUltraTheme.ApplyTheme("spectrum-35-2")
                If Not ModUltraTheme.Save() Then Throw New Exception("Theme save failed")
                Settings.Set("UltraReducedMotion", True)
                Settings.Set("UltraMotionPreset", 119)
                UltraAppearance.Save(New UltraAppearanceOptions With {.CardOpacity = 0.42, .WallpaperShade = 0.31, .PauseDuringGame = True})
                Dim Preview As UltraAppearanceOptions = UltraAppearance.Current
                Preview.CardOpacity = 0.1
                UltraAppearance.Preview(Preview)
                If UltraAppearance.Current.CardOpacity <> 0.1 Then Throw New Exception("Appearance preview failed")
                UltraAppearance.RevertPreview()
                If UltraAppearance.Current.CardOpacity <> 0.42 Then Throw New Exception("Appearance revert failed")
                Console.WriteLine("PASS: persisted theme, reduced motion and preset in isolated process")
            Else
                ModUltraTheme.Load()
                If ModUltraTheme.CurrentTheme <> "spectrum-35-2" Then Throw New Exception("Theme key did not survive restart")
                ModUltraTheme.ApplyTheme(ModUltraTheme.CurrentTheme)
                Dim Preset As UltraThemePreset = UltraThemeCatalog.Find(ModUltraTheme.CurrentTheme)
                If Preset Is Nothing OrElse Preset.Hue <> 350 OrElse Preset.Saturation <> 76 Then Throw New Exception("Restored theme color mismatch")
                If Not App.Resources.Contains("ColorBrush3") Then Throw New Exception("Theme resources not initialized")
                If Not Settings.Get(Of Boolean)("UltraReducedMotion") Then Throw New Exception("Reduced motion did not survive restart")
                If Settings.Get(Of Integer)("UltraMotionPreset") <> 119 Then Throw New Exception("Preset did not survive restart")
                If UltraAppearance.Current.CardOpacity <> 0.42 OrElse UltraAppearance.Current.WallpaperShade <> 0.31 Then Throw New Exception("Appearance did not survive restart")
                Console.WriteLine("PASS: second process restored theme, motion and V2 appearance settings")
            End If
            App.Shutdown()
        Catch Ex As Exception
            Console.Error.WriteLine(Ex.ToString())
            Environment.ExitCode = 1
        End Try
    End Sub
End Module
