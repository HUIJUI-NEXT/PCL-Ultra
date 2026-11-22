''' <summary>会话内有界失败任务记录。不会写日志、账号或任务参数到磁盘。</summary>
Public NotInheritable Class UltraProTaskHistory
    Private Sub New()
    End Sub
    Public Const Capacity As Integer = 32
    Private Shared ReadOnly Gate As New Object
    Private Shared ReadOnly Failures As New List(Of ModLoader.LoaderBase)

    Public Shared Sub RecordFailure(Task As ModLoader.LoaderBase)
        If Task Is Nothing OrElse Not Task.Show OrElse Task.State <> LoadState.Failed Then Return
        SyncLock Gate
            If Failures.Contains(Task) Then Return
            Failures.Insert(0, Task)
            If Failures.Count > Capacity Then Failures.RemoveRange(Capacity, Failures.Count - Capacity)
        End SyncLock
    End Sub

    Public Shared Sub Dismiss(Task As ModLoader.LoaderBase)
        If Task Is Nothing Then Return
        SyncLock Gate
            Failures.Remove(Task)
        End SyncLock
    End Sub

    Public Shared Function SnapshotFailures() As ModLoader.LoaderBase()
        SyncLock Gate
            Failures.RemoveAll(Function(Task) Task.State <> LoadState.Failed)
            Return Failures.ToArray()
        End SyncLock
    End Function
End Class
