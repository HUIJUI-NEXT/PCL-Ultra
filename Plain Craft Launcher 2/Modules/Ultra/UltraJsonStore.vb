Imports System.IO
Imports System.Text
Imports Newtonsoft.Json.Linq

''' <summary>Ultra JSON 配置采用同目录暂存与原子替换；最近一次有效内容保存在 .bak。</summary>
Public Module UltraJsonStore
    Private ReadOnly StoreLock As New Object

    Public Function ReadObject(FilePath As String) As JObject
        SyncLock StoreLock
            If Not File.Exists(FilePath) Then Return New JObject
            Try
                Return JObject.Parse(File.ReadAllText(FilePath, Encoding.UTF8))
            Catch ex As Newtonsoft.Json.JsonException
                If Not File.Exists(FilePath & ".bak") Then Throw
                Dim Recovered = JObject.Parse(File.ReadAllText(FilePath & ".bak", Encoding.UTF8))
                Logger.Warn("Ultra 配置内容损坏，已读取上次备份：" & Path.GetFileName(FilePath))
                Return Recovered
            End Try
        End SyncLock
    End Function

    Public Sub WriteObject(FilePath As String, Value As JObject)
        If Value Is Nothing Then Throw New ArgumentNullException(NameOf(Value))
        Dim Target = Path.GetFullPath(FilePath)
        SyncLock StoreLock
            Directory.CreateDirectory(Path.GetDirectoryName(Target))
            Dim Temporary = Target & "." & Guid.NewGuid().ToString("N") & ".tmp"
            Try
                Using Stream As New FileStream(Temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)
                    Dim Bytes = New UTF8Encoding(False).GetBytes(Value.ToString())
                    Stream.Write(Bytes, 0, Bytes.Length)
                    Stream.Flush(True)
                End Using
                If File.Exists(Target) Then
                    '损坏文件不能覆盖最近一次有效备份。
                    Dim BackupPath As String = Target & ".bak"
                    Try
                        JObject.Parse(File.ReadAllText(Target, Encoding.UTF8))
                    Catch ex As Newtonsoft.Json.JsonException
                        BackupPath = Nothing
                    End Try
                    File.Replace(Temporary, Target, BackupPath, True)
                Else
                    File.Move(Temporary, Target)
                End If
            Finally
                If File.Exists(Temporary) Then File.Delete(Temporary)
            End Try
        End SyncLock
    End Sub
End Module
