Imports System.Globalization
Imports Newtonsoft.Json.Linq

''' <summary>V2 Pro 外观设置；透明度仅用于表面，不影响文字及交互控件。</summary>
Public NotInheritable Class UltraAppearanceOptions
    Public Property WallpaperPath As String = ""
    Public Property CardOpacity As Double = 0.94
    Public Property TitleOpacity As Double = 1
    Public Property WallpaperShade As Double = 0.25
    Public Property WallpaperVolume As Double = 0
    Public Property WallpaperFit As String = "UniformToFill"
    Public Property PauseWhenInactive As Boolean = True
    Public Property PauseDuringGame As Boolean = True
    Public Property PauseOnBattery As Boolean = True
    Public Property BodyFont As String = UltraTypography.DefaultBodyFontKey
    Public Property CardShadow As Double = 1
    Public Property CardBorder As Double = 1
    Public Property CardRadius As Double = 14
    Public Property MaterialPreset As String = "frost"
    Public Property Density As String = "comfortable"
    Public Property HighContrast As Boolean = False
    '自定义颜色始终保留，切换内置材质不会覆盖用户调色。
    Public Property CustomSurface As String = "#F1F7FD"
    Public Property CustomText As String = "#243246"
    Public Property CustomMuted As String = "#586A80"
    Public Property CustomBorder As String = "#9AAFC7"
    Public Property CustomAccent As String = "#287FB5"
    Public Property CustomCanvas As String = "#EAF0F8"

    Public Function Copy() As UltraAppearanceOptions
        Return DirectCast(MemberwiseClone(), UltraAppearanceOptions)
    End Function
End Class

Public NotInheritable Class UltraAppearance
    Public Const SchemaVersion As Integer = 3
    Private Shared ReadOnly Gate As New Object
    Private Shared CurrentValue As New UltraAppearanceOptions
    Private Shared Loaded As Boolean
    Private Shared SavedValue As New UltraAppearanceOptions
    Public Shared Event Changed As EventHandler

    Public Shared ReadOnly Property Current As UltraAppearanceOptions
        Get
            EnsureLoaded()
            SyncLock Gate
                Return CurrentValue.Copy()
            End SyncLock
        End Get
    End Property

    Private Shared Function Unit(Value As Double, Fallback As Double) As Double
        If Double.IsNaN(Value) OrElse Double.IsInfinity(Value) Then Return Fallback
        Return Math.Max(0, Math.Min(1, Value))
    End Function

    Public Shared Function Normalize(Value As UltraAppearanceOptions) As UltraAppearanceOptions
        If Value Is Nothing Then Throw New ArgumentNullException(NameOf(Value))
        Dim Result = Value.Copy()
        Result.WallpaperPath = If(Result.WallpaperPath, "").Trim()
        Result.CardOpacity = Unit(Result.CardOpacity, 0.94)
        Result.TitleOpacity = Unit(Result.TitleOpacity, 1)
        Result.WallpaperShade = Unit(Result.WallpaperShade, 0.25)
        Result.WallpaperVolume = Unit(Result.WallpaperVolume, 0)
        Result.CardShadow = Unit(Result.CardShadow, 1)
        Result.CardBorder = Unit(Result.CardBorder, 1)
        Result.CardRadius = If(Double.IsNaN(Result.CardRadius) OrElse Double.IsInfinity(Result.CardRadius), 14, Math.Max(0, Math.Min(24, Result.CardRadius)))
        Result.MaterialPreset = If(Result.MaterialPreset, "frost").Trim().ToLowerInvariant()
        Result.Density = If(Result.Density, "comfortable").Trim().ToLowerInvariant()
        If Not {"frost", "porcelain", "graphite", "custom"}.Contains(Result.MaterialPreset) Then Result.MaterialPreset = "frost"
        If Not {"compact", "comfortable", "spacious"}.Contains(Result.Density) Then Result.Density = "comfortable"
        Result.CustomSurface = UltraProDesign.NormalizeHex(Result.CustomSurface, "#F1F7FD")
        Result.CustomText = UltraProDesign.NormalizeHex(Result.CustomText, "#243246")
        Result.CustomMuted = UltraProDesign.NormalizeHex(Result.CustomMuted, "#586A80")
        Result.CustomBorder = UltraProDesign.NormalizeHex(Result.CustomBorder, "#9AAFC7")
        Result.CustomAccent = UltraProDesign.NormalizeHex(Result.CustomAccent, "#287FB5")
        Result.CustomCanvas = UltraProDesign.NormalizeHex(Result.CustomCanvas, "#EAF0F8")
        If Not {"Uniform", "UniformToFill", "Fill", "None"}.Contains(Result.WallpaperFit) Then Result.WallpaperFit = "UniformToFill"
        If Not {"misans", "sarasa-ui", "embedded", "system"}.Contains(Result.BodyFont) Then Result.BodyFont = UltraTypography.DefaultBodyFontKey
        Return Result
    End Function

    ''' <summary>只为缺失字体的配置采用新默认；任何已记录的有效字体选择都保留，不按版本猜测用户意图。</summary>
    Public Shared Function FromStoredJson(Json As JObject) As UltraAppearanceOptions
        If Json Is Nothing Then Throw New ArgumentNullException(NameOf(Json))
        Return Normalize(Json.ToObject(Of UltraAppearanceOptions)())
    End Function

    Public Shared Sub ApplyResources()
        Dim App = System.Windows.Application.Current
        If App Is Nothing Then Return
        If Not App.Dispatcher.CheckAccess() Then
            App.Dispatcher.BeginInvoke(New Action(AddressOf ApplyResources))
            Return
        End If
        Dim Options = Current
        Dim Font = UltraTypography.GetBodyFont(Options.BodyFont)
        Dim Existing = TryCast(App.Resources("UltraBodyFont"), System.Windows.Media.FontFamily)
        If Not Object.ReferenceEquals(Existing, Font) Then App.Resources("UltraBodyFont") = Font
        SetSurfaceBrush(App, "ColorBrushBackgroundTransparentSidebar", Options.CardOpacity)
        SetSurfaceBrush(App, "UltraAuxiliarySurface", Options.CardOpacity)
        UltraProDesign.Apply(App, Options)
        UltraProLegacyTheme.Apply(App, Options)
        If FrmMain IsNot Nothing AndAlso FrmMain.PanTitle IsNot Nothing AndAlso FrmMain.PanTitle.Background IsNot Nothing Then
            Dim TitleBrush = FrmMain.PanTitle.Background
            If TitleBrush.Opacity <> Options.TitleOpacity Then
                If TitleBrush.IsFrozen Then TitleBrush = TitleBrush.Clone()
                TitleBrush.Opacity = Options.TitleOpacity
                FrmMain.PanTitle.Background = TitleBrush
            End If
        End If
        If FrmMain IsNot Nothing AndAlso FrmMain.ImgTitle IsNot Nothing Then FrmMain.ImgTitle.Opacity = Options.TitleOpacity
    End Sub

    Private Shared ReadOnly SurfaceState As New UltraSurfaceState
    Private Shared ReadOnly SurfaceBrushes As New Dictionary(Of String, System.Windows.Media.SolidColorBrush)

    Private Shared Sub SetSurfaceBrush(App As System.Windows.Application, Key As String, Opacity As Double)
        SurfaceState.Value = Opacity
        Dim Brush As System.Windows.Media.SolidColorBrush = Nothing
        If Not SurfaceBrushes.TryGetValue(Key, Brush) Then
            Brush = New System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White)
            System.Windows.Data.BindingOperations.SetBinding(Brush, System.Windows.Media.Brush.OpacityProperty, New System.Windows.Data.Binding("Value") With {.Source = SurfaceState, .Mode = System.Windows.Data.BindingMode.OneWay})
            SurfaceBrushes.Add(Key, Brush)
        End If
        If Not Object.ReferenceEquals(App.Resources(Key), Brush) Then App.Resources(Key) = Brush
    End Sub

    Private Shared Sub EnsureLoaded()
        SyncLock Gate
            If Loaded Then Return
            Try
                Dim Json = UltraJsonStore.ReadObject(IO.Path.Combine(Paths.BaseThenName, "UltraAppearance.json"))
                CurrentValue = FromStoredJson(Json)
            Catch ex As Exception
                Logger.Warn(ex, "读取外观配置失败，使用默认外观")
                CurrentValue = New UltraAppearanceOptions
            End Try
            SavedValue = CurrentValue.Copy()
            Loaded = True
        End SyncLock
    End Sub

    Public Shared Sub Preview(Value As UltraAppearanceOptions)
        EnsureLoaded()
        Dim NextValue = Normalize(Value)
        SyncLock Gate
            CurrentValue = NextValue
        End SyncLock
        ApplyResources()
        RaiseEvent Changed(Nothing, EventArgs.Empty)
    End Sub

    Public Shared Sub RevertPreview()
        EnsureLoaded()
        SyncLock Gate
            CurrentValue = SavedValue.Copy()
        End SyncLock
        ApplyResources()
        RaiseEvent Changed(Nothing, EventArgs.Empty)
    End Sub

    Public Shared Sub Save(Value As UltraAppearanceOptions)
        Dim NextValue = Normalize(Value)
        SyncLock Gate
            Dim Json = JObject.FromObject(NextValue)
            Json("SchemaVersion") = SchemaVersion
            UltraJsonStore.WriteObject(IO.Path.Combine(Paths.BaseThenName, "UltraAppearance.json"), Json)
            CurrentValue = NextValue
            SavedValue = NextValue.Copy()
            Loaded = True
        End SyncLock
        ApplyResources()
        RaiseEvent Changed(Nothing, EventArgs.Empty)
    End Sub
End Class
