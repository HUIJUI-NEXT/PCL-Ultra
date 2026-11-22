Imports System.Globalization
Imports System.Linq
Imports System.Threading.Tasks
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports Microsoft.Win32

''' <summary>头像裁切编辑器。身份在打开时捕获，取消不会写入，保存只影响本地启动器。</summary>
Public Class UltraProAvatarEditor
    Inherits Window
    Public ReadOnly Property AccountKey As String
    Private ReadOnly Identity As UltraProAvatarIdentity
    Private ReadOnly DefaultPicture As BitmapSource
    Private ReadOnly Picture As New Image With {.Stretch = Stretch.Uniform}
    Private ReadOnly Preview As New Border With {.Width = 280, .Height = 280, .CornerRadius = New CornerRadius(32), .BorderThickness = New Thickness(2), .Focusable = True, .Cursor = Cursors.SizeAll}
    Private ReadOnly Initial As New TextBlock With {.FontSize = 76, .FontWeight = FontWeights.SemiBold, .HorizontalAlignment = HorizontalAlignment.Center, .VerticalAlignment = VerticalAlignment.Center}
    Private ReadOnly Zoom As New Slider With {.Minimum = 1, .Maximum = 4, .Value = 1, .SmallChange = 0.05, .LargeChange = 0.25, .VerticalAlignment = VerticalAlignment.Center}
    Private ReadOnly ZoomLabel As New TextBlock With {.Text = "1.00×", .VerticalAlignment = VerticalAlignment.Center, .HorizontalAlignment = HorizontalAlignment.Right, .MinWidth = 52}
    Private ReadOnly Status As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .MinHeight = 38, .Margin = New Thickness(0, 10, 0, 10), .FontSize = 12}
    Private ReadOnly SaveButton As Button
    Private ReadOnly ChooseButton As Button
    Private ReadOnly SkinButton As Button
    Private ReadOnly DefaultButton As Button
    Private ReadOnly RotateButton As Button
    Private ReadOnly CenterButton As Button
    Private ReadOnly PreviewTimer As New Threading.DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(30)}
    Private Source As BitmapSource
    Private ReadyPicture As BitmapSource
    Private OffsetX As Double
    Private OffsetY As Double
    Private Dragging As Boolean
    Private LastPoint As Point
    Private PendingDefault As Boolean
    Private Busy As Boolean
    Private ClosedEditor As Boolean

    Public Shared Function ShowForCurrentAccount(Owner As Window) As Boolean?
        Dim Current = UltraProAvatarStore.GetCurrentIdentity()
        If Current Is Nothing Then
            MessageBox.Show(Owner, "请先选择游戏角色，或填写离线角色名，再自定义头像。", "自定义头像", MessageBoxButton.OK, MessageBoxImage.Information)
            Return False
        End If
        Dim Editor As New UltraProAvatarEditor(Current, UltraProAvatarStore.GetCurrentDefaultImage())
        If Owner IsNot Nothing AndAlso Owner.IsLoaded Then Editor.Owner = Owner
        Return Editor.ShowDialog()
    End Function

    Public Sub New(Current As UltraProAvatarIdentity, Optional DefaultImage As BitmapSource = Nothing)
        If Current Is Nothing Then Throw New ArgumentNullException(NameOf(Current))
        Identity = Current : AccountKey = Current.Key : DefaultPicture = DefaultImage
        Title = "自定义账号头像" : Width = 620 : Height = 730 : MinWidth = 520 : MinHeight = 680
        WindowStartupLocation = WindowStartupLocation.CenterOwner : ShowInTaskbar = False
        SetResourceReference(BackgroundProperty, "UltraProBrushCanvas")
        Dim Layout As New Grid With {.Margin = New Thickness(26, 22, 26, 22)}
        For i = 0 To 5
            Layout.RowDefinitions.Add(New RowDefinition With {.Height = If(i = 2, New GridLength(1, GridUnitType.Star), GridLength.Auto)})
        Next
        Content = Layout
        Dim Header As New StackPanel
        Header.Children.Add(Label("为角色定制头像", 25, True))
        Header.Children.Add(Label(Current.DisplayName & " · 仅在此启动器内展示", 12))
        Dim Note = Label("不会上传图片，也不会更改 Minecraft 皮肤。保存时始终使用本窗口打开时的角色。", 11.5)
        Note.TextWrapping = TextWrapping.Wrap : Note.Margin = New Thickness(0, 7, 0, 0) : Header.Children.Add(Note)
        Layout.Children.Add(Header)
        Dim Actions As New WrapPanel With {.Margin = New Thickness(0, 16, 0, 10)}
        ChooseButton = MakeButton("选择图片", True) : SkinButton = MakeButton("用角色皮肤") : RotateButton = MakeButton("旋转 90°") : CenterButton = MakeButton("居中")
        SkinButton.ToolTip = "直接使用当前角色的 Minecraft 皮肤头像"
        For Each Button In {ChooseButton, SkinButton, RotateButton, CenterButton}
            Button.Margin = New Thickness(0, 0, 8, 6) : Actions.Children.Add(Button)
        Next
        Grid.SetRow(Actions, 1) : Layout.Children.Add(Actions)
        Dim PreviewCard As New Border With {.CornerRadius = New CornerRadius(16), .Padding = New Thickness(20, 12, 20, 12), .BorderThickness = New Thickness(1)}
        PreviewCard.SetResourceReference(Border.BackgroundProperty, "UltraProBrushSurface")
        PreviewCard.SetResourceReference(Border.BorderBrushProperty, "UltraProBrushBorder")
        Dim PreviewHost As New StackPanel With {.HorizontalAlignment = HorizontalAlignment.Center, .VerticalAlignment = VerticalAlignment.Center}
        Dim ImageHost As New Grid
        ImageHost.Children.Add(Picture) : ImageHost.Children.Add(Initial) : Preview.Child = ImageHost
        Preview.SetResourceReference(Border.BackgroundProperty, "UltraProBrushAccentSoft")
        Preview.SetResourceReference(Border.BorderBrushProperty, "UltraProBrushAccent")
        Preview.Clip = New RectangleGeometry(New Rect(0, 0, 280, 280), 32, 32)
        RenderOptions.SetBitmapScalingMode(Picture, BitmapScalingMode.HighQuality)
        Initial.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushAccent")
        PreviewHost.Children.Add(Preview)
        Dim Help = Label("拖动调整裁切 · 滚轮缩放 · 方向键微调", 11.5)
        Help.Margin = New Thickness(0, 10, 0, 0) : Help.HorizontalAlignment = HorizontalAlignment.Center
        PreviewHost.Children.Add(Help) : PreviewCard.Child = PreviewHost
        Grid.SetRow(PreviewCard, 2) : Layout.Children.Add(PreviewCard)
        Dim ZoomRow As New Grid With {.Margin = New Thickness(0, 14, 0, 0)}
        ZoomRow.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(44)})
        ZoomRow.ColumnDefinitions.Add(New ColumnDefinition)
        ZoomRow.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(58)})
        ZoomRow.Children.Add(Label("缩放", 12)) : Grid.SetColumn(Zoom, 1) : ZoomRow.Children.Add(Zoom)
        ZoomLabel.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushText")
        Grid.SetColumn(ZoomLabel, 2) : ZoomRow.Children.Add(ZoomLabel)
        Grid.SetRow(ZoomRow, 3) : Layout.Children.Add(ZoomRow)
        Status.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushMuted")
        Grid.SetRow(Status, 4) : Layout.Children.Add(Status)
        Dim Footer As New DockPanel With {.LastChildFill = False}
        DefaultButton = MakeButton("恢复默认") : DockPanel.SetDock(DefaultButton, System.Windows.Controls.Dock.Left) : Footer.Children.Add(DefaultButton)
        Dim CancelButton = MakeButton("取消") : CancelButton.IsCancel = True : DockPanel.SetDock(CancelButton, System.Windows.Controls.Dock.Right) : Footer.Children.Add(CancelButton)
        SaveButton = MakeButton("保存头像", True) : SaveButton.Margin = New Thickness(0, 0, 8, 0) : DockPanel.SetDock(SaveButton, System.Windows.Controls.Dock.Right) : Footer.Children.Add(SaveButton)
        Grid.SetRow(Footer, 5) : Layout.Children.Add(Footer)
        Automation.AutomationProperties.SetName(Preview, "头像裁切预览，可拖动或使用方向键调整")
        Automation.AutomationProperties.SetName(Zoom, "头像缩放")
        AddHandler ChooseButton.Click, AddressOf ChooseImage
        AddHandler SkinButton.Click, AddressOf UseSkinHead
        AllowDrop = True
        AddHandler DragOver, AddressOf EditorDragOver
        AddHandler Drop, AddressOf EditorDrop
        AddHandler RotateButton.Click, AddressOf RotateImage
        AddHandler CenterButton.Click, Sub() CenterCrop()
        AddHandler DefaultButton.Click, AddressOf UseDefault
        AddHandler SaveButton.Click, AddressOf SaveAvatar
        AddHandler Zoom.ValueChanged, Sub() RequestPreview()
        AddHandler Preview.MouseLeftButtonDown, AddressOf PreviewDown
        AddHandler Preview.MouseMove, AddressOf PreviewMove
        AddHandler Preview.MouseLeftButtonUp, AddressOf PreviewUp
        AddHandler Preview.LostMouseCapture, Sub() Dragging = False
        AddHandler Preview.MouseWheel, AddressOf PreviewWheel
        AddHandler Preview.KeyDown, AddressOf PreviewKey
        AddHandler PreviewTimer.Tick, Sub()
                                          PreviewTimer.Stop()
                                          If Not ClosedEditor Then UpdatePreview()
                                      End Sub
        AddHandler Closed, Sub()
                               ClosedEditor = True : PreviewTimer.Stop() : Dragging = False
                               If Preview.IsMouseCaptured Then Preview.ReleaseMouseCapture()
                               Source = Nothing : ReadyPicture = Nothing
                           End Sub
        Source = UltraProAvatarStore.GetImage(AccountKey)
        If Source Is Nothing Then Source = DefaultPicture
        SkinButton.IsEnabled = DefaultPicture IsNot Nothing
        Status.Text = "支持 PNG/JPG，文件至多 10 MB，也可以直接把图片拖进窗口；保存为 256 × 256 PNG。取消不会更改现有头像。"
        UpdatePreview()
    End Sub

    Private Shared Function Label(Text As String, Size As Double, Optional Strong As Boolean = False) As TextBlock
        Dim Result As New TextBlock With {.Text = Text, .FontSize = Size, .FontWeight = If(Strong, FontWeights.SemiBold, FontWeights.Normal)}
        Result.SetResourceReference(TextBlock.ForegroundProperty, If(Strong, "UltraProBrushText", "UltraProBrushMuted"))
        Return Result
    End Function
    Private Shared Function MakeButton(Text As String, Optional Primary As Boolean = False) As Button
        Dim Result As New Button With {.Content = Text, .Padding = New Thickness(16, 8, 16, 8), .MinHeight = 35, .Cursor = Cursors.Hand, .BorderThickness = New Thickness(1)}
        Result.SetResourceReference(Control.BackgroundProperty, If(Primary, "UltraProBrushAccentSoft", "UltraProBrushSurfaceRaised"))
        Result.SetResourceReference(Control.ForegroundProperty, If(Primary, "UltraProBrushAccent", "UltraProBrushText"))
        Result.SetResourceReference(Control.BorderBrushProperty, "UltraProBrushBorder")
        Dim Surface As New FrameworkElementFactory(GetType(Border))
        Surface.SetValue(Border.CornerRadiusProperty, New CornerRadius(8))
        For Each PropertyName In {"Background", "BorderBrush", "BorderThickness", "Padding"}
            Dim PropertyInfo = GetType(Border).GetField(PropertyName & "Property")
            Surface.SetBinding(DirectCast(PropertyInfo.GetValue(Nothing), DependencyProperty), New Data.Binding(PropertyName) With {.RelativeSource = New Data.RelativeSource(Data.RelativeSourceMode.TemplatedParent)})
        Next
        Dim Presenter As New FrameworkElementFactory(GetType(ContentPresenter))
        Presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center)
        Presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center)
        Surface.AppendChild(Presenter)
        Dim Template As New ControlTemplate(GetType(Button)) With {.VisualTree = Surface}
        Dim Hover As New Trigger With {.Property = UIElement.IsMouseOverProperty, .Value = True}
        Hover.Setters.Add(New Setter(Control.BorderBrushProperty, New DynamicResourceExtension("UltraProBrushAccent")))
        Template.Triggers.Add(Hover)
        Dim Pressed As New Trigger With {.Property = Button.IsPressedProperty, .Value = True}
        Pressed.Setters.Add(New Setter(UIElement.OpacityProperty, 0.75)) : Template.Triggers.Add(Pressed)
        Dim Focused As New Trigger With {.Property = UIElement.IsKeyboardFocusedProperty, .Value = True}
        Focused.Setters.Add(New Setter(Control.BorderBrushProperty, New DynamicResourceExtension("UltraProBrushAccent"))) : Template.Triggers.Add(Focused)
        Dim Disabled As New Trigger With {.Property = UIElement.IsEnabledProperty, .Value = False}
        Disabled.Setters.Add(New Setter(UIElement.OpacityProperty, 0.42)) : Template.Triggers.Add(Disabled)
        Result.Template = Template
        Return Result
    End Function

    Private Sub SetBusy(Value As Boolean)
        Busy = Value
        ChooseButton.IsEnabled = Not Value : DefaultButton.IsEnabled = Not Value
        SkinButton.IsEnabled = Not Value AndAlso DefaultPicture IsNot Nothing
        RotateButton.IsEnabled = Not Value AndAlso Source IsNot Nothing AndAlso Not PendingDefault
        CenterButton.IsEnabled = RotateButton.IsEnabled : Zoom.IsEnabled = RotateButton.IsEnabled
        SaveButton.IsEnabled = Not Value AndAlso (PendingDefault OrElse Source IsNot Nothing)
    End Sub
    Private Async Sub ChooseImage(sender As Object, e As RoutedEventArgs)
        If Busy Then Return
        Dim Picker As New OpenFileDialog With {.Title = "选择本地头像图片", .Filter = "PNG/JPEG 图片|*.png;*.jpg;*.jpeg", .CheckFileExists = True, .Multiselect = False}
        If Picker.ShowDialog(Me) <> True Then Return
        SetBusy(True) : Status.Text = "正在读取图片……"
        Try
            Dim SelectedPath = Picker.FileName
            Dim Image = Await Task.Run(Function() UltraProAvatarStore.LoadImport(SelectedPath))
            If ClosedEditor Then Return
            Source = Image : PendingDefault = False : SaveButton.Content = "保存头像"
            CenterCrop() : Status.Text = "已读取 " & Image.PixelWidth & " × " & Image.PixelHeight & " 图片；拖动与缩放后保存。"
        Catch ex As Exception
            If Not ClosedEditor Then Status.Text = "无法读取图片。" & If(TypeOf ex Is IO.InvalidDataException, ex.Message, "请检查文件是否可访问，或换一张图片。")
        Finally
            If Not ClosedEditor Then SetBusy(False)
        End Try
    End Sub
    Private Sub UseSkinHead(sender As Object, e As RoutedEventArgs)
        If Busy OrElse DefaultPicture Is Nothing Then Return
        Source = DefaultPicture : PendingDefault = False : ReadyPicture = Nothing
        SaveButton.Content = "保存头像"
        CenterCrop()
        Status.Text = "已使用当前角色的皮肤头像，可继续裁剪或缩放。"
    End Sub
    Private Sub EditorDragOver(sender As Object, e As DragEventArgs)
        If Busy OrElse Not e.Data.GetDataPresent(DataFormats.FileDrop) Then Return
        e.Effects = DragDropEffects.Copy : e.Handled = True
    End Sub
    Private Async Sub EditorDrop(sender As Object, e As DragEventArgs)
        If Busy Then Return
        Dim Files = TryCast(e.Data.GetData(DataFormats.FileDrop), String())
        If Files Is Nothing OrElse Files.Length = 0 Then Return
        Dim Path = Files.FirstOrDefault(Function(Item) {".png", ".jpg", ".jpeg"}.Contains(IO.Path.GetExtension(Item).ToLowerInvariant()))
        If Path Is Nothing Then Status.Text = "请拖入 PNG、JPG 或 JPEG 图片。" : Return
        SetBusy(True) : Status.Text = "正在读取图片……"
        Try
            Dim Image = Await Task.Run(Function() UltraProAvatarStore.LoadImport(Path))
            If ClosedEditor Then Return
            Source = Image : PendingDefault = False : SaveButton.Content = "保存头像"
            CenterCrop() : Status.Text = "已读取 " & Image.PixelWidth & " × " & Image.PixelHeight & " 图片；拖动与缩放后保存。"
        Catch ex As Exception
            If Not ClosedEditor Then Status.Text = "无法读取图片。" & If(TypeOf ex Is IO.InvalidDataException, ex.Message, "请检查文件是否可访问，或换一张图片。")
        Finally
            If Not ClosedEditor Then SetBusy(False)
        End Try
    End Sub
    Private Sub CenterCrop()
        OffsetX = 0 : OffsetY = 0 : Zoom.Value = 1 : UpdatePreview()
    End Sub
    Private Sub RotateImage(sender As Object, e As RoutedEventArgs)
        If Source Is Nothing OrElse Busy Then Return
        Dim Rotated As New TransformedBitmap(Source, New RotateTransform(90))
        Rotated.Freeze() : Source = Rotated : CenterCrop()
    End Sub
    Private Sub UseDefault(sender As Object, e As RoutedEventArgs)
        PendingDefault = True : Source = Nothing : ReadyPicture = Nothing
        SaveButton.Content = "应用默认头像" : Status.Text = "保存后恢复默认头像。取消将保留当前自定义头像。"
        UpdatePreview()
    End Sub
    Private Sub RequestPreview()
        If ClosedEditor Then Return
        PreviewTimer.Stop() : PreviewTimer.Start()
    End Sub
    Private Sub UpdatePreview()
        PreviewTimer.Stop()
        If Source IsNot Nothing AndAlso Not PendingDefault Then
            ReadyPicture = UltraProAvatarStore.CropSquare(Source, Zoom.Value, OffsetX, OffsetY)
        Else
            ReadyPicture = Nothing
        End If
        Picture.Source = If(PendingDefault, DefaultPicture, ReadyPicture)
        Picture.Visibility = If(Picture.Source Is Nothing, Visibility.Collapsed, Visibility.Visible)
        Initial.Visibility = If(Picture.Source Is Nothing, Visibility.Visible, Visibility.Collapsed)
        Dim Caption = If(Identity.DisplayName, "").Trim()
        Initial.Text = If(Caption.Length = 0, "?", StringInfo.GetNextTextElement(Caption).ToUpperInvariant())
        ZoomLabel.Text = Zoom.Value.ToString("0.00", CultureInfo.InvariantCulture) & "×"
        SetBusy(Busy)
    End Sub
    Private Sub SaveAvatar(sender As Object, e As RoutedEventArgs)
        If Busy Then Return
        Try
            SetBusy(True) : CommitSelection()
            DialogResult = True
        Catch
            Status.Text = "头像保存失败，请检查启动器文件夹的写入权限后重试。"
        Finally
            If Not ClosedEditor Then SetBusy(False)
        End Try
    End Sub
    Private Sub CommitSelection()
        UpdatePreview()
        If PendingDefault Then
            UltraProAvatarStore.Reset(AccountKey)
        Else
            If ReadyPicture Is Nothing Then Throw New InvalidOperationException("请先选择头像图片。")
            UltraProAvatarStore.Save(AccountKey, ReadyPicture)
        End If
    End Sub

    Private Sub Pan(DeltaX As Double, DeltaY As Double)
        If Source Is Nothing OrElse PendingDefault OrElse Busy Then Return
        Dim Side = Math.Min(Source.PixelWidth, Source.PixelHeight) / Zoom.Value
        If Source.PixelWidth > Side Then OffsetX = Math.Max(-1, Math.Min(1, OffsetX - 2 * DeltaX * Side / (280 * (Source.PixelWidth - Side))))
        If Source.PixelHeight > Side Then OffsetY = Math.Max(-1, Math.Min(1, OffsetY - 2 * DeltaY * Side / (280 * (Source.PixelHeight - Side))))
        RequestPreview()
    End Sub
    Private Sub PreviewDown(sender As Object, e As MouseButtonEventArgs)
        If Source Is Nothing OrElse PendingDefault OrElse Busy Then Return
        Preview.Focus() : LastPoint = e.GetPosition(Preview) : Dragging = Preview.CaptureMouse() : e.Handled = True
    End Sub
    Private Sub PreviewMove(sender As Object, e As MouseEventArgs)
        If Not Dragging Then Return
        If e.LeftButton <> MouseButtonState.Pressed Then
            Dragging = False : Preview.ReleaseMouseCapture() : Return
        End If
        Dim Point = e.GetPosition(Preview)
        Pan(Point.X - LastPoint.X, Point.Y - LastPoint.Y) : LastPoint = Point
    End Sub
    Private Sub PreviewUp(sender As Object, e As MouseButtonEventArgs)
        If Not Dragging Then Return
        Dragging = False : Preview.ReleaseMouseCapture() : UpdatePreview() : e.Handled = True
    End Sub
    Private Sub PreviewWheel(sender As Object, e As MouseWheelEventArgs)
        If Source Is Nothing OrElse PendingDefault OrElse Busy Then Return
        Zoom.Value = Math.Max(1, Math.Min(4, Zoom.Value + If(e.Delta > 0, 0.15, -0.15))) : e.Handled = True
    End Sub
    Private Sub PreviewKey(sender As Object, e As KeyEventArgs)
        Select Case e.Key
            Case Key.Left : Pan(-8, 0)
            Case Key.Right : Pan(8, 0)
            Case Key.Up : Pan(0, -8)
            Case Key.Down : Pan(0, 8)
            Case Key.Home : CenterCrop()
            Case Else : Return
        End Select
        e.Handled = True
    End Sub
End Class
