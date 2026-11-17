''' <summary>壁纸和卡片材质的统一设置面板。</summary>
Public Class UltraAppearanceEditor
    Inherits StackPanel
    Private ReadOnly Wallpaper As New TextBlock With {.TextWrapping = TextWrapping.Wrap}
    Private ReadOnly CardAlpha As New Slider With {.Minimum = 0, .Maximum = 100, .TickFrequency = 1, .IsSnapToTickEnabled = True}
    Private ReadOnly ShadeAlpha As New Slider With {.Minimum = 0, .Maximum = 100, .TickFrequency = 1, .IsSnapToTickEnabled = True}
    Private ReadOnly TitleAlpha As New Slider With {.Minimum = 0, .Maximum = 100, .TickFrequency = 1, .IsSnapToTickEnabled = True}
    Private ReadOnly TitleLabel As New TextBlock
    Private ReadOnly CardLabel As New TextBlock
    Private ReadOnly ShadeLabel As New TextBlock
    Private ReadOnly ShadowStrength As New Slider With {.Minimum = 0, .Maximum = 100, .TickFrequency = 1, .IsSnapToTickEnabled = True}
    Private ReadOnly BorderStrength As New Slider With {.Minimum = 0, .Maximum = 100, .TickFrequency = 1, .IsSnapToTickEnabled = True}
    Private ReadOnly Radius As New Slider With {.Minimum = 0, .Maximum = 24, .TickFrequency = 1, .IsSnapToTickEnabled = True}
    Private ReadOnly ShadowLabel As New TextBlock
    Private ReadOnly BorderLabel As New TextBlock
    Private ReadOnly RadiusLabel As New TextBlock
    Private ReadOnly BodyFont As New ComboBox With {.MinWidth = 180, .HorizontalAlignment = HorizontalAlignment.Left}
    Private ReadOnly Fit As New ComboBox With {.MinWidth = 180, .HorizontalAlignment = HorizontalAlignment.Left}
    Private ReadOnly Inactive As New CheckBox With {.Content = "窗口不活动时暂停动态壁纸"}
    Private ReadOnly DuringGame As New CheckBox With {.Content = "游戏运行时暂停动态壁纸", .Margin = New Thickness(0, 8, 0, 0)}
    Private ReadOnly Volume As New Slider With {.Minimum = 0, .Maximum = 100, .TickFrequency = 1, .IsSnapToTickEnabled = True}
    Private ReadOnly VolumeLabel As New TextBlock With {.Margin = New Thickness(0, 12, 0, 4)}
    Private ReadOnly Status As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 12, 0, 0)}
    Private Draft As UltraAppearanceOptions
    Private Loading As Boolean
    Private Dirty As Boolean
    Private EntryAppearance As UltraAppearanceOptions
    Private ReadOnly SaveTimer As New System.Windows.Threading.DispatcherTimer With {.Interval = TimeSpan.FromMilliseconds(450)}
    Private StatusAttached As Boolean
    Private ReadOnly PlaybackStatus As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 8, 0, 0)}

    Private Sub RefreshPlaybackStatus(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() RefreshPlaybackStatus(sender, e)))
            Return
        End If
        PlaybackStatus.Text = UltraWallpaperStatus.Message
    End Sub

    Private Sub AttachStatus(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If Not StatusAttached Then
            AddHandler UltraWallpaperStatus.StatusChanged, AddressOf RefreshPlaybackStatus
            StatusAttached = True
        End If
        RefreshPlaybackStatus(Me, EventArgs.Empty)
    End Sub

    Private Sub DetachStatus(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        If Not StatusAttached Then Return
        RemoveHandler UltraWallpaperStatus.StatusChanged, AddressOf RefreshPlaybackStatus
        StatusAttached = False
    End Sub

    Public Sub New()
        Margin = New Thickness(25, 45, 25, 25)
        Children.Add(Wallpaper)
        Dim Buttons As New WrapPanel With {.Margin = New Thickness(0, 12, 0, 12)}
        AddButton(Buttons, "选择壁纸", AddressOf ChooseWallpaper)
        AddButton(Buttons, "清除壁纸", Sub()
                                      If Draft Is Nothing Then LoadValues()
                                      Draft.WallpaperPath = ""
                                      PreviewDraft()
                                  End Sub)
        AddButton(Buttons, "暂停 / 继续", Sub() UltraWallpaperStatus.ManuallyPaused = Not UltraWallpaperStatus.ManuallyPaused)
        AddButton(Buttons, "恢复外观默认", AddressOf RestoreDefaults)
        Children.Add(Buttons)
        Dim Material As New StackPanel
        For Each Element As FrameworkElement In {CardLabel, CardAlpha, TitleLabel, TitleAlpha, ShadeLabel, ShadeAlpha, ShadowLabel, ShadowStrength, BorderLabel, BorderStrength, RadiusLabel, Radius}
            Element.Margin = New Thickness(0, 4, 0, 4)
            Material.Children.Add(Element)
        Next
        AddSection("卡片材质与背景遮罩", Material, True)
        Dim Typography As New StackPanel
        AddHandler ShadowStrength.ValueChanged, Sub(sender, e)
                                                     ShadowLabel.Text = "卡片阴影强度：" & CInt(ShadowStrength.Value) & "%"
                                                     PreviewDraft()
                                                 End Sub
        AddHandler BorderStrength.ValueChanged, Sub(sender, e)
                                                     BorderLabel.Text = "卡片描边强度：" & CInt(BorderStrength.Value) & "%"
                                                     PreviewDraft()
                                                 End Sub
        AddHandler Radius.ValueChanged, Sub(sender, e)
                                            RadiusLabel.Text = "卡片圆角：" & CInt(Radius.Value) & " px"
                                            PreviewDraft()
                                        End Sub
        For Each Item In {"填充并裁切", "完整适应", "拉伸", "原始尺寸"}
            Fit.Items.Add(Item)
        Next
        Typography.Children.Add(New TextBlock With {.Text = "壁纸布局", .Margin = New Thickness(0, 12, 0, 6)})
        Typography.Children.Add(Fit)
        Typography.Children.Add(New TextBlock With {.Text = "正文字体", .Margin = New Thickness(0, 12, 0, 6)})
        BodyFont.Items.Add("Noto Sans CJK · 内嵌")
        BodyFont.Items.Add("系统 UI 字体")
        Typography.Children.Add(BodyFont)
        AddSection("字体与壁纸布局", Typography, False)
        Dim Presets As New WrapPanel With {.Margin = New Thickness(0, 12, 0, 0)}
        AddButton(Presets, "清晰实色", Sub() PreviewMaterial(1, 0.35))
        AddButton(Presets, "舒适轻透", Sub() PreviewMaterial(0.88, 0.3))
        AddButton(Presets, "壁纸通透", Sub() PreviewMaterial(0.65, 0.45))
        AddButton(Presets, "导入外观方案", AddressOf ImportScheme)
        AddButton(Presets, "导出外观方案", AddressOf ExportScheme)
        Children.Add(Presets)
        Inactive.Margin = New Thickness(0, 12, 0, 0)
        Dim Playback As New StackPanel
        Playback.Children.Add(Inactive)
        Playback.Children.Add(DuringGame)
        Playback.Children.Add(VolumeLabel)
        Playback.Children.Add(Volume)
        AddSection("播放与节能", Playback, False)
        AddHandler Volume.ValueChanged, Sub(sender, e) VolumeLabel.Text = "视频音量：" & CInt(Volume.Value) & "%（默认静音）"
        Dim Apply As New WrapPanel With {.Margin = New Thickness(0, 12, 0, 0)}
        AddButton(Apply, "应用外观设置", AddressOf SaveDraft)
        AddButton(Apply, "撤销本次调整", AddressOf UndoSession)
        Children.Add(Apply)
        Children.Add(Status)
        Children.Add(PlaybackStatus)
        AddHandler SaveTimer.Tick, Sub(sender, e)
                                       SaveTimer.Stop()
                                       If Dirty Then SaveDraft()
                                   End Sub
        AddHandler Loaded, Sub(sender, e)
                               EntryAppearance = UltraAppearance.Current
                               LoadValues()
                           End Sub
        AddHandler Unloaded, Sub(sender, e)
                                 SaveTimer.Stop()
                                 If Dirty Then SaveDraft()
                             End Sub
        AddHandler TitleAlpha.ValueChanged, Sub(sender, e)
                                               TitleLabel.Text = "顶栏背景不透明度：" & CInt(TitleAlpha.Value) & "%"
                                               PreviewDraft()
                                           End Sub
        AddHandler CardAlpha.ValueChanged, Sub(sender, e) PreviewDraft()
        AddHandler ShadeAlpha.ValueChanged, Sub(sender, e) PreviewDraft()
        AddHandler Volume.ValueChanged, Sub(sender, e) PreviewDraft()
        AddHandler Fit.SelectionChanged, Sub(sender, e) PreviewDraft()
        AddHandler BodyFont.SelectionChanged, Sub(sender, e) PreviewDraft()
        AddHandler Inactive.Checked, Sub(sender, e) PreviewDraft()
        AddHandler Inactive.Unchecked, Sub(sender, e) PreviewDraft()
        AddHandler DuringGame.Checked, Sub(sender, e) PreviewDraft()
        AddHandler DuringGame.Unchecked, Sub(sender, e) PreviewDraft()
        AddHandler CardAlpha.ValueChanged, Sub(sender, e) CardLabel.Text = "卡片背景不透明度：" & CInt(CardAlpha.Value) & "%（文字不变淡）"
        AddHandler ShadeAlpha.ValueChanged, Sub(sender, e) ShadeLabel.Text = "壁纸暗色遮罩：" & CInt(ShadeAlpha.Value) & "%"
    End Sub

    Private Sub AddSection(Title As String, Content As UIElement, Expanded As Boolean)
        Children.Add(New Expander With {.Header = Title, .Content = Content, .IsExpanded = Expanded, .Margin = New Thickness(0, 10, 0, 4), .HorizontalContentAlignment = HorizontalAlignment.Stretch})
    End Sub

    Private Sub AddButton(Panel As Panel, Text As String, Action As Action)
        Dim Button As New MyButton With {.Text = Text, .Height = 34, .MinWidth = 120, .Margin = New Thickness(0, 0, 8, 8)}
        AddHandler Button.Click, Sub(sender, e) Action()
        Panel.Children.Add(Button)
    End Sub

    Private Sub LoadValues()
        Loading = True
        Try
            Draft = UltraAppearance.Current
            Wallpaper.Text = If(String.IsNullOrWhiteSpace(Draft.WallpaperPath), "当前使用默认背景", "壁纸：" & Draft.WallpaperPath)
            CardAlpha.Value = Draft.CardOpacity * 100
            TitleAlpha.Value = Draft.TitleOpacity * 100
            TitleLabel.Text = "顶栏背景不透明度：" & CInt(TitleAlpha.Value) & "%"
            ShadeAlpha.Value = Draft.WallpaperShade * 100
            ShadowStrength.Value = Draft.CardShadow * 100
            BorderStrength.Value = Draft.CardBorder * 100
            Radius.Value = Draft.CardRadius
            ShadowLabel.Text = "卡片阴影强度：" & CInt(ShadowStrength.Value) & "%"
            BorderLabel.Text = "卡片描边强度：" & CInt(BorderStrength.Value) & "%"
            RadiusLabel.Text = "卡片圆角：" & CInt(Radius.Value) & " px"
            CardLabel.Text = "卡片背景不透明度：" & CInt(CardAlpha.Value) & "%（文字不变淡）"
            ShadeLabel.Text = "壁纸暗色遮罩：" & CInt(ShadeAlpha.Value) & "%"
            Fit.SelectedIndex = Array.IndexOf({"UniformToFill", "Uniform", "Fill", "None"}, Draft.WallpaperFit)
            BodyFont.SelectedIndex = If(Draft.BodyFont = "system", 1, 0)
            Inactive.IsChecked = Draft.PauseWhenInactive
            DuringGame.IsChecked = Draft.PauseDuringGame
            Volume.Value = Draft.WallpaperVolume * 100
            VolumeLabel.Text = "视频音量：" & CInt(Volume.Value) & "%（默认静音）"
        Finally
            Loading = False
        End Try
    End Sub

    Private Sub ChooseWallpaper()
        If Draft Is Nothing Then LoadValues()
        Dim Dialog As New Microsoft.Win32.OpenFileDialog With {.Title = "选择本地壁纸", .Filter = "壁纸文件|*.png;*.jpg;*.jpeg;*.gif;*.mp4|图片和动图|*.png;*.jpg;*.jpeg;*.gif|MP4 视频|*.mp4", .CheckFileExists = True}
        If Dialog.ShowDialog(Window.GetWindow(Me)) <> True Then Return
        Draft.WallpaperPath = Dialog.FileName
        PreviewDraft()
    End Sub

    Private Sub QueueSave()
        Dirty = True
        SaveTimer.Stop()
        SaveTimer.Start()
        Status.Text = "已应用，稍后自动保存；切换页面也会保留。"
    End Sub

    Private Sub UndoSession()
        If EntryAppearance Is Nothing Then Return
        SaveTimer.Stop()
        Try
            UltraAppearance.Save(EntryAppearance)
            Dirty = False
            LoadValues()
            Status.Text = "已恢复进入本页前的外观设置。"
        Catch ex As Exception
            Status.Text = "撤销失败：" & ex.Message
        End Try
    End Sub

    Private Sub RestoreDefaults()
        Try
            UltraAppearance.Preview(New UltraAppearanceOptions)
            LoadValues()
            QueueSave()
        Catch ex As Exception
            Status.Text = "恢复失败：" & ex.Message
        End Try
    End Sub

    Private Sub ImportScheme()
        Try
            Dim Dialog As New Microsoft.Win32.OpenFileDialog With {.Title = "导入外观方案", .Filter = "Ultra外观方案|*.json", .CheckFileExists = True}
            If Dialog.ShowDialog(Window.GetWindow(Me)) <> True Then Return
            If New IO.FileInfo(Dialog.FileName).Length > 65536 Then Throw New FormatException("外观方案超过64 KiB。")
            Dim Imported = UltraAppearanceScheme.Import(IO.File.ReadAllText(Dialog.FileName, System.Text.Encoding.UTF8), UltraAppearance.Current)
            UltraAppearance.Preview(Imported)
            LoadValues()
            QueueSave()
        Catch ex As Exception
            Status.Text = "导入失败：" & ex.Message
        End Try
    End Sub

    Private Sub ExportScheme()
        Try
            If Draft Is Nothing Then LoadValues()
            ReadControls()
            Dim Dialog As New Microsoft.Win32.SaveFileDialog With {.Title = "导出外观方案（不含壁纸路径）", .Filter = "Ultra外观方案|*.json", .FileName = "Ultra-appearance.json", .OverwritePrompt = True}
            If Dialog.ShowDialog(Window.GetWindow(Me)) <> True Then Return
            IO.File.WriteAllText(Dialog.FileName, UltraAppearanceScheme.Export(Draft), New System.Text.UTF8Encoding(False))
            Status.Text = "已导出；不含壁纸文件、路径或账号设置。"
        Catch ex As Exception
            Status.Text = "导出失败：" & ex.Message
        End Try
    End Sub

    Private Sub PreviewMaterial(Opacity As Double, Shade As Double)
        If Draft Is Nothing Then LoadValues()
        Loading = True
        CardAlpha.Value = Opacity * 100
        ShadeAlpha.Value = Shade * 100
        Loading = False
        PreviewDraft()
    End Sub

    Private Sub ReadControls()
        Draft.CardOpacity = CardAlpha.Value / 100
        Draft.TitleOpacity = TitleAlpha.Value / 100
        Draft.WallpaperShade = ShadeAlpha.Value / 100
        Draft.WallpaperFit = {"UniformToFill", "Uniform", "Fill", "None"}(Math.Max(0, Math.Min(3, Fit.SelectedIndex)))
        Draft.PauseWhenInactive = Inactive.IsChecked.GetValueOrDefault(True)
        Draft.PauseDuringGame = DuringGame.IsChecked.GetValueOrDefault(True)
        Draft.WallpaperVolume = Volume.Value / 100
        Draft.BodyFont = If(BodyFont.SelectedIndex = 1, "system", "embedded")
        Draft.CardShadow = ShadowStrength.Value / 100
        Draft.CardBorder = BorderStrength.Value / 100
        Draft.CardRadius = Radius.Value
    End Sub

    Private Sub PreviewDraft()
        If Loading OrElse Draft Is Nothing OrElse Not IsLoaded Then Return
        ReadControls()
        UltraAppearance.Preview(Draft)
        Wallpaper.Text = If(Draft.WallpaperPath = "", "当前使用默认背景", "壁纸：" & Draft.WallpaperPath)
        QueueSave()
    End Sub

    Private Sub SaveDraft()
        If Loading Then Return
        If Draft Is Nothing Then LoadValues()
        Try
            ReadControls()
            UltraAppearance.Save(Draft)
            Dirty = False
            SaveTimer.Stop()
            Wallpaper.Text = If(Draft.WallpaperPath = "", "当前使用默认背景", "壁纸：" & Draft.WallpaperPath)
            Status.Text = "已保存。视频默认静音；MP4 是否可播放取决于系统解码器。"
        Catch ex As Exception
            Status.Text = "保存失败：" & ex.Message
            Logger.Warn(ex, "保存外观设置失败")
        End Try
    End Sub
End Class
