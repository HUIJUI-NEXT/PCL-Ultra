''' <summary>无标题卡片不展示装饰强调条。</summary>
Public NotInheritable Class CardTitleVisibilityConverter
    Implements IValueConverter
    Public Function Convert(Value As Object, TargetType As Type, Parameter As Object, Culture As Globalization.CultureInfo) As Object Implements IValueConverter.Convert
        Return If(String.IsNullOrWhiteSpace(TryCast(Value, String)), Visibility.Collapsed, Visibility.Visible)
    End Function
    Public Function ConvertBack(Value As Object, TargetType As Type, Parameter As Object, Culture As Globalization.CultureInfo) As Object Implements IValueConverter.ConvertBack
        Return Binding.DoNothing
    End Function
End Class
