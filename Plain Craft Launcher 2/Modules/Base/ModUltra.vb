Imports System.Net

''' <summary>Ultra 代理与面板缓存的兼容入口。</summary>
Public Module ModUltra
    Private ReadOnly ProxyLock As New Object
    Private ReadOnly CacheLock As New Object
    Private ReadOnly SystemProxy As IWebProxy = WebRequest.DefaultWebProxy
    Private _ProxyLoaded As Boolean
    Public UltraProxyEnabled As Boolean
    Public UltraProxyHost As String = ""
    Public UltraProxyPort As Integer

    Private ReadOnly Property ProxyPath As String
        Get
            Return Paths.BaseThenName & "UltraProxy.json"
        End Get
    End Property

    Public Function IsValidProxy(Host As String, Port As Integer) As Boolean
        Return Not String.IsNullOrWhiteSpace(Host) AndAlso Port > 0 AndAlso Port <= 65535 AndAlso Uri.CheckHostName(Host.Trim()) <> UriHostNameType.Unknown
    End Function

    Public Sub LoadProxyConfig()
        SyncLock ProxyLock
            If _ProxyLoaded Then Return
            Try
                Dim Json = UltraJsonStore.ReadObject(ProxyPath)
                Dim Enabled As Boolean
                Boolean.TryParse(If(Json("Enabled")?.ToString(), "False"), Enabled)
                Dim Host = If(Json("Host")?.ToString(), "").Trim()
                Dim Port As Integer
                Integer.TryParse(If(Json("Port")?.ToString(), "0"), Port)
                If Enabled AndAlso Not IsValidProxy(Host, Port) Then Throw New ArgumentException("代理配置中的地址或端口无效。")
                UltraProxyEnabled = Enabled
                UltraProxyHost = Host
                UltraProxyPort = Port
            Catch ex As Exception
                Logger.Warn(ex, "读取 Ultra 代理配置失败，保留系统代理")
            End Try
            _ProxyLoaded = True
            ApplyProxyCore()
        End SyncLock
    End Sub

    Public Function SaveProxyConfig(Enabled As Boolean, Host As String, Port As Integer) As Boolean
        SyncLock ProxyLock
            Try
                Host = If(Host, "").Trim()
                If Enabled AndAlso Not IsValidProxy(Host, Port) Then Throw New ArgumentException("请填写有效主机名或 IP，以及 1–65535 的端口。")
                Dim Json As New JObject From {{"Enabled", Enabled}, {"Host", Host}, {"Port", Port}}
                UltraJsonStore.WriteObject(ProxyPath, Json)
                ' 仅在写入成功后提交内存状态，避免界面误报保存成功。
                UltraProxyEnabled = Enabled
                UltraProxyHost = Host
                UltraProxyPort = Port
                _ProxyLoaded = True
                ApplyProxyCore()
                Return True
            Catch ex As Exception
                Logger.Warn(ex, "保存 Ultra 代理配置失败")
                Return False
            End Try
        End SyncLock
    End Function

    Public Function GetProxy() As IWebProxy
        SyncLock ProxyLock
            If UltraProxyEnabled AndAlso IsValidProxy(UltraProxyHost, UltraProxyPort) Then Return New WebProxy(UltraProxyHost, UltraProxyPort)
            Return SystemProxy
        End SyncLock
    End Function

    Public Sub ApplyProxy()
        LoadProxyConfig()
        ApplyProxyCore()
    End Sub

    Private Sub ApplyProxyCore()
        WebRequest.DefaultWebProxy = GetProxy()
        Logger.Info(If(UltraProxyEnabled, "Ultra 自定义代理已应用", "Ultra 使用系统默认网络设置"))
    End Sub

    Public Function TestProxy(Host As String, Port As Integer, Url As String, TimeoutMs As Integer) As String
        Try
            If Not IsValidProxy(Host, Port) Then Return "失败：代理地址或端口无效"
            Using Handler As New HttpClientHandler With {.Proxy = New WebProxy(Host.Trim(), Port), .UseProxy = True}
                Using Client As New HttpClient(Handler)
                    Client.Timeout = TimeSpan.FromMilliseconds(Math.Max(1000, TimeoutMs))
                    Using Response = Client.GetAsync(Url).GetAwaiter().GetResult()
                        Return "HTTP " & CInt(Response.StatusCode)
                    End Using
                End Using
            End Using
        Catch ex As Exception
            Return "失败：" & ex.Message
        End Try
    End Function

    Public LastCacheHit As Boolean
    Private _CacheTime As Long
    Private _CacheKey As String = ""
    Private _CacheValue As Object

    Public Function GetCached(Of T)(Key As String, TtlMs As Long, Factory As Func(Of T)) As T
        SyncLock CacheLock
            Dim Now = GetTimeMs()
            If TypeOf _CacheValue Is T AndAlso Now - _CacheTime >= 0 AndAlso Now - _CacheTime < TtlMs AndAlso String.Equals(_CacheKey, Key, StringComparison.OrdinalIgnoreCase) Then
                LastCacheHit = True
                Return CType(_CacheValue, T)
            End If
            Dim Value = Factory()
            _CacheValue = Value
            _CacheKey = Key
            _CacheTime = GetTimeMs()
            LastCacheHit = False
            Return Value
        End SyncLock
    End Function

    Public Sub InvalidateCache()
        SyncLock CacheLock
            _CacheTime = 0
            _CacheValue = Nothing
            _CacheKey = ""
        End SyncLock
    End Sub
End Module
