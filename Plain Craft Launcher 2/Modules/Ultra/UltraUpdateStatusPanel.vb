Option Strict On

Imports System
Imports System.Windows
Imports System.Windows.Controls

''' <summary>可嵌入更新卡片的状态与操作区。</summary>
Public Class UltraUpdateStatusPanel
    Inherits StackPanel

    Private ReadOnly _automatic As New CheckBox With {
        .Content = "启动时及运行中每 10 分钟自动检查正式版",
        .Margin = New Thickness(0, 0, 0, 12)
    }
    Private ReadOnly _lastResult As New TextBlock With {.TextWrapping = TextWrapping.Wrap}
    Private ReadOnly _activity As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 6, 0, 0)}
    Private ReadOnly _retry As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 6, 0, 0)}
    Private _subscribed As Boolean
    Private _updatingControls As Boolean

    Public Sub New()
        Margin = New Thickness(25, 45, 25, 25)
        Dim check As New MyButton With {
            .Text = "立即检查更新",
            .HorizontalAlignment = HorizontalAlignment.Left,
            .MinWidth = 130,
            .Height = 34,
            .Margin = New Thickness(0, 0, 0, 12)
        }
        Children.Add(_automatic)
        Children.Add(check)
        Children.Add(_lastResult)
        Children.Add(_activity)
        Children.Add(_retry)
        AddHandler check.Click, Sub(sender, e) UltraUpdateService.CheckNow()
        AddHandler _automatic.Checked, AddressOf OnAutomaticChanged
        AddHandler _automatic.Unchecked, AddressOf OnAutomaticChanged
        AddHandler Loaded, AddressOf OnPanelLoaded
        AddHandler Unloaded, AddressOf OnPanelUnloaded
    End Sub

    Private Sub OnPanelLoaded(sender As Object, e As RoutedEventArgs)
        If _subscribed Then Return
        AddHandler UltraUpdateService.StatusChanged, AddressOf RefreshStatus
        _subscribed = True
        RefreshStatus()
    End Sub

    Private Sub OnPanelUnloaded(sender As Object, e As RoutedEventArgs)
        If Not _subscribed Then Return
        RemoveHandler UltraUpdateService.StatusChanged, AddressOf RefreshStatus
        _subscribed = False
    End Sub

    Private Sub OnAutomaticChanged(sender As Object, e As RoutedEventArgs)
        If Not _subscribed OrElse _updatingControls Then Return
        UltraUpdateService.SetAutomaticEnabled(_automatic.IsChecked.GetValueOrDefault())
    End Sub

    Private Sub RefreshStatus()
        If Not _subscribed Then Return
        Dim status = UltraUpdateService.GetStatus()
        If _automatic.IsChecked.GetValueOrDefault() <> status.AutomaticEnabled Then
            _updatingControls = True
            Try
                _automatic.IsChecked = status.AutomaticEnabled
            Finally
                _updatingControls = False
            End Try
        End If
        Dim result = status.LastResult
        If status.LastCompletedUtc.HasValue Then
            result = "最近一次检查（" & status.LastCompletedUtc.Value.ToLocalTime().ToString("g") & "）" & vbCrLf & result
        End If
        _lastResult.Text = result
        _activity.Text = status.Activity
        _activity.Visibility = If(String.IsNullOrEmpty(status.Activity), Visibility.Collapsed, Visibility.Visible)
        _retry.Text = If(status.RetryAfterUtc.HasValue, "可重试时间 " & status.RetryAfterUtc.GetValueOrDefault().ToLocalTime().ToString("G"), "")
        _retry.Visibility = If(status.RetryAfterUtc.HasValue, Visibility.Visible, Visibility.Collapsed)
    End Sub
End Class
