Public Class UltraDiagnosticsPanel
    Inherits StackPanel
    Private ReadOnly Report As New TextBox With {.IsReadOnly = True, .TextWrapping = TextWrapping.Wrap, .AcceptsReturn = True, .VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .MaxHeight = 240, .MinHeight = 140}
    Private ReadOnly Status As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 8, 0, 0)}

    Public Sub New()
        Margin = New Thickness(25, 45, 25, 25)
        Children.Add(New TextBlock With {.Text = "可复制的环境摘要；不包含原始日志、账号令牌与绝对路径。", .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 0, 0, 8)})
        Children.Add(Report)
        Dim Buttons As New WrapPanel With {.Margin = New Thickness(0, 12, 0, 0)}
        Dim Refresh As New MyButton With {.Text = "生成 / 刷新摘要", .MinWidth = 140, .Height = 34, .Margin = New Thickness(0, 0, 8, 8)}
        Dim Save As New MyButton With {.Text = "保存为文本", .MinWidth = 120, .Height = 34, .Margin = New Thickness(0, 0, 8, 8)}
        AddHandler Refresh.Click, Sub(sender, e)
                                      Report.Text = UltraDiagnostics.CreateReport()
                                      Status.Text = "摘要已生成，可在上方检查内容后保存。"
                                  End Sub
        AddHandler Save.Click, Sub(sender, e) SaveReport()
        Buttons.Children.Add(Refresh)
        Buttons.Children.Add(Save)
        Children.Add(Buttons)
        Children.Add(Status)
    End Sub

    Private Sub SaveReport()
        Try
            If Report.Text = "" Then Report.Text = UltraDiagnostics.CreateReport()
            Dim Dialog As New Microsoft.Win32.SaveFileDialog With {.Title = "保存环境诊断摘要", .FileName = "PCL-Ultra-diagnostics.txt", .Filter = "文本文件|*.txt", .AddExtension = True, .OverwritePrompt = True}
            If Dialog.ShowDialog(Window.GetWindow(Me)) <> True Then Return
            IO.File.WriteAllText(Dialog.FileName, Report.Text, New System.Text.UTF8Encoding(False))
            Status.Text = "已保存诊断摘要。"
        Catch ex As Exception
            Status.Text = "保存失败：" & ex.Message
            Logger.Warn(ex, "保存环境诊断摘要失败")
        End Try
    End Sub
End Class
