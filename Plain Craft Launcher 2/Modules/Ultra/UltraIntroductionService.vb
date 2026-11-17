Option Strict On

Imports System
Imports System.Threading
Imports System.Windows

''' <summary>本地功能介绍，不依赖更新请求或网络。</summary>
Public Module UltraIntroductionService
    Private _showing As Integer
    Public Event IntroductionClosed()

    Public ReadOnly Property IsShowing As Boolean
        Get
            Return Interlocked.CompareExchange(_showing, 0, 0) <> 0
        End Get
    End Property

    ''' <summary>供关于页调用；即使已经确认，也可以再次查看。</summary>
    Public Sub ShowIntroduction()
        QueueIntroduction(False)
    End Sub

    ''' <summary>首次启动入口；仅用户点击“开始使用”后记录已读。</summary>
    Public Sub ShowFirstRunIntroduction()
        QueueIntroduction(True)
    End Sub

    Private Sub QueueIntroduction(firstRunOnly As Boolean)
        Dim app = System.Windows.Application.Current
        If app Is Nothing OrElse app.Dispatcher.HasShutdownStarted Then Return
        app.Dispatcher.BeginInvoke(New Action(Sub() ShowCore(firstRunOnly)))
    End Sub

    Private Sub ShowCore(firstRunOnly As Boolean)
        If Interlocked.CompareExchange(_showing, 1, 0) <> 0 Then Return
        Try
            If firstRunOnly AndAlso Settings.Get(Of Boolean)("UltraIntroShown") Then Return
            Dim text = "欢迎使用 PCL Ultra！" & vbCrLf & vbCrLf &
                "这是基于 PCL 2.14 的 Minecraft 启动器与版本管理工具。" & vbCrLf &
                "• 版本管理：安装多个游戏版本、配置版本隔离、导入或导出整合包。" & vbCrLf &
                "• 模组管理：浏览、安装、更新模组，启用或禁用已安装模组。" & vbCrLf &
                "• 下载任务：查看下载进度，调整下载源、并发与限速。" & vbCrLf &
                "• Java 与启动设置：识别 Java，配置内存和游戏启动参数。" & vbCrLf &
                "• Ultra 面板：查看环境信息，设置主题、代理和背景，运行网络检测。" & vbCrLf &
                "• 动态壁纸：PNG/JPG/GIF/MP4，卡片、侧栏与顶栏透明度，外观自动保存。" & vbCrLf &
                "• 批量模组：Modrinth项目清单匹配、必需依赖预览、下载哈希校验，不覆盖原有文件。" & vbCrLf &
                "• 诊断与清单：预览环境摘要，导出模组文件哈希清单。" & vbCrLf &
                "• 玻璃 Dock：点击或拖动顶部导航切换页面。" & vbCrLf & vbCrLf &
                "更新检查：启动时及运行中每 10 分钟查询官方 GitHub 正式版；这是轮询，并非即时推送。" & vbCrLf &
                "是否下载由你决定；启动器只打开官方发布页，不会自动安装。"
            Dim result = MyMsgBox(text, "PCL Ultra 功能介绍", "开始使用", ForceWait:=True)
            If result = 1 Then Settings.Set("UltraIntroShown", True)
        Catch ex As Exception
            Logger.Warn(ex, "显示 PCL Ultra 功能介绍失败")
        Finally
            Interlocked.Exchange(_showing, 0)
            RaiseEvent IntroductionClosed()
        End Try
    End Sub
End Module
