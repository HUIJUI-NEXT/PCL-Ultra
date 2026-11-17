Imports System.IO
Imports System.Threading

''' <summary>批次提交：先验证全部暂存文件，不覆盖现有文件；失败仅回滚本批次已移动文件。</summary>
Public NotInheritable Class UltraBatchInstall
    Private Sub New()
    End Sub

    Public Shared Sub Commit(Plan As UltraBatchMods.Plan, Stage As String, Folder As String, Token As CancellationToken)
        If Plan Is Nothing OrElse Not Plan.CanDownload Then Throw New InvalidOperationException("批量计划无效。")
        Dim StageRoot = Path.GetFullPath(Stage).TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar
        Dim TargetRoot = Path.GetFullPath(Folder).TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar
        If String.Equals(StageRoot, TargetRoot, StringComparison.OrdinalIgnoreCase) Then Throw New IOException("暂存目录不能是安装目录。")
        Dim Names As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each Item In Plan.Items
            Token.ThrowIfCancellationRequested()
            If String.IsNullOrEmpty(Item.FileName) OrElse Path.GetFileName(Item.FileName) <> Item.FileName OrElse Item.FileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 OrElse Not Names.Add(Item.FileName) Then Throw New IOException("计划包含重复或不安全的文件名。")
            Dim Source = Path.Combine(StageRoot, Item.FileName)
            Dim Destination = Path.Combine(TargetRoot, Item.FileName)
            If File.Exists(Destination) OrElse Directory.Exists(Destination) Then Throw New IOException("目标已存在：" & Item.FileName)
            Dim Issue = New FileChecker With {.Hash = Item.Hash, .ActualSize = Item.Size}.Check(Source)
            If Issue IsNot Nothing Then Throw New IOException("暂存校验失败：" & Item.FileName & "：" & Issue)
        Next
        Directory.CreateDirectory(TargetRoot)
        Dim Installed As New List(Of String)
        Try
            For Each Item In Plan.Items
                Token.ThrowIfCancellationRequested()
                Dim Destination = Path.Combine(TargetRoot, Item.FileName)
                File.Move(Path.Combine(StageRoot, Item.FileName), Destination)
                Installed.Add(Destination)
            Next
        Catch Original As Exception
            Dim RollbackErrors As New List(Of Exception)
            For Each Destination In Installed.AsEnumerable().Reverse()
                Try
                    File.Move(Destination, Path.Combine(StageRoot, Path.GetFileName(Destination)))
                Catch ex As Exception
                    RollbackErrors.Add(ex)
                End Try
            Next
            If RollbackErrors.Count > 0 Then
                RollbackErrors.Insert(0, Original)
                Throw New AggregateException("安装失败且部分文件回退失败，请检查目标目录和暂存目录。", RollbackErrors)
            End If
            Throw
        End Try
    End Sub
End Class
