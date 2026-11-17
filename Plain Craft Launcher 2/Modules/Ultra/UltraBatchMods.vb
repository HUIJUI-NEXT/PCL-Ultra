Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Net.Http
Imports System.Text.RegularExpressions
Imports System.Threading
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

''' <summary>仅通过 Modrinth 公共 GET API 构建预览计划；不创建文件，不下载 JAR。请在后台线程调用。</summary>
Public NotInheritable Class UltraBatchMods
    Public Const MaximumFiles As Integer = 100
    Public Const MaximumDependencyDepth As Integer = 12
    Private ReadOnly RequestJson As Func(Of String, JToken)

    ''' <param name="requestJson">可注入离线 JSON 获取器；URL 始终是 Modrinth 公共 API，调用语义为 GET。</param>
    Public Sub New(Optional requestJson As Func(Of String, JToken) = Nothing)
        Me.RequestJson = If(requestJson, Function(url) DlModRequest(url, HttpMethod.Get))
    End Sub

    Public Class Plan
        Public Property GameVersion As String
        Public Property Loader As String
        Public ReadOnly Property Items As New List(Of Item)
        Public ReadOnly Property Errors As New List(Of String)
        Public ReadOnly Property Warnings As New List(Of String)
        Public ReadOnly Property CanDownload As Boolean
            Get
                Return Errors.Count = 0 AndAlso Items.Count > 0
            End Get
        End Property
    End Class

    Public Class Item
        Public Property ProjectId As String
        Public Property VersionId As String
        Public Property DisplayName As String
        Public Property VersionNumber As String
        Public Property FileName As String
        Public Property DownloadUrl As String
        Public Property HashAlgorithm As String
        Public Property Hash As String
        Public Property Size As Long
        Public Property IsDependency As Boolean
        Public Property IsBeta As Boolean
        ''' <summary>元数据来自已验证的主文件；不要使用此对象的 Dependencies 重新解析依赖。</summary>
        Public Property Resource As ResourceVersion
    End Class

    ''' <summary>同步构建计划。取消会抛出 OperationCanceledException；其他失败记入 Errors。任何 Errors 都禁止执行计划。</summary>
    ''' <remarks>现有 DlModRequest 不支持取消正在进行的 HTTP；每次请求前后及解析时均检查取消。</remarks>
    Public Function BuildPlan(inputText As String, gameVersion As String, loader As String, cancellationToken As CancellationToken) As Plan
        cancellationToken.ThrowIfCancellationRequested()
        Dim result As New Plan With {.GameVersion = gameVersion, .Loader = loader}
        If String.IsNullOrWhiteSpace(gameVersion) OrElse Not Regex.IsMatch(gameVersion, "\A(?:\d+\.\d+(?:\.\d+)?(?:-(?:pre|rc|snapshot)-?\d+)?|\d{2}w\d{2}[a-z]|[ab]\d+\.\d+(?:\.\d+)?(?:_\d+)?)\z", RegexOptions.CultureInvariant) Then
            result.Errors.Add("必须指定明确的 Minecraft 游戏版本（例如 1.20.1）；不接受范围、通配符或最新版本字样。")
            Return result
        End If
        If loader Is Nothing OrElse Not {"fabric", "forge", "quilt", "neoforge", "liteloader", "rift"}.Contains(loader, StringComparer.Ordinal) Then
            result.Errors.Add("必须指定明确的加载器：fabric、forge、quilt、neoforge、liteloader 或 rift。")
            Return result
        End If
        Dim roots As New List(Of String)
        For Each line In Regex.Split(If(inputText, ""), "\r\n|\n|\r")
            cancellationToken.ThrowIfCancellationRequested()
            If String.IsNullOrWhiteSpace(line) Then Continue For
            Try
                Dim id = ParseInput(line.Trim())
                If Not roots.Contains(id, StringComparer.Ordinal) Then roots.Add(id)
            Catch ex As FormatException
                result.Errors.Add(ex.Message)
            End Try
            If roots.Count > MaximumFiles Then
                result.Errors.Add("输入项目超过 100 个。")
                Return result
            End If
        Next
        If roots.Count = 0 Then result.Errors.Add("请每行输入一个 Modrinth 项目链接或 slug/id。")
        If result.Errors.Count > 0 Then Return result
        Dim context As New BuildContext(Me, result, cancellationToken)
        For Each root In roots
            context.Resolve(root, Nothing, 0, False)
        Next
        Return result
    End Function

    Private Shared Function ParseInput(value As String) As String
        If Regex.IsMatch(value, "\A[A-Za-z0-9_-]+\z", RegexOptions.CultureInvariant) Then Return value
        Dim address As Uri = Nothing
        Dim candidate = If(value.StartsWith("modrinth.com/", StringComparison.OrdinalIgnoreCase), "https://" & value, value)
        If Not Uri.TryCreate(candidate, UriKind.Absolute, address) OrElse address.Scheme <> Uri.UriSchemeHttps OrElse
            Not String.Equals(address.Host, "modrinth.com", StringComparison.OrdinalIgnoreCase) OrElse
            Not address.IsDefaultPort OrElse address.UserInfo <> "" OrElse address.Query <> "" OrElse address.Fragment <> "" Then
            Throw New FormatException("无效输入：仅接受 slug/id 或 https://modrinth.com/mod/{slug}：" & value)
        End If
        Dim match = Regex.Match(address.AbsolutePath, "\A/mod/([A-Za-z0-9_-]+)/?\z", RegexOptions.CultureInvariant)
        If Not match.Success Then Throw New FormatException("链接必须精确指向 Modrinth mod 项目：" & value)
        Return match.Groups(1).Value
    End Function

    Private Shared Function Text(data As JObject, key As String) As String
        Dim token = data(key)
        If token Is Nothing OrElse token.Type = JTokenType.Null Then Return Nothing
        If token.Type <> JTokenType.String Then Throw New FormatException("字段 " & key & " 必须为字符串。")
        Return token.ToString()
    End Function

    Private Shared Function Identifier(data As JObject, key As String) As String
        Dim value = Text(data, key)
        If value Is Nothing OrElse Not Regex.IsMatch(value, "\A[A-Za-z0-9_-]+\z", RegexOptions.CultureInvariant) Then Throw New FormatException("缺少或无效的 " & key & "。")
        Return value
    End Function

    Private Class BuildContext
        Private ReadOnly Owner As UltraBatchMods
        Private ReadOnly Result As Plan
        Private ReadOnly Token As CancellationToken
        Private ReadOnly Projects As New Dictionary(Of String, Item)(StringComparer.Ordinal)
        Private ReadOnly FileNames As New Dictionary(Of String, Item)(StringComparer.OrdinalIgnoreCase)
        Private ReadOnly Lists As New Dictionary(Of String, JArray)(StringComparer.Ordinal)
        Private ReadOnly Versions As New Dictionary(Of String, JObject)(StringComparer.Ordinal)

        Public Sub New(owner As UltraBatchMods, result As Plan, token As CancellationToken)
            Me.Owner = owner
            Me.Result = result
            Me.Token = token
        End Sub

        Private Function Fetch(url As String) As JToken
            Token.ThrowIfCancellationRequested()
            Dim data = Owner.RequestJson(url)
            Token.ThrowIfCancellationRequested()
            If data Is Nothing Then Throw New FormatException("API 返回空内容。")
            Return data
        End Function

        Private Function ListVersions(project As String) As JArray
            If Not Lists.ContainsKey(project) Then
                Dim url = "https://api.modrinth.com/v2/project/" & Uri.EscapeDataString(project) & "/version?loaders=" &
                    Uri.EscapeDataString(JsonConvert.SerializeObject(New String() {Result.Loader})) & "&game_versions=" &
                    Uri.EscapeDataString(JsonConvert.SerializeObject(New String() {Result.GameVersion}))
                Dim data = TryCast(Fetch(url), JArray)
                If data Is Nothing Then Throw New FormatException("版本列表不是 JSON 数组。")
                Lists.Add(project, data)
            End If
            Return Lists(project)
        End Function

        Private Function Compatible(data As JObject) As Boolean
            Dim games = TryCast(data("game_versions"), JArray)
            Dim loaders = TryCast(data("loaders"), JArray)
            Return games IsNot Nothing AndAlso loaders IsNot Nothing AndAlso
                games.Any(Function(v) v.Type = JTokenType.String AndAlso String.Equals(v.ToString(), Result.GameVersion, StringComparison.Ordinal)) AndAlso
                loaders.Any(Function(v) v.Type = JTokenType.String AndAlso String.Equals(v.ToString(), Result.Loader, StringComparison.Ordinal))
        End Function

        Private Shared Function Published(data As JObject) As DateTimeOffset
            Dim value As DateTimeOffset
            Dim raw = data("date_published")
            If raw Is Nothing OrElse Not DateTimeOffset.TryParse(raw.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, value) Then Throw New FormatException("无效的版本发布时间。")
            Return value
        End Function

        Private Function SelectVersion(project As String) As JObject
            Dim candidates As New List(Of JObject)
            For Each raw In ListVersions(project)
                Token.ThrowIfCancellationRequested()
                Dim data = TryCast(raw, JObject)
                If data Is Nothing Then Throw New FormatException("无效的版本列表项。")
                If Compatible(data) Then candidates.Add(data)
            Next
            Dim releases = candidates.Where(Function(v) Text(v, "version_type") = "release").ToList()
            Dim choices = If(releases.Count > 0, releases, candidates.Where(Function(v) Text(v, "version_type") = "beta").ToList())
            If choices.Count = 0 Then Throw New FormatException("没有精确匹配 " & Result.GameVersion & " / " & Result.Loader & " 的 release 或 beta 版本。")
            Return choices.OrderByDescending(Function(v) Published(v)).ThenBy(Function(v) Identifier(v, "id"), StringComparer.Ordinal).First()
        End Function

        Public Sub Resolve(project As String, version As String, depth As Integer, dependency As Boolean)
            Token.ThrowIfCancellationRequested()
            Try
                If depth > MaximumDependencyDepth Then Throw New FormatException("required 依赖深度超过 12。")
                If dependency AndAlso version Is Nothing AndAlso project IsNot Nothing AndAlso Projects.ContainsKey(project) Then Return
                Dim data As JObject
                If version IsNot Nothing Then
                    If Not Versions.ContainsKey(version) Then
                        Dim exact = TryCast(Fetch("https://api.modrinth.com/v2/version/" & Uri.EscapeDataString(version)), JObject)
                        If exact Is Nothing Then Throw New FormatException("固定版本不是 JSON 对象。")
                        Versions.Add(version, exact)
                    End If
                    data = Versions(version)
                    If Identifier(data, "id") <> version Then Throw New FormatException("固定 version_id 与 API 返回不一致。")
                Else
                    data = SelectVersion(project)
                End If
                Dim projectId = Identifier(data, "project_id")
                Dim versionId = Identifier(data, "id")
                If version IsNot Nothing AndAlso project IsNot Nothing AndAlso project <> projectId Then Throw New FormatException("依赖 project_id 与固定版本所属项目不一致。")
                If Not Compatible(data) Then Throw New FormatException("固定版本不精确支持指定游戏版本和加载器。")
                If Projects.ContainsKey(projectId) Then
                    If Projects(projectId).VersionId <> versionId Then Throw New FormatException("同一项目出现不同版本冲突：" & projectId & " (" & Projects(projectId).VersionId & " / " & versionId & ")。")
                    If Not dependency Then Projects(projectId).IsDependency = False
                    Return
                End If
                Dim kind = Text(data, "version_type")
                If kind <> "release" AndAlso kind <> "beta" Then Throw New FormatException("不接受 alpha 或未知发布类型。")
                If kind = "beta" AndAlso version IsNot Nothing Then
                    If ListVersions(projectId).OfType(Of JObject)().Any(Function(v) Compatible(v) AndAlso Text(v, "version_type") = "release") Then Throw New FormatException("固定 beta 依赖存在可匹配的 release；不能自动替换固定版本。")
                End If
                If Result.Items.Count >= MaximumFiles Then Throw New FormatException("计划文件数超过 100。")
                Dim item = CreateItem(data, dependency)
                If FileNames.ContainsKey(item.FileName) Then Throw New FormatException("同名文件冲突：" & item.FileName & "。")
                Projects.Add(projectId, item)
                FileNames.Add(item.FileName, item)
                Result.Items.Add(item)
                If item.IsBeta Then Result.Warnings.Add(item.DisplayName & " 使用 Beta：没有精确匹配的 release；请在预览中确认。")
                Dim dependencies = TryCast(data("dependencies"), JArray)
                If data("dependencies") IsNot Nothing AndAlso dependencies Is Nothing Then Throw New FormatException("无效的 dependencies 数组。")
                If dependencies Is Nothing Then Return
                For Each raw In dependencies
                    Token.ThrowIfCancellationRequested()
                    Dim entry = TryCast(raw, JObject)
                    If entry Is Nothing Then Throw New FormatException("无效的依赖项。")
                    If Text(entry, "dependency_type") <> "required" Then Continue For
                    Dim requiredProject = Text(entry, "project_id")
                    Dim requiredVersion = Text(entry, "version_id")
                    If String.IsNullOrEmpty(requiredProject) Then requiredProject = Nothing
                    If String.IsNullOrEmpty(requiredVersion) Then requiredVersion = Nothing
                    If requiredProject Is Nothing AndAlso requiredVersion Is Nothing Then Throw New FormatException("required 依赖缺少 project_id / version_id。")
                    If requiredProject IsNot Nothing Then Identifier(entry, "project_id")
                    If requiredVersion IsNot Nothing Then Identifier(entry, "version_id")
                    Resolve(requiredProject, requiredVersion, depth + 1, True)
                Next
            Catch ex As OperationCanceledException
                Throw
            Catch ex As Exception
                Result.Errors.Add(If(project, "version:" & version) & "：" & ex.Message)
            End Try
        End Sub

        Private Function CreateItem(data As JObject, dependency As Boolean) As Item
            Dim files = TryCast(data("files"), JArray)
            If files Is Nothing OrElse files.Count = 0 Then Throw New FormatException("版本没有文件。")
            Dim objects = files.OfType(Of JObject)().ToList()
            If objects.Count <> files.Count Then Throw New FormatException("无效的文件元数据。")
            Dim primary = objects.Where(Function(f) f("primary") IsNot Nothing AndAlso f("primary").Type = JTokenType.Boolean AndAlso f("primary").Value(Of Boolean)()).ToList()
            If primary.Count > 1 Then Throw New FormatException("版本存在多个 primary 文件。")
            If primary.Count = 0 AndAlso objects.Count <> 1 Then Throw New FormatException("多个文件但未标记 primary，无法确定下载文件。")
            Dim file = If(primary.Count = 1, primary(0), objects(0))
            Dim name = Text(file, "filename")
            If String.IsNullOrWhiteSpace(name) OrElse name.Length > 240 OrElse name <> Path.GetFileName(name) OrElse
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 OrElse name.EndsWith(".", StringComparison.Ordinal) OrElse
                name.EndsWith(" ", StringComparison.Ordinal) OrElse Not name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) OrElse
                Regex.IsMatch(name, "\A(?:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)", RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant) Then Throw New FormatException("不安全的文件名或非 JAR 文件。")
            Dim url = Text(file, "url")
            Dim address As Uri = Nothing
            If Not Uri.TryCreate(url, UriKind.Absolute, address) OrElse address.Scheme <> Uri.UriSchemeHttps OrElse
                Not String.Equals(address.Host, "cdn.modrinth.com", StringComparison.OrdinalIgnoreCase) OrElse Not address.IsDefaultPort OrElse
                address.UserInfo <> "" OrElse address.Fragment <> "" Then Throw New FormatException("文件必须来自 Modrinth HTTPS CDN。")
            Dim hashes = TryCast(file("hashes"), JObject)
            If hashes Is Nothing Then Throw New FormatException("文件缺少 SHA1 / SHA512。")
            Dim sha1 = Text(hashes, "sha1")
            Dim sha512 = Text(hashes, "sha512")
            If sha1 IsNot Nothing AndAlso Not Regex.IsMatch(sha1, "\A[0-9a-fA-F]{40}\z") Then Throw New FormatException("SHA1 元数据无效。")
            If sha512 IsNot Nothing AndAlso Not Regex.IsMatch(sha512, "\A[0-9a-fA-F]{128}\z") Then Throw New FormatException("SHA512 元数据无效。")
            If sha1 Is Nothing AndAlso sha512 Is Nothing Then Throw New FormatException("文件缺少 SHA1 / SHA512。")
            Dim size As Long
            If file("size") Is Nothing OrElse file("size").Type <> JTokenType.Integer OrElse Not Long.TryParse(file("size").ToString(), size) OrElse size <= 0 OrElse size > Integer.MaxValue Then Throw New FormatException("无效或过大的 JAR 文件大小。")
            Dim item As New Item With {.ProjectId = Identifier(data, "project_id"), .VersionId = Identifier(data, "id"),
                .DisplayName = Text(data, "name"), .VersionNumber = Text(data, "version_number"), .FileName = name, .DownloadUrl = url,
                .HashAlgorithm = If(sha1 IsNot Nothing, "sha1", "sha512"), .Hash = If(sha1, sha512).ToLowerInvariant(),
                .Size = size, .IsDependency = dependency, .IsBeta = Text(data, "version_type") = "beta"}
            If String.IsNullOrWhiteSpace(item.DisplayName) Then item.DisplayName = item.ProjectId
            Dim modLoader As ModLoaders
            If Not [Enum].TryParse(Result.Loader, True, modLoader) Then Throw New FormatException("当前启动器不支持该加载器。")
            item.Resource = New ResourceVersion With {.Id = item.VersionId, .ResourceType = ResourceTypes.Mod, .Display = item.DisplayName,
                .Version = item.VersionNumber, .ReleaseDate = Published(data).UtcDateTime, .ReleaseType = If(item.IsBeta, ResourceVersion.ReleaseTypes.Beta, ResourceVersion.ReleaseTypes.Release),
                .ModLoaders = modLoader, .GameVersions = New List(Of String) From {Result.GameVersion}, .FileName = name,
                .DownloadUrls = New List(Of String) From {url}, .Hash = item.Hash, .Size = CInt(size)}
            Return item
        End Function
    End Class
End Class
