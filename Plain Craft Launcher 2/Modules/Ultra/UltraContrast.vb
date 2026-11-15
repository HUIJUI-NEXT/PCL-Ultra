Imports System.Windows.Media

''' <summary>透明导航的底色约束；标题栏白字至少达到 4.5:1 对比度。</summary>
Public NotInheritable Class UltraContrast
    Private Sub New()
    End Sub

    Private Shared Function Linear(Channel As Byte) As Double
        Dim Value As Double = Channel / 255.0
        Return If(Value <= 0.04045, Value / 12.92, Math.Pow((Value + 0.055) / 1.055, 2.4))
    End Function

    Public Shared Function WhiteRatio(Value As Color) As Double
        Dim Luminance = 0.2126 * Linear(Value.R) + 0.7152 * Linear(Value.G) + 0.0722 * Linear(Value.B)
        Return 1.05 / (Luminance + 0.05)
    End Function

    Public Shared Function TitleColor(Hue As Double, Saturation As Double, Lightness As Double) As Color
        Dim Result As Color = New MyColor().FromHSL2(Hue, Saturation, Lightness)
        'Dock 的底色最多叠加24/255白色，因此按叠加后的最亮点计算。
        For i = 0 To 100
            Dim Overlay As Color = Color.FromRgb(CByte(Math.Round(Result.R * 231.0 / 255 + 24)), CByte(Math.Round(Result.G * 231.0 / 255 + 24)), CByte(Math.Round(Result.B * 231.0 / 255 + 24)))
            If WhiteRatio(Overlay) >= 5.0 Then Return Result
            Result = Color.FromRgb(CByte(Math.Floor(Result.R * 0.96)), CByte(Math.Floor(Result.G * 0.96)), CByte(Math.Floor(Result.B * 0.96)))
        Next
        Return Result
    End Function
End Class
