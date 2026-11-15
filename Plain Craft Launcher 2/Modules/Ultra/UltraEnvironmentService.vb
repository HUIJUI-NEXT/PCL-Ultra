Imports System.IO

''' <summary>环境概览是文件清点，不把存在 JAR 误报为已经通过启动兼容性检查。</summary>
Public Structure UltraEnvironmentSnapshot
    Public McPath As String
    Public VersionCount As Integer
    Public Launchable As Integer
    Public ModEnabled As Integer
    Public ModTotal As Integer
    Public ModdedInstances As Integer
    Public JavaCount As Integer
    Public ModernJava As Integer
    Public Profiles As Boolean
    Public PclIni As Boolean
End Structure

Public Module UltraEnvironmentService
    Public Function Collect(McPath As String, JavaCount As Integer, ModernJava As Integer) As UltraEnvironmentSnapshot
        Dim Result As New UltraEnvironmentSnapshot With {.McPath = If(McPath, ""), .JavaCount = JavaCount, .ModernJava = ModernJava}
        If String.IsNullOrWhiteSpace(McPath) OrElse Not Directory.Exists(McPath) Then Return Result
        Result.PclIni = File.Exists(Path.Combine(McPath, "PCL.ini"))
        Result.Profiles = File.Exists(Path.Combine(McPath, "launcher_profiles.json"))
        Dim Versions = Path.Combine(McPath, "versions")
        If Directory.Exists(Versions) Then
            For Each Folder In Directory.GetDirectories(Versions)
                Try
                    Dim Name = Path.GetFileName(Folder)
                    If File.Exists(Path.Combine(Folder, Name & ".json")) Then Result.VersionCount += 1
                    If File.Exists(Path.Combine(Folder, Name & ".jar")) Then Result.Launchable += 1
                    CountMods(Path.Combine(Folder, "mods"), Result)
                Catch ex As IOException
                    Logger.Warn("环境扫描跳过暂时不可读的实例：" & Path.GetFileName(Folder))
                Catch ex As UnauthorizedAccessException
                    Logger.Warn("环境扫描跳过无权读取的实例：" & Path.GetFileName(Folder))
                End Try
            Next
        End If
        CountMods(Path.Combine(McPath, "mods"), Result)
        Return Result
    End Function

    Private Sub CountMods(Folder As String, ByRef Result As UltraEnvironmentSnapshot)
        If Not Directory.Exists(Folder) Then Return
        Dim Enabled = Directory.GetFiles(Folder, "*.jar").Length
        Dim Disabled = Directory.GetFiles(Folder, "*.jar.disabled").Length
        Result.ModEnabled += Enabled
        Result.ModTotal += Enabled + Disabled
        If Enabled + Disabled > 0 Then Result.ModdedInstances += 1
    End Sub
End Module
