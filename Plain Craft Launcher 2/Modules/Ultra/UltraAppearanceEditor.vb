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
    Private ReadOnly MaterialPreset As New ComboBox With {.MinWidth = 220, .HorizontalAlignment = HorizontalAlignment.Left}
    Private ReadOnly Density As New MyComboBox With {.MinWidth = 180, .HorizontalAlignment = HorizontalAlignment.Left}
    Private ReadOnly Contrast As New CheckBox With {.Content = "增强文字、描边与表面的对比度", .Margin = New Thickness(0, 12, 0, 0)}
    Private ReadOnly CustomPalette As New StackPanel With {.Margin = New Thickness(0, 8, 0, 0)}
    Private ReadOnly CustomColors As New Dictionary(Of String, TextBox)
    Private Shared ReadOnly MaterialKeys As String() = {"frost", "porcelain", "graphite", "custom"}
    Private Shared ReadOnly DensityKeys As String() = {"compact", "comfortable", "spacious"}
    Private Shared ReadOnly FontKeys As String() = {"misans", "sarasa-ui", "system", "embedded"}
    Private ReadOnly BodyFont As New MyComboBox With {.MinWidth = 180, .HorizontalAlignment = HorizontalAlignment.Left}
    Private ReadOnly Fit As New MyComboBox With {.MinWidth = 180, .HorizontalAlignment = HorizontalAlignment.Left}
    Private ReadOnly Inactive As New CheckBox With {.Content = "窗口不活动时暂停动态壁纸"}
    Private ReadOnly DuringGame As New CheckBox With {.Content = "游戏运行时暂停动态壁纸", .Margin = New Thickness(0, 8, 0, 0)}
    Private ReadOnly AutoTheme As New CheckBox With {.Content = "跟随系统深浅色（浅色冰川 / 深色石墨）", .Margin = New Thickness(0, 10, 0, 0)}
    Private ReadOnly OnBattery As New CheckBox With {.Content = "电池供电时暂停动态壁纸", .Margin = New Thickness(0, 8, 0, 0)}
    Private ReadOnly Volume As New Slider With {.Minimum = 0, .Maximum = 100, .TickFrequency = 1, .IsSnapToTickEnabled = True}
    Private ReadOnly VolumeLabel As New TextBlock With {.Margin = New Thickness(0, 12, 0, 4)}
    Private ReadOnly Status As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 12, 0, 0)}
    Private ReadOnly StudioPreview As New UltraProStudioPreview
    Private ReadOnly PresetGrid As New System.Windows.Controls.Primitives.UniformGrid With {.Columns = 2}
    Private ReadOnly PresetFrames As New List(Of Border)
    Private ReadOnly PresetPreviews As New List(Of UltraProStudioPreview)
    Private ReadOnly DensityTip As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .FontSize = 11.5, .Opacity = 0.72, .Margin = New Thickness(0, 8, 0, 0)}
    Private ReadOnly PerformanceTip As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .FontSize = 12, .Margin = New Thickness(0, 6, 0, 0)}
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
        Margin = New Thickness(32)
        Dim StudioKicker As New TextBlock With {.Text = "APPEARANCE STUDIO", .FontSize = 10.5, .FontWeight = FontWeights.SemiBold}
        StudioKicker.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushAccent")
        Children.Add(StudioKicker)
        Children.Add(New TextBlock With {.Text = "让每次打开，都更合你的心意。", .FontSize = 22, .FontWeight = FontWeights.SemiBold, .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 6, 0, 6)})
        Children.Add(New TextBlock With {.Text = "选择材质，再微调留白、对比度与壁纸。预览会自动保存，离开页面也会保留。", .TextWrapping = TextWrapping.Wrap, .Opacity = 0.7, .Margin = New Thickness(0, 0, 0, 16)})
        Dim SaveBand As New Border With {.Padding = New Thickness(16), .CornerRadius = New CornerRadius(8), .Margin = New Thickness(0, 0, 0, 20)}
        SaveBand.SetResourceReference(Border.BackgroundProperty, "UltraProBrushAccentSoft")
        Dim SaveBody As New StackPanel
        Status.Margin = New Thickness(0, 0, 0, 10)
        SaveBody.Children.Add(Status)
        Dim SaveActions As New WrapPanel
        AddButton(SaveActions, "立即保存", AddressOf SaveDraft)
        AddButton(SaveActions, "撤销本次调整", AddressOf UndoSession)
        SaveBody.Children.Add(SaveActions)
        SaveBand.Child = SaveBody
        Children.Add(SaveBand)
        Children.Add(StudioPreview)
        Children.Add(New TextBlock With {.Text = "材质样本", .FontSize = 16, .FontWeight = FontWeights.SemiBold, .Margin = New Thickness(0, 22, 0, 10)})
        Dim Names = {"Frost / 雾蓝", "Porcelain / 暖瓷", "Graphite / 石墨", "Custom / 自定义"}
        Dim Descriptions = {"轻透冷色，清晰且有层次。", "实色暖白，更少视觉干扰。", "沉静深色，让内容更聚焦。", "保留你自己的六色调色板。"}
        For Index = 0 To MaterialKeys.Length - 1
            MaterialPreset.Items.Add(Names(Index))
            AddPresetCard(Index, Names(Index), Descriptions(Index))
        Next
        MaterialPreset.Visibility = Visibility.Collapsed
        Children.Add(MaterialPreset)
        Children.Add(PresetGrid)
        AddHandler SizeChanged, Sub(sender, e) PresetGrid.Columns = If(ActualWidth >= 800, 4, 2)
        Children.Add(New TextBlock With {.Text = "材质会同步到全局卡片、侧栏与常用控件；透明度只改变表面，不降低正文清晰度。", .FontSize = 11.5, .Opacity = 0.68, .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 8, 0, 18)})
        Dim DensityBody As New StackPanel
        For Each Item As String In {"紧凑 · 更少留白", "舒适 · 推荐", "宽松 · 更大间距"}
            Density.Items.Add(Item)
        Next
        DensityBody.Children.Add(Density)
        DensityBody.Children.Add(DensityTip)
        DensityBody.Children.Add(Contrast)
        DensityBody.Children.Add(AutoTheme)
        AddSection("阅读与留白", DensityBody, True)
        CustomPalette.Children.Add(New TextBlock With {.Text = "输入 #RRGGBB 色值。内置材质与自定义调色分开保存，来回切换不会丢失。", .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 6, 0, 12)})
        For Each Pair In New KeyValuePair(Of String, String)() {
            New KeyValuePair(Of String, String)("Surface", "表面"), New KeyValuePair(Of String, String)("Text", "正文"),
            New KeyValuePair(Of String, String)("Muted", "次要文字"), New KeyValuePair(Of String, String)("Border", "描边"),
            New KeyValuePair(Of String, String)("Accent", "强调色"), New KeyValuePair(Of String, String)("Canvas", "画布")}
            AddColorEditor(Pair.Key, Pair.Value)
        Next
        Children.Add(CustomPalette)
        Dim WallpaperBody As New StackPanel
        WallpaperBody.Children.Add(Wallpaper)
        Dim WallpaperActions As New WrapPanel With {.Margin = New Thickness(0, 12, 0, 2)}
        AddButton(WallpaperActions, "选择本地壁纸", AddressOf ChooseWallpaper)
        AddButton(WallpaperActions, "清除壁纸", Sub()
                                                     If Draft Is Nothing Then LoadValues()
                                                     Draft.WallpaperPath = ""
                                                     PreviewDraft()
                                                 End Sub)
        AddButton(WallpaperActions, "暂停 / 继续", Sub() UltraWallpaperStatus.ManuallyPaused = Not UltraWallpaperStatus.ManuallyPaused)
        WallpaperBody.Children.Add(WallpaperActions)
        For Each Item As String In {"填充并裁切", "完整适应", "拉伸", "原始尺寸"}
            Fit.Items.Add(Item)
        Next
        WallpaperBody.Children.Add(New TextBlock With {.Text = "画面适应方式", .Margin = New Thickness(0, 6, 0, 6)})
        WallpaperBody.Children.Add(Fit)
        WallpaperBody.Children.Add(PlaybackStatus)
        AddSection("壁纸与画面", WallpaperBody, False)
        Dim SurfaceBody As New StackPanel
        For Each Element As FrameworkElement In New FrameworkElement() {CardLabel, CardAlpha, TitleLabel, TitleAlpha, ShadeLabel, ShadeAlpha, ShadowLabel, ShadowStrength, BorderLabel, BorderStrength, RadiusLabel, Radius}
            Element.Margin = New Thickness(0, 4, 0, 4)
            SurfaceBody.Children.Add(Element)
        Next
        AddSection("表面精调 / 不透明度、阴影、圆角", SurfaceBody, False)
        Dim Typography As New StackPanel
        BodyFont.Items.Add("MiSans · 官方许可多字重（推荐）")
        BodyFont.Items.Add("更纱 UI SC · OFL 多字重")
        BodyFont.Items.Add("系统 UI（Segoe UI / 微软雅黑 UI）")
        BodyFont.Items.Add("Noto Sans CJK · 内嵌")
        Typography.Children.Add(New TextBlock With {.Text = "正文字体", .Margin = New Thickness(0, 8, 0, 6)})
        Typography.Children.Add(BodyFont)
        AddSection("字体", Typography, False)
        Dim Playback As New StackPanel
        Playback.Children.Add(PerformanceTip)
        Inactive.Margin = New Thickness(0, 12, 0, 0)
        Playback.Children.Add(Inactive)
        Playback.Children.Add(DuringGame)
        Playback.Children.Add(OnBattery)
        Playback.Children.Add(VolumeLabel)
        Playback.Children.Add(Volume)
        Playback.Children.Add(New TextBlock With {.Text = "低配设备建议：Porcelain 实色、静态壁纸，配合下方全局「减少动画」。透明表面不等于实时模糊；MP4 播放能力取决于系统解码器。", .TextWrapping = TextWrapping.Wrap, .FontSize = 11.5, .Opacity = 0.72, .Margin = New Thickness(0, 12, 0, 0)})
        AddSection("播放与性能取舍", Playback, False)
        Dim Share As New WrapPanel With {.Margin = New Thickness(0, 18, 0, 0)}
        AddButton(Share, "导入外观方案", AddressOf ImportScheme)
        AddButton(Share, "导出外观方案", AddressOf ExportScheme)
        AddButton(Share, "恢复默认", AddressOf RestoreDefaults)
        Children.Add(Share)
        Dim FooterStatus As New TextBlock With {.TextWrapping = TextWrapping.Wrap, .FontSize = 11.5, .Opacity = 0.72, .Margin = New Thickness(0, 8, 0, 0)}
        FooterStatus.SetBinding(TextBlock.TextProperty, New System.Windows.Data.Binding("Text") With {.Source = Status})
        Children.Add(FooterStatus)
        AddHandler SaveTimer.Tick, Sub(sender, e)
                                       SaveTimer.Stop()
                                       If Dirty Then SaveDraft()
                                   End Sub
        AddHandler Loaded, Sub(sender, e)
                               EntryAppearance = UltraAppearance.Current
                               LoadValues()
                               If Not Dirty Then SetSaveStatus("已载入保存的外观 · 调整后会自动保存。")
                           End Sub
        AddHandler Unloaded, Sub(sender, e)
                                 SaveTimer.Stop()
                                 If Dirty Then SaveDraft()
                             End Sub
        For Each Slider As Slider In New Slider() {TitleAlpha, CardAlpha, ShadeAlpha, ShadowStrength, BorderStrength, Radius, Volume}
            AddHandler Slider.ValueChanged, Sub(sender, e)
                                                UpdateSliderLabels()
                                                PreviewDraft()
                                            End Sub
        Next
        AddHandler Fit.SelectionChanged, Sub(sender, e) PreviewDraft()
        AddHandler BodyFont.SelectionChanged, Sub(sender, e) PreviewDraft()
        AddHandler MaterialPreset.SelectionChanged, AddressOf ChangeMaterial
        AddHandler Density.SelectionChanged, Sub(sender, e) PreviewDraft()
        For Each Check As CheckBox In {Inactive, DuringGame, OnBattery, Contrast}
            AddHandler Check.Checked, Sub(sender, e) PreviewDraft()
            AddHandler Check.Unchecked, Sub(sender, e) PreviewDraft()
        Next
        AddHandler AutoTheme.Checked, Sub(sender, e) ToggleAutoTheme(True)
        AddHandler AutoTheme.Unchecked, Sub(sender, e) ToggleAutoTheme(False)
    End Sub

    Private Sub AddPresetCard(Index As Integer, Name As String, Description As String)
        Dim Body As New StackPanel
        Dim Preview As New UltraProStudioPreview(True)
        Body.Children.Add(Preview)
        Body.Children.Add(New TextBlock With {.Text = Name, .FontWeight = FontWeights.SemiBold, .FontSize = 13.5, .Margin = New Thickness(0, 9, 0, 5)})
        Body.Children.Add(New TextBlock With {.Text = Description, .TextWrapping = TextWrapping.Wrap, .FontSize = 11.5, .Opacity = 0.7})
        Dim Frame As New Border With {.Child = Body, .Padding = New Thickness(20), .CornerRadius = New CornerRadius(12), .BorderThickness = New Thickness(1)}
        Frame.SetResourceReference(Border.BackgroundProperty, "UltraProBrushSurfaceRaised")
        Frame.SetResourceReference(Border.BorderBrushProperty, "ColorBrush6")
        Dim Tile As New Button With {.Content = Frame, .Padding = New Thickness(0), .Background = Brushes.Transparent, .BorderThickness = New Thickness(0), .HorizontalContentAlignment = HorizontalAlignment.Stretch, .Margin = New Thickness(0, 0, 10, 10), .Cursor = System.Windows.Input.Cursors.Hand}
        Tile.Template = UltraProStudioPreview.ButtonTemplate(12)
        System.Windows.Automation.AutomationProperties.SetName(Tile, "使用 " & Name & " 材质")
        AddHandler Tile.Click, Sub(sender, e)
                                   If MaterialPreset.SelectedIndex = Index Then
                                       ChangeMaterial(MaterialPreset, Nothing)
                                   Else
                                       MaterialPreset.SelectedIndex = Index
                                   End If
                               End Sub
        PresetGrid.Children.Add(Tile)
        PresetFrames.Add(Frame)
        PresetPreviews.Add(Preview)
    End Sub

    Private Sub UpdateSliderLabels()
        TitleLabel.Text = "顶栏背景：" & CInt(TitleAlpha.Value) & "%"
        CardLabel.Text = "卡片表面：" & CInt(CardAlpha.Value) & "%（正文保持不透明）"
        ShadeLabel.Text = "壁纸暗色遮罩：" & CInt(ShadeAlpha.Value) & "%"
        ShadowLabel.Text = "阴影强度：" & CInt(ShadowStrength.Value) & "%"
        BorderLabel.Text = "描边强度：" & CInt(BorderStrength.Value) & "%"
        RadiusLabel.Text = "卡片圆角：" & CInt(Radius.Value)
        VolumeLabel.Text = "视频音量：" & CInt(Volume.Value) & "%（默认静音）"
    End Sub

    Private Sub UpdateStudioPreview()
        If Draft Is Nothing Then Return
        StudioPreview.UpdatePreview(Draft)
        For Index = 0 To PresetFrames.Count - 1
            PresetFrames(Index).BorderThickness = New Thickness(If(Index = MaterialPreset.SelectedIndex, 2, 1))
            PresetFrames(Index).SetResourceReference(Border.BorderBrushProperty, If(Index = MaterialPreset.SelectedIndex, "ColorBrush3", "ColorBrush6"))
            PresetPreviews(Index).UpdatePreview(UltraProDesign.WithPreset(Draft, MaterialKeys(Index)))
        Next
        DensityTip.Text = If(Draft.Density = "compact", "更少留白，让同一屏容纳更多信息；不会改变下载线程或游戏性能。", If(Draft.Density = "spacious", "放大 Pro 区域间距与操作高度；更易点击，但需要更多滚动。", "推荐的阅读间距，在信息量与操作舒适度之间保持平衡。"))
        PerformanceTip.Text = If({".gif", ".mp4"}.Contains(IO.Path.GetExtension(Draft.WallpaperPath).ToLowerInvariant()), "当前使用动态壁纸；开启自动暂停可减少后台解码与绘制。", "当前使用静态或默认背景，不需要持续的视频解码。")
    End Sub

    Private Sub SetSaveStatus(Message As String, Optional Failure As Boolean = False)
        Status.Text = Message
        Status.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushText")
        Status.FontWeight = If(Failure, FontWeights.SemiBold, FontWeights.Normal)
    End Sub

    Private Sub AddColorEditor(Key As String, Label As String)
        Dim Row As New WrapPanel With {.Margin = New Thickness(0, 0, 0, 6)}
        Row.Children.Add(New TextBlock With {.Text = Label, .Width = 90, .VerticalAlignment = VerticalAlignment.Center})
        Dim Input As New MyTextBox With {.MinWidth = 150, .MaxLength = 7, .Padding = New Thickness(8, 5, 8, 5)}
        System.Windows.Automation.AutomationProperties.SetName(Input, "Pro 自定义" & Label & "颜色")
        CustomColors.Add(Key, Input)
        AddHandler Input.LostKeyboardFocus, Sub(sender, e) PreviewDraft()
        Row.Children.Add(Input)
        CustomPalette.Children.Add(Row)
    End Sub

    Private Sub ChangeMaterial(sender As Object, e As SelectionChangedEventArgs)
        If Loading OrElse Draft Is Nothing OrElse Not IsLoaded Then Return
        ReadControls()
        Draft = UltraProDesign.WithPreset(Draft, MaterialKeys(Math.Max(0, MaterialPreset.SelectedIndex)))
        UltraAppearance.Preview(Draft)
        LoadValues()
        QueueSave()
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
            MaterialPreset.SelectedIndex = Array.IndexOf(MaterialKeys, Draft.MaterialPreset)
            Density.SelectedIndex = Array.IndexOf(DensityKeys, Draft.Density)
            Contrast.IsChecked = Draft.HighContrast
            CustomColors("Surface").Text = Draft.CustomSurface
            CustomColors("Text").Text = Draft.CustomText
            CustomColors("Muted").Text = Draft.CustomMuted
            CustomColors("Border").Text = Draft.CustomBorder
            CustomColors("Accent").Text = Draft.CustomAccent
            CustomColors("Canvas").Text = Draft.CustomCanvas
            CustomPalette.Visibility = If(Draft.MaterialPreset = "custom", Visibility.Visible, Visibility.Collapsed)
            ShadowLabel.Text = "卡片阴影强度：" & CInt(ShadowStrength.Value) & "%"
            BorderLabel.Text = "卡片描边强度：" & CInt(BorderStrength.Value) & "%"
            RadiusLabel.Text = "卡片圆角：" & CInt(Radius.Value)
            CardLabel.Text = "卡片背景不透明度：" & CInt(CardAlpha.Value) & "%（文字不变淡）"
            ShadeLabel.Text = "壁纸暗色遮罩：" & CInt(ShadeAlpha.Value) & "%"
            Fit.SelectedIndex = Array.IndexOf({"UniformToFill", "Uniform", "Fill", "None"}, Draft.WallpaperFit)
            BodyFont.SelectedIndex = Math.Max(0, Array.IndexOf(FontKeys, Draft.BodyFont))
            Inactive.IsChecked = Draft.PauseWhenInactive
            DuringGame.IsChecked = Draft.PauseDuringGame
            OnBattery.IsChecked = Draft.PauseOnBattery
            AutoTheme.IsChecked = Settings.Get(Of Boolean)("UltraAutoTheme")
            Volume.Value = Draft.WallpaperVolume * 100
            VolumeLabel.Text = "视频音量：" & CInt(Volume.Value) & "%（默认静音）"
        Finally
            Loading = False
        End Try
        UpdateSliderLabels()
        UpdateStudioPreview()
    End Sub

    ''' <summary>跟随系统主题是启动器级开关，立即写入设置并同步材质下拉框。</summary>
    Private Sub ToggleAutoTheme(Enabled As Boolean)
        If Loading Then Return
        If Settings.Get(Of Boolean)("UltraAutoTheme") = Enabled Then Return
        Settings.Set("UltraAutoTheme", Enabled)
        If Enabled Then
            UltraSystemTheme.ApplyCurrent()
            MaterialPreset.SelectedIndex = Math.Max(0, Array.IndexOf(MaterialKeys, UltraAppearance.Current.MaterialPreset))
            Status.Text = "已开启跟随系统深浅色；只自动切换冰川与石墨。"
        Else
            Status.Text = "已停止跟随系统深浅色，当前材质保持不变。"
        End If
    End Sub

    Private Sub ChooseWallpaper()
        If Draft Is Nothing Then LoadValues()
        Dim Dialog As New Microsoft.Win32.OpenFileDialog With {.Title = "选择本地壁纸", .Filter = "壁纸文件|*.png;*.jpg;*.jpeg;*.gif;*.mp4|图片和动图|*.png;*.jpg;*.jpeg;*.gif|MP4 视频|*.mp4", .CheckFileExists = True}
        If Dialog.ShowDialog(Window.GetWindow(Me)) <> True Then Return
        Draft.WallpaperPath = Dialog.FileName
        RevealWallpaper()
        PreviewDraft()
    End Sub

    '选中壁纸后把卡片与顶栏调到适度透明，让画面真正透出来；用户已手动调低时保持原值。
    Private Sub RevealWallpaper()
        If CardAlpha.Value > 74 Then CardAlpha.Value = 72
        If TitleAlpha.Value > 60 Then TitleAlpha.Value = 55
        If ShadeAlpha.Value < 15 Then ShadeAlpha.Value = 18
    End Sub

    Private Sub QueueSave()
        Dirty = True
        SaveTimer.Stop()
        SaveTimer.Start()
        SetSaveStatus("已实时预览 · 等待自动保存…")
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

    Private Sub ReadControls()
        Draft.CardOpacity = CardAlpha.Value / 100
        Draft.TitleOpacity = TitleAlpha.Value / 100
        Draft.WallpaperShade = ShadeAlpha.Value / 100
        Draft.WallpaperFit = {"UniformToFill", "Uniform", "Fill", "None"}(Math.Max(0, Math.Min(3, Fit.SelectedIndex)))
        Draft.PauseWhenInactive = Inactive.IsChecked.GetValueOrDefault(True)
        Draft.PauseDuringGame = DuringGame.IsChecked.GetValueOrDefault(True)
        Draft.PauseOnBattery = OnBattery.IsChecked.GetValueOrDefault(True)
        Draft.WallpaperVolume = Volume.Value / 100
        Draft.BodyFont = FontKeys(Math.Max(0, Math.Min(FontKeys.Length - 1, BodyFont.SelectedIndex)))
        Draft.CardShadow = ShadowStrength.Value / 100
        Draft.CardBorder = BorderStrength.Value / 100
        Draft.CardRadius = Radius.Value
        Draft.MaterialPreset = MaterialKeys(Math.Max(0, Math.Min(MaterialKeys.Length - 1, MaterialPreset.SelectedIndex)))
        Draft.Density = DensityKeys(Math.Max(0, Math.Min(DensityKeys.Length - 1, Density.SelectedIndex)))
        Draft.HighContrast = Contrast.IsChecked.GetValueOrDefault(False)
        '无效输入不进入配置；保留编辑框供用户继续修改。
        Draft.CustomSurface = UltraProDesign.NormalizeHex(CustomColors("Surface").Text, Draft.CustomSurface)
        Draft.CustomText = UltraProDesign.NormalizeHex(CustomColors("Text").Text, Draft.CustomText)
        Draft.CustomMuted = UltraProDesign.NormalizeHex(CustomColors("Muted").Text, Draft.CustomMuted)
        Draft.CustomBorder = UltraProDesign.NormalizeHex(CustomColors("Border").Text, Draft.CustomBorder)
        Draft.CustomAccent = UltraProDesign.NormalizeHex(CustomColors("Accent").Text, Draft.CustomAccent)
        Draft.CustomCanvas = UltraProDesign.NormalizeHex(CustomColors("Canvas").Text, Draft.CustomCanvas)
    End Sub

    Private Sub PreviewDraft()
        If Loading OrElse Draft Is Nothing OrElse Not IsLoaded Then Return
        If MaterialPreset.SelectedIndex = 3 AndAlso CustomColors.Values.Any(Function(Input) UltraProDesign.NormalizeHex(Input.Text, "") = "") Then
            SetSaveStatus("颜色未应用：请使用 #RRGGBB，例如 #83D6F7。", True)
            Return
        End If
        ReadControls()
        UltraAppearance.Preview(Draft)
        Wallpaper.Text = If(Draft.WallpaperPath = "", "当前使用默认背景", "壁纸：" & Draft.WallpaperPath)
        UpdateStudioPreview()
        QueueSave()
    End Sub

    Private Sub SaveDraft()
        If Loading Then Return
        If Draft Is Nothing Then LoadValues()
        Try
            If MaterialPreset.SelectedIndex = 3 AndAlso CustomColors.Values.Any(Function(Input) UltraProDesign.NormalizeHex(Input.Text, "") = "") Then
                '保留已经预览的最后有效值，不把半输入色值写入配置。
                UltraAppearance.Save(Draft)
                Dirty = False
                SaveTimer.Stop()
                SetSaveStatus("已保留上次有效设置；未保存格式错误的颜色。请使用 #RRGGBB 后重试。", True)
                Return
            End If
            ReadControls()
            UltraAppearance.Save(Draft)
            Dirty = False
            SaveTimer.Stop()
            Wallpaper.Text = If(Draft.WallpaperPath = "", "当前使用默认背景", "壁纸：" & Draft.WallpaperPath)
            SetSaveStatus("已保存到本机 · " & DateTime.Now.ToString("HH:mm:ss") & " · 切换工作区后仍会保留。")
        Catch ex As Exception
            SetSaveStatus("保存失败：" & ex.Message & "。当前预览仍保留，可检查目录权限后重试。", True)
            Logger.Warn(ex, "保存外观设置失败")
        End Try
    End Sub
End Class
