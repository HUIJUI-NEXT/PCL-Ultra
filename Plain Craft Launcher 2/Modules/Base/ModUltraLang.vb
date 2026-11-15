Imports System.Windows.Media

''' <summary>
''' PCL Ultra：杂鱼语（ざこ语）皮肤层。
''' 只做「显示层」替换，不改业务逻辑；可随时关闭恢复标准中文。
''' 覆盖方式：词条精确匹配 + 全可视树遍历（含动态生成的控件）。
''' </summary>
Public Module ModUltraLang

#Region "状态与配置"

    Public Enabled As Boolean = False
    Private _Loaded As Boolean = False

    Private ReadOnly Property CfgPath As String
        Get
            Return Paths.BaseThenName & "UltraLang.json"
        End Get
    End Property

    Public Sub Load()
        If _Loaded Then Return
        _Loaded = True
        Try
            If File.Exists(CfgPath) Then
                Dim J = UltraJsonStore.ReadObject(CfgPath)
                If J IsNot Nothing AndAlso J("Zako") IsNot Nothing Then
                    Enabled = J("Zako").ToString.ToLower = "true"
                End If
            End If
        Catch ex As Exception
            Logger.Warn(ex, "读取杂鱼语配置失败")
        End Try
    End Sub

    Public Sub Save()
        _Loaded = True
        Try
            Dim J As New JObject
            J("Zako") = Enabled
            UltraJsonStore.WriteObject(CfgPath, J)
        Catch ex As Exception
            Logger.Warn(ex, "保存杂鱼语配置失败")
        End Try
    End Sub

#End Region

#Region "词条表"

    '弱引用键避免文案恢复表长期保留已卸载页面和资源列表项。
    Private ReadOnly Originals As New System.Runtime.CompilerServices.ConditionalWeakTable(Of DependencyObject, OriginalText)
    Private NotInheritable Class OriginalText
        Public ReadOnly Value As String
        Public Sub New(Text As String)
            Value = Text
        End Sub
    End Class
    Private ReadOnly Dict As New Dictionary(Of String, String) From {
        {"启动", "启动嘛♡"},
        {"下载", "下载♡"},
        {"设置", "设置♡"},
        {"更多", "更多♡"},
        {"帮助", "求我帮忙？"},
        {"关于与鸣谢", "谁做的？"},
        {"个性化", "打扮一下"},
        {"其他", "杂七杂八"},
        {"启动游戏", "快点启动啦♡"},
        {"版本选择", "挑个版本嘛"},
        {"游戏用户名", "你叫什么"},
        {"正版", "正版哦"},
        {"离线", "没网也能玩"},
        {"搜索", "给我搜！"},
        {"重置条件", "算了重来"},
        {"名称", "叫它什么"},
        {"版本", "版本君"},
        {"来源", "从哪来"},
        {"类型", "什么货色"},
        {"搜索 Mod", "搜杂鱼 Mod～"},
        {"整合包", "整合包酱"},
        {"数据包", "数据包酱"},
        {"资源包", "资源包酱"},
        {"光影包", "光影包酱"},
        {"自动配置", "让本小姐来配"},
        {"自定义", "我自己来"},
        {"启动选项", "启动那点事"},
        {"内存分配", "内存给多少"},
        {"已使用内存", "已经吃掉"},
        {"游戏分配", "分给游戏"},
        {"窗口大小", "窗口多大"},
        {"进程优先级", "优先级"},
        {"默认版本隔离", "版本各过各的"},
        {"游戏窗口标题", "窗口标题"},
        {"自定义信息", "自定义信息"},
        {"启动器可见性", "要不要藏起来"},
        {"重新扫描", "再看一眼"},
        {"开始检测", "测一测嘛"},
        {"保存", "记住它"},
        {"校验", "验一下"},
        {"清除", "扔掉"},
        {"去申请", "去要一个"},
        {"启用", "打开它"},
        {"测试", "试一下"},
        {"关闭", "关掉"},
        {"确定", "好啦"},
        {"取消", "算了"},
        {"选择图片…", "挑张图～"},
        {"立即应用", "马上换"},
        {"清空背景", "不要背景了"},
        {"打开图库", "看看图库"},
        {"打开作者主页", "看作者去"},
        {"GitHub 主页", "GitHub"},
        {"六边形战力 · Ultra Radar", "六边形战力 · 杂鱼版"},
        {"网络诊断", "网通不通？"},
        {"代理设置（启动器级）", "代理怎么走"},
        {"Ultra 构建信息", "Ultra 档案"},
        {"个性化 · 自定义背景", "换个背景吧"},
        {"总览", "一眼看完"},
        {"加载中", "等本小姐一下"},
        {"正在加载", "正在…别催"},
        {"请稍候", "等一下嘛"},
        {"没有找到可用的游戏版本", "欸～连个版本都没有？真是杂鱼呢♡"},
        {"下载失败", "哈啊？失败了？杂鱼网络♡"},
        {"网络错误", "网都连不上，杂鱼～"}
    }

    ''' <summary>精确词条替换；命中就换成杂鱼版，没命中保持原样。</summary>
    Public Function T(S As String) As String
        If Not Enabled OrElse String.IsNullOrEmpty(S) Then Return S
        Dim V As String = Nothing
        If Dict.TryGetValue(S, V) AndAlso V IsNot Nothing Then Return V
        Dim Trimmed As String = S.Trim
        If Trimmed.Length = 0 OrElse Trimmed.EndsWith("♡") Then Return S
        If Trimmed.Contains("http") OrElse Trimmed.Contains("://") OrElse Trimmed.Contains("/") Then Return S
        If System.Text.RegularExpressions.Regex.IsMatch(Trimmed, "^[\u4e00-\u9fa5]{2,10}$") Then Return S.Replace(Trimmed, Trimmed & "♡")
        If (Trimmed.Contains("错误") OrElse Trimmed.Contains("失败") OrElse Trimmed.Contains("异常")) AndAlso Not Trimmed.StartsWith("欸～") Then Return "欸～" & S
        Return S
    End Function

