Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Xml
Imports System.Xaml

''' <summary>主页与帮助共用的动态 XAML 边界。内部任务卡片不再依赖字符串 XAML。</summary>
Public Module UltraXaml
    Private ReadOnly NamespaceDeclaration As New Regex("\s+xmlns(?::[A-Za-z_][\w.-]*)?\s*=\s*([""'])[^""']*\1", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))
    Private ReadOnly LegacyNamespace As New Regex("(?<prefix>\bxmlns(?::[A-Za-z_][\w.-]*)?\s*=\s*[""'])clr-namespace:PCL;assembly=(?:Plain Craft Launcher 2|PCL Ultra)(?<quote>[""'])", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))

    Public ReadOnly Property LocalNamespace As String
        Get
            Return "clr-namespace:PCL;assembly=" & GetType(MyCard).Assembly.GetName().Name
        End Get
    End Property

    Public Function PrepareFragment(Content As String) As String
        If Content Is Nothing Then Throw New ArgumentNullException(NameOf(Content))
        Content = NamespaceDeclaration.Replace(Content, "")
        Return "<StackPanel xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:sys=""clr-namespace:System;assembly=mscorlib"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" xmlns:local=""" & LocalNamespace & """ xmlns:core=""clr-namespace:MeloongCore;assembly=MeloongCore"" xmlns:corewpf=""clr-namespace:MeloongCore.Wpf;assembly=MeloongCore.Wpf"">" & Content & "</StackPanel>"
    End Function

    Public Function NormalizeAssemblyNamespaces(Content As String) As String
        Return LegacyNamespace.Replace(Content, Function(m) m.Groups("prefix").Value & LocalNamespace & m.Groups("quote").Value)
    End Function

    Public Function Load(Content As String) As Object
        If Content Is Nothing Then Throw New ArgumentNullException(NameOf(Content))
        If Content.Length > 4 * 1024 * 1024 Then Throw New InvalidDataException("自定义 XAML 超过 4 MiB 字符限制。")
        Content = NormalizeAssemblyNamespaces(Content)
        Dim XmlSettings As New XmlReaderSettings With {.DtdProcessing = DtdProcessing.Prohibit, .XmlResolver = Nothing, .MaxCharactersInDocument = 4 * 1024 * 1024}
        Using TextReader As New StringReader(Content)
            Using Xml = XmlReader.Create(TextReader, XmlSettings)
                Using Reader As New XamlXmlReader(Xml)
                    While Reader.Read()
                        For Each BlockedType In {GetType(WebBrowser), GetType(Frame), GetType(MediaElement), GetType(ObjectDataProvider), GetType(XamlReader), GetType(Window), GetType(XmlDataProvider), GetType(SettingService)}
                            If Reader.Type?.UnderlyingType IsNot Nothing AndAlso BlockedType.IsAssignableFrom(Reader.Type.UnderlyingType) Then Throw New UnauthorizedAccessException($"基于安全考虑，不允许使用 {BlockedType.Name} 类型。")
                            If TypeOf Reader.Value Is String AndAlso CStr(Reader.Value) = BlockedType.Name Then Throw New UnauthorizedAccessException($"基于安全考虑，不允许使用 {BlockedType.Name} 值。")
                        Next
                        If Reader.Member IsNot Nothing AndAlso {"Code", "FactoryMethod", "Static"}.Contains(Reader.Member.Name) Then Throw New UnauthorizedAccessException($"基于安全考虑，不允许使用 {Reader.Member.Name} 成员。")
                    End While
                End Using
            End Using
        End Using
        Using TextReader As New StringReader(Content)
            Using Xml = XmlReader.Create(TextReader, XmlSettings)
                Return Markup.XamlReader.Load(Xml)
            End Using
        End Using
    End Function
End Module
