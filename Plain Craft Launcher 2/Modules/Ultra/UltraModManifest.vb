Imports System.IO
Imports System.Security.Cryptography
Imports System.Threading
Imports Newtonsoft.Json.Linq

''' <summary>只读清点当前mods目录；不分析或保证模组兼容。</summary>
Public NotInheritable Class UltraModManifest
    Private Sub New()
    End Sub

    Public Shared Function Collect(Folder As String, Token As CancellationToken) As JObject
        Dim Entries As New JArray
        If Directory.Exists(Folder) Then
            For Each FilePath In Directory.GetFiles(Folder).OrderBy(Function(p) Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                Token.ThrowIfCancellationRequested()
                Dim Name = Path.GetFileName(FilePath)
                Dim Disabled = Name.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase) OrElse Name.EndsWith(".jar.old", StringComparison.OrdinalIgnoreCase)
                If Not Disabled AndAlso Not Name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) Then Continue For
                Dim Entry As New JObject From {{"File", Name}, {"Enabled", Not Disabled}}
                Try
                    Using Stream As New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                        Entry("Bytes") = Stream.Length
                        Using Hash = SHA256.Create()
                            Dim Buffer(65535) As Byte
                            Do
                                Token.ThrowIfCancellationRequested()
                                Dim Count = Stream.Read(Buffer, 0, Buffer.Length)
                                If Count = 0 Then Exit Do
                                Hash.TransformBlock(Buffer, 0, Count, Buffer, 0)
                            Loop
                            Hash.TransformFinalBlock(New Byte() {}, 0, 0)
                            Entry("SHA256") = BitConverter.ToString(Hash.Hash).Replace("-", "").ToLowerInvariant()
                        End Using
                    End Using
                Catch ex As IOException
                    Entry("Error") = "文件正在变化、不可读或被占用；请暂停安装后重试。"
                Catch ex As UnauthorizedAccessException
                    Entry("Error") = "无权读取此文件。"
                End Try
                Entries.Add(Entry)
            Next
        End If
        Return New JObject From {{"Format", "PCL-Ultra-ModManifest"}, {"SchemaVersion", 1}, {"GeneratedUtc", DateTime.UtcNow.ToString("o")}, {"Files", Entries}, {"Notice", "文件清单不代表模组兼容性；未包含账号、实例绝对路径或存档。"}}
    End Function
End Class
