Imports System

''' <summary>仅作本地欢迎语个性化，不授予权限、不表示远程身份验证结果。</summary>
Public NotInheritable Class UltraProWelcome
    Private Sub New()
    End Sub

    Public Shared Function MatchesAuthor(IsAuth As Boolean, HasSession As Boolean, Server As String, Account As String, Player As String) As Boolean
        If Not IsAuth OrElse Not HasSession Then Return False
        If Not String.Equals(If(Account, "").Trim(), "Huijui12325@outlook.com", StringComparison.OrdinalIgnoreCase) OrElse
           Not String.Equals(If(Player, "").Trim(), "Huijui12325", StringComparison.Ordinal) Then Return False
        Dim Address As Uri = Nothing
        Return Uri.TryCreate(If(Server, ""), UriKind.Absolute, Address) AndAlso
            Address.Scheme = Uri.UriSchemeHttps AndAlso Address.IsDefaultPort AndAlso
            Address.Host.Equals("littleskin.cn", StringComparison.OrdinalIgnoreCase) AndAlso
            Address.AbsolutePath.TrimEnd("/"c).Equals("/api/yggdrasil", StringComparison.Ordinal) AndAlso
            Address.UserInfo = "" AndAlso Address.Query = "" AndAlso Address.Fragment = ""
    End Function
End Class
