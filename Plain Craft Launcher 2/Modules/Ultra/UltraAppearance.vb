Imports System.Globalization
Imports Newtonsoft.Json.Linq

''' <summary>V2 外观设置；透明度仅用于表面，不影响文字及交互控件。</summary>
Public NotInheritable Class UltraAppearanceOptions
    Public Property WallpaperPath As String = ""
    Public Property CardOpacity As Double = 0.94
    Public Property TitleOpacity As Double = 1
    Public Property WallpaperShade As Double = 0.25
    Public Property WallpaperVolume As Double = 0
    Public Property WallpaperFit As String = "UniformToFill"
    Public Property PauseWhenInactive As Boolean = True
    Public Property PauseDuringGame As Boolean = True
    Public Property BodyFont As String = "embedded"
    Public Property CardShadow As Double = 1
    Public Property CardBorder As Double = 1
    Public Property CardRadius As Double = 14

    Public Function Copy() As UltraAppearanceOptions
        Return DirectCast(MemberwiseClone(), UltraAppearanceOptions)
    End Function
End Class

Public NotInheritable Class UltraAppearance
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
        If Not {"Uniform", "UniformToFill", "Fill", "None"}.Contains(Result.WallpaperFit) Then Result.WallpaperFit = "UniformToFill"
        If Not {"embedded", "system"}.Contains(Result.BodyFont) Then Result.BodyFont = "embedded"
        Return Result
    End Function

    Public Shared Sub ApplyResources()
        Dim App = System.Windows.Application.Current
        If App Is Nothing Then Return
        If Not App.Dispatcher.CheckAccess() Then
            App.Dispatcher.BeginInvoke(New Action(AddressOf ApplyResources))
            Return
        End If
        Dim Font = If(Current.BodyFont = "system", "Segoe UI, Microsoft YaHei UI", "/PCL Ultra;component/Resources/Fonts/#Noto Sans CJK SC, Microsoft YaHei UI")
        Dim Existing = TryCast(App.Resources("UltraBodyFont"), System.Windows.Media.FontFamily)
        If Existing Is Nothing OrElse Existing.Source <> Font Then App.Resources("UltraBodyFont") = New System.Windows.Media.FontFamily(Font)
        SetSurfaceBrush(App, "ColorBrushBackgroundTransparentSidebar", Current.CardOpacity)
        SetSurfaceBrush(App, "UltraAuxiliarySurface", Current.CardOpacity)
        If FrmMain IsNot Nothing AndAlso FrmMain.PanTitle IsNot Nothing AndAlso FrmMain.PanTitle.Background IsNot Nothing Then
            Dim TitleBrush = FrmMain.PanTitle.Background
            If TitleBrush.Opacity <> Current.TitleOpacity Then
                If TitleBrush.IsFrozen Then TitleBrush = TitleBrush.Clone()
                TitleBrush.Opacity = Current.TitleOpacity
                FrmMain.PanTitle.Background = TitleBrush
            End If
            If FrmMain.ImgTitle IsNot Nothing Then FrmMain.ImgTitle.Opacity = Current.TitleOpacity
        End If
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
                CurrentValue = Normalize(Json.ToObject(Of UltraAppearanceOptions)())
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
            Json("SchemaVersion") = 1
            UltraJsonStore.WriteObject(IO.Path.Combine(Paths.BaseThenName, "UltraAppearance.json"), Json)
            CurrentValue = NextValue
            SavedValue = NextValue.Copy()
            Loaded = True
        End SyncLock
        ApplyResources()
        RaiseEvent Changed(Nothing, EventArgs.Empty)
    End Sub
End Class
