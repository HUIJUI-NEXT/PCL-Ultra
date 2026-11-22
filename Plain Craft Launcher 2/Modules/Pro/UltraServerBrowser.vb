Imports System.Globalization
Imports System.IO
Imports System.Net
Imports System.Net.Sockets
Imports System.Text
Imports System.Threading
Imports System.Threading.Tasks
Imports Newtonsoft.Json.Linq
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

''' <summary>
''' Java Edition server list. Sends only status/latency packets, never login credentials.
''' Local/private endpoints are intentionally supported. No room hosting, relay or SRV discovery.
''' All instance methods and UI construction are used on the WPF dispatcher.
''' </summary>
Public Class UltraServerBrowser
    Inherits Grid

    Public Const MaximumServers As Integer = 100
    Public Const ProbeTimeoutMilliseconds As Integer = 2500
    Private Const MaximumPacketBytes As Integer = 65536
    Private Shared ReadOnly StrictUtf8 As New UTF8Encoding(False, True)
    Private Shared ReadOnly ProbeSlots As New SemaphoreSlim(4, 4)

    Public NotInheritable Class ServerAddress
        Public ReadOnly Property Host As String
        Public ReadOnly Property Port As Integer
        Public ReadOnly Property Address As String
        Friend Sub New(hostValue As String, portValue As Integer)
            Host = hostValue
            Port = portValue
            Address = If(hostValue.Contains(":"), "[" & hostValue & "]", hostValue) & ":" & portValue.ToString(CultureInfo.InvariantCulture)
        End Sub
        Public Overrides Function ToString() As String
            Return Address
        End Function
    End Class

    Public NotInheritable Class ServerStatus
        Public Property Online As Boolean
        Public Property Description As String = ""
        Public Property VersionName As String = ""
        Public Property Protocol As Integer = -1
        Public Property PlayersOnline As Integer = 0
        Public Property PlayersMaximum As Integer = 0
        Public Property LatencyMilliseconds As Long = -1
        Public Property FaviconDataUri As String = Nothing
        Public Property [Error] As String = ""
    End Class

    Private NotInheritable Class SavedServer
        Public Address As ServerAddress
        Public Favorite As Boolean
        Public LastJoinedUtc As DateTimeOffset = DateTimeOffset.MinValue
    End Class

    Private ReadOnly Entries As New List(Of SavedServer)
    Private ReadOnly Statuses As New Dictionary(Of String, ServerStatus)(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly RowStatuses As New Dictionary(Of String, TextBlock)(StringComparer.OrdinalIgnoreCase)
    Private ReadOnly AddressInput As New MyTextBox With {.MaxLength = 300, .MinWidth = 240, .MaxWidth = 580, .Height = 34, .VerticalContentAlignment = VerticalAlignment.Center, .Margin = New Thickness(0, 0, 8, 8), .HintText = "主机名或 IP:端口"}
    Private ReadOnly Filter As New ComboBox With {.Width = 130, .Height = 32, .Margin = New Thickness(0, 0, 8, 8)}
    Private ReadOnly Rows As New StackPanel
    Private ReadOnly Footer As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 12, 0, 0), .Opacity = 0.78}
    Private RefreshCancellation As CancellationTokenSource
    Private RefreshGeneration As Integer
    Private StoreLoaded As Boolean
    Private ReadOnly CompatibilityButton As MyButton

    Public Event CompatibilityRequested As EventHandler
    ''' <summary>Enable only after the parent wires CompatibilityRequested to its preserved P2P UI.</summary>
    Public Property ShowCompatibilityEntry As Boolean
        Get
            Return CompatibilityButton.Visibility = Visibility.Visible
        End Get
        Set(value As Boolean)
            CompatibilityButton.Visibility = If(value, Visibility.Visible, Visibility.Collapsed)
        End Set
    End Property

    Public Sub New()
        Margin = New Thickness(22, 16, 22, 20)
        RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        RowDefinitions.Add(New RowDefinition With {.Height = New GridLength(1, GridUnitType.Star)})
        RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Dim heading As New StackPanel With {.Margin = New Thickness(0, 0, 0, 16)}
        heading.Children.Add(New TextBlock With {.Text = "服务器 · 一起游玩", .FontSize = 26, .FontWeight = FontWeights.SemiBold})
        heading.Children.Add(New TextBlock With {.Text = "保存真实 Minecraft Java 服务器，查看状态，再用当前实例加入。内网与本地私服也可使用，请仅连接你信任的地址。", .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 7, 0, 0), .Opacity = 0.76})
        Children.Add(heading)
        Dim tools As New WrapPanel With {.Margin = New Thickness(0, 0, 0, 8)}
        AddressInput.ToolTip = "主机名、IPv4、[IPv6]:端口；默认端口 25565。不接受网页链接。"
        tools.Children.Add(AddressInput)
        tools.Children.Add(ActionButton("添加地址", Sub() AddAddress(AddressInput.Text)))
        tools.Children.Add(ActionButton("粘贴导入", AddressOf ImportClipboard))
        tools.Children.Add(ActionButton("刷新状态", AddressOf RefreshServers))
        Filter.Items.Add("全部服务器")
        Filter.Items.Add("仅收藏")
        Filter.Items.Add("最近加入")
        Filter.SelectedIndex = 0
        AddHandler Filter.SelectionChanged, Sub() RenderRows()
        tools.Children.Add(Filter)
        CompatibilityButton = ActionButton("旧版 P2P（兼容）", Sub() RaiseEvent CompatibilityRequested(Me, EventArgs.Empty))
        CompatibilityButton.Visibility = Visibility.Collapsed
        tools.Children.Add(CompatibilityButton)
        SetRow(tools, 1)
        Children.Add(tools)
        Dim scroller As New ScrollViewer With {.Content = Rows, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled}
        SetRow(scroller, 2)
        Children.Add(scroller)
        SetRow(Footer, 3)
        Children.Add(Footer)
        AddHandler AddressInput.KeyDown, Sub(sender, e)
                                            If e.Key = System.Windows.Input.Key.Enter Then
                                                AddAddress(AddressInput.Text)
                                                e.Handled = True
                                            End If
                                        End Sub
        AddHandler Loaded, AddressOf BrowserLoaded
        AddHandler Unloaded, Sub() CancelRefresh()
    End Sub

    Private Sub EnsureStoreLoaded()
        If StoreLoaded Then Return
        StoreLoaded = True
        LoadServers()
    End Sub

    Private Sub BrowserLoaded(sender As Object, e As RoutedEventArgs)
        EnsureStoreLoaded()
        RenderRows()
        If Footer.Text = "" Then Footer.Text = "手动刷新才会探测地址；状态正常不代表版本、模组或账号条件一定匹配。不提供房间托管、穿透或中继；暂不解析 DNS SRV，请填写实际主机和端口。"
    End Sub

    Private Shared Function ActionButton(text As String, action As Action) As MyButton
        Dim button As New MyButton With {.Text = text, .Height = 32, .MinWidth = 76, .Padding = New Thickness(10, 0, 10, 0), .Margin = New Thickness(0, 0, 8, 8)}
        AddHandler button.Click, Sub() action()
        Return button
    End Function

    ''' <summary>Accepts a host, host:port, [IPv6]:port, or bare IPv6 with default port. URLs are rejected.</summary>
    Public Shared Function TryParseAddress(value As String, ByRef parsed As ServerAddress, ByRef errorMessage As String) As Boolean
        parsed = Nothing
        errorMessage = "请输入服务器地址，例如 play.example.org:25565。"
        If String.IsNullOrWhiteSpace(value) Then Return False
        Dim source = value.Trim()
        If source.Length > 300 OrElse source.Any(Function(c) Char.IsWhiteSpace(c) OrElse Char.IsControl(c)) OrElse source.IndexOfAny(New Char() {"/"c, "\"c, "?"c, "#"c, "@"c, "%"c}) >= 0 Then
            errorMessage = "只接受服务器主机名与端口，不接受网址、路径、空白或 IPv6 区域标识。"
            Return False
        End If
        Dim hostValue As String
        Dim portText As String = Nothing
        If source.StartsWith("[", StringComparison.Ordinal) Then
            Dim closing = source.IndexOf("]"c)
            If closing <= 1 Then Return False
            hostValue = source.Substring(1, closing - 1)
            Dim remainder = source.Substring(closing + 1)
            If remainder.Length > 0 Then
                If Not remainder.StartsWith(":", StringComparison.Ordinal) Then Return False
                portText = remainder.Substring(1)
            End If
            Dim ipv6 As IPAddress = Nothing
            If Not IPAddress.TryParse(hostValue, ipv6) OrElse ipv6.AddressFamily <> AddressFamily.InterNetworkV6 Then Return False
            hostValue = ipv6.ToString()
        Else
            If source.Contains("[") OrElse source.Contains("]") Then Return False
            Dim colonCount = source.Count(Function(c) c = ":"c)
            If colonCount > 1 Then
                Dim ipv6 As IPAddress = Nothing
                If Not IPAddress.TryParse(source, ipv6) OrElse ipv6.AddressFamily <> AddressFamily.InterNetworkV6 Then
                    errorMessage = "IPv6 自定义端口请使用 [IPv6]:端口。"
                    Return False
                End If
                hostValue = ipv6.ToString()
            Else
                Dim colon = source.LastIndexOf(":"c)
                hostValue = If(colon < 0, source, source.Substring(0, colon))
                If colon >= 0 Then portText = source.Substring(colon + 1)
                Dim ipv4 As IPAddress = Nothing
                If IPAddress.TryParse(hostValue, ipv4) Then
                    If ipv4.AddressFamily <> AddressFamily.InterNetwork Then Return False
                    ' Reject noncanonical shortened, octal and integer IPv4 spellings.
                    If Not String.Equals(hostValue, ipv4.ToString(), StringComparison.Ordinal) Then Return False
                    hostValue = ipv4.ToString()
                Else
                    Try
                        hostValue = New IdnMapping().GetAscii(hostValue.TrimEnd("."c)).ToLowerInvariant()
                    Catch ex As ArgumentException
                        Return False
                    End Try
                    If hostValue.Length = 0 OrElse hostValue.Length > 253 Then Return False
                    For Each label In hostValue.Split("."c)
                        If label.Length = 0 OrElse label.Length > 63 OrElse label.StartsWith("-", StringComparison.Ordinal) OrElse label.EndsWith("-", StringComparison.Ordinal) OrElse label.Any(Function(c) Not ((c >= "a"c AndAlso c <= "z"c) OrElse (c >= "0"c AndAlso c <= "9"c) OrElse c = "-"c)) Then Return False
                    Next
                End If
            End If
        End If
        Dim portValue As Integer = 25565
        If portText IsNot Nothing AndAlso (portText.Length = 0 OrElse portText.Length > 5 OrElse portText.Any(Function(c) c < "0"c OrElse c > "9"c) OrElse Not Integer.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, portValue) OrElse portValue < 1 OrElse portValue > 65535) Then
            errorMessage = "端口必须为 1 至 65535 的整数。"
            Return False
        End If
        parsed = New ServerAddress(hostValue, portValue)
        errorMessage = Nothing
        Return True
    End Function

    Private ReadOnly Property StorePath As String
        Get
            Return Path.Combine(Paths.BaseThenName, "UltraServers.json")
        End Get
    End Property

    Private Sub LoadServers()
        Try
            If File.Exists(StorePath) AndAlso New FileInfo(StorePath).Length > 131072 Then Throw New InvalidDataException("服务器列表文件过大。")
            Dim saved = TryCast(UltraJsonStore.ReadObject(StorePath)("servers"), JArray)
            If saved Is Nothing Then Return
            For Each item As JObject In saved.OfType(Of JObject)().Take(MaximumServers)
                Dim parsed As ServerAddress = Nothing, parseError As String = Nothing
                If Not TryParseAddress(CStr(item("address")), parsed, parseError) OrElse Entries.Any(Function(entry) entry.Address.Address.Equals(parsed.Address, StringComparison.OrdinalIgnoreCase)) Then Continue For
                Dim joined As DateTimeOffset
                DateTimeOffset.TryParse(CStr(item("lastJoinedUtc")), CultureInfo.InvariantCulture, DateTimeStyles.None, joined)
                Entries.Add(New SavedServer With {.Address = parsed, .Favorite = item.Value(Of Boolean?)("favorite").GetValueOrDefault(), .LastJoinedUtc = joined})
            Next
        Catch ex As Exception
            Footer.Text = "本地服务器列表读取失败，未连接任何服务器：" & ex.Message
        End Try
    End Sub

    Private Function SaveServers() As Boolean
        Try
            Dim array As New JArray
            For Each entry In Entries.Take(MaximumServers)
                array.Add(New JObject(New JProperty("address", entry.Address.Address), New JProperty("favorite", entry.Favorite), New JProperty("lastJoinedUtc", entry.LastJoinedUtc.ToString("O", CultureInfo.InvariantCulture))))
            Next
            UltraJsonStore.WriteObject(StorePath, New JObject(New JProperty("schema", 1), New JProperty("servers", array)))
            Return True
        Catch ex As Exception
            Footer.Text = "更改已用于当前页面，但写入本地列表失败：" & ex.Message
            Return False
        End Try
    End Function

    Public Function AddAddress(value As String) As Boolean
        EnsureStoreLoaded()
        Dim parsed As ServerAddress = Nothing, parseError As String = Nothing
        If Not TryParseAddress(value, parsed, parseError) Then
            Footer.Text = parseError
            Return False
        End If
        If Entries.Any(Function(entry) entry.Address.Address.Equals(parsed.Address, StringComparison.OrdinalIgnoreCase)) Then
            Footer.Text = "此地址已在列表中。"
            Return False
        End If
        If Entries.Count >= MaximumServers Then
            Footer.Text = "最多保存 100 个服务器，请先移除不需要的条目。"
            Return False
        End If
        Entries.Add(New SavedServer With {.Address = parsed})
        If SaveServers() Then Footer.Text = "地址已保存。点击刷新状态进行真实服务器探测。"
        AddressInput.Clear()
        RenderRows()
        Return True
    End Function

    Private Sub ImportClipboard()
        EnsureStoreLoaded()
        Try
            Dim text = Clipboard.GetText()
            If text.Length > 32768 Then
                Footer.Text = "粘贴内容过长，单次最多 32 KiB。"
                Return
            End If
            Dim added As Integer = 0, rejected As Integer = 0
            For Each line In text.Split(New String() {vbCrLf, vbLf, vbCr}, StringSplitOptions.RemoveEmptyEntries).Take(MaximumServers + 1)
                Dim parsed As ServerAddress = Nothing, parseError As String = Nothing
                If Entries.Count >= MaximumServers OrElse Not TryParseAddress(line, parsed, parseError) Then
                    rejected += 1
                ElseIf Not Entries.Any(Function(entry) entry.Address.Address.Equals(parsed.Address, StringComparison.OrdinalIgnoreCase)) Then
                    Entries.Add(New SavedServer With {.Address = parsed})
                    added += 1
                End If
            Next
            If SaveServers() Then Footer.Text = $"已导入 {added} 个地址，跳过 {rejected} 个无效或超额条目；重复地址不重复添加。"
            RenderRows()
        Catch ex As Exception
            Footer.Text = "无法读取剪贴板，请直接输入地址。"
        End Try
    End Sub

    Private Sub RenderRows()
        Rows.Children.Clear()
        RowStatuses.Clear()
        Dim visible As IEnumerable(Of SavedServer) = Entries
        If Filter.SelectedIndex = 1 Then visible = visible.Where(Function(entry) entry.Favorite)
        If Filter.SelectedIndex = 2 Then visible = visible.Where(Function(entry) entry.LastJoinedUtc > DateTimeOffset.MinValue)
        Dim ordered = If(Filter.SelectedIndex = 2, visible.OrderByDescending(Function(entry) entry.LastJoinedUtc).ThenBy(Function(entry) entry.Address.Address), visible.OrderByDescending(Function(entry) entry.Favorite).ThenByDescending(Function(entry) entry.LastJoinedUtc).ThenBy(Function(entry) entry.Address.Address)).ToList()
        If ordered.Count = 0 Then
            Rows.Children.Add(New TextBlock With {.Text = "这里还没有服务器。添加朋友提供的地址，或切换列表筛选。", .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(10, 28, 10, 28), .Opacity = 0.72})
            Return
        End If
        For Each entry In ordered
            Dim current = entry
            Dim body As New StackPanel
            body.Children.Add(New TextBlock With {.Text = If(entry.Favorite, "★  ", "") & entry.Address.Address, .FontSize = 16, .FontWeight = FontWeights.SemiBold, .TextWrapping = TextWrapping.Wrap})
            Dim statusText As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 8, 0, 10), .Opacity = 0.8}
            RowStatuses(entry.Address.Address) = statusText
            body.Children.Add(statusText)
            UpdateRow(entry.Address.Address)
            Dim actions As New WrapPanel
            actions.Children.Add(ActionButton("加入服务器", Sub() JoinServer(current)))
            actions.Children.Add(ActionButton(If(entry.Favorite, "取消收藏", "收藏"), Sub()
                                                                                       current.Favorite = Not current.Favorite
                                                                                       SaveServers()
                                                                                       RenderRows()
                                                                                   End Sub))
            actions.Children.Add(ActionButton("复制地址", Sub()
                                                         Try
                                                             Clipboard.SetText(current.Address.Address)
                                                             Footer.Text = "已复制纯服务器地址，不包含账号信息。"
                                                         Catch ex As Exception
                                                             Footer.Text = "剪贴板暂不可用。"
                                                         End Try
                                                     End Sub))
            actions.Children.Add(ActionButton("移除", Sub()
                                                       CancelRefresh()
                                                       Entries.Remove(current)
                                                       Statuses.Remove(current.Address.Address)
                                                       SaveServers()
                                                       RenderRows()
                                                   End Sub))
            body.Children.Add(actions)
            Dim surface As New Border With {.CornerRadius = New CornerRadius(15), .Padding = New Thickness(18, 16, 18, 8), .Margin = New Thickness(0, 0, 0, 12), .Child = body}
            surface.SetResourceReference(Border.BackgroundProperty, "UltraAuxiliarySurface")
            Rows.Children.Add(surface)
        Next
    End Sub

    Private Sub JoinServer(entry As SavedServer)
        Dim selected = McInstanceSelected
        If selected Is Nothing Then
            Footer.Text = "请先在游戏库选择与服务器版本及模组匹配的实例。"
            If FrmMain IsNot Nothing Then FrmMain.PageChange(FormMain.PageType.InstanceSelect)
            Return
        End If
        If McLaunchStart(New McLaunchOptions With {.ServerIp = entry.Address.Address, .Instance = selected}) Then
            entry.LastJoinedUtc = DateTimeOffset.UtcNow
            If SaveServers() Then Footer.Text = "已提交游戏启动请求；是否成功进入服务器由游戏连接结果决定。"
            RenderRows()
        Else
            Footer.Text = "未开始新的游戏启动，请查看启动器提示。"
        End If
    End Sub

    Private Sub UpdateRow(address As String)
        Dim row As TextBlock = Nothing
        If Not RowStatuses.TryGetValue(address, row) Then Return
        Dim status As ServerStatus = Nothing
        If Not Statuses.TryGetValue(address, status) Then
            row.Text = "尚未探测 · 点击刷新状态查看 MOTD、版本、人数与延迟。"
        ElseIf Not status.Online Then
            row.Text = "暂不可达 · " & status.Error
        Else
            Dim latency = If(status.LatencyMilliseconds >= 0, status.LatencyMilliseconds.ToString(CultureInfo.InvariantCulture) & " ms", "延迟未返回")
            row.Text = status.Description & vbCrLf & $"{status.VersionName} · 协议 {status.Protocol} · {status.PlayersOnline}/{status.PlayersMaximum} 人 · {latency}"
            If status.Error <> "" Then row.Text &= vbCrLf & status.Error
        End If
    End Sub

    Public Sub CancelRefresh()
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(AddressOf CancelRefresh))
            Return
        End If
        RefreshGeneration += 1
        Dim old = RefreshCancellation
        RefreshCancellation = Nothing
        If old IsNot Nothing Then old.Cancel()
        ' The refresh operation owns and disposes its own CTS after all probes finish.
    End Sub

    Public Async Sub RefreshServers()
        If Not Dispatcher.CheckAccess() Then
            '仅排队到 UI 线程；由 UI 刷新方法继续管理取消与清理，不阻塞调用线程。
            Dim PendingRefresh As System.Windows.Threading.DispatcherOperation = Dispatcher.BeginInvoke(New Action(AddressOf RefreshServers))
            Return
        End If
        'Some embedding paths invoke a dispatcher thread without installing its context.
        'Capture an explicit WPF context so the final UI/CTS cleanup stays dispatcher-owned.
        If Not TypeOf SynchronizationContext.Current Is System.Windows.Threading.DispatcherSynchronizationContext Then
            Dim previousContext = SynchronizationContext.Current
            Try
                SynchronizationContext.SetSynchronizationContext(New System.Windows.Threading.DispatcherSynchronizationContext(Dispatcher))
                RefreshServers()
            Finally
                SynchronizationContext.SetSynchronizationContext(previousContext)
            End Try
            Return
        End If
        EnsureStoreLoaded()
        CancelRefresh()
        Dim generation = RefreshGeneration
        Dim cancellation As New CancellationTokenSource
        RefreshCancellation = cancellation
        Dim snapshot = Entries.Select(Function(entry) entry.Address).ToArray()
        Footer.Text = $"正在探测 {snapshot.Length} 个服务器（最多 4 个并发，单个最长 2.5 秒）…"
        Try
            Dim operations = snapshot.Select(Async Function(address)
                                                 Dim result = Await ProbeAsync(address, cancellation.Token).ConfigureAwait(False)
                                                 Await Dispatcher.InvokeAsync(Sub()
                                                                                  If generation <> RefreshGeneration OrElse cancellation.IsCancellationRequested OrElse Not IsLoaded Then Return
                                                                                  Statuses(address.Address) = result
                                                                                  UpdateRow(address.Address)
                                                                              End Sub).Task.ConfigureAwait(False)
                                             End Function).ToArray()
            Await Task.WhenAll(operations)
            If generation = RefreshGeneration AndAlso IsLoaded Then Footer.Text = "状态已刷新。仅探测 Java 版服务器，不检查账号权限或模组兼容性；未执行登录。"
        Catch ex As OperationCanceledException
            ' Unloaded/replaced requests must not overwrite the newer page state.
        Catch ex As Exception
            If generation = RefreshGeneration AndAlso IsLoaded Then Footer.Text = "刷新未完成：" & ex.Message
        Finally
            If ReferenceEquals(RefreshCancellation, cancellation) Then RefreshCancellation = Nothing
            cancellation.Dispose()
        End Try
    End Sub

    ''' <summary>Globally bounded to four probes. The 2.5-second deadline starts after acquiring a slot.</summary>
    Public Shared Async Function ProbeAsync(address As ServerAddress, token As CancellationToken) As Task(Of ServerStatus)
        If address Is Nothing Then Throw New ArgumentNullException(NameOf(address))
        Await ProbeSlots.WaitAsync(token).ConfigureAwait(False)
        Try
            Using deadline = CancellationTokenSource.CreateLinkedTokenSource(token)
                deadline.CancelAfter(ProbeTimeoutMilliseconds)
                Using client As TcpClient = CreateClient(address.Host)
                    Using abort = deadline.Token.Register(Sub() client.Close())
                        Try
                            Dim connection = client.ConnectAsync(address.Host, address.Port)
                            Dim cancelled = Task.Delay(Timeout.Infinite, deadline.Token)
                            If Not Object.ReferenceEquals(Await Task.WhenAny(connection, cancelled).ConfigureAwait(False), connection) Then
                                ObserveFailure(connection)
                                deadline.Token.ThrowIfCancellationRequested()
                            End If
                            Await connection.ConfigureAwait(False)
                            client.NoDelay = True
                            Using stream = client.GetStream()
                                Using handshake As New MemoryStream
                                    WriteVarInt(handshake, 0)
                                    WriteVarInt(handshake, 47)
                                    WriteString(handshake, address.Host)
                                    handshake.WriteByte(CByte((address.Port >> 8) And 255))
                                    handshake.WriteByte(CByte(address.Port And 255))
                                    WriteVarInt(handshake, 1)
                                    Await SendFrameAsync(stream, handshake.ToArray(), deadline.Token).ConfigureAwait(False)
                                End Using
                                Dim watch = System.Diagnostics.Stopwatch.StartNew()
                                Await SendFrameAsync(stream, New Byte() {0}, deadline.Token).ConfigureAwait(False)
                                Dim packet As New PacketReader(Await ReadFrameAsync(stream, deadline.Token).ConfigureAwait(False))
                                If packet.ReadVarInt() <> 0 Then Throw New InvalidDataException("服务器没有返回状态数据。")
                                Dim json = packet.ReadString()
                                If Not packet.AtEnd Then Throw New InvalidDataException("状态数据存在多余字节。")
                                Dim status = ParseStatus(json)
                                Dim nonce = BitConverter.GetBytes(DateTime.UtcNow.Ticks)
                                If BitConverter.IsLittleEndian Then Array.Reverse(nonce)
                                Dim ping(8) As Byte
                                ping(0) = 1
                                Buffer.BlockCopy(nonce, 0, ping, 1, 8)
                                watch.Restart()
                                Try
                                    Await SendFrameAsync(stream, ping, deadline.Token).ConfigureAwait(False)
                                    Dim pong As New PacketReader(Await ReadFrameAsync(stream, deadline.Token).ConfigureAwait(False))
                                    If pong.ReadVarInt() <> 1 OrElse Not pong.ReadBytes(8).SequenceEqual(nonce) OrElse Not pong.AtEnd Then Throw New InvalidDataException("服务器返回了无效的延迟响应。")
                                    status.LatencyMilliseconds = watch.ElapsedMilliseconds
                                Catch ex As Exception
                                    token.ThrowIfCancellationRequested()
                                    'A valid status proves the server answered even if its optional pong never arrives.
                                    status.Error = "状态已返回，未取得有效的延迟响应。"
                                End Try
                                status.Online = True
                                Return status
                            End Using
                        Catch ex As Exception
                            token.ThrowIfCancellationRequested()
                            Return New ServerStatus With {.Error = If(deadline.IsCancellationRequested, "探测超时（2.5 秒）", If(TypeOf ex Is InvalidDataException OrElse TypeOf ex Is DecoderFallbackException, "服务器返回的数据无效或不符合 Java 版状态协议。", "连接失败，服务器可能离线、关闭状态查询或地址不可达。"))}
                        End Try
                    End Using
                End Using
            End Using
        Finally
            ProbeSlots.Release()
        End Try
    End Function

    Private Shared Function CreateClient(host As String) As TcpClient
        Dim literal As IPAddress = Nothing
        If IPAddress.TryParse(host, literal) Then Return New TcpClient(literal.AddressFamily)
        If Socket.OSSupportsIPv6 Then
            Dim dual As New TcpClient(AddressFamily.InterNetworkV6)
            dual.Client.DualMode = True
            Return dual
        End If
        Return New TcpClient(AddressFamily.InterNetwork)
    End Function

    Private Shared Sub ObserveFailure(task As Task)
        task.ContinueWith(Sub(failed)
                              Dim observed = failed.Exception
                          End Sub, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted Or TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default)
    End Sub

    Private Shared Async Function SendFrameAsync(stream As Stream, payload As Byte(), token As CancellationToken) As Task
        If payload.Length > MaximumPacketBytes Then Throw New InvalidDataException("数据包过大。")
        Using frame As New MemoryStream
            WriteVarInt(frame, payload.Length)
            frame.Write(payload, 0, payload.Length)
            Dim bytes = frame.ToArray()
            Await stream.WriteAsync(bytes, 0, bytes.Length, token).ConfigureAwait(False)
        End Using
    End Function

    Private Shared Async Function ReadFrameAsync(stream As Stream, token As CancellationToken) As Task(Of Byte())
        Dim length As Integer = 0
        Dim singleByte(0) As Byte
        For index = 0 To 4
            Await ReadExactAsync(stream, singleByte, token).ConfigureAwait(False)
            Dim value = CInt(singleByte(0))
            If index = 4 AndAlso (value And 240) <> 0 Then Throw New InvalidDataException("无效的 VarInt。")
            length = length Or ((value And 127) << (7 * index))
            If (value And 128) = 0 Then
                If length <= 0 OrElse length > MaximumPacketBytes Then Throw New InvalidDataException("状态包长度超过 64 KiB 限制。")
                Dim payload(length - 1) As Byte
                Await ReadExactAsync(stream, payload, token).ConfigureAwait(False)
                Return payload
            End If
        Next
        Throw New InvalidDataException("VarInt 超过 5 字节。")
    End Function

    Private Shared Async Function ReadExactAsync(stream As Stream, bytes As Byte(), token As CancellationToken) As Task
        Dim offset As Integer = 0
        While offset < bytes.Length
            Dim count = Await stream.ReadAsync(bytes, offset, bytes.Length - offset, token).ConfigureAwait(False)
            If count = 0 Then Throw New EndOfStreamException()
            offset += count
        End While
    End Function

    Private Shared Sub WriteVarInt(stream As Stream, value As Integer)
        If value < 0 Then Throw New ArgumentOutOfRangeException(NameOf(value))
        Do
            Dim part = value And 127
            value = value >> 7
            stream.WriteByte(CByte(If(value > 0, part Or 128, part)))
        Loop While value > 0
    End Sub

    Private Shared Sub WriteString(stream As Stream, text As String)
        Dim bytes = StrictUtf8.GetBytes(text)
        WriteVarInt(stream, bytes.Length)
        stream.Write(bytes, 0, bytes.Length)
    End Sub

    Private NotInheritable Class PacketReader
        Private ReadOnly Bytes As Byte()
        Private Position As Integer
        Public Sub New(value As Byte())
            Bytes = value
        End Sub
        Public ReadOnly Property AtEnd As Boolean
            Get
                Return Position = Bytes.Length
            End Get
        End Property
        Public Function ReadVarInt() As Integer
            Dim result As Integer = 0
            For index = 0 To 4
                If Position >= Bytes.Length Then Throw New InvalidDataException("状态数据不完整。")
                Dim value = CInt(Bytes(Position))
                Position += 1
                If index = 4 AndAlso (value And 240) <> 0 Then Throw New InvalidDataException("无效的 VarInt。")
                result = result Or ((value And 127) << (7 * index))
                If (value And 128) = 0 Then Return result
            Next
            Throw New InvalidDataException("VarInt 超过 5 字节。")
        End Function
        Public Function ReadBytes(count As Integer) As Byte()
            If count < 0 OrElse count > Bytes.Length - Position Then Throw New InvalidDataException("状态数据长度无效。")
            Dim result(count - 1) As Byte
            Buffer.BlockCopy(Bytes, Position, result, 0, count)
            Position += count
            Return result
        End Function
        Public Function ReadString() As String
            Dim length = ReadVarInt()
            If length < 0 OrElse length > MaximumPacketBytes Then Throw New InvalidDataException("状态文本过长。")
            Return StrictUtf8.GetString(ReadBytes(length))
        End Function
    End Class

    Private Shared Function ParseStatus(json As String) As ServerStatus
        Dim root As JObject
        Using textReader As New StringReader(json)
            Using reader As New Newtonsoft.Json.JsonTextReader(textReader) With {.MaxDepth = 32, .DateParseHandling = Newtonsoft.Json.DateParseHandling.None}
                root = JObject.Load(reader)
                If reader.Read() Then Throw New InvalidDataException("状态 JSON 存在额外内容。")
            End Using
        End Using
        Dim result As New ServerStatus
        result.Description = PlainDescription(root("description"), 0)
        If result.Description.Length = 0 Then result.Description = "服务器未提供 MOTD"
        Dim version = TryCast(root("version"), JObject)
        If version IsNot Nothing Then
            result.VersionName = CleanText(CStr(version("name")), 120)
            result.Protocol = ReadBoundedInteger(version("protocol"), -1, Integer.MaxValue, -1)
        End If
        Dim players = TryCast(root("players"), JObject)
        If players IsNot Nothing Then
            result.PlayersOnline = ReadBoundedInteger(players("online"), 0, Integer.MaxValue, 0)
            result.PlayersMaximum = ReadBoundedInteger(players("max"), 0, Integer.MaxValue, 0)
        End If
        Dim icon = TryCast(root("favicon"), JValue)
        If icon IsNot Nothing AndAlso icon.Type = JTokenType.String Then
            Dim data = CStr(icon)
            If data.Length <= 32768 AndAlso data.StartsWith("data:image/png;base64,", StringComparison.Ordinal) Then result.FaviconDataUri = data
        End If
        Return result
    End Function

    Private Shared Function ReadBoundedInteger(value As JToken, minimum As Integer, maximum As Integer, fallback As Integer) As Integer
        Dim number As Long
        If value Is Nothing OrElse value.Type <> JTokenType.Integer OrElse Not Long.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, number) OrElse number < minimum OrElse number > maximum Then Return fallback
        Return CInt(number)
    End Function

    Private Shared Function PlainDescription(value As JToken, depth As Integer) As String
        If value Is Nothing OrElse depth >= 8 Then Return ""
        If value.Type = JTokenType.String Then Return CleanText(CStr(value), 1024)
        Dim result As New StringBuilder
        If value.Type = JTokenType.Array Then
            For Each child In value.Children().Take(128)
                result.Append(PlainDescription(child, depth + 1))
                If result.Length >= 1024 Then Exit For
            Next
        ElseIf value.Type = JTokenType.Object Then
            result.Append(PlainDescription(value("text"), depth + 1))
            result.Append(PlainDescription(value("extra"), depth + 1))
        End If
        Return CleanText(result.ToString(), 1024)
    End Function

    Private Shared Function CleanText(value As String, limit As Integer) As String
        If value Is Nothing Then Return ""
        value = System.Text.RegularExpressions.Regex.Replace(value, "§[0-9A-FK-ORX]", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        Dim clean As New StringBuilder
        For Each character In value
            If Not Char.IsControl(character) OrElse character = ChrW(10) Then clean.Append(character)
            If clean.Length >= limit Then Exit For
        Next
        Return clean.ToString().Trim()
    End Function
End Class
