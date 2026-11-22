Imports System.Diagnostics
Imports System.IO
Imports System.IO.Compression
Imports System.Linq
Imports System.Text
Imports System.Text.RegularExpressions
Imports Newtonsoft.Json.Linq

''' <summary>EasyTier 联机房间配置。凭据只保存在本机启动器目录。</summary>
Public Class UltraMultiplayerConfig
    Public Property NetworkName As String = ""
    Public Property NetworkSecret As String = ""
    Public Property Peers As String = "tcp://public.easytier.cn:11010"
    Public Property UseDhcp As Boolean = True
    Public Property StaticSubnet As String = "10.126.126.0/24"
    Public Property ListenPort As Integer = 11010
    Public Property Hostname As String = ""
End Class

Public Enum MultiplayerStartResult
    Started
    AlreadyRunning
    CoreMissing
    InvalidConfig
    Failed
End Enum

''' <summary>通过 EasyTier 命令行核心组建虚拟局域网，让朋友能连接到本机的 Minecraft 局域网世界。</summary>
Public NotInheritable Class UltraProMultiplayer
    Public Const DownloadPage As String = "https://easytier.cn/guide/download.html"
    Public Const DefaultPeer As String = "tcp://public.easytier.cn:11010"

    Private Shared ReadOnly Gate As New Object()
    Private Shared ReadOnly Output As New List(Of String)
    Private Shared CoreProcess As Process

    Private Sub New()
    End Sub

    Public Shared ReadOnly Property ConfigPath As String
        Get
            Return Path.Combine(Paths.BaseThenName, "UltraMultiplayer.json")
        End Get
    End Property

    Public Shared ReadOnly Property LogPath As String
        Get
            Return Path.Combine(Paths.BaseThenName, "UltraMultiplayer.log")
        End Get
    End Property

    Public Shared Function LoadConfig() As UltraMultiplayerConfig
        Dim Result As New UltraMultiplayerConfig()
        Try
            If Not File.Exists(ConfigPath) Then Return Result
            Dim Json = UltraJsonStore.ReadObject(ConfigPath)
            If Json("NetworkName") IsNot Nothing Then Result.NetworkName = Json.Value(Of String)("NetworkName")
            If Json("NetworkSecret") IsNot Nothing Then Result.NetworkSecret = Json.Value(Of String)("NetworkSecret")
            If Json("Peers") IsNot Nothing Then Result.Peers = Json.Value(Of String)("Peers")
            If Json("UseDhcp") IsNot Nothing Then Result.UseDhcp = Json.Value(Of Boolean)("UseDhcp")
            If Json("StaticSubnet") IsNot Nothing Then Result.StaticSubnet = Json.Value(Of String)("StaticSubnet")
            If Json("ListenPort") IsNot Nothing Then Result.ListenPort = Json.Value(Of Integer)("ListenPort")
            If Json("Hostname") IsNot Nothing Then Result.Hostname = Json.Value(Of String)("Hostname")
        Catch ex As Exception
            Logger.Warn("无法读取联机配置，将使用默认值：" & ex.Message)
        End Try
        Return Result
    End Function

    Public Shared Sub SaveConfig(Config As UltraMultiplayerConfig)
        If Config Is Nothing Then Throw New ArgumentNullException(NameOf(Config))
        Dim Json As New JObject From {
            {"SchemaVersion", 1},
            {"NetworkName", If(Config.NetworkName, "")},
            {"NetworkSecret", If(Config.NetworkSecret, "")},
            {"Peers", If(Config.Peers, "")},
            {"UseDhcp", Config.UseDhcp},
            {"StaticSubnet", If(Config.StaticSubnet, "")},
            {"ListenPort", Math.Max(0, Config.ListenPort)},
            {"Hostname", If(Config.Hostname, "")}
        }
        UltraJsonStore.WriteObject(ConfigPath, Json)
    End Sub

    ''' <summary>在启动器目录、EasyTier 子目录与常见安装位置寻找命令行核心。</summary>
    Public Shared Function FindCore() As String
        Dim Candidates As String() = {
            Path.Combine(Paths.Base, "EasyTier", "easytier-core.exe"),
            Path.Combine(Paths.Base, "easytier-core.exe"),
            Path.Combine(Paths.Base, "EasyTier", "easytier-core", "easytier-core.exe"),
            Path.Combine(Paths.BaseThenName, "EasyTier", "easytier-core.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "EasyTier", "easytier-core.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "EasyTier", "easytier-core.exe")
        }
        For Each Item In Candidates
            If File.Exists(Item) Then Return Item
        Next
        For Each Item In Process.GetProcessesByName("easytier-core")
            Try
                If Not String.IsNullOrEmpty(Item.MainModule?.FileName) Then Return Item.MainModule.FileName
            Catch
                ' 没有权限读取别的进程路径时忽略。
            End Try
        Next
        Return ""
    End Function

    ''' <summary>随包内置的 EasyTier 压缩包；核心缺失时解压到启动器目录并返回路径。</summary>
    Public Shared Function EnsureBundledCore() As String
        Dim Found = FindCore()
        If Found <> "" Then Return Found
        Dim Targets As String() = {Path.Combine(Paths.Base, "EasyTier"), Path.Combine(Paths.BaseThenName, "EasyTier")}
        For Each Target In Targets
            Try
                Dim Info = System.Windows.Application.GetResourceStream(New Uri("Resources/EasyTier/easytier-core.zip", UriKind.Relative))
                If Info Is Nothing Then Return ""
                Directory.CreateDirectory(Target)
                Using Stream = Info.Stream
                    Using Archive As New ZipArchive(Stream, ZipArchiveMode.Read)
                        For Each Entry In Archive.Entries
                            If String.IsNullOrEmpty(Entry.Name) Then Continue For
                            Entry.ExtractToFile(Path.Combine(Target, Entry.Name), True)
                        Next
                    End Using
                End Using
                Found = FindCore()
                If Found <> "" Then Return Found
            Catch ex As UnauthorizedAccessException
                '启动器位于受保护目录时改用用户数据目录。
            Catch ex As Exception
                Logger.Warn("解压内置 EasyTier 失败：" & ex.Message)
                Return ""
            End Try
        Next
        Return ""
    End Function

    Public Shared ReadOnly Property IsInstalled As Boolean
        Get
            Return FindCore() <> ""
        End Get
    End Property

    Public Shared ReadOnly Property IsRunning As Boolean
        Get
            SyncLock Gate
                If CoreProcess IsNot Nothing AndAlso Not CoreProcess.HasExited Then Return True
            End SyncLock
            Return Process.GetProcessesByName("easytier-core").Length > 0
        End Get
    End Property

    ''' <summary>把配置整理成一行可复制的启动参数，便于排查。</summary>
    Public Shared Function BuildArguments(Config As UltraMultiplayerConfig) As String
        If Config Is Nothing Then Return ""
        Dim Parts As New List(Of String)
        If Config.UseDhcp Then
            Parts.Add("-d")
        ElseIf Not String.IsNullOrWhiteSpace(Config.StaticSubnet) Then
            Parts.Add("-i")
            Parts.Add(Quote(Config.StaticSubnet.Trim()))
        End If
        If Not String.IsNullOrWhiteSpace(Config.NetworkName) Then
            Parts.Add("--network-name")
            Parts.Add(Quote(Config.NetworkName.Trim()))
        End If
        If Not String.IsNullOrWhiteSpace(Config.NetworkSecret) Then
            Parts.Add("--network-secret")
            Parts.Add(Quote(Config.NetworkSecret))
        End If
        For Each Peer In SplitPeers(Config.Peers)
            Parts.Add("-p")
            Parts.Add(Quote(Peer))
        Next
        If Config.ListenPort > 0 Then
            Parts.Add("-l")
            Parts.Add(Config.ListenPort.ToString())
        End If
        If Not String.IsNullOrWhiteSpace(Config.Hostname) Then
            Parts.Add("--hostname")
            Parts.Add(Quote(Config.Hostname.Trim()))
        End If
        Return String.Join(" ", Parts)
    End Function

    Public Shared Function Start(Config As UltraMultiplayerConfig) As MultiplayerStartResult
        If Config Is Nothing Then Return MultiplayerStartResult.InvalidConfig
        If IsRunning Then Return MultiplayerStartResult.AlreadyRunning
        Dim Core = EnsureBundledCore()
        If Core = "" Then Return MultiplayerStartResult.CoreMissing
        If String.IsNullOrWhiteSpace(Config.NetworkName) OrElse String.IsNullOrWhiteSpace(Config.NetworkSecret) Then
            Return MultiplayerStartResult.InvalidConfig
        End If
        Dim Arguments = BuildArguments(Config)
        Try
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath))
            File.WriteAllText(LogPath, "PCL Ultra 联机房间" & vbCrLf &
                              "启动：" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") & vbCrLf &
                              "核心：" & Core & vbCrLf &
                              "参数：" & Arguments & vbCrLf & vbCrLf, New UTF8Encoding(False))
        Catch ex As Exception
            Logger.Warn("无法写入联机日志：" & ex.Message)
        End Try
        SyncLock Gate
            Output.Clear()
        End SyncLock
        Try
            Dim Info As New ProcessStartInfo(Core) With {
                .Arguments = Arguments,
                .UseShellExecute = False,
                .CreateNoWindow = True,
                .RedirectStandardOutput = True,
                .RedirectStandardError = True,
                .WorkingDirectory = Path.GetDirectoryName(Core)
            }
            Dim Proc As New Process With {.StartInfo = Info, .EnableRaisingEvents = True}
            AddHandler Proc.OutputDataReceived, AddressOf OnCoreOutput
            AddHandler Proc.ErrorDataReceived, AddressOf OnCoreOutput
            AddHandler Proc.Exited, AddressOf OnCoreExited
            If Not Proc.Start() Then
                Proc.Dispose()
                Return MultiplayerStartResult.Failed
            End If
            Proc.BeginOutputReadLine()
            Proc.BeginErrorReadLine()
            SyncLock Gate
                CoreProcess = Proc
            End SyncLock
            Return MultiplayerStartResult.Started
        Catch ex As Exception
            AppendLog("启动失败：" & ex.Message)
            Return MultiplayerStartResult.Failed
        End Try
    End Function

    Public Shared Sub [Stop]()
        SyncLock Gate
            If CoreProcess IsNot Nothing Then
                Try
                    If Not CoreProcess.HasExited Then CoreProcess.Kill()
                Catch ex As Exception
                    Logger.Warn("无法结束联机进程：" & ex.Message)
                End Try
                Try
                    CoreProcess.Dispose()
                Catch
                End Try
                CoreProcess = Nothing
            End If
        End SyncLock
        For Each Item In Process.GetProcessesByName("easytier-core")
            Try
                Item.Kill()
            Catch
            End Try
        Next
        AppendLog("已停止 EasyTier 联机核心。")
    End Sub

    Public Shared Function RecentLog(LineCount As Integer) As String
        SyncLock Gate
            Dim Count = Math.Max(1, LineCount)
            Dim Start = Math.Max(0, Output.Count - Count)
            Return String.Join(Environment.NewLine, Output.Skip(Start))
        End SyncLock
    End Function

    ''' <summary>从核心输出里推断本机虚拟 IPv4，供复制联机信息使用。</summary>
    Public Shared Function DetectedIp() As String
        SyncLock Gate
            For i = Output.Count - 1 To 0 Step -1
                Dim Line = Output(i)
                If Line.IndexOf("ip", StringComparison.OrdinalIgnoreCase) < 0 Then Continue For
                Dim Match = Regex.Match(Line, "\b(10|172|192)\.\d{1,3}\.\d{1,3}\.\d{1,3}\b")
                If Match.Success Then Return Match.Value
            Next
        End SyncLock
        Return ""
    End Function

    Public Shared Function BuildShareText(Config As UltraMultiplayerConfig) As String
        Dim Ip = DetectedIp()
        Dim Room As New StringBuilder()
        Room.AppendLine("PCL Ultra 联机房间")
        Room.AppendLine("网络名称：" & Config.NetworkName)
        Room.AppendLine("网络密码：" & Config.NetworkSecret)
        Room.AppendLine("共享节点：" & Config.Peers)
        Room.AppendLine("虚拟 IP：" & If(Ip = "", "启动后可在日志中查看", Ip))
        Room.AppendLine()
        Room.AppendLine("联机步骤：")
        Room.AppendLine("1. 主机进入单人游戏，按 Esc → 对局域网开放。")
        Room.AppendLine("2. 把聊天栏提示的端口记下来（例如 54321）。")
        Room.AppendLine("3. 朋友在多人游戏 → 直接连接，输入 " & If(Ip = "", "<本机虚拟 IP>", Ip) & ":<端口>。")
        Room.AppendLine("4. 所有人使用相同的网络名称、密码与共享节点。")
        Return Room.ToString()
    End Function

    Private Shared Sub OnCoreOutput(sender As Object, e As DataReceivedEventArgs)
        If e Is Nothing OrElse String.IsNullOrWhiteSpace(e.Data) Then Return
        AppendLog(e.Data)
    End Sub

    Private Shared Sub OnCoreExited(sender As Object, e As EventArgs)
        Dim Code = "?"
        Try
            Code = DirectCast(sender, Process).ExitCode.ToString()
        Catch
        End Try
        AppendLog("easytier-core 已退出（代码 " & Code & "）。若提示权限不足，请以管理员身份运行启动器。")
    End Sub

    Private Shared Sub AppendLog(Line As String)
        SyncLock Gate
            Output.Add(Line)
            If Output.Count > 600 Then Output.RemoveRange(0, Output.Count - 600)
        End SyncLock
        Try
            File.AppendAllText(LogPath, Line & vbCrLf, New UTF8Encoding(False))
        Catch
        End Try
    End Sub

    Private Shared Function SplitPeers(Value As String) As IEnumerable(Of String)
        If String.IsNullOrWhiteSpace(Value) Then Return Enumerable.Empty(Of String)()
        Return Value.Split(New Char() {" "c, ","c, ";"c, vbCr, vbLf}, StringSplitOptions.RemoveEmptyEntries).
            Select(Function(Item) Item.Trim()).
            Where(Function(Item) Item.Length > 0)
    End Function

    Private Shared Function Quote(Value As String) As String
        If Value.IndexOfAny(New Char() {" "c, ";"c}) >= 0 Then Return """" & Value.Replace("""", "\""") & """"
        Return Value
    End Function
End Class
