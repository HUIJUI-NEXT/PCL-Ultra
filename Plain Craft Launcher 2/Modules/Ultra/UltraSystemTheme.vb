Imports Microsoft.Win32
Imports System.Windows.Threading

''' <summary>
''' 可选的“跟随系统深浅色”：只在冰川玻璃与石墨之间自动切换。
''' 自定义调色板和暖瓷是用户的显式选择，自动化不会覆盖它们。
''' </summary>
Public Module UltraSystemTheme

    Private ReadOnly Debounce As New DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(400)}
    Private Watching As Boolean
    Private LastDark As Boolean

    Public Event Changed As EventHandler

    ''' <summary>系统应用主题是否为深色；读取失败时按浅色处理。</summary>
    Public ReadOnly Property IsDark As Boolean
        Get
            Try
                Using Key = Registry.CurrentUser.OpenSubKey("Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")
                    Dim Value = Key?.GetValue("AppsUseLightTheme")
                    If Value IsNot Nothing Then Return CInt(Value) = 0
                End Using
            Catch ex As Exception
                Logger.Trace("读取系统深浅色失败：" & ex.GetType().Name)
            End Try
            Return False
        End Get
    End Property

    ''' <summary>纯规则：只有自动管理的两套材质会随系统切换。</summary>
    Public Function ResolvePreset(CurrentPreset As String, Dark As Boolean) As String
        Select Case If(CurrentPreset, "").Trim().ToLowerInvariant()
            Case "frost", "graphite"
                Return If(Dark, "graphite", "frost")
            Case Else
                Return CurrentPreset
        End Select
    End Function

    Public ReadOnly Property Enabled As Boolean
        Get
            Return Settings.Get(Of Boolean)("UltraAutoTheme")
        End Get
    End Property

    ''' <summary>开始监听系统主题变化；重复调用安全。</summary>
    Public Sub Start()
        If Watching Then Return
        Watching = True
        LastDark = IsDark
        AddHandler SystemEvents.UserPreferenceChanged, AddressOf PreferenceChanged
        AddHandler Debounce.Tick, AddressOf DebounceTick
    End Sub

    Public Sub [Stop]()
        If Not Watching Then Return
        Watching = False
        RemoveHandler SystemEvents.UserPreferenceChanged, AddressOf PreferenceChanged
        Debounce.Stop()
    End Sub

    Private Sub PreferenceChanged(sender As Object, e As UserPreferenceChangedEventArgs)
        If Not Watching Then Return
        If e.Category <> UserPreferenceCategory.General AndAlso e.Category <> UserPreferenceCategory.VisualStyle Then Return
        Debounce.Stop()
        Debounce.Start()
    End Sub

    Private Sub DebounceTick(sender As Object, e As EventArgs)
        Debounce.Stop()
        Dim Dark = IsDark
        If Dark = LastDark Then Return
        LastDark = Dark
        ApplyCurrent()
    End Sub

    ''' <summary>按当前系统主题应用自动材质；未开启或无需变化时什么都不做。</summary>
    Public Sub ApplyCurrent()
        Try
            If Not Enabled Then Return
            Dim Current = UltraAppearance.Current
            Dim Target = ResolvePreset(Current.MaterialPreset, IsDark)
            If String.Equals(Target, Current.MaterialPreset, StringComparison.OrdinalIgnoreCase) Then Return
            UltraAppearance.Save(UltraProDesign.WithPreset(Current, Target))
            RaiseEvent Changed(Nothing, EventArgs.Empty)
            Logger.Info($"跟随系统主题：已切换到 {Target}")
        Catch ex As Exception
            Logger.Warn(ex, "应用系统主题失败")
        End Try
    End Sub

    ''' <summary>启动时把上次保存的材质与当前系统主题对齐；需要窗口出现前调用。</summary>
    Public Sub ApplyAtStartup()
        LastDark = IsDark
        ApplyCurrent()
    End Sub

    ''' <summary>切换开关并立即对齐一次；返回新的开关状态。</summary>
    Public Function Toggle() As Boolean
        Dim NextValue = Not Enabled
        Settings.Set("UltraAutoTheme", NextValue)
        If NextValue Then ApplyCurrent()
        Return NextValue
    End Function
End Module
