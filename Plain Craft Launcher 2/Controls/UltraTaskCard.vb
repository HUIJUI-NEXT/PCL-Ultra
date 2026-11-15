''' <summary>只由任务管理页持有的强类型卡片，内容不使用动态 XAML 或子元素索引。</summary>
Public Class UltraTaskCard
    Inherits MyCard

    Public Event CancelRequested As EventHandler
    Private ReadOnly Rows As New Grid With {.Margin = New Thickness(14, 40, 15, 10)}
    Private ReadOnly Indicators As New List(Of TextBlock)
    Private ReadOnly Labels As New List(Of TextBlock)
    Private ReadOnly CancelButton As MyIconButton
    Private ShowingError As Boolean

    Public Sub New()
        Margin = New Thickness(0, 0, 0, 15)
        Rows.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(50)})
        Rows.ColumnDefinitions.Add(New ColumnDefinition)
        Children.Add(Rows)
        CancelButton = New MyIconButton With {.Logo = "F1 M2,0 L0,2 8,10 0,18 2,20 10,12 18,20 20,18 12,10 20,2 18,0 10,8 2,0Z", .Height = 20, .Width = 20, .Margin = New Thickness(0, 10, 10, 0), .LogoScale = 1.1, .HorizontalAlignment = HorizontalAlignment.Right, .VerticalAlignment = VerticalAlignment.Top, .ToolTip = "取消任务或关闭错误详情"}
        AddHandler CancelButton.Click, Sub(sender, e) RaiseEvent CancelRequested(Me, EventArgs.Empty)
        Children.Add(CancelButton)
    End Sub

    Public Sub UpdateTask(Loader As LoaderBase, Tasks As IList(Of LoaderBase))
        Title = Loader.Name
        If Loader.State = LoadState.Failed Then
            ShowFailure(If(Loader.Error Is Nothing, "任务失败，但未提供错误详情。", Loader.Error.GetDisplay(True)))
            Return
        End If
        If ShowingError OrElse Indicators.Count <> Tasks.Count Then
            ShowingError = False
            Rows.Children.Clear()
            Rows.RowDefinitions.Clear()
            Indicators.Clear()
            Labels.Clear()
            For i = 0 To Tasks.Count - 1
                Rows.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
                Dim Indicator As New TextBlock With {.HorizontalAlignment = HorizontalAlignment.Center, .Margin = New Thickness(0, 3, 0, 3)}
                Indicator.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush3")
                Dim Label As New TextBlock With {.Margin = New Thickness(0, 3, 0, 3), .TextWrapping = TextWrapping.Wrap}
                Label.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
                Grid.SetRow(Indicator, i)
                Grid.SetRow(Label, i)
                Grid.SetColumn(Label, 1)
                Rows.Children.Add(Indicator)
                Rows.Children.Add(Label)
                Indicators.Add(Indicator)
                Labels.Add(Label)
            Next
        End If
        For i = 0 To Tasks.Count - 1
            Dim Task = Tasks(i)
            Labels(i).Text = Task.Name
            Select Case Task.State
                Case LoadState.Loading
                    Dim Progress = Task.Progress
                    If Double.IsNaN(Progress) OrElse Double.IsInfinity(Progress) Then Progress = 0
                    Indicators(i).Text = Math.Floor(Math.Max(0, Math.Min(1, Progress)) * 100).ToString() & "%"
                Case LoadState.Finished
                    Indicators(i).Text = "✓"
                Case LoadState.Failed
                    Indicators(i).Text = "×"
                Case LoadState.Canceled
                    Indicators(i).Text = "—"
                Case Else
                    Indicators(i).Text = "•••"
            End Select
        Next
    End Sub

    Private Sub ShowFailure(Message As String)
        If Not ShowingError Then
            Rows.Children.Clear()
            Rows.RowDefinitions.Clear()
            Dim Detail As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .ToolTip = "单击复制错误详情", .Margin = New Thickness(8, 0, 0, 6)}
            Detail.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
            Grid.SetColumnSpan(Detail, 2)
            AddHandler Detail.MouseLeftButtonDown, Sub(sender, e)
                                                       ClipboardSet(Detail.Text, False)
                                                       Hint("已复制错误详情！", HintType.Green)
                                                   End Sub
            Rows.Children.Add(Detail)
            ShowingError = True
        End If
        DirectCast(Rows.Children(0), TextBlock).Text = Message
    End Sub
End Class
