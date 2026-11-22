Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Data
Imports System.Windows.Media

''' <summary>材质的真实颜色与间距示意，不读取或伪造游戏状态。</summary>
Public NotInheritable Class UltraProStudioPreview
    Inherits Border
    Private ReadOnly Surface As New Border
    Private ReadOnly Navigation As New Border
    Private ReadOnly AccentBlock As New Border
    Private ReadOnly PreviewShadow As New MyDropShadow With {.Color = Color.FromRgb(12, 25, 44), .ShadowRadius = 5, .Margin = New Thickness(-5, -4, -5, -6), .IsHitTestVisible = False}
    Private ReadOnly Heading As TextBlock
    Private ReadOnly Caption As TextBlock
    Private ReadOnly Detail As TextBlock
    Private ReadOnly ActionLabel As New TextBlock With {.Text = "强调色与操作区域", .FontSize = 11.5, .HorizontalAlignment = HorizontalAlignment.Center, .VerticalAlignment = VerticalAlignment.Center}
    Private ReadOnly Compact As Boolean

    Public Sub New(Optional Small As Boolean = False)
        Compact = Small
        Height = If(Small, 76, 216)
        CornerRadius = New CornerRadius(If(Small, 10, 14))
        Padding = New Thickness(If(Small, 8, 20))
        Dim Layout As New Grid
        Layout.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(If(Small, 23, 48))})
        Layout.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
        Child = Layout
        Navigation.CornerRadius = New CornerRadius(If(Small, 4, 9))
        Navigation.Margin = New Thickness(0, 0, If(Small, 7, 14), 0)
        Dim Rails As New StackPanel With {.Margin = New Thickness(If(Small, 5, 10)), .VerticalAlignment = VerticalAlignment.Top}
        For Index = 0 To 3
            Rails.Children.Add(New Border With {.Height = If(Small, 4, 7), .Margin = New Thickness(0, 0, 0, If(Small, 6, 12)), .CornerRadius = New CornerRadius(2), .Background = Brushes.White, .Opacity = If(Index = 0, 0.85, 0.28)})
        Next
        Navigation.Child = Rails
        Layout.Children.Add(Navigation)
        Surface.CornerRadius = New CornerRadius(If(Small, 6, 12))
        Surface.BorderThickness = New Thickness(1)
        Dim SurfaceHost As New Grid
        If Not Small Then SurfaceHost.Children.Add(PreviewShadow)
        SurfaceHost.Children.Add(Surface)
        Grid.SetColumn(SurfaceHost, 1)
        Layout.Children.Add(SurfaceHost)
        Dim Body As New StackPanel
        Surface.Child = Body
        Heading = New TextBlock With {.Text = If(Small, "", "界面示意"), .FontSize = 18, .FontWeight = FontWeights.SemiBold}
        Caption = New TextBlock With {.Text = "表面层次、圆角与留白实时预览", .FontSize = 11.5, .Margin = New Thickness(0, 5, 0, 0), .TextWrapping = TextWrapping.Wrap}
        Detail = New TextBlock With {.FontSize = 11, .Margin = New Thickness(0, 9, 0, 0), .TextWrapping = TextWrapping.Wrap}
        If Not Small Then
            Body.Children.Add(Heading)
            Body.Children.Add(Caption)
        End If
        AccentBlock.Height = If(Small, 10, 30)
        AccentBlock.CornerRadius = New CornerRadius(If(Small, 3, 8))
        AccentBlock.Margin = New Thickness(0, If(Small, 4, 15), If(Small, 12, 0), 0)
        If Not Small Then
            AccentBlock.Child = ActionLabel
        End If
        Body.Children.Add(AccentBlock)
        If Not Small Then Body.Children.Add(Detail)
        UpdatePreview(New UltraAppearanceOptions)
        IsHitTestVisible = False
    End Sub

    Public Sub UpdatePreview(Options As UltraAppearanceOptions)
        Dim Safe = UltraAppearance.Normalize(Options)
        Dim Palette = UltraProDesign.Palette(Safe)
        Dim Scale = If(Safe.Density = "compact", 0.8, If(Safe.Density = "spacious", 1.2, 1.0))
        Background = Brush(Palette("Canvas"))
        Navigation.Background = Brush(Palette("Accent"))
        Surface.Background = Brush(Palette("SurfaceRaised"), If(Safe.HighContrast, Math.Max(0.96, Safe.CardOpacity), Safe.CardOpacity))
        Surface.BorderBrush = Brush(Palette("Border"), 0.5 * Safe.CardBorder)
        Surface.CornerRadius = New CornerRadius(If(Compact, Math.Min(8, Safe.CardRadius / 2), Safe.CardRadius))
        PreviewShadow.CornerRadius = Surface.CornerRadius
        Surface.Padding = New Thickness(If(Compact, 8, 18 * Scale))
        PreviewShadow.Opacity = If(Safe.HighContrast OrElse SystemParameters.HighContrast, 0, Safe.CardShadow * Safe.CardOpacity * 0.18)
        Heading.Foreground = Brush(Palette("Text"))
        Caption.Foreground = Brush(Palette("Muted"))
        Detail.Foreground = Brush(Palette("Muted"))
        AccentBlock.Background = Brush(Palette("Accent"), 0.15)
        ActionLabel.Foreground = Brush(Palette("Accent"))
        Detail.Text = If(Safe.Density = "compact", "紧凑密度", If(Safe.Density = "spacious", "宽松密度", "舒适密度")) & " · 圆角 " & CInt(Safe.CardRadius) & " · 表面 " & CInt(Safe.CardOpacity * 100) & "%"
    End Sub

    Private Shared Function Brush(Value As String, Optional Alpha As Double = 1) As SolidColorBrush
        Return New SolidColorBrush(DirectCast(ColorConverter.ConvertFromString(Value), Color)) With {.Opacity = Alpha}
    End Function

    Public Shared Function ButtonTemplate(Radius As Double) As ControlTemplate
        Dim Chrome As New FrameworkElementFactory(GetType(Border))
        Chrome.SetValue(Border.CornerRadiusProperty, New CornerRadius(Radius))
        For Each Pair In New KeyValuePair(Of DependencyProperty, String)() {
            New KeyValuePair(Of DependencyProperty, String)(Border.BackgroundProperty, "Background"),
            New KeyValuePair(Of DependencyProperty, String)(Border.BorderBrushProperty, "BorderBrush"),
            New KeyValuePair(Of DependencyProperty, String)(Border.BorderThicknessProperty, "BorderThickness"),
            New KeyValuePair(Of DependencyProperty, String)(Border.PaddingProperty, "Padding")}
            Chrome.SetBinding(Pair.Key, New Binding(Pair.Value) With {.RelativeSource = New RelativeSource(RelativeSourceMode.TemplatedParent)})
        Next
        Chrome.AppendChild(New FrameworkElementFactory(GetType(ContentPresenter)))
        Return New ControlTemplate(GetType(Button)) With {.VisualTree = Chrome}
    End Function
End Class

''' <summary>工作台入口，使用原生 Button 的键盘、焦点和自动化语义。</summary>
Public Class UltraProStudioToolTile
    Inherits Button
    Private ReadOnly CaptionLabel As New TextBlock With {.FontSize = 17, .FontWeight = FontWeights.SemiBold, .TextWrapping = TextWrapping.Wrap}
    Private ReadOnly SummaryLabel As New TextBlock With {.FontSize = 12, .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 8, 0, 0)}
    Private ReadOnly IconLabel As New TextBlock With {.FontFamily = New FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), .FontSize = 21, .HorizontalAlignment = HorizontalAlignment.Center, .VerticalAlignment = VerticalAlignment.Center}

    Public Property Caption As String
        Get
            Return CaptionLabel.Text
        End Get
        Set(Value As String)
            CaptionLabel.Text = Value
            System.Windows.Automation.AutomationProperties.SetName(Me, Value)
        End Set
    End Property
    Public Property Summary As String
        Get
            Return SummaryLabel.Text
        End Get
        Set(Value As String)
            SummaryLabel.Text = Value
        End Set
    End Property
    Public Property Glyph As String
        Get
            Return IconLabel.Text
        End Get
        Set(Value As String)
            IconLabel.Text = Value
        End Set
    End Property

    Public Sub New()
        MinHeight = 178
        Padding = New Thickness(24)
        BorderThickness = New Thickness(1)
        HorizontalContentAlignment = HorizontalAlignment.Stretch
        Cursor = Input.Cursors.Hand
        SetResourceReference(BackgroundProperty, "UltraProBrushSurfaceRaised")
        SetResourceReference(BorderBrushProperty, "UltraProBrushBorder")
        CaptionLabel.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushText")
        SummaryLabel.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushMuted")
        IconLabel.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushAccent")
        Dim IconFrame As New Border With {.Width = 44, .Height = 44, .CornerRadius = New CornerRadius(10), .Child = IconLabel, .HorizontalAlignment = HorizontalAlignment.Left, .Margin = New Thickness(0, 0, 0, 14)}
        IconFrame.SetResourceReference(Border.BackgroundProperty, "UltraProBrushAccentSoft")
        Dim Body As New StackPanel
        Body.Children.Add(IconFrame) : Body.Children.Add(CaptionLabel) : Body.Children.Add(SummaryLabel)
        Content = Body
        Dim Chrome As New FrameworkElementFactory(GetType(Border))
        Chrome.SetResourceReference(Border.CornerRadiusProperty, "UltraProCornerRadius")
        For Each Pair In New KeyValuePair(Of DependencyProperty, String)() {
            New KeyValuePair(Of DependencyProperty, String)(Border.BackgroundProperty, "Background"),
            New KeyValuePair(Of DependencyProperty, String)(Border.BorderBrushProperty, "BorderBrush"),
            New KeyValuePair(Of DependencyProperty, String)(Border.BorderThicknessProperty, "BorderThickness"),
            New KeyValuePair(Of DependencyProperty, String)(Border.PaddingProperty, "Padding")}
            Chrome.SetBinding(Pair.Key, New Binding(Pair.Value) With {.RelativeSource = New RelativeSource(RelativeSourceMode.TemplatedParent)})
        Next
        Dim Presenter As New FrameworkElementFactory(GetType(ContentPresenter))
        Chrome.AppendChild(Presenter)
        Template = New ControlTemplate(GetType(Button)) With {.VisualTree = Chrome}
        AddHandler MouseEnter, Sub() Opacity = 0.9
        AddHandler MouseLeave, Sub() Opacity = 1
        AddHandler GotKeyboardFocus, Sub() SetResourceReference(BorderBrushProperty, "UltraProBrushAccent")
        AddHandler LostKeyboardFocus, Sub() SetResourceReference(BorderBrushProperty, "UltraProBrushBorder")
    End Sub
End Class
