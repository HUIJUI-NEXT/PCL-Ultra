Imports System.Net

''' <summary>
''' PCL Ultra 全局增强层：代理配置、性能缓存等与 UI 无关的基础设施。
''' 配置文件统一放在 程序目录\PCL\ 下，均为本机 JSON。
''' </summary>
Public Module ModUltra

#Region "代理"

    Private ReadOnly Property ProxyPath As String
        Get
            Return Paths.BaseThenName & "UltraProxy.json"
        End Get
    End Property

    Public UltraProxyEnabled As Boolean = False
    Public UltraProxyHost As String = ""
    Public UltraProxyPort As Integer = 0

    Private _ProxyLoaded As Boolean = False

    ''' <summary>
    ''' 读取代理配置（只读一次），并应用到全局 WebRequest。
    ''' </summary>
    Public Sub LoadProxyConfig()
        If _ProxyLoaded Then Return
        _ProxyLoaded = True
        Try
            If File.Exists(ProxyPath) Then
                Dim Json = FileUtils.ReadAsJson(ProxyPath)
                If Json IsNot Nothing Then
                    UltraProxyEnabled = (Json("Enabled") IsNot Nothing AndAlso Json("Enabled").ToString.ToLower = "true")
                    UltraProxyHost = If(Json("Host")?.ToString, "").Trim
                    Integer.TryParse(If(Json("Port")?.ToString, "0"), UltraProxyPort)
                End If
            End If
        Catch ex As Exception
            Logger.Warn(ex, "读取 Ultra 代理配置失败")
        End Try
        ApplyProxyCore()
    End Sub

    Public Sub SaveProxyConfig(Enabled As Boolean, Host As String, Port As Integer)
        UltraProxyEnabled = Enabled
        UltraProxyHost = If(Host, "").Trim
        UltraProxyPort = Port
        _ProxyLoaded = True
        Try
            Dim Json As New JObject
            Json("Enabled") = Enabled
            Json("Host") = UltraProxyHost
            Json("Port") = UltraProxyPort
            FileUtils.Write(ProxyPath, Json.ToString)
        Catch ex As Exception
            Logger.Warn(ex, "保存 Ultra 代理配置失败")
        End Try
        ApplyProxyCore()
    End Sub

    Public Function GetProxy() As IWebProxy
        Try
            If Not UltraProxyEnabled OrElse UltraProxyHost = "" OrElse UltraProxyPort <= 0 Then Return Nothing
            Return New WebProxy(UltraProxyHost, UltraProxyPort)
        Catch
            Return Nothing
        End Try
    End Function

    Public Sub ApplyProxy()
        LoadProxyConfig()
        ApplyProxyCore()
    End Sub

    Private Sub ApplyProxyCore()
        Try
            Dim P = GetProxy()
            WebRequest.DefaultWebProxy = P
            If P IsNot Nothing Then
                Logger.Info($"Ultra 代理已生效：{UltraProxyHost}:{UltraProxyPort}")
            Else
                Logger.Info("Ultra 代理未启用（直连）")
            End If
        Catch ex As Exception
            Logger.Warn(ex, "应用 Ultra 代理失败")
        End Try
    End Sub

    ''' <summary>
    ''' 用指定代理实测一次连通性（不依赖全局设置）。
    ''' </summary>
    Public Function TestProxy(Host As String, Port As Integer, Url As String, TimeoutMs As Integer) As String
        Try
            Dim H As New HttpClientHandler With {
                .Proxy = New WebProxy(If(Host, "").Trim, Port),
                .UseProxy = True
            }
            Using Client As New HttpClient(H)
                Client.Timeout = TimeSpan.FromMilliseconds(TimeoutMs)
                Using Resp = Client.GetAsync(Url).Result
                    Return "HTTP " & CInt(Resp.StatusCode)
                End Using
            End Using
        Catch ex As Exception
            Dim Inner = If(ex.InnerException, ex)
            Return "失败：" & Inner.Message
        End Try
    End Function

#End Region

#Region "性能：Ultra 面板扫描缓存"

    Public LastCacheHit As Boolean = False

    Private _CacheTime As Long = 0
    Private _CacheKey As String = ""
    Private _CacheValue As Object = Nothing

    ''' <summary>
    ''' 以 Key（通常是 MC 文件夹）为缓存键，在 TTL 内复用扫描结果，避免每次切页都遍历磁盘。
    ''' </summary>
    Public Function GetCached(Of T)(Key As String, TtlMs As Long, Factory As Func(Of T)) As T
        Dim Now = GetTimeMs()
        If _CacheValue IsNot Nothing AndAlso Now - _CacheTime < TtlMs AndAlso _CacheKey = Key Then
            LastCacheHit = True
            Return CType(_CacheValue, T)
        End If
        LastCacheHit = False
        Dim V As T = Factory()
        _CacheValue = V
        _CacheKey = Key
        _CacheTime = Now
        Return V
    End Function

    Public Sub InvalidateCache()
        _CacheTime = 0
        _CacheValue = Nothing
        _CacheKey = ""
    End Sub

#End Region

End Module
