Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media

''' <summary>壳层语义按钮，保留原生键盘、焦点与自动化行为。</summary>
Public NotInheritable Class UltraProChromeButton
    Inherits Button
    Private ReadOnly Caption As New TextBlock With {.VerticalAlignment = VerticalAlignment.Center, .HorizontalAlignment = HorizontalAlignment.Center}
    Private AccessibleNameValue As String
    Public Shared ReadOnly UseFilledBackgroundProperty As DependencyProperty = DependencyProperty.Register(NameOf(UseFilledBackground), GetType(Boolean), GetType(UltraProChromeButton), New PropertyMetadata(False))
    Public Property UseFilledBackground As Boolean
        Get
            Return CBool(GetValue(UseFilledBackgroundProperty))
        End Get
        Set(Value As Boolean)
            SetValue(UseFilledBackgroundProperty, Value)
        End Set
    End Property
    Public Property AccessibleName As String
        Get
            Return AccessibleNameValue
        End Get
        Set(Value As String)
            AccessibleNameValue = Value
            Automation.AutomationProperties.SetName(Me, If(String.IsNullOrEmpty(Value), Text, Value))
        End Set
    End Property
    Public Property Text As String
        Get
            Return Caption.Text
        End Get
        Set(Value As String)
            Caption.Text = Value
            Automation.AutomationProperties.SetName(Me, If(String.IsNullOrEmpty(AccessibleNameValue), Value, AccessibleNameValue))
        End Set
    End Property
    Public Sub New()
        Content = Caption
        SetResourceReference(FontFamilyProperty, "UltraBodyFont")
        Caption.SetResourceReference(TextBlock.ForegroundProperty, "UltraProBrushText")
        Caption.SetBinding(TextBlock.FontFamilyProperty, New System.Windows.Data.Binding("FontFamily") With {.Source = Me})
        Caption.SetBinding(TextBlock.FontSizeProperty, New System.Windows.Data.Binding("FontSize") With {.Source = Me})
        Height = 32 : Padding = New Thickness(12, 0, 12, 0)
        FontSize = 12
        BorderThickness = New Thickness(1)
        Dim Frame As New FrameworkElementFactory(GetType(Border))
        Frame.SetValue(Border.CornerRadiusProperty, New CornerRadius(9))
        For Each Prop In {Border.BackgroundProperty, Border.BorderBrushProperty, Border.BorderThicknessProperty, Border.PaddingProperty}
            Frame.SetBinding(Prop, New System.Windows.Data.Binding(Prop.Name) With {.RelativeSource = New System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)})
        Next
        Dim Presenter As New FrameworkElementFactory(GetType(ContentPresenter))
        Presenter.SetValue(ContentPresenter.ContentSourceProperty, "Content")
        Presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center)
        Frame.AppendChild(Presenter)
        Template = New ControlTemplate(GetType(Button)) With {.VisualTree = Frame}
        Dim ChromeStyle As New Style(GetType(UltraProChromeButton))
        ChromeStyle.Setters.Add(New Setter(CursorProperty, System.Windows.Input.Cursors.Hand))
        ChromeStyle.Setters.Add(New Setter(BackgroundProperty, Brushes.Transparent))
        ChromeStyle.Setters.Add(New Setter(BorderBrushProperty, Brushes.Transparent))
        Dim Filled As New Trigger With {.Property = UseFilledBackgroundProperty, .Value = True}
        Filled.Setters.Add(New Setter(BackgroundProperty, New DynamicResourceExtension("UltraProBrushCanvas")))
        Filled.Setters.Add(New Setter(BorderBrushProperty, New DynamicResourceExtension("UltraProBrushBorder")))
        ChromeStyle.Triggers.Add(Filled)
        Dim Hover As New Trigger With {.Property = IsMouseOverProperty, .Value = True}
        Hover.Setters.Add(New Setter(BackgroundProperty, New DynamicResourceExtension("UltraProBrushAccentSoft")))
        ChromeStyle.Triggers.Add(Hover)
        Dim Pressed As New Trigger With {.Property = IsPressedProperty, .Value = True}
        Pressed.Setters.Add(New Setter(BorderBrushProperty, New DynamicResourceExtension("UltraProBrushAccent")))
        ChromeStyle.Triggers.Add(Pressed)
        Dim Focus As New Trigger With {.Property = IsKeyboardFocusedProperty, .Value = True}
        Focus.Setters.Add(New Setter(BorderBrushProperty, New DynamicResourceExtension("UltraProBrushAccent")))
        ChromeStyle.Triggers.Add(Focus)
        Dim Disabled As New Trigger With {.Property = IsEnabledProperty, .Value = False}
        Disabled.Setters.Add(New Setter(OpacityProperty, 0.45))
        Disabled.Setters.Add(New Setter(CursorProperty, System.Windows.Input.Cursors.Arrow))
        ChromeStyle.Triggers.Add(Disabled)
        Style = ChromeStyle
    End Sub
End Class
