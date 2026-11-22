Option Strict On

Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Text.RegularExpressions
Imports Newtonsoft.Json.Linq

''' <summary>用于版本比较的 SemVer 值；不从任意文案中提取数字。</summary>
Public NotInheritable Class UltraReleaseVersion
    Implements IComparable(Of UltraReleaseVersion)

    Public ReadOnly Major As Integer
    Public ReadOnly Minor As Integer
    Public ReadOnly Patch As Integer
    Public ReadOnly PreRelease As String

    Private Sub New(major As Integer, minor As Integer, patch As Integer, preRelease As String)
        Me.Major = major
        Me.Minor = minor
        Me.Patch = patch
        Me.PreRelease = preRelease
    End Sub

    Public Shared Function TryParse(value As String, ByRef result As UltraReleaseVersion) As Boolean
        result = Nothing
        If value Is Nothing OrElse value.Length > 160 Then Return False
        Dim match = Regex.Match(value.Trim(), "^(?:Ultra\s+|v)?(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$", RegexOptions.CultureInvariant)
        If Not match.Success Then Return False
        Dim major, minor, patch As Integer
        If Not Integer.TryParse(match.Groups(1).Value, NumberStyles.None, CultureInfo.InvariantCulture, major) OrElse
           Not Integer.TryParse(match.Groups(2).Value, NumberStyles.None, CultureInfo.InvariantCulture, minor) OrElse
           Not Integer.TryParse(match.Groups(3).Value, NumberStyles.None, CultureInfo.InvariantCulture, patch) Then Return False
        Dim pre = match.Groups(4).Value
        For Each identifier In pre.Split("."c)
            If IsNumericIdentifier(identifier) AndAlso identifier.Length > 1 AndAlso identifier(0) = "0"c Then Return False
        Next
        result = New UltraReleaseVersion(major, minor, patch, pre)
        Return True
    End Function

    Private Shared Function IsNumericIdentifier(value As String) As Boolean
        If value.Length = 0 Then Return False
        For Each character In value
            If character < "0"c OrElse character > "9"c Then Return False
        Next
        Return True
    End Function

    Public Function CompareTo(other As UltraReleaseVersion) As Integer Implements IComparable(Of UltraReleaseVersion).CompareTo
        If other Is Nothing Then Return 1
        Dim order = Major.CompareTo(other.Major)
        If order <> 0 Then Return order
        order = Minor.CompareTo(other.Minor)
        If order <> 0 Then Return order
        order = Patch.CompareTo(other.Patch)
        If order <> 0 Then Return order
        If PreRelease = other.PreRelease Then Return 0
        If PreRelease.Length = 0 Then Return 1
        If other.PreRelease.Length = 0 Then Return -1
        Dim left = PreRelease.Split("."c), right = other.PreRelease.Split("."c)
        For index = 0 To Math.Min(left.Length, right.Length) - 1
            Dim ln = IsNumericIdentifier(left(index)), rn = IsNumericIdentifier(right(index))
            If ln AndAlso rn Then
                ' 数字标识符不必能装进 Int32，例如 rc.99999999999999999999。
                order = left(index).Length.CompareTo(right(index).Length)
                If order = 0 Then order = String.CompareOrdinal(left(index), right(index))
            ElseIf ln <> rn Then
                order = If(ln, -1, 1)
            Else
                order = String.CompareOrdinal(left(index), right(index))
            End If
            If order <> 0 Then Return order
        Next
        Return left.Length.CompareTo(right.Length)
    End Function

    Public Overrides Function ToString() As String
        Return Major.ToString(CultureInfo.InvariantCulture) & "." & Minor.ToString(CultureInfo.InvariantCulture) & "." & Patch.ToString(CultureInfo.InvariantCulture) & If(PreRelease.Length = 0, "", "-" & PreRelease)
    End Function
End Class

Public NotInheritable Class UltraReleaseInfo
    Public ReadOnly Tag As String
    Public ReadOnly Version As UltraReleaseVersion
    Public ReadOnly PageUrl As Uri

    Friend Sub New(tag As String, version As UltraReleaseVersion, pageUrl As Uri)
        Me.Tag = tag
        Me.Version = version
        Me.PageUrl = pageUrl
    End Sub
End Class

''' <summary>当前构建与正式发布的比较结果。</summary>
Public Enum UltraReleaseComparison
    Unavailable
    UpdateAvailable
    UpToDate
    LocalVersionNewer
End Enum

