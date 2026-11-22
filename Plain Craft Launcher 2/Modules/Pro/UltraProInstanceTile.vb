Imports System.Windows.Automation

''' <summary>Pro 原生动作按钮；保留键盘、焦点和自动化语义。</summary>
Public Class UltraProActionButton
    Inherits Button
    Private ReadOnly Caption As TextBlock
    Private ReadOnly Symbol As TextBlock
    Private _ColorType As MyButton.ColorState
    Public Property Text As String
        Get
            Return Caption.Text
        End Get
        Set(value As String)
            Caption.Text = value
            AutomationProperties.SetName(Me, value)
        End Set
    End Property
    Public Property Glyph As String
        Get
            Return Symbol.Text
        End Get
        Set(value As String)
            Symbol.Text = value
            Symbol.Visibility = If(String.IsNullOrEmpty(value), Visibility.Collapsed, Visibility.Visible)
        End Set
    End Property
    Public Property ColorType As MyButton.ColorState
        Get
            Return _ColorType
        End Get
        Set(value As MyButton.ColorState)
            _ColorType = value
            SetResourceReference(BackgroundProperty, If(value = MyButton.ColorState.Highlight, "UltraProBrushAccentSoft", "UltraProBrushSurfaceRaised"))
            SetResourceReference(ForegroundProperty, If(value = MyButton.ColorState.Highlight, "UltraProBrushAccent", "UltraProBrushText"))
            SetResourceReference(BorderBrushProperty, If(value = MyButton.ColorState.Highlight, "UltraProBrushAccent", "UltraProBrushBorder"))
        End Set
    End Property
    Public Sub New()
        SetResourceReference(MinHeightProperty, "UltraProControlHeight")
        SetResourceReference(HeightProperty, "UltraProActionHeight")
        SetResourceReference(PaddingProperty, "UltraProActionPadding")
        Cursor = Cursors.Hand
        FocusVisualStyle = Nothing '焦点使用同一圆角轮廓触发器，避免叠加系统矩形焦点框。
        BorderThickness = New Thickness(1) : FontSize = 12.5 : FontWeight = FontWeights.SemiBold
        SetResourceReference(BorderBrushProperty, "UltraProBrushBorder")
        Dim Chrome As New FrameworkElementFactory(GetType(Border), "Chrome")
        Chrome.SetValue(Border.CornerRadiusProperty, New CornerRadius(9))
        For Each Pair In {New KeyValuePair(Of DependencyProperty, String)(Border.BackgroundProperty, "Background"),
                          New KeyValuePair(Of DependencyProperty, String)(Border.BorderBrushProperty, "BorderBrush"),
                          New KeyValuePair(Of DependencyProperty, String)(Border.BorderThicknessProperty, "BorderThickness"),
                          New KeyValuePair(Of DependencyProperty, String)(Border.PaddingProperty, "Padding")}
            Chrome.SetBinding(Pair.Key, New Binding(Pair.Value) With {.RelativeSource = New RelativeSource(RelativeSourceMode.TemplatedParent)})
        Next
        Dim Presenter As New FrameworkElementFactory(GetType(ContentPresenter))
        Presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center)
        Presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center)
        Chrome.AppendChild(Presenter)
        Dim ButtonTemplate As New ControlTemplate(GetType(Button)) With {.VisualTree = Chrome}
        For Each Watch In {IsMouseOverProperty, IsKeyboardFocusWithinProperty}
            Dim Active As New Trigger With {.Property = Watch, .Value = True}
            Active.Setters.Add(New Setter(Border.BorderBrushProperty, New DynamicResourceExtension("UltraProBrushAccent"), "Chrome"))
            ButtonTemplate.Triggers.Add(Active)
        Next
        Dim Pressed As New Trigger With {.Property = IsPressedProperty, .Value = True}
        Pressed.Setters.Add(New Setter(OpacityProperty, 0.72)) : ButtonTemplate.Triggers.Add(Pressed)
        Dim Disabled As New Trigger With {.Property = IsEnabledProperty, .Value = False}
        Disabled.Setters.Add(New Setter(OpacityProperty, 0.42)) : ButtonTemplate.Triggers.Add(Disabled)
        Template = ButtonTemplate
        Dim Labels As New StackPanel With {.Orientation = Orientation.Horizontal, .VerticalAlignment = VerticalAlignment.Center}
        Symbol = New TextBlock With {.FontFamily = New FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), .FontSize = 14, .Margin = New Thickness(0, 0, 8, 0), .VerticalAlignment = VerticalAlignment.Center}
        Caption = New TextBlock With {.VerticalAlignment = VerticalAlignment.Center}
        Caption.SetResourceReference(TextBlock.FontFamilyProperty, "UltraBodyFont")
        Caption.SetBinding(TextBlock.FontSizeProperty, New Binding("FontSize") With {.Source = Me})
        Caption.SetBinding(TextBlock.FontWeightProperty, New Binding("FontWeight") With {.Source = Me})
        Symbol.SetBinding(TextBlock.ForegroundProperty, New Binding("Foreground") With {.Source = Me})
        Caption.SetBinding(TextBlock.ForegroundProperty, New Binding("Foreground") With {.Source = Me})
        Labels.Children.Add(Symbol) : Labels.Children.Add(Caption) : Content = Labels
        Glyph = "" : ColorType = MyButton.ColorState.Normal
    End Sub
    Public Sub New(Label As String, Icon As String, Invoke As Action, Optional Primary As Boolean = False)
        Me.New()
        Text = Label : Glyph = Icon
        ColorType = If(Primary, MyButton.ColorState.Highlight, MyButton.ColorState.Normal)
        If Invoke IsNot Nothing Then AddHandler Click, Sub(sender, e) Invoke()
    End Sub
End Class

''' <summary>仅使用实例已加载元数据，不枚举存档或生成虚假统计。</summary>
Public NotInheritable Class UltraProWorkspaceUi
    Private Sub New()
    End Sub
    Public Shared Function Label(Value As String, Optional Size As Double = 12, Optional Muted As Boolean = False) As TextBlock
        Dim Result As New TextBlock With {.Text = Value, .FontSize = Size, .TextWrapping = TextWrapping.Wrap}
        Result.SetResourceReference(TextBlock.FontFamilyProperty, "UltraBodyFont")
        TextOptions.SetTextFormattingMode(Result, TextFormattingMode.Display)
        TextOptions.SetTextRenderingMode(Result, TextRenderingMode.Auto)
        Result.UseLayoutRounding = True : Result.SnapsToDevicePixels = True
        Result.SetResourceReference(TextBlock.ForegroundProperty, If(Muted, "UltraProBrushMuted", "UltraProBrushText"))
        Return Result
    End Function
    Public Shared Function InstanceIcon(Target As McInstance, Optional Size As Double = 58) As Border
        Dim Result As New Border With {.Width = Size, .Height = Size, .CornerRadius = New CornerRadius(Math.Max(10, Size / 4)), .Padding = New Thickness(Size / 6)}
        Result.SetResourceReference(Border.BackgroundProperty, "UltraProBrushAccentSoft")
        Try
            If Target IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(Target.Logo) Then
                Dim Source = If(Target.Logo.EndsWithF("PCL\Logo.png"), Target.PathVersion & "PCL\Logo.png", Target.Logo)
                Dim Icon As New Image With {.Source = New MyBitmap(Source), .Stretch = Stretch.Uniform}
                RenderOptions.SetBitmapScalingMode(Icon, If(IsPixelArtIcon(Source), BitmapScalingMode.NearestNeighbor, BitmapScalingMode.HighQuality))
                Result.Child = Icon : Return Result
            End If
        Catch ex As Exception
            Logger.Trace("Pro 实例图标使用默认图形：" & ex.Message)
        End Try
        Dim Fallback = Label(ChrW(&HE7FC), Math.Max(22, Size / 2))
        Fallback.FontFamily = New FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets")
        Fallback.HorizontalAlignment = HorizontalAlignment.Center : Fallback.VerticalAlignment = VerticalAlignment.Center
        Fallback.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushAccent")
        Result.Child = Fallback : Return Result
    End Function
    ''' <summary>只有已知内置 Minecraft 方块图标采用逐像素缩放；用户图片始终平滑采样。</summary>
    Public Shared Function IsPixelArtIcon(Source As String) As Boolean
        If String.IsNullOrWhiteSpace(Source) Then Return False
        Dim Path = Source.Replace("\", "/")
        Return Path.StartsWith("pack://application:,,,/images/blocks/", StringComparison.OrdinalIgnoreCase) OrElse
            Path.StartsWith("pack://application:,,,/PCL Ultra;component/images/blocks/", StringComparison.OrdinalIgnoreCase)
    End Function
    Public Shared Function VersionCaption(Target As McInstance) As String
        If Target Is Nothing Then Return "未选择版本"
        If Target.State = McInstance.McInstanceState.Error Then Return "文件需要检查"
        Return If(Target.Version.VanillaName, "版本未知")
    End Function
    Public Shared Function LoaderCaption(Target As McInstance) As String
        If Target Is Nothing Then Return "等待选择"
        If Target.State = McInstance.McInstanceState.Error Then Return "无法读取加载器"
        Dim Value = Target.Version.ModLoaders.ToString()
        If Target.Version.HasOptiFine Then Value = If(Value = "None", "OptiFine", Value & " + OptiFine")
        Return If(Value = "None" OrElse String.IsNullOrWhiteSpace(Value), "原版 Minecraft", Value)
    End Function
    Public Shared Function CanManage(Target As McInstance) As Boolean
        Return Target IsNot Nothing AndAlso Target.State <> McInstance.McInstanceState.Error AndAlso Not McInstanceLock.IsLocked(Target)
    End Function
    Public Shared Function Chip(Value As String) As Border
        Dim Text = Label(Value, 11.5)
        Text.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushAccent")
        Dim Result As New Border With {.Child = Text, .Padding = New Thickness(9, 5, 9, 5), .CornerRadius = New CornerRadius(7), .Margin = New Thickness(0, 0, 6, 6)}
        Result.SetResourceReference(Border.BackgroundProperty, "UltraProBrushAccentSoft")
        Return Result
    End Function
    Public Shared Sub OpenSettings(Target As McInstance, Optional Mods As Boolean = False)
        If Not CanManage(Target) OrElse FrmMain Is Nothing Then Return
        PageInstanceLeft.Instance = Target
        FrmMain.PageChange(FormMain.PageType.InstanceSetup, If(Mods, FormMain.PageSubType.InstanceMod, FormMain.PageSubType.InstanceOverall))
    End Sub
    Public Shared Sub CopyText(Value As String, Success As String)
        If String.IsNullOrWhiteSpace(Value) Then Return
        Try
            Clipboard.SetText(Value) : Hint(Success, HintType.Green)
        Catch ex As System.Runtime.InteropServices.ExternalException
            Hint("剪贴板暂不可用，请稍后再试。", HintType.Red)
        End Try
    End Sub
End Class

''' <summary>原生语义材质实例卡，卡片与上下文菜单共用现有操作。</summary>
Public Class UltraProInstanceTile
    Inherits Border
    Public ReadOnly Property Instance As McInstance
    Private ReadOnly SelectionFrame As Border
    Private ReadOnly SelectionText As TextBlock
    Private ReadOnly SelectAction As UltraProActionButton
    Private ReadOnly FavoriteAction As UltraProActionButton
    Private ReadOnly CompactView As Boolean
    Private Subscribed As Boolean
    Public Sub New(Target As McInstance, Compact As Boolean, CategoryName As String)
        If Target Is Nothing Then Throw New ArgumentNullException(NameOf(Target))
        Instance = Target : SelectionFrame = Me : CompactView = Compact
        CornerRadius = New CornerRadius(16) : BorderThickness = New Thickness(1)
        SetResourceReference(PaddingProperty, If(Compact, "UltraProCompactTilePadding", "UltraProTilePadding"))
        Margin = New Thickness(0, 0, 12, 12) : Focusable = True
        SetResourceReference(BackgroundProperty, "UltraProBrushSurface")
        Dim Broken = Target.State = McInstance.McInstanceState.Error
        AutomationProperties.SetName(Me, Target.Name & " · " & If(Broken, "需要检查", "游戏实例"))
        ToolTip = "Enter 选择实例 · 右键查看全部操作"
        Dim Body As New StackPanel
        Dim Topline As New DockPanel With {.Margin = New Thickness(0, 0, 0, 12)}
        SelectionText = UltraProWorkspaceUi.Label("", 11.5) : SelectionText.FontWeight = FontWeights.SemiBold
        SelectionText.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushAccent")
        DockPanel.SetDock(SelectionText, System.Windows.Controls.Dock.Right)
        Topline.Children.Add(SelectionText)
        Topline.Children.Add(UltraProWorkspaceUi.Label(CategoryName, 11.5, True))
        If Not Compact Then Body.Children.Add(Topline)
        Dim Header As New Grid
        Header.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(If(Compact, 54, 68))})
        Header.ColumnDefinitions.Add(New ColumnDefinition)
        If Compact Then Header.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
        Header.Children.Add(UltraProWorkspaceUi.InstanceIcon(Target, If(Compact, 44, 56)))
        Dim Names As New StackPanel With {.VerticalAlignment = VerticalAlignment.Center}
        Dim Name = UltraProWorkspaceUi.Label(Target.Name, If(Compact, 14, 18))
        Name.FontWeight = FontWeights.SemiBold : Name.TextTrimming = TextTrimming.CharacterEllipsis : Name.TextWrapping = TextWrapping.NoWrap
        Names.Children.Add(Name)
        Dim Detail = UltraProWorkspaceUi.Label(If(Broken, If(Target.Info, "实例文件异常"), UltraProWorkspaceUi.LoaderCaption(Target)), 12.5, True)
        Detail.Margin = New Thickness(0, 5, 0, 0) : Names.Children.Add(Detail)
        If Compact Then
            Topline.Children.Remove(SelectionText)
            SelectionText.Margin = New Thickness(0, 4, 0, 0)
            Names.Children.Add(SelectionText)
        End If
        Grid.SetColumn(Names, 1) : Header.Children.Add(Names) : Body.Children.Add(Header)
        If Not Compact Then
            Dim Tags As New WrapPanel With {.Margin = New Thickness(0, 16, 0, 5)}
            Tags.Children.Add(UltraProWorkspaceUi.Chip(UltraProWorkspaceUi.VersionCaption(Target)))
            If Target.IsStar Then Tags.Children.Add(UltraProWorkspaceUi.Chip("已收藏"))
            Body.Children.Add(Tags)
            Dim Location = UltraProWorkspaceUi.Label(Target.PathVersion, 11.5, True)
            Location.TextWrapping = TextWrapping.NoWrap : Location.TextTrimming = TextTrimming.CharacterEllipsis
            Location.ToolTip = Target.PathVersion : Location.Margin = New Thickness(0, 3, 0, 13) : Body.Children.Add(Location)
        End If
        Dim Actions As New WrapPanel With {.Margin = New Thickness(0, If(Compact, 12, 2), 0, -6)}
        SelectAction = New UltraProActionButton(If(Broken, "检查目录", "选用实例"), ChrW(If(Broken, &HE8B7, &HE768)), Sub() PageSelectRight.ChooseInstance(Target), True) With {.Margin = New Thickness(0, 0, 6, 6)}
        FavoriteAction = New UltraProActionButton(If(Target.IsStar, "已收藏", "收藏"), ChrW(If(Target.IsStar, &HE735, &HE734)), Sub() PageSelectRight.ToggleFavorite(Target)) With {.Margin = New Thickness(0, 0, 6, 6)}
        Actions.Children.Add(SelectAction) : Actions.Children.Add(FavoriteAction)
        Dim More As New UltraProActionButton("更多", ChrW(&HE712), Nothing) With {.Margin = New Thickness(0, 0, 0, 6)}
        AddHandler More.Click, Sub(sender, e)
                                   Dim Menu = CreateMenu()
                                   Menu.PlacementTarget = More : Menu.IsOpen = True
                               End Sub
        Actions.Children.Add(More) : Body.Children.Add(Actions) : Child = Body
        If Compact Then
            Dim InlineActions As Boolean
            AddHandler SizeChanged,
                Sub(sender, e)
                    If Not e.WidthChanged Then Return
                    Dim ShowInline = e.NewSize.Width >= 620
                    If ShowInline = InlineActions Then Return
                    If ShowInline Then
                        Body.Children.Remove(Actions)
                        Grid.SetColumn(Actions, 2)
                        Actions.Margin = New Thickness(12, 0, 0, -6)
                        Actions.VerticalAlignment = VerticalAlignment.Center
                        Header.Children.Add(Actions)
                    Else
                        Header.Children.Remove(Actions)
                        Actions.Margin = New Thickness(0, 12, 0, -6)
                        Body.Children.Add(Actions)
                    End If
                    InlineActions = ShowInline
                End Sub
        End If
        AddHandler ContextMenuOpening, Sub(sender, e) ContextMenu = CreateMenu()
        ContextMenu = CreateMenu()
        AddHandler Loaded, AddressOf AttachSelection
        AddHandler Unloaded, AddressOf DetachSelection
        AddHandler IsKeyboardFocusWithinChanged, Sub(sender, e) RefreshSelection(Me, EventArgs.Empty)
        AddHandler KeyDown, Sub(sender, e)
                                If Not IsKeyboardFocused OrElse e.IsRepeat OrElse (e.Key <> Key.Enter AndAlso e.Key <> Key.Space) Then Return
                                e.Handled = True : PageSelectRight.ChooseInstance(Target)
                            End Sub
        RefreshSelection(Me, EventArgs.Empty)
    End Sub
    Private Function CreateMenu() As ContextMenu
        Dim Menu As New ContextMenu
        AddMenu(Menu, "选为当前实例", Sub() PageSelectRight.ChooseInstance(Instance), UltraProWorkspaceUi.CanManage(Instance))
        AddMenu(Menu, "实例详情与设置", Sub() UltraProWorkspaceUi.OpenSettings(Instance), UltraProWorkspaceUi.CanManage(Instance))
        AddMenu(Menu, "管理模组", Sub() UltraProWorkspaceUi.OpenSettings(Instance, True), UltraProWorkspaceUi.CanManage(Instance) AndAlso Instance.State <> McInstance.McInstanceState.Original AndAlso Instance.State <> McInstance.McInstanceState.Snapshot)
        Menu.Items.Add(New Separator)
        AddMenu(Menu, "打开实例目录", Sub() PageInstanceOverall.OpenInstanceFolder(Instance))
        AddMenu(Menu, "复制实例路径", Sub() UltraProWorkspaceUi.CopyText(Instance.PathVersion, "已复制实例路径。"))
        AddMenu(Menu, "复制实例名称", Sub() UltraProWorkspaceUi.CopyText(Instance.Name, "已复制实例名称。"))
        AddMenu(Menu, If(Instance.IsStar, "取消收藏", "收藏实例"), Sub() PageSelectRight.ToggleFavorite(Instance), Not McInstanceLock.IsLocked(Instance))
        Menu.Items.Add(New Separator)
        AddMenu(Menu, "删除实例…", Sub() PageSelectRight.DeleteInstance(Nothing, Instance), Not McInstanceLock.IsLocked(Instance))
        Return Menu
    End Function
    Private Shared Sub AddMenu(Menu As ContextMenu, Text As String, Invoke As Action, Optional Enabled As Boolean = True)
        Dim Item As New MenuItem With {.Header = Text, .IsEnabled = Enabled, .Padding = New Thickness(12, 7, 18, 7)}
        AddHandler Item.Click, Sub(sender, e) Invoke()
        Menu.Items.Add(Item)
    End Sub
    Private Sub AttachSelection(sender As Object, e As RoutedEventArgs)
        If Not Subscribed Then
            AddHandler SelectedInstanceChanged, AddressOf RefreshSelection : Subscribed = True
        End If
        RefreshSelection(Me, EventArgs.Empty)
    End Sub
    Private Sub DetachSelection(sender As Object, e As RoutedEventArgs)
        If Not Subscribed Then Return
        RemoveHandler SelectedInstanceChanged, AddressOf RefreshSelection : Subscribed = False
    End Sub
    Private Sub RefreshSelection(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() RefreshSelection(sender, e))) : Return
        End If
        Dim Selected = McInstanceSelected IsNot Nothing AndAlso PathUtils.IsSame(Instance.PathVersion, McInstanceSelected.PathVersion)
        SelectionText.Text = If(Selected, "当前实例", If(Instance.State = McInstance.McInstanceState.Error, "需要检查", ""))
        SelectionFrame.SetResourceReference(Border.BorderBrushProperty, If(Selected OrElse IsKeyboardFocusWithin, "UltraProBrushAccent", "UltraProBrushCardBorder"))
        SelectionFrame.SetResourceReference(Border.BackgroundProperty, If(CompactView, If(Selected, "UltraProBrushAccentSoft", "ColorBrushTransparent"), "UltraProBrushSurfaceRaised"))
        SelectionFrame.BorderThickness = New Thickness(If(CompactView, 0, 1))
        SelectAction.Text = If(Instance.State = McInstance.McInstanceState.Error, "检查目录", If(CompactView, If(Selected, "已选中", "选用"), If(Selected, "当前实例", "选用实例")))
        SelectAction.IsEnabled = Not McInstanceLock.IsLocked(Instance)
        FavoriteAction.IsEnabled = Not McInstanceLock.IsLocked(Instance)
        FavoriteAction.Text = If(Instance.IsStar, "已收藏", "收藏")
    End Sub
End Class