#End Region

#Region "应用"

    ''' <summary>遍历可视树，把界面上已显示的文本换成杂鱼语。</summary>
    Public Sub Apply(Root As DependencyObject)
        If Root Is Nothing Then Return
        Try
            ApplyOne(Root)
            Dim N As Integer = VisualTreeHelper.GetChildrenCount(Root)
            For i As Integer = 0 To N - 1
                Apply(VisualTreeHelper.GetChild(Root, i))
            Next
        Catch
        End Try
    End Sub

    Private Sub ApplyOne(El As DependencyObject)
        Try
            If TypeOf El Is TextBlock Then
                Dim Tb = DirectCast(El, TextBlock)
                If Not Enabled Then
                    RestoreFor(Tb, Sub(V) Tb.SetCurrentValue(TextBlock.TextProperty, V))
                    Return
                End If
                Dim NewText As String = T(Tb.Text)
                If Not String.Equals(NewText, Tb.Text, StringComparison.Ordinal) Then
                    Remember(Tb, Tb.Text)
                    Tb.SetCurrentValue(TextBlock.TextProperty, NewText)
                End If
            ElseIf TypeOf El Is MyButton Then
                Dim B = DirectCast(El, MyButton)
                If Not Enabled Then
                    RestoreFor(B, Sub(V) B.Text = V)
                    Return
                End If
                Dim NewText As String = T(B.Text)
                If Not String.Equals(NewText, B.Text, StringComparison.Ordinal) Then
                    Remember(B, B.Text)
                    B.Text = NewText
                End If
            ElseIf TypeOf El Is MyRadioButton Then
                Dim R = DirectCast(El, MyRadioButton)
                If Not Enabled Then
                    RestoreFor(R, Sub(V) R.Text = V)
                    Return
                End If
                Dim NewText As String = T(R.Text)
                If Not String.Equals(NewText, R.Text, StringComparison.Ordinal) Then
                    Remember(R, R.Text)
                    R.Text = NewText
                End If
            ElseIf TypeOf El Is MyListItem Then
                Dim L = DirectCast(El, MyListItem)
                If Not Enabled Then
                    RestoreFor(L, Sub(V) L.Title = V)
                    Return
                End If
                Dim NewText As String = T(L.Title)
                If Not String.Equals(NewText, L.Title, StringComparison.Ordinal) Then
                    Remember(L, L.Title)
                    L.Title = NewText
                End If
            End If
        Catch
        End Try
    End Sub

#End Region


    Private Sub Remember(El As DependencyObject, Original As String)
        Try
            Originals.GetValue(El, Function(key) New OriginalText(Original))
        Catch
        End Try
    End Sub

    Private Sub RestoreFor(El As DependencyObject, Setter As Action(Of String))
        Try
            Dim V As OriginalText = Nothing
            If Originals.TryGetValue(El, V) AndAlso V IsNot Nothing Then
                Setter(V.Value)
                Originals.Remove(El)
            End If
        Catch
        End Try
    End Sub
End Module