''' <summary>无 UI/网络/设置副作用的发布筛选与提示规则。</summary>
Public NotInheritable Class UltraReleasePolicy
    Public Const RepositoryUrl As String = "https://github.com/HuiJui-forge/PCL-Ultra"
    Public Const LatestApiUrl As String = "https://api.github.com/repos/HuiJui-forge/PCL-Ultra/releases/latest"
    Public Shared ReadOnly AutomaticInterval As TimeSpan = TimeSpan.FromMinutes(10)
    Public Shared ReadOnly ManualInterval As TimeSpan = TimeSpan.FromSeconds(30)
    Public Shared ReadOnly RemindLaterInterval As TimeSpan = TimeSpan.FromHours(24)
    Friend Shared ReadOnly DefaultRetryDelay As TimeSpan = TimeSpan.FromMinutes(15)
    Friend Shared ReadOnly MaximumRetryDelay As TimeSpan = TimeSpan.FromDays(1)

    Private Sub New()
    End Sub

    Public Shared Function TryReadRelease(json As String, ByRef release As UltraReleaseInfo) As Boolean
        release = Nothing
        If String.IsNullOrWhiteSpace(json) OrElse json.Length > 1024 * 1024 Then Return False
        Try
            Dim root = JObject.Parse(json)
            ' 缺少发布状态也拒绝，不能把草稿、预览版、任意 JSON 当正式发布。
            If root("draft") Is Nothing OrElse root("draft").Type <> JTokenType.Boolean OrElse root("draft").Value(Of Boolean)() Then Return False
            If root("prerelease") Is Nothing OrElse root("prerelease").Type <> JTokenType.Boolean OrElse root("prerelease").Value(Of Boolean)() Then Return False
            If root("tag_name") Is Nothing OrElse root("tag_name").Type <> JTokenType.String OrElse
               root("html_url") Is Nothing OrElse root("html_url").Type <> JTokenType.String OrElse
               root("published_at") Is Nothing OrElse root("published_at").Type = JTokenType.Null Then Return False
            Dim published As DateTimeOffset
            If Not DateTimeOffset.TryParse(root("published_at").ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, published) Then Return False
            Dim tag = root("tag_name").Value(Of String)()
            Dim version As UltraReleaseVersion = Nothing
            If Not Regex.IsMatch(tag, "^v?[0-9]+\.[0-9]+\.[0-9]+(?:\+[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant) OrElse
               Not UltraReleaseVersion.TryParse(tag, version) OrElse version.PreRelease.Length > 0 Then Return False
            Dim pageUrl As Uri = Nothing
            If Not TryOfficialReleaseUrl(root("html_url").Value(Of String)(), tag, pageUrl) Then Return False
            release = New UltraReleaseInfo(tag, version, pageUrl)
            Return True
        Catch ex As Newtonsoft.Json.JsonException
            Return False
        Catch ex As ArgumentException
            Return False
        End Try
    End Function

    Public Shared Function TryOfficialReleaseUrl(value As String, tag As String, ByRef result As Uri) As Boolean
        result = Nothing
        Dim parsed As Uri = Nothing
        If String.IsNullOrEmpty(tag) OrElse Not Uri.TryCreate(value, UriKind.Absolute, parsed) Then Return False
        If parsed.Scheme <> Uri.UriSchemeHttps OrElse Not String.Equals(parsed.Host, "github.com", StringComparison.OrdinalIgnoreCase) OrElse
           Not parsed.IsDefaultPort OrElse parsed.UserInfo.Length > 0 OrElse parsed.Query.Length > 0 OrElse parsed.Fragment.Length > 0 Then Return False
        Dim expected = "/HuiJui-forge/PCL-Ultra/releases/tag/" & Uri.EscapeDataString(tag)
        If Not String.Equals(parsed.AbsolutePath, expected, StringComparison.Ordinal) Then Return False
        result = parsed
        Return True
    End Function

    Public Shared Function CompareRelease(release As UltraReleaseInfo, currentVersion As String) As UltraReleaseComparison
        Dim current As UltraReleaseVersion = Nothing
        If release Is Nothing OrElse Not UltraReleaseVersion.TryParse(currentVersion, current) Then Return UltraReleaseComparison.Unavailable
        Dim order = release.Version.CompareTo(current)
        If order > 0 Then Return UltraReleaseComparison.UpdateAvailable
        If order = 0 Then Return UltraReleaseComparison.UpToDate
        Return UltraReleaseComparison.LocalVersionNewer
    End Function

    Public Shared Function ShouldPrompt(release As UltraReleaseInfo, currentText As String, manual As Boolean,
                                        skippedVersion As String, lastPromptVersion As String, remindAfterUtc As DateTimeOffset,
                                        nowUtc As DateTimeOffset) As Boolean
        If CompareRelease(release, currentText) <> UltraReleaseComparison.UpdateAvailable Then Return False
        If manual Then Return True
        Dim key = release.Version.ToString()
        If String.Equals(key, skippedVersion, StringComparison.Ordinal) Then Return False
        If String.Equals(key, lastPromptVersion, StringComparison.Ordinal) AndAlso nowUtc < remindAfterUtc Then Return False
        Return True
    End Function

    Friend Shared Function BoundRetryDelay(requestedDelay As TimeSpan) As TimeSpan
        If requestedDelay < ManualInterval Then Return ManualInterval
        If requestedDelay > MaximumRetryDelay Then Return MaximumRetryDelay
        Return requestedDelay
    End Function

    ''' <summary>启动时校正持久化退避，避免旧时钟或超大时间戳锁死检查。</summary>
    Friend Shared Function ResumeRetryDelay(nowUtc As DateTimeOffset, lastAttemptUtc As DateTimeOffset, retryAfterUtc As DateTimeOffset) As TimeSpan
        Dim referenceTime = nowUtc
        ' 最近一次请求与退避可能是在两种墙钟时间下写入的。
        If lastAttemptUtc > nowUtc AndAlso retryAfterUtc > lastAttemptUtc Then referenceTime = lastAttemptUtc
        Dim remaining = retryAfterUtc - referenceTime
        If remaining <= TimeSpan.Zero Then Return TimeSpan.Zero
        Return If(remaining > MaximumRetryDelay, MaximumRetryDelay, remaining)
    End Function

    Public Shared Function CanCheck(nowUtc As DateTimeOffset, lastAttemptUtc As DateTimeOffset,
                                    retryAfterUtc As DateTimeOffset, manual As Boolean) As Boolean
        If nowUtc < retryAfterUtc Then Return False
        ' 时钟回拨时不把用户锁死；仍尊重服务端 Retry-After。
        If lastAttemptUtc > nowUtc Then Return True
        Return nowUtc - lastAttemptUtc >= If(manual, ManualInterval, AutomaticInterval)
    End Function
End Class
