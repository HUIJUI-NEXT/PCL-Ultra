Imports System.Text

''' <summary>结构化环境报告，不读取账号、令牌、代理或原始日志。</summary>
Public NotInheritable Class UltraDiagnostics
    Private Sub New()
    End Sub

    Public Shared Function CreateReport() As String
        Dim Appearance = UltraAppearance.Current
        Dim Text As New StringBuilder
        Text.AppendLine("PCL Ultra · 环境诊断摘要")
        Text.AppendLine("生成时间（UTC）：" & DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"))
        Text.AppendLine("程序版本：" & UltraVersion.Number)
        Text.AppendLine("操作系统：" & Environment.OSVersion.VersionString)
        Text.AppendLine("64位系统：" & Environment.Is64BitOperatingSystem)
        Text.AppendLine("64位进程：" & Environment.Is64BitProcess)
        Text.AppendLine("CLR版本：" & Environment.Version.ToString())
        Text.AppendLine("渲染级别：" & (System.Windows.Media.RenderCapability.Tier >> 16))
        Text.AppendLine("系统动画：" & SystemParameters.ClientAreaAnimation)
        Text.AppendLine("减少动画：" & UltraMotion.ReducedMotion)
        Text.AppendLine("正文排版：" & Appearance.BodyFont)
        Text.AppendLine("卡片背景不透明度：" & CInt(Appearance.CardOpacity * 100) & "%")
        Text.AppendLine("壁纸遮罩：" & CInt(Appearance.WallpaperShade * 100) & "%")
        Dim Extension = IO.Path.GetExtension(Appearance.WallpaperPath).ToLowerInvariant()
        Text.AppendLine("壁纸类型：" & If(Extension = "", "默认背景", Extension))
        Text.AppendLine("壁纸文件可读：" & (Appearance.WallpaperPath <> "" AndAlso IO.File.Exists(Appearance.WallpaperPath)))
        Text.AppendLine("游戏运行时暂停壁纸：" & Appearance.PauseDuringGame)
        Text.AppendLine("失焦时暂停壁纸：" & Appearance.PauseWhenInactive)
        Text.AppendLine("游戏是否运行：" & HasRunningMinecraft)
        Text.AppendLine("主题键：" & ModUltraTheme.CurrentTheme)
        Text.AppendLine()
        Text.AppendLine("此报告未读取账号、密码、访问令牌、代理设置、设备用户名、文件绝对路径或原始日志。")
        Text.AppendLine("环境摘要不能替代崩溃日志分析，也不证明游戏或模组兼容。")
        Return Text.ToString()
    End Function
End Class
