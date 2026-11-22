''' <summary>
''' PCL Ultra：主题系统。
''' 走 PCL 自带的 HSL 主题引擎（ColorHue / ColorSat + ThemeRefresh），
''' 这样顶栏渐变、页面底色、全部颜色对象会一起重算，不会出现「只变一半」。
''' </summary>
Public Module ModUltraTheme

#Region "配置"

    Public CurrentTheme As String = "default"
    Private _Loaded As Boolean = False

    Private ReadOnly Property CfgPath As String
        Get
            Return Paths.BaseThenName & "UltraTheme.json"
        End Get
    End Property

    Public Sub Load()
        If _Loaded Then Return
        _Loaded = True
        Try
            If File.Exists(CfgPath) Then
                Dim J = UltraJsonStore.ReadObject(CfgPath)
                If J IsNot Nothing AndAlso J("Theme") IsNot Nothing Then CurrentTheme = J("Theme").ToString.ToLowerInvariant()
            End If
        Catch ex As Exception
            Logger.Warn(ex, "读取主题配置失败")
        End Try
    End Sub

    Public Function Save() As Boolean
        _Loaded = True
        Try
            Dim J As New JObject
            J("Theme") = CurrentTheme
            UltraJsonStore.WriteObject(CfgPath, J)
            Return True
        Catch ex As Exception
            Logger.Warn(ex, "保存主题配置失败")
            Return False
        End Try
    End Function

#End Region

#Region "色相表"

    ' 色相 / 饱和度 / 亮度偏移：交给 PCL 的 FromHSL2 统一生成 8 级色阶
    Private ReadOnly Palettes As Dictionary(Of String, Integer()) = UltraThemeCatalog.Presets.ToDictionary(Function(p) p.Key, Function(p) New Integer() {p.Hue, p.Saturation, 0})

    Public Function ThemeName(Key As String) As String
        Dim Preset = UltraThemeCatalog.Find(Key)
        Return If(Preset Is Nothing, "默认蓝", Preset.Name)
    End Function

#End Region

#Region "应用"

    Public Sub ApplyTheme(Key As String)
        Try
            Key = If(Key, "default").Trim().ToLowerInvariant()
            If Not Palettes.ContainsKey(Key) Then Key = "default"
            CurrentTheme = Key
            Dim P = Palettes(Key)
            ColorHue = P(0)
            ColorSat = P(1)
            ColorLightAdjust = P(2)
            ThemeRefresh()
            UltraAppearance.ApplyResources()
            Logger.Info($"Ultra 主题已应用：{ThemeName(Key)}（H{P(0)} S{P(1)}）")
        Catch ex As Exception
            Logger.Warn(ex, "应用主题失败")
        End Try
    End Sub

#End Region

End Module
