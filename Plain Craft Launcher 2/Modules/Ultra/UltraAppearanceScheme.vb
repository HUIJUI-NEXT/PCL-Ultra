Imports Newtonsoft.Json.Linq

Public NotInheritable Class UltraAppearanceScheme
    Private Sub New()
    End Sub

    Public Shared Function Export(Value As UltraAppearanceOptions) As String
        Dim Safe = UltraAppearance.Normalize(Value)
        Safe.WallpaperPath = ""
        Dim Json = JObject.FromObject(Safe)
        Json.Remove("WallpaperPath")
        Json("Format") = "PCL-Ultra-Appearance"
        Json("SchemaVersion") = UltraAppearance.SchemaVersion
        Return Json.ToString()
    End Function

    Public Shared Function Import(Text As String, Existing As UltraAppearanceOptions) As UltraAppearanceOptions
        If Text Is Nothing OrElse Text.Length > 65536 Then Throw New FormatException("外观方案为空或超过64 KiB。")
        Dim Json = JObject.Parse(Text)
        Dim Version = CInt(If(Json("SchemaVersion"), New JValue(0)))
        If CStr(Json("Format")) <> "PCL-Ultra-Appearance" OrElse (Version < 1 OrElse Version > UltraAppearance.SchemaVersion) Then Throw New FormatException("不支持的外观方案格式或版本。")
        '导入只读取公开外观项；路径不从外部方案进入播放器。
        Dim Result = UltraAppearance.Normalize(Json.ToObject(Of UltraAppearanceOptions)())
        Result.WallpaperPath = If(Existing Is Nothing, "", Existing.WallpaperPath)
        Return Result
    End Function
End Class
