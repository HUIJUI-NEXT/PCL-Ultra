Imports System.Windows.Media

''' <summary>使用原始多字重 UI 字体；保留官方资源字节、稳定 pack 基址和显式字体选项。</summary>
Public NotInheritable Class UltraTypography
    Private Sub New()
    End Sub

    Public Const SystemFontSource As String = "Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI"
    Public Const EmbeddedFontSource As String = "/PCL Ultra;component/Resources/Fonts/#Noto Sans CJK SC, Microsoft YaHei UI"
    Public Const DefaultBodyFontKey As String = "misans"
    Public Const SarasaFontSource As String = "/PCL Ultra;component/Resources/Fonts/Sarasa/#Sarasa UI SC, Segoe UI, Microsoft YaHei UI"
    Public Const MiSansFontSource As String = "/PCL Ultra;component/Resources/Fonts/MiSans/#MiSans, Segoe UI, Microsoft YaHei UI"
    Private Shared ReadOnly NativeFamily As New FontFamily(SystemFontSource)
    Private Shared ReadOnly EmbeddedFamily As New FontFamily(New Uri("pack://application:,,,/", UriKind.Absolute), EmbeddedFontSource)
    Private Shared ReadOnly SarasaFamily As New FontFamily(New Uri("pack://application:,,,/", UriKind.Absolute), SarasaFontSource)
    Private Shared ReadOnly MiSansFamily As New FontFamily(New Uri("pack://application:,,,/", UriKind.Absolute), MiSansFontSource)

    Public Shared Function GetBodyFont(Key As String) As FontFamily
        Select Case Key
            Case "system" : Return NativeFamily
            Case "embedded" : Return EmbeddedFamily
            Case "sarasa-ui" : Return SarasaFamily
            Case "misans" : Return MiSansFamily
            Case Else : Return MiSansFamily
        End Select
    End Function
End Class
