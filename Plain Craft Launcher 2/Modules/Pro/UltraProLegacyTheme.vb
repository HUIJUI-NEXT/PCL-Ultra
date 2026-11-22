Imports System.Windows
Imports System.Windows.Media

''' <summary>把旧业务控件的语义色别名接到同一材质，避免深色下出现白底白字。</summary>
Public NotInheritable Class UltraProLegacyTheme
    Private Sub New()
    End Sub
    Public Shared Sub Apply(App As System.Windows.Application, Options As UltraAppearanceOptions)
        If App Is Nothing Then Return
        Dim Surface = BrushColor(App, "UltraProBrushSurface")
        Dim Raised = BrushColor(App, "UltraProBrushSurfaceRaised")
        Dim Text = BrushColor(App, "UltraProBrushText")
        Dim Muted = BrushColor(App, "UltraProBrushMuted")
        Dim Canvas = BrushColor(App, "UltraProBrushCanvas")
        Dim Border = BrushColor(App, "UltraProBrushBorder")
        Dim Accent = BrushColor(App, "UltraProBrushAccent")
        Dim IsDark = Surface.R * 0.2126 + Surface.G * 0.7152 + Surface.B * 0.0722 < 128
        '预设色相仍然有效；自定义材质则完全使用用户选择的强调色。
        If Options.MaterialPreset <> "custom" AndAlso ModUltraTheme.CurrentTheme <> "default" Then
            Dim Preset = UltraThemeCatalog.Find(ModUltraTheme.CurrentTheme)
            If Preset IsNot Nothing Then Accent = New MyColor().FromHSL2(Preset.Hue, Preset.Saturation, If(IsDark, 76, 42))
            SetBrush(App, "UltraProBrushAccent", Accent)
            SetBrush(App, "UltraProBrushAccentSoft", Accent, If(Options.HighContrast, 0.24, 0.12))
        End If
        SetAlias(App, "1", Text)
        SetAlias(App, "2", Accent)
        SetAlias(App, "3", Accent)
        SetAlias(App, "4", Mix(Accent, Text, 0.15))
        SetAlias(App, "5", Mix(Accent, Raised, 0.4))
        SetAlias(App, "6", Mix(Accent, Surface, 0.84))
        SetAlias(App, "7", Mix(Accent, Surface, 0.93))
        Color1 = New MyColor(Text)
        Color2 = New MyColor(Accent)
        Color3 = New MyColor(Accent)
        Color4 = New MyColor(Mix(Accent, Text, 0.15))
        Color5 = New MyColor(Mix(Accent, Raised, 0.4))
        Color6 = New MyColor(Mix(Accent, Surface, 0.84))
        Color7 = New MyColor(Mix(Accent, Surface, 0.93))
        ColorBg0 = New MyColor(Border)
        ColorBg1 = New MyColor(Canvas)
        '8/White继续表示白色前景，输入背景通过明确的Surface角色取色。
        SetAlias(App, "Bg0", Border)
        SetAlias(App, "Bg1", Canvas)
        SetAlias(App, "Gray1", Text)
        SetAlias(App, "Gray2", Muted)
        SetAlias(App, "Gray3", Muted)
        SetAlias(App, "Gray4", Mix(Muted, Surface, 0.25))
        SetAlias(App, "Gray5", Border)
        SetAlias(App, "Gray6", Canvas)
        SetAlias(App, "Gray7", Surface)
        SetAlias(App, "Gray8", Canvas)
        Dim Glass As Double = Math.Max(0.62, Options.CardOpacity)
        If Not String.IsNullOrWhiteSpace(Options.WallpaperPath) AndAlso Not UltraProDesign.UsesStrongContrast(Options) Then Glass = Math.Min(0.74, Options.CardOpacity)
        SetBrush(App, "ColorBrushHalfWhite", Raised, Glass)
        SetBrush(App, "ColorBrushSemiWhite", Raised, If(String.IsNullOrWhiteSpace(Options.WallpaperPath), Math.Max(0.9, Options.CardOpacity), Math.Min(0.9, Math.Max(0.72, Options.CardOpacity * 0.8))))
        SetBrush(App, "ColorBrushBackgroundTransparentSidebar", Surface)
        SetBrush(App, "UltraAuxiliarySurface", Surface)
        If IsDark Then
            SetBrush(App, "ColorBrushRedBack", Mix(Color.FromRgb(255, 76, 76), Surface, 0.84))
        Else
            SetBrush(App, "ColorBrushRedBack", Color.FromArgb(128, 251, 221, 221))
        End If
    End Sub

    Private Shared Sub SetAlias(App As System.Windows.Application, Key As String, Value As Color)
        SetBrush(App, "ColorBrush" & Key, Value)
        Dim ObjectKey = "ColorObject" & Key
        If Not TypeOf App.Resources(ObjectKey) Is Color OrElse DirectCast(App.Resources(ObjectKey), Color) <> Value Then App.Resources(ObjectKey) = Value
    End Sub

    Private Shared Sub SetBrush(App As System.Windows.Application, Key As String, Value As Color, Optional Opacity As Double = 1)
        Dim Existing = TryCast(App.Resources(Key), SolidColorBrush)
        If Existing Is Nothing OrElse Existing.IsFrozen Then
            App.Resources(Key) = New SolidColorBrush(Value) With {.Opacity = Opacity}
        Else
            If Existing.Color <> Value Then Existing.Color = Value
            If Not System.Windows.Data.BindingOperations.IsDataBound(Existing, Brush.OpacityProperty) AndAlso Existing.Opacity <> Opacity Then Existing.Opacity = Opacity
        End If
    End Sub

    Private Shared Function BrushColor(App As System.Windows.Application, Key As String) As Color
        Return DirectCast(App.Resources(Key), SolidColorBrush).Color
    End Function
    Private Shared Function Mix(First As Color, Second As Color, Amount As Double) As Color
        Return Color.FromRgb(CByte(Math.Round(First.R * (1 - Amount) + Second.R * Amount)), CByte(Math.Round(First.G * (1 - Amount) + Second.G * Amount)), CByte(Math.Round(First.B * (1 - Amount) + Second.B * Amount)))
    End Function
End Class
