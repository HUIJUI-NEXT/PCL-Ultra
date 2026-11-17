Imports System.Text
Imports System.Threading

''' <summary>指定实例的批量匹配与任务队列入口。</summary>
Public Class UltraBatchModsPanel
    Inherits StackPanel
    Private ReadOnly Input As New TextBox With {.AcceptsReturn = True, .TextWrapping = TextWrapping.Wrap, .Height = 110, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .MaxLength = 12000}
    Private ReadOnly Preview As New TextBox With {.IsReadOnly = True, .AcceptsReturn = True, .TextWrapping = TextWrapping.Wrap, .Height = 180, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto}
    Private ReadOnly Analyze As New MyButton With {.Text = "匹配所选实例", .Height = 34, .MinWidth = 140, .Margin = New Thickness(0, 0, 8, 8)}
    Private ReadOnly Download As New MyButton With {.Text = "确认下载并安装", .Height = 34, .MinWidth = 150, .IsEnabled = False, .Margin = New Thickness(0, 0, 8, 8)}
    Private Cancellation As CancellationTokenSource
    Private Planned As UltraBatchMods.Plan
    Private TargetFolder As String
    Private ActiveDownload As Boolean

    Public Sub New()
        Margin = New Thickness(25, 45, 25, 25)
        Children.Add(New TextBlock With {.Text = "每行输入一个 Modrinth 模组链接或项目 ID。按启动页当前所选实例精确匹配游戏版本与加载器，并解析必需依赖。已有同名文件不会覆盖。", .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 0, 0, 8)})
        Children.Add(Input)
        Dim Buttons As New WrapPanel With {.Margin = New Thickness(0, 12, 0, 0)}
        Buttons.Children.Add(Analyze) : Buttons.Children.Add(Download)
        Children.Add(Buttons) : Children.Add(Preview)
        AddHandler Analyze.Click, Sub(sender, e) BuildPlan()
        AddHandler Download.Click, Sub(sender, e) StartDownload()
        AddHandler Input.TextChanged, Sub(sender, e)
                                          Planned = Nothing
                                          Download.IsEnabled = False
                                      End Sub
        AddHandler Unloaded, Sub(sender, e)
                                 If Cancellation IsNot Nothing Then Cancellation.Cancel()
                             End Sub
    End Sub

    Private Async Sub BuildPlan()
        If Cancellation IsNot Nothing OrElse ActiveDownload Then Return
        Dim Instance = McInstanceSelected
        If Instance Is Nothing OrElse Not Instance.Modable Then
            Preview.Text = "请先在启动页选择一个可安装模组的实例。"
            Return
        End If
        Dim Loaders = Instance.Version.ModLoaders
        Dim Names = {"fabric", "forge", "quilt", "neoforge", "liteloader", "rift"}.Where(Function(n)
                                                                                              Dim Flag As ModLoaders
                                                                                              Return [Enum].TryParse(n, True, Flag) AndAlso Loaders.HasFlag(Flag)
                                                                                          End Function).ToList()
        If Names.Count <> 1 Then
            Preview.Text = "需要具有单一明确加载器的实例；混合加载器实例请使用单项下载。"
            Return
        End If
        Dim Text = Input.Text
        Dim Game = Instance.Version.VanillaName
        Dim Folder = IO.Path.Combine(Instance.PathIndie, "mods")
        Dim Request As New CancellationTokenSource
        Cancellation = Request
        Analyze.IsEnabled = False : Download.IsEnabled = False : Planned = Nothing
        Preview.Text = "正在匹配版本与必需依赖……"
        Try
            Dim Result = Await System.Threading.Tasks.Task.Run(Function() New UltraBatchMods().BuildPlan(Text, Game, Names(0), Request.Token), Request.Token)
            Request.Token.ThrowIfCancellationRequested()
            If Text <> Input.Text Then
                Preview.Text = "输入已变化，请重新匹配。" : Return
            End If
            Dim Summary As New StringBuilder
            Summary.AppendLine("目标：" & Instance.Name & " · " & Game & " / " & Names(0))
            Summary.AppendLine("文件数：" & Result.Items.Count)
            For Each Item In Result.Items
                Summary.AppendLine(If(Item.IsDependency, "[依赖] ", "[项目] ") & Item.DisplayName & " · " & Item.VersionNumber & " → " & Item.FileName)
                If IO.File.Exists(IO.Path.Combine(Folder, Item.FileName)) Then Result.Errors.Add("已有同名文件：" & Item.FileName & "；请先检查已安装版本。")
            Next
            For Each Warning In Result.Warnings : Summary.AppendLine("提示：" & Warning) : Next
            For Each Issue In Result.Errors : Summary.AppendLine("阻止：" & Issue) : Next
            Summary.AppendLine("元数据匹配不代表所有模组可共同运行。请先备份实例和存档。")
            Preview.Text = Summary.ToString()
            Planned = Result : TargetFolder = Folder
            Download.IsEnabled = Result.CanDownload
        Catch ex As OperationCanceledException
            Preview.Text = "匹配已取消。"
        Catch ex As Exception
            Preview.Text = "匹配失败：" & ex.Message
        Finally
            Cancellation = Nothing : Request.Dispose() : Analyze.IsEnabled = True
        End Try
    End Sub

    Private Sub StartDownload()
        If ActiveDownload OrElse Planned Is Nothing OrElse Not Planned.CanDownload Then Return
        If McInstanceSelected Is Nothing OrElse Not String.Equals(IO.Path.Combine(McInstanceSelected.PathIndie, "mods"), TargetFolder, StringComparison.OrdinalIgnoreCase) Then
            Preview.Text = "所选实例已变化，请重新匹配。" : Download.IsEnabled = False : Return
        End If
        If McInstanceSelected.Version.VanillaName <> Planned.GameVersion OrElse Not McInstanceSelected.Version.ModLoaders.ToString().Split(","c).Any(Function(n) String.Equals(n.Trim(), Planned.Loader, StringComparison.OrdinalIgnoreCase)) Then
            Preview.Text = "实例版本或加载器已变化，请重新匹配。" : Download.IsEnabled = False : Return
        End If
        If MyMsgBox("将为所选实例下载 " & Planned.Items.Count & " 个文件（含必需依赖）。已有同名文件不会覆盖。请先备份存档。", "确认批量下载", "开始下载", "取消") <> 1 Then Return
        Try
            Dim Plan = Planned
            Dim Folder = TargetFolder
            '暂存于实例同一卷，提交使用不覆盖的原子重命名。
            Dim Stage = IO.Path.Combine(IO.Path.GetDirectoryName(Folder), ".ultra-batch", Guid.NewGuid().ToString("N"))
            IO.Directory.CreateDirectory(Stage)
            Dim Files As New List(Of NetFile)
            For Each Item In Plan.Items
                If IO.File.Exists(IO.Path.Combine(Folder, Item.FileName)) Then Throw New IO.IOException("已有同名文件：" & Item.FileName)
                Files.Add(New NetFile(New String() {Item.DownloadUrl}, IO.Path.Combine(Stage, Item.FileName), New FileChecker With {.Hash = Item.Hash, .ActualSize = Item.Size}, SimulateBrowserHeaders:=True))
            Next
            Dim Steps As New List(Of LoaderBase) From {New LoaderDownload("下载并校验批量模组", Files)}
            Steps.Add(New LoaderTask(Of Integer, Integer)("安装批量模组", Sub(Task) UltraBatchInstall.Commit(Plan, Stage, Folder, Task.CreateCancellationToken())))
            Dim Loader As New LoaderCombo(Of Integer)("批量模组下载 · " & Plan.Items.Count & " 项", Steps)
            Loader.OnStateChanged = Sub()
                                        If Loader.State <> LoadState.Finished AndAlso Loader.State <> LoadState.Failed AndAlso Loader.State <> LoadState.Canceled Then Return
                                        RunInUi(Sub()
                                                    ActiveDownload = False
                                                    Analyze.IsEnabled = True
                                                    If Loader.State = LoadState.Finished Then
                                                        Preview.Text = "批量安装完成：" & Plan.Items.Count & " 个文件。请刷新实例模组列表。"
                                                    Else
                                                        Preview.Text = "批量任务未完成，请查看任务管理。暂存文件保留在实例的 .ultra-batch 目录，原有文件没有覆盖。"
                                                    End If
                                                End Sub)
                                        If Loader.State = LoadState.Finished Then
                                            Try
                                                If IO.Directory.Exists(Stage) AndAlso Not IO.Directory.EnumerateFileSystemEntries(Stage).Any() Then IO.Directory.Delete(Stage)
                                            Catch ex As IO.IOException
                                                Logger.Warn(ex, "清理空批量暂存目录失败")
                                            End Try
                                        End If
                                    End Sub
            ActiveDownload = True
            Analyze.IsEnabled = False
            Loader.Start()
            LoaderTaskbarAdd(Loader)
            FrmMain.BtnExtraDownload.ShowRefresh()
            Planned = Nothing : Download.IsEnabled = False
            Preview.Text = "已加入任务队列。下载先暂存，校验完成后安装；进度及取消请查看任务管理。"
        Catch ex As Exception
            ActiveDownload = False
            Analyze.IsEnabled = True
            Preview.Text = "无法开始下载：" & ex.Message
        End Try
    End Sub
End Class
