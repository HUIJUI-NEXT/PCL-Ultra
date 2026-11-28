Imports System.Collections.ObjectModel

''' <summary>
''' 第三方（Authlib-Injector / Yggdrasil）账号的入口与预设。
''' 默认提供 LittleSkin，也允许填写任意自建认证服务器。
''' </summary>
Public NotInheritable Class UltraProThirdPartyLogin
    Private Sub New()
    End Sub

    Public Const LittleSkinServer As String = "https://littleskin.cn/api/yggdrasil"
    Public Const LittleSkinRegister As String = "https://littleskin.cn/auth/register"
    Public Const LittleSkinName As String = "LittleSkin 登录"

    ''' <summary>当前实际生效的认证服务器地址（优先跟随所选实例）。</summary>
    Public Shared Function CurrentServer() As String
        Dim Value As String
        If McInstanceSelected Is Nothing Then
            Value = Settings.Get(Of String)("CacheAuthServerServer")
        Else
            Value = Settings.Get(Of String)("VersionServerAuthServer", Instance:=McInstanceSelected)
        End If
        Return If(Value, "").Trim()
    End Function

    ''' <summary>当前生效的服务器显示名。</summary>
    Public Shared Function CurrentName() As String
        Dim Value As String
        If McInstanceSelected Is Nothing Then
            Value = Settings.Get(Of String)("CacheAuthServerName")
        Else
            Value = Settings.Get(Of String)("VersionServerAuthName", Instance:=McInstanceSelected)
        End If
        If String.IsNullOrWhiteSpace(Value) Then
            Value = If(CurrentServer().IndexOf("littleskin.cn", StringComparison.OrdinalIgnoreCase) >= 0, LittleSkinName, "")
        End If
        Return If(Value, "").Trim()
    End Function

    ''' <summary>
    ''' 打开第三方登录页时静默补齐认证服务器，避免新装或旧配置为空时一进来就显示登录失败。
    ''' 只有当前确实没有任何服务器配置时才写入 LittleSkin 预设，不覆盖用户已有设置。
    ''' </summary>
    Public Shared Function EnsureServerSilently() As Boolean
        If Not String.IsNullOrWhiteSpace(CurrentServer()) Then Return False
        Apply(LittleSkinServer, LittleSkinRegister, LittleSkinName)
        Return True
    End Function

    ''' <summary>把认证服务器写入当前实例或全局缓存。</summary>
    Public Shared Sub Apply(Server As String, Register As String, DisplayName As String)
        Server = If(Server, "").Trim().TrimEnd("/"c)
        If String.IsNullOrWhiteSpace(Register) Then
            Register = If(Server.IndexOf("/api/yggdrasil", StringComparison.OrdinalIgnoreCase) >= 0,
                          Server.Replace("/api/yggdrasil", "/auth/register"), Server)
        End If
        If McInstanceSelected Is Nothing Then
            Settings.Set("CacheAuthServerServer", Server)
            Settings.Set("CacheAuthServerRegister", Register)
            Settings.Set("CacheAuthServerName", DisplayName)
        Else
            Settings.Set("VersionServerAuthServer", Server, Instance:=McInstanceSelected)
            Settings.Set("VersionServerAuthRegister", Register, Instance:=McInstanceSelected)
            Settings.Set("VersionServerAuthName", DisplayName, Instance:=McInstanceSelected)
        End If
        '服务器变了，旧的第三方凭据不再可信，回到账号密码页
        Settings.Set("CacheAuthAccess", "")
        Settings.Set("CacheAuthUuid", "")
    End Sub

    ''' <summary>弹出第三方服务器选择；取消时返回 False。</summary>
    Public Shared Function Choose() As Boolean
        Dim Choice As Integer = MyMsgBox(
            "第三方账号使用 Yggdrasil / Authlib-Injector 认证，登录后可直接使用该皮肤站的皮肤。" & vbCrLf & vbCrLf &
            "LittleSkin 是最常用的中文皮肤站；也可以填写任意自建认证服务器地址。",
            "第三方账号", "使用 LittleSkin", "自定义地址", "取消")
        Select Case Choice
            Case 1
                Apply(LittleSkinServer, LittleSkinRegister, LittleSkinName)
                Return True
            Case 2
                Dim Address As String = MyMsgBoxInput("自定义认证服务器",
                    "填写完整的 Yggdrasil API 地址，例如 https://example.com/api/yggdrasil。",
                    If(CurrentServer(), ""), New Collection(Of Validate) From {New ValidateHttp()}, "https://littleskin.cn/api/yggdrasil")
                Address = If(Address, "").Trim()
                If Address.Length = 0 Then Return False
                If Address.IndexOf("littleskin.cn", StringComparison.OrdinalIgnoreCase) >= 0 Then
                    Apply(LittleSkinServer, LittleSkinRegister, LittleSkinName)
                Else
                    Apply(Address, "", "")
                End If
                Return True
            Case Else
                Return False
        End Select
    End Function

    ''' <summary>确保已配置服务器并把登录方式切到第三方；返回 False 表示用户取消。</summary>
    Public Shared Function Ensure() As Boolean
        If String.IsNullOrWhiteSpace(CurrentServer()) Then
            If Not Choose() Then Return False
        End If
        If McInstanceSelected Is Nothing Then
            Settings.Set("LoginPageType", 4)
        Else
            Settings.Set("VersionServerLogin", 4, Instance:=McInstanceSelected)
        End If
        Return True
    End Function
End Class
