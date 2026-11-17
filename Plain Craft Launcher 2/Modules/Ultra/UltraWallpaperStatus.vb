''' <summary>单窗口壁纸播放状态；通知不包含账号或网络凭据。</summary>
Public NotInheritable Class UltraWallpaperStatus
    Private Sub New()
    End Sub
    Private Shared MessageValue As String = "默认背景"
    Private Shared PausedValue As Boolean
    Public Shared Event StatusChanged As EventHandler
    Public Shared Event PlaybackChanged As EventHandler
    Public Shared ReadOnly Property Message As String
        Get
            Return MessageValue
        End Get
    End Property
    Public Shared Property ManuallyPaused As Boolean
        Get
            Return PausedValue
        End Get
        Set(Value As Boolean)
            If PausedValue = Value Then Return
            PausedValue = Value
            RaiseEvent PlaybackChanged(Nothing, EventArgs.Empty)
        End Set
    End Property
    Public Shared Sub Report(Value As String)
        If MessageValue = Value Then Return
        MessageValue = Value
        RaiseEvent StatusChanged(Nothing, EventArgs.Empty)
    End Sub
End Class
