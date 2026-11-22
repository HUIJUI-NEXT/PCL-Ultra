Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Controls.Primitives
Imports System.Windows.Input
Imports System.Windows.Media

''' <summary>常驻工作区导航；业务路由仍由主窗口负责。</summary>
Public NotInheritable Class UltraProNavigationRail
    Inherits Border

    Public Event ItemSelected As EventHandler(Of Integer)
    Public Event CommandRequested As EventHandler(Of UltraProCommandEventArgs)
    Private ReadOnly Rows As New List(Of NavRow)
    Private ReadOnly FooterRows As New List(Of NavRow)
    Private ReadOnly SectionLabel As TextBlock
    Private ReadOnly StatusLabel As TextBlock
    Private IsSynchronizing As Boolean
    Private ExpandedValue As Boolean = True
    Private SelectedValue As Integer

    Private NotInheritable Class NavRow
        Public Button As ToggleButton
        Public Layout As StackPanel
        Public Icon As TextBlock
        Public Label As TextBlock
        Public FullCaption As String
        Public CompactCaption As String
    End Class

    Public Sub New()
        SetResourceReference(BackgroundProperty, "UltraProBrushSurfaceRaised")
        SetResourceReference(BorderBrushProperty, "UltraProBrushBorder")
        BorderThickness = New Thickness(0, 0, 1, 0)
        Dim Layout As New Grid With {.Margin = New Thickness(10, 16, 10, 12)}
        Layout.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Layout.RowDefinitions.Add(New RowDefinition)
        Layout.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Child = Layout
        SectionLabel = Label("工作区", 11, "UltraProBrushMuted")
        SectionLabel.Margin = New Thickness(12, 0, 0, 12)
        Layout.Children.Add(SectionLabel)
        Dim Scroll As New ScrollViewer With {.VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, .Padding = New Thickness(0)}
        Dim ScrollStyle = TryCast(Application.Current?.TryFindResource("ScrollViewerNoMargin"), Style)
        If ScrollStyle IsNot Nothing Then Scroll.Style = ScrollStyle
        Scroll.SetResourceReference(Control.ForegroundProperty, "UltraProBrushMuted")
        Dim List As New StackPanel
        Scroll.Content = List : Grid.SetRow(Scroll, 1) : Layout.Children.Add(Scroll)
        Dim Names = {"指挥台", "游戏库", "发现", "任务中心", "帮助", "工具工作台", "服务器"}
        Dim CompactNames = {"首页", "游戏库", "发现", "任务", "帮助", "工具", "服务器"}
        Dim Glyphs = {&HE80F, &HE8F1, &HE721, &HE9D5, &HE897, &HE770, &HE774}
        For Index = 0 To Names.Length - 1
            Dim Key = Index
            Dim Entry As New ToggleButton With {.Height = 46, .Margin = New Thickness(0, 0, 0, 7), .Cursor = Cursors.Hand,
                .BorderThickness = New Thickness(1), .Padding = New Thickness(12, 0, 12, 0), .HorizontalContentAlignment = HorizontalAlignment.Stretch,
                .Template = ButtonTemplate()}
            Entry.Style = NavStyle()
            Dim Content As New StackPanel With {.Orientation = Orientation.Horizontal, .VerticalAlignment = VerticalAlignment.Center}
            Dim Icon = Label(ChrW(Glyphs(Index)), 18, "UltraProBrushMuted")
            Icon.FontFamily = New FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets")
            Icon.Width = 29 : Icon.VerticalAlignment = VerticalAlignment.Center
            Dim Caption = Label(Names(Index), 13, "UltraProBrushText")
            Caption.VerticalAlignment = VerticalAlignment.Center
            Content.Children.Add(Icon) : Content.Children.Add(Caption)
            Entry.Content = Content
            Entry.ToolTip = Names(Index) & "  Ctrl+" & (Index + 1)
            Automation.AutomationProperties.SetName(Entry, Names(Index))
            Automation.AutomationProperties.SetHelpText(Entry, "主工作区导航，按 Enter 或空格切换。")
            AddHandler Entry.Click, Sub()
                                        If IsSynchronizing Then Return
                                        SetSelected(Key)
                                        RaiseEvent ItemSelected(Me, Key)
                                    End Sub
            Rows.Add(New NavRow With {.Button = Entry, .Layout = Content, .Icon = Icon, .Label = Caption, .FullCaption = Names(Index), .CompactCaption = CompactNames(Index)})
            List.Children.Add(Entry)
        Next
        Dim Footer As New StackPanel With {.Margin = New Thickness(0, 10, 0, 0)}
        StatusLabel = Label("工作区就绪", 11.5, "UltraProBrushMuted")
        StatusLabel.TextWrapping = TextWrapping.Wrap
        StatusLabel.Margin = New Thickness(8, 4, 8, 12)
        Footer.Children.Add(StatusLabel)
        Footer.Children.Add(FooterButton("设置", &HE713, "settings"))
        Footer.Children.Add(FooterButton("快捷命令", &HE721, "commands"))
        Grid.SetRow(Footer, 2) : Layout.Children.Add(Footer)
        UpdateDensity()
        SetSelected(0)
    End Sub

    Public Property Expanded As Boolean
        Get
            Return ExpandedValue
        End Get
        Set(Value As Boolean)
            If ExpandedValue = Value Then Return
            ExpandedValue = Value : UpdateDensity()
        End Set
    End Property

    Public ReadOnly Property SelectedIndex As Integer
        Get
            Return SelectedValue
        End Get
    End Property

    Public Sub SetSelected(Index As Integer)
        If Index < 0 OrElse Index >= Rows.Count Then Return
        IsSynchronizing = True
        Try
            SelectedValue = Index
            For I = 0 To Rows.Count - 1
                Rows(I).Button.IsChecked = I = Index
                Rows(I).Icon.SetResourceReference(TextBlock.ForegroundProperty, If(I = Index, "UltraProBrushAccent", "UltraProBrushMuted"))
                Rows(I).Label.FontWeight = If(I = Index, FontWeights.SemiBold, FontWeights.Normal)
            Next
        Finally
            IsSynchronizing = False
        End Try
    End Sub

    Public Sub SetItemVisible(Index As Integer, Show As Boolean)
        If Index < 0 OrElse Index >= Rows.Count Then Return
        Rows(Index).Button.Visibility = If(Show, Visibility.Visible, Visibility.Collapsed)
    End Sub

    Public Sub SetActivity(Running As Integer, Failed As Integer)
        Dim Text = If(Failed > 0, Failed & " 项需要处理", If(Running > 0, Running & " 项任务运行中", "工作区就绪"))
        If StatusLabel.Text <> Text Then StatusLabel.Text = Text
        Rows(3).FullCaption = If(Running > 0, "任务 · " & Running, "任务中心")
        Rows(3).Label.Text = If(ExpandedValue, Rows(3).FullCaption, Rows(3).CompactCaption)
    End Sub

    Private Sub UpdateDensity()
        SectionLabel.Visibility = If(ExpandedValue, Visibility.Visible, Visibility.Collapsed)
        StatusLabel.Visibility = If(ExpandedValue, Visibility.Visible, Visibility.Collapsed)
        For Each Row In Rows
            Row.Layout.Orientation = If(ExpandedValue, Orientation.Horizontal, Orientation.Vertical)
            Row.Layout.HorizontalAlignment = If(ExpandedValue, HorizontalAlignment.Left, HorizontalAlignment.Center)
            Row.Button.SetResourceReference(HeightProperty, If(ExpandedValue, "UltraProNavigationHeight", "UltraProNavigationCompactHeight"))
            Row.Button.SetResourceReference(MarginProperty, "UltraProNavigationGap")
            Row.Button.Padding = New Thickness(If(ExpandedValue, 12, 3), 5, If(ExpandedValue, 12, 3), 5)
            Row.Icon.Width = If(ExpandedValue, 29, Double.NaN)
            Row.Icon.HorizontalAlignment = HorizontalAlignment.Center
            Row.Label.FontSize = If(ExpandedValue, 13, 11.5)
            Row.Label.Text = If(ExpandedValue, Row.FullCaption, Row.CompactCaption)
            Row.Label.Margin = If(ExpandedValue, New Thickness(0), New Thickness(0, 6, 0, 0))
        Next
        For Each Row In FooterRows
            Row.Label.Visibility = If(ExpandedValue, Visibility.Visible, Visibility.Collapsed)
            Row.Layout.HorizontalAlignment = If(ExpandedValue, HorizontalAlignment.Left, HorizontalAlignment.Center)
            Row.Icon.Width = If(ExpandedValue, 27, Double.NaN)
        Next
    End Sub

    Private Function FooterButton(Caption As String, Glyph As Integer, CommandId As String) As Button
        Dim Button As New Button With {.Height = 36, .Padding = New Thickness(12, 4, 12, 4), .BorderThickness = New Thickness(1),
            .Margin = New Thickness(0, 0, 0, 4), .Cursor = Cursors.Hand, .Template = ButtonTemplate()}
        Button.SetResourceReference(HeightProperty, "UltraProNavigationFooterHeight")
        Dim FooterStyle As New Style(GetType(Button))
        FooterStyle.Setters.Add(New Setter(Control.BackgroundProperty, Brushes.Transparent))
        FooterStyle.Setters.Add(New Setter(Control.BorderBrushProperty, Brushes.Transparent))
        Dim Hover As New Trigger With {.Property = IsMouseOverProperty, .Value = True}
        Hover.Setters.Add(New Setter(Control.BackgroundProperty, New DynamicResourceExtension("UltraProBrushAccentSoft")))
        FooterStyle.Triggers.Add(Hover)
        Dim Focus As New Trigger With {.Property = IsKeyboardFocusedProperty, .Value = True}
        Focus.Setters.Add(New Setter(Control.BorderBrushProperty, New DynamicResourceExtension("UltraProBrushAccent")))
        FooterStyle.Triggers.Add(Focus)
        Button.Style = FooterStyle
        Dim Layout As New StackPanel With {.Orientation = Orientation.Horizontal, .VerticalAlignment = VerticalAlignment.Center}
        Dim Icon = Label(ChrW(Glyph), 15, "UltraProBrushMuted")
        Icon.FontFamily = New FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets")
        Icon.Width = 27 : Icon.VerticalAlignment = VerticalAlignment.Center
        Dim Text = Label(Caption, 12, "UltraProBrushText")
        Text.VerticalAlignment = VerticalAlignment.Center
        Layout.Children.Add(Icon) : Layout.Children.Add(Text)
        Button.Content = Layout : Button.ToolTip = Caption
        Automation.AutomationProperties.SetName(Button, Caption)
        FooterRows.Add(New NavRow With {.Layout = Layout, .Icon = Icon, .Label = Text})
        AddHandler Button.Click, Sub() RaiseEvent CommandRequested(Me, New UltraProCommandEventArgs(CommandId))
        Return Button
    End Function

    Private Shared Function Label(Value As String, Size As Double, Brush As String) As TextBlock
        Dim Result As New TextBlock With {.Text = Value, .FontSize = Size, .TextTrimming = TextTrimming.CharacterEllipsis}
        Result.SetResourceReference(TextBlock.ForegroundProperty, Brush)
        Return Result
    End Function

    Private Shared Function ButtonTemplate() As ControlTemplate
        Dim Frame As New FrameworkElementFactory(GetType(Border))
        Frame.SetValue(Border.CornerRadiusProperty, New CornerRadius(14))
        For Each Prop In {Border.BackgroundProperty, Border.BorderBrushProperty, Border.BorderThicknessProperty, Border.PaddingProperty}
            Frame.SetBinding(Prop, New System.Windows.Data.Binding(Prop.Name) With {.RelativeSource = New System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)})
        Next
        Dim Presenter As New FrameworkElementFactory(GetType(ContentPresenter))
        Presenter.SetValue(ContentPresenter.ContentSourceProperty, "Content")
        Presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center)
        Frame.AppendChild(Presenter)
        Return New ControlTemplate(GetType(ButtonBase)) With {.VisualTree = Frame}
    End Function

    Private Shared Function NavStyle() As Style
        Dim Result As New Style(GetType(ToggleButton))
        Result.Setters.Add(New Setter(Control.BackgroundProperty, Brushes.Transparent))
        Result.Setters.Add(New Setter(Control.BorderBrushProperty, Brushes.Transparent))
        Dim Hover As New Trigger With {.Property = IsMouseOverProperty, .Value = True}
        Hover.Setters.Add(New Setter(Control.BackgroundProperty, New DynamicResourceExtension("UltraProBrushAccentSoft")))
        Result.Triggers.Add(Hover)
        Dim Selected As New Trigger With {.Property = ToggleButton.IsCheckedProperty, .Value = True}
        Selected.Setters.Add(New Setter(Control.BackgroundProperty, New DynamicResourceExtension("UltraProBrushAccentSoft")))
        Result.Triggers.Add(Selected)
        Dim Focus As New Trigger With {.Property = IsKeyboardFocusedProperty, .Value = True}
        Focus.Setters.Add(New Setter(Control.BorderBrushProperty, New DynamicResourceExtension("UltraProBrushAccent")))
        Result.Triggers.Add(Focus)
        Return Result
    End Function
End Class
