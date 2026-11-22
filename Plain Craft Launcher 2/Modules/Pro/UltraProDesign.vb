Imports System.Windows
Imports System.Windows.Media
Imports System.Windows.Media.Effects

''' <summary>启动器统一的语义材质、圆角与布局资源。</summary>
Public NotInheritable Class UltraProDesign
    Private Sub New()
    End Sub

    Public Shared Function NormalizeHex(Value As String, Fallback As String) As String
        Dim Text = If(Value, "").Trim()
        If Text.Length <> 7 OrElse Text(0) <> "#"c Then Return Fallback
        For Each Character As Char In Text.Substring(1)
            If Not Uri.IsHexDigit(Character) Then Return Fallback
        Next
        Return Text.ToUpperInvariant()
    End Function

    ''' <summary>只更新材质参数，保留壁纸、字体、播放策略、密度及用户自定义调色。</summary>
    Public Shared Function WithPreset(Value As UltraAppearanceOptions, Key As String) As UltraAppearanceOptions
        Dim Result = UltraAppearance.Normalize(Value)
        Select Case If(Key, "").ToLowerInvariant()
            Case "porcelain"
                Result.MaterialPreset = "porcelain"
                Result.CardOpacity = 1
                Result.CardRadius = 12
                Result.CardShadow = 0.35
                Result.CardBorder = 0.7
            Case "graphite"
                Result.MaterialPreset = "graphite"
                Result.CardOpacity = 0.98
                Result.CardRadius = 16
                Result.CardShadow = 0.65
                Result.CardBorder = 1
            Case "custom"
                Result.MaterialPreset = "custom"
            Case Else
                Result.MaterialPreset = "frost"
                Result.CardOpacity = 0.94
                Result.CardRadius = 14
                Result.CardShadow = 0.7
                Result.CardBorder = 1
        End Select
        Return Result
    End Function

    Public Shared Function Palette(Options As UltraAppearanceOptions) As Dictionary(Of String, String)
        Options = UltraAppearance.Normalize(Options)
        Dim Surface As String, Raised As String, Text As String, Muted As String, Border As String, Accent As String, Canvas As String
        Select Case Options.MaterialPreset
            Case "porcelain"
                Surface = "#FBF9F5" : Raised = "#FFFEFB" : Text = "#28332D" : Muted = "#5D665F"
                Border = "#ACB5A9" : Accent = "#2D6956" : Canvas = "#F2EFE8"
            Case "graphite"
                Surface = "#202834" : Raised = "#2B3544" : Text = "#F0F5FC" : Muted = "#B7C5D6"
                Border = "#778AA4" : Accent = "#8BD7F6" : Canvas = "#151C26"
            Case "custom"
                Surface = Options.CustomSurface : Raised = Options.CustomSurface : Text = Options.CustomText : Muted = Options.CustomMuted
                Border = Options.CustomBorder : Accent = Options.CustomAccent : Canvas = Options.CustomCanvas
            Case Else
                Surface = "#F7FAFE" : Raised = "#FFFFFF" : Text = "#243247" : Muted = "#55667D"
                Border = "#A7B8CE" : Accent = "#1C6596" : Canvas = "#ECF1F8"
        End Select
        If UsesStrongContrast(Options) Then
            Dim SurfaceColor = ParseColor(Surface)
            Dim IsDark = (0.2126 * SurfaceColor.R + 0.7152 * SurfaceColor.G + 0.0722 * SurfaceColor.B) < 128
            Text = If(IsDark, "#FFFFFF", "#101820")
            Muted = If(IsDark, "#DCE8F7", "#344458")
            Border = If(IsDark, "#B7CBE5", "#52667D")
        End If
        Return New Dictionary(Of String, String) From {{"Surface", Surface}, {"SurfaceRaised", Raised}, {"Text", Text}, {"Muted", Muted}, {"Border", Border}, {"Accent", Accent}, {"Canvas", Canvas}}
    End Function

    Friend Shared Function UsesStrongContrast(Options As UltraAppearanceOptions) As Boolean
        Return Options.HighContrast OrElse SystemParameters.HighContrast
    End Function

    Friend Shared Function CardSurfaceOpacity(Options As UltraAppearanceOptions) As Double
        If Options Is Nothing Then Return 0.94
        If UsesStrongContrast(Options) Then Return Math.Max(0.96, Options.CardOpacity)
        '卡片透明度严格跟随用户设置；选壁纸时的自动压暗由外观编辑器负责，避免偷偷改写用户数值。
        Return Options.CardOpacity
    End Function

    ''' <summary>卡片玻璃层的不透明度：有壁纸时进一步透出背景，但正文与控件不受影响。</summary>
    Friend Shared Function CardGlassOpacity(Options As UltraAppearanceOptions) As Double
        If Options Is Nothing Then Return 0.94
        If UsesStrongContrast(Options) Then Return Math.Max(0.96, Options.CardOpacity)
        If String.IsNullOrWhiteSpace(Options.WallpaperPath) Then Return Options.CardOpacity
        If Options.MaterialPreset = "graphite" Then Return Math.Min(0.72, Options.CardOpacity)
        '浅色材质在白底上靠纯透明度很难读出玻璃感，压到 0.3-0.55 让壁纸真正透上来。
        '不覆盖用户已设置的更低透明度，只把默认的 0.94 压到 0.55 以下。
        Return Math.Min(0.36, Options.CardOpacity)
    End Function

    Public Shared Sub Apply(App As System.Windows.Application, Options As UltraAppearanceOptions)
        If App Is Nothing OrElse Options Is Nothing Then Return
        If Not App.Dispatcher.CheckAccess() Then Throw New InvalidOperationException("Pro 材质资源必须在 UI 线程更新。")
        Dim Colors = Palette(Options)
        Dim StrongContrast = UsesStrongContrast(Options)
        Dim SurfaceOpacity = CardSurfaceOpacity(Options)
        Dim IsGraphite = Options.MaterialPreset = "graphite"
        Dim ShadowColor = If(IsGraphite, Color.FromRgb(6, 10, 17), Color.FromRgb(20, 35, 55))
        SetBrush(App, "UltraProBrushSurface", Colors("Surface"), SurfaceOpacity)
        SetBrush(App, "UltraProBrushSurfaceRaised", Colors("SurfaceRaised"), SurfaceOpacity)
        SetBrush(App, "UltraProBrushPopup", Colors("SurfaceRaised"))
        Dim ChromeOpacity = Options.TitleOpacity
        If Not StrongContrast AndAlso Not String.IsNullOrWhiteSpace(Options.WallpaperPath) Then ChromeOpacity = Math.Min(0.6, ChromeOpacity)
        SetBrush(App, "UltraProBrushChrome", Colors("SurfaceRaised"), If(StrongContrast, Math.Max(0.96, Options.TitleOpacity), ChromeOpacity))
        SetBrush(App, "UltraProBrushText", Colors("Text"))
        SetBrush(App, "UltraProBrushMuted", Colors("Muted"))
        SetBrush(App, "UltraProBrushBorder", Colors("Border"), If(StrongContrast, 0.8, 0.48 * Options.CardBorder))
        SetBrush(App, "UltraProBrushCardBorder", Colors("Border"), If(StrongContrast, 0.8, If(IsGraphite, 0.28, 0.24) * Options.CardBorder))
        SetValue(App, "UltraProShadowColor", ShadowColor)
        SetBrush(App, "UltraProBrushAccent", Colors("Accent"))
        SetBrush(App, "UltraProBrushAccentSoft", Colors("Accent"), If(StrongContrast, 0.24, 0.12))
        SetBrush(App, "UltraProBrushCanvas", Colors("Canvas"))
        Dim Scale = If(Options.Density = "compact", 0.8, If(Options.Density = "spacious", 1.2, 1.0))
        SetValue(App, "UltraProSpacingUnit", 8.0 * Scale)
        SetValue(App, "UltraProControlHeight", If(Options.Density = "compact", 32.0, If(Options.Density = "spacious", 42.0, 36.0)))
        SetValue(App, "UltraProMenuItemHeight", If(Options.Density = "compact", 30.0, If(Options.Density = "spacious", 40.0, 34.0)))
        SetValue(App, "UltraProPopupShadowOpacity", If(StrongContrast, 0.0, 0.18 * Options.CardShadow))
        SetValue(App, "UltraProNavigationHeight", If(Options.Density = "compact", 42.0, If(Options.Density = "spacious", 52.0, 46.0)))
        SetValue(App, "UltraProNavigationCompactHeight", If(Options.Density = "compact", 58.0, If(Options.Density = "spacious", 68.0, 62.0)))
        SetValue(App, "UltraProNavigationFooterHeight", If(Options.Density = "compact", 32.0, If(Options.Density = "spacious", 42.0, 36.0)))
        SetValue(App, "UltraProNavigationGap", New Thickness(0, 0, 0, If(Options.Density = "compact", 5.0, If(Options.Density = "spacious", 9.0, 7.0))))
        SetValue(App, "UltraProActionHeight", If(Options.Density = "compact", 34.0, If(Options.Density = "spacious", 44.0, 38.0)))
        SetValue(App, "UltraProActionPadding", New Thickness(Math.Round(18 * Scale), Math.Round(8 * Scale), Math.Round(18 * Scale), Math.Round(8 * Scale)))
        SetValue(App, "UltraProPagePadding", New Thickness(Math.Round(25 * Scale), Math.Round(25 * Scale), Math.Round(25 * Scale), Math.Round(10 * Scale)))
        SetValue(App, "UltraProContentPadding", New Thickness(Math.Round(20 * Scale)))
        SetValue(App, "UltraProInsetPadding", New Thickness(Math.Round(18 * Scale)))
        SetValue(App, "UltraProFilterPadding", New Thickness(Math.Round(15 * Scale)))
        SetValue(App, "UltraProCompactTilePadding", New Thickness(Math.Round(10 * Scale)))
        SetValue(App, "UltraProTilePadding", New Thickness(Math.Round(18 * Scale)))
        Dim PageGap = Math.Round(15 * Scale)
        SetValue(App, "UltraProPageGap", New Thickness(0, 0, 0, PageGap))
        SetValue(App, "UltraProHeroTrailingGap", New Thickness(0, 0, PageGap, 0))
        SetValue(App, "UltraProHeroTopGap", New Thickness(0, PageGap, 0, 0))
        SetValue(App, "UltraProZeroMargin", New Thickness(0))
        SetValue(App, "UltraProQuickCardGap", New Thickness(0, 0, PageGap, PageGap))
        SetValue(App, "UltraProQuickPanelMargin", New Thickness(0, 0, -PageGap, 0))
        SetValue(App, "UltraProCardPadding", New Thickness(16 * Scale))
        SetValue(App, "UltraProSectionGap", New Thickness(0, 0, 0, 16 * Scale))
        SetValue(App, "UltraProCornerRadius", New CornerRadius(Options.CardRadius))
        SetValue(App, "UltraProRadius", New CornerRadius(Options.CardRadius))
        '保留历史品牌图形资源兼容性，普通卡片与输入控件使用圆角资源。
        SetValue(App, "UltraProHexCut", Options.CardRadius + 10.0)
        SetValue(App, "UltraProBorderThickness", New Thickness(If(StrongContrast, Math.Max(1, Options.CardBorder), Options.CardBorder)))
        SetValue(App, "UltraProFontSizeBody", 13.0)
        SetValue(App, "UltraProFontSizeCaption", 11.5)
        SetValue(App, "UltraProFontSizeTitle", 22.0)
        Dim ShadowOpacity = If(StrongContrast, 0, Options.CardShadow * SurfaceOpacity * 0.16)
        Dim ExistingShadow = TryCast(App.Resources("UltraProShadow"), DropShadowEffect)
        If ExistingShadow Is Nothing OrElse ExistingShadow.Color <> ShadowColor OrElse ExistingShadow.Opacity <> ShadowOpacity OrElse ExistingShadow.ShadowDepth <> 3 * Scale OrElse ExistingShadow.BlurRadius <> 18 * Scale Then
            Dim Shadow As New DropShadowEffect With {.Color = ShadowColor, .Direction = 270, .ShadowDepth = 3 * Scale,
                .BlurRadius = 18 * Scale, .Opacity = ShadowOpacity, .RenderingBias = RenderingBias.Quality}
            Shadow.Freeze()
            App.Resources("UltraProShadow") = Shadow
        End If
    End Sub

    Private Shared Function ParseColor(Value As String) As Color
        Return DirectCast(ColorConverter.ConvertFromString(Value), Color)
    End Function

    Private Shared Sub SetValue(App As System.Windows.Application, Key As String, Value As Object)
        If Not Object.Equals(App.Resources(Key), Value) Then App.Resources(Key) = Value
    End Sub

    Private Shared Sub SetBrush(App As System.Windows.Application, Key As String, Value As String, Optional Opacity As Double = 1)
        Dim Brush = TryCast(App.Resources(Key), SolidColorBrush)
        Dim Color = ParseColor(Value)
        'WPF 可能冻结已被样式引用的画刷；值未变化时仍可复用，避免重复应用外观替换整组资源。
        If Brush IsNot Nothing AndAlso Brush.Color = Color AndAlso Brush.Opacity = Opacity Then Return
        If Brush IsNot Nothing AndAlso Not Brush.IsFrozen Then
            If Brush.Color <> Color Then Brush.Color = Color
            If Brush.Opacity <> Opacity Then Brush.Opacity = Opacity
        Else
            App.Resources(Key) = New SolidColorBrush(Color) With {.Opacity = Opacity}
        End If
    End Sub
End Class
