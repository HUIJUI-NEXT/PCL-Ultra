Imports System.Windows.Shapes
Imports System.Windows.Documents
Imports System.Windows.Media.Animation

''' <summary>
''' PCL Ultra 专属页面：六边形战力雷达 + 本地环境体检 + CurseForge Key 管理。
''' 所有数值均由本地真实数据计算（版本、模组、整合包、Java、启动就绪度、外观配置），不做假数据填充。
''' 动效统一使用 PCL 原生动画引擎（AniStart）与 WPF 缓动，遵守全局动画开关。
''' </summary>
Public Class PageUltra

    Private ReadOnly Axes As String() = {"启动", "版本", "模组", "整合", "Java", "外观"}
    Private Values As Double() = New Double(5) {}
    Private LastStats As UltraStats

    Private GridBrush As Brush
    Private AccentBrush As Brush
    Private TextBrush As Brush
    Private DimBrush As Brush

    Private HexPoly As Polygon
    Private HexGroup As Canvas
    Private Cx As Double = 200
    Private Cy As Double = 200
    Private R As Double = 134

    Private ReadOnly BarFills As New List(Of Border)
    Private ReadOnly Dots As New List(Of Ellipse)
    Private ReadOnly AxisLabels As New List(Of TextBlock)
    Private ReadOnly StatCells As New List(Of Border)
    Private HaloEl As Ellipse
    Private _Built As Boolean = False
    Private _BuiltMcKey As String = ""

    Private Structure UltraStats
        Public McPath As String
        Public VersionCount As Integer
        Public Launchable As Integer
        Public ModEnabled As Integer
        Public ModTotal As Integer
        Public ModdedInstances As Integer
        Public JavaCount As Integer
        Public ModernJava As Integer
        Public Profiles As Boolean
        Public PclIni As Boolean
    End Structure

#Region "初始化与入口"

    Private Sub PageUltra_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        PanBack.ScrollToHome()
        Refresh()
        UpdateKeyState()
        UpdateProxyState()
        UpdateBackState()
        UpdateLangState()
        UpdateAccountState()
        UpdateDownloadState()
        UpdateThemeState()
        UpdatePerfState()
        AnimateCards()
    End Sub

    Private Sub BtnUltraRefresh_Click(sender As Object, e As RoutedEventArgs) Handles BtnUltraRefresh.Click
        ModUltra.InvalidateCache()
        Refresh()
        Hint("Ultra 面板已重新扫描本地环境", HintType.Green)
    End Sub

    Public Sub Refresh()
        Dim SwAll As Stopwatch = Stopwatch.StartNew()
        Try
            Dim McKey As String = ""
            Try : McKey = McFolderSelected : Catch : End Try
            Dim Sw As Stopwatch = Stopwatch.StartNew()
            LastStats = ModUltra.GetCached(Of UltraStats)(McKey, 10000, AddressOf Collect)
            Sw.Stop()
            Values = Score(LastStats)
            ResolveBrushes()

            ' 缓存命中时复用已构建的视觉树，只重放动效：切页近乎零成本
            Dim NeedRebuild As Boolean = (Not _Built) OrElse (_BuiltMcKey <> McKey) OrElse (Not ModUltra.LastCacheHit)
            If NeedRebuild Then
                DrawEmblem()
                BuildHero()
                BuildStats()
                DrawRadar()
                BuildMetrics(LastStats)
                BuildSummary(LastStats)
                _Built = True
                _BuiltMcKey = McKey
            End If
            AnimateRadar()
            AnimateHero()
            AnimateStats()

            SwAll.Stop()
            Logger.Info($"Ultra 面板就绪：数据 {Sw.ElapsedMilliseconds} ms（{(If(ModUltra.LastCacheHit, "缓存命中", "磁盘扫描"))}），渲染 {SwAll.ElapsedMilliseconds - Sw.ElapsedMilliseconds} ms，重建={NeedRebuild}")
        Catch ex As Exception
            Logger.Error(ex, "刷新 Ultra 面板失败")
        End Try
    End Sub

    Private Sub ResolveBrushes()
        GridBrush = ResBrush("ColorBrush2", Color.FromRgb(120, 126, 138))
        AccentBrush = ResBrush("ColorBrush3", Color.FromRgb(43, 108, 212))
        TextBrush = ResBrush("ColorBrush1", Color.FromRgb(28, 30, 34))
        DimBrush = ResBrush("ColorBrush5", Color.FromRgb(120, 124, 132))
        'Ultra：浅色卡片上使用深色半透明文字，保证对比度
        Try
            Dim Tb0 = TryCast(TextBrush, SolidColorBrush)
            If Tb0 IsNot Nothing Then
                DimBrush = New SolidColorBrush(Color.FromArgb(150, Tb0.Color.R, Tb0.Color.G, Tb0.Color.B))
                GridBrush = New SolidColorBrush(Color.FromArgb(90, Tb0.Color.R, Tb0.Color.G, Tb0.Color.B))
            End If
        Catch
        End Try
    End Sub

#End Region

#Region "数据采集"

    Private Function Collect() As UltraStats
        Dim st As New UltraStats
        Dim mcPath As String = ""
        Try
            mcPath = McFolderSelected
        Catch
        End Try

        st.McPath = If(mcPath, "")
        If st.McPath.Length > 0 AndAlso Not st.McPath.EndsWith("\") Then st.McPath &= "\"

        If st.McPath.Length > 0 AndAlso Directory.Exists(st.McPath) Then
            st.PclIni = File.Exists(st.McPath & "PCL.ini")
            st.Profiles = File.Exists(st.McPath & "launcher_profiles.json")

            Dim verRoot As String = st.McPath & "versions\"
            If Directory.Exists(verRoot) Then
                For Each folder As String In Directory.GetDirectories(verRoot)
                    Dim name As String = IO.Path.GetFileName(folder)
                    If File.Exists(IO.Path.Combine(folder, name & ".json")) Then st.VersionCount += 1
                    If File.Exists(IO.Path.Combine(folder, name & ".jar")) Then st.Launchable += 1

                    Dim modsRoot As String = IO.Path.Combine(folder, "mods")
                    If Directory.Exists(modsRoot) Then
                        Dim enabledJars = Directory.GetFiles(modsRoot, "*.jar")
                        Dim disabledJars = Directory.GetFiles(modsRoot, "*.jar.disabled")
                        st.ModEnabled += enabledJars.Length
                        st.ModTotal += enabledJars.Length + disabledJars.Length
                        If enabledJars.Length + disabledJars.Length > 0 Then st.ModdedInstances += 1
                    End If
                Next
            End If

            Dim globalMods As String = IO.Path.Combine(st.McPath, "mods")
            If Directory.Exists(globalMods) Then
                Dim enabledJars = Directory.GetFiles(globalMods, "*.jar")
                Dim disabledJars = Directory.GetFiles(globalMods, "*.jar.disabled")
                st.ModEnabled += enabledJars.Length
                st.ModTotal += enabledJars.Length + disabledJars.Length
                If enabledJars.Length + disabledJars.Length > 0 Then st.ModdedInstances += 1
            End If
        End If

        Try
            Dim javas = Configs.JavaList.Get()
            st.JavaCount = javas.Count
            For Each j In javas
                Try
                    If j.Version IsNot Nothing AndAlso j.Version.Major >= 17 Then st.ModernJava += 1
                Catch
                End Try
            Next
        Catch
        End Try

        Return st
    End Function

    Private Function Score(st As UltraStats) As Double()
        Dim v As Double() = New Double(5) {}

        Dim launch As Double = 0
        If st.Launchable > 0 Then launch += 0.4
        If st.JavaCount > 0 Then launch += 0.3
        If st.Profiles Then launch += 0.15
        If st.PclIni Then launch += 0.15
        v(0) = Math.Min(1, launch)

        v(1) = Math.Min(1, st.VersionCount / 6.0)
        v(2) = Math.Min(1, st.ModEnabled / 20.0)
        v(3) = Math.Min(1, st.ModdedInstances / 3.0)
        v(4) = Math.Min(1, st.JavaCount * 0.2 + st.ModernJava * 0.4)

        Dim look As Double = 0.4
        If GetBool("UiBackgroundColorful") Then look += 0.3
        If GetInt("UiLauncherTransparent") > 0 Then look += 0.3
        v(5) = Math.Min(1, look)

        Return v
    End Function

    Private Function GetBool(key As String) As Boolean
        Try
            Return Settings.Get(Of Boolean)(key)
        Catch
            Return False
        End Try
    End Function

    Private Function GetInt(key As String) As Integer
        Try
            Return Settings.Get(Of Integer)(key)
        Catch
            Return 0
        End Try
    End Function

#End Region

#Region "Hero 与数据带"

    Private Sub DrawEmblem()
        PanEmblem.Children.Clear()
        Dim W As Double = PanEmblem.Width
        Dim Cx As Double = W / 2
        Dim Cy As Double = PanEmblem.Height / 2
        Dim R As Double = Math.Min(W, PanEmblem.Height) / 2 - 8

        Dim AccentColor As Color = Color.FromRgb(43, 108, 212)
        Dim SB = TryCast(AccentBrush, SolidColorBrush)
        If SB IsNot Nothing Then AccentColor = SB.Color

        PanEmblem.Children.Add(New Polygon With {
            .Points = HexPoints(Cx, Cy, R),
            .Stroke = New SolidColorBrush(Color.FromArgb(42, AccentColor.R, AccentColor.G, AccentColor.B)),
            .StrokeThickness = 10,
            .Fill = Brushes.Transparent
        })

        Dim Grad As New LinearGradientBrush()
        Grad.StartPoint = New Point(0, 0)
        Grad.EndPoint = New Point(1, 1)
        Grad.GradientStops.Add(New GradientStop(AccentColor, 0))
        Grad.GradientStops.Add(New GradientStop(Color.FromArgb(170, AccentColor.R, AccentColor.G, AccentColor.B), 1))

        PanEmblem.Children.Add(New Polygon With {
            .Points = HexPoints(Cx, Cy, R),
            .Stroke = Grad,
            .StrokeThickness = 2.6,
            .Fill = New SolidColorBrush(Color.FromArgb(16, AccentColor.R, AccentColor.G, AccentColor.B))
        })

        PanEmblem.Children.Add(New Polygon With {
            .Points = HexPoints(Cx, Cy, R * 0.62),
            .Stroke = New SolidColorBrush(Color.FromArgb(80, AccentColor.R, AccentColor.G, AccentColor.B)),
            .StrokeThickness = 1.2,
            .Fill = Brushes.Transparent,
            .StrokeDashArray = New DoubleCollection({3, 3})
        })
    End Sub

    Private Sub BuildHero()
        Dim Avg As Double = Values.Average()
        Dim AccentColor As Color = Color.FromRgb(43, 108, 212)
        Dim SB = TryCast(AccentBrush, SolidColorBrush)
        If SB IsNot Nothing Then AccentColor = SB.Color

        LabHeroTitle.SetValue(TextBlock.ForegroundProperty, TextBrush)
        LabHeroSub.SetValue(TextBlock.ForegroundProperty, DimBrush)
        LabHeroHint.SetValue(TextBlock.ForegroundProperty, DimBrush)
        LabHeroHint.Text = $"版本 {LastStats.VersionCount} 个 · 模组 {LastStats.ModTotal} 个 · Java {LastStats.JavaCount} 个 · 可启动 {LastStats.Launchable} 个"

        LabGrade.Text = GradeOf(Avg)
        LabGrade.SetValue(TextBlock.ForegroundProperty, AccentBrush)
        LabGradeSub.Text = "六边形均值 " & CInt(Avg * 100) & "%"
        LabGradeSub.SetValue(TextBlock.ForegroundProperty, DimBrush)

        BadgeGrade.BorderBrush = AccentBrush
        BadgeGrade.Background = New SolidColorBrush(Color.FromArgb(18, AccentColor.R, AccentColor.G, AccentColor.B))
        BadgeGrade.Effect = New System.Windows.Media.Effects.DropShadowEffect With {
            .Color = AccentColor,
            .BlurRadius = 24,
            .ShadowDepth = 0,
            .Opacity = 0.3
        }
    End Sub

    Private Sub BuildStats()
        PanStats.Children.Clear()
        Dim Items As ValueTuple(Of String, String, String)() = {
            ("版本", LastStats.VersionCount.ToString, "已识别版本"),
            ("模组", LastStats.ModTotal.ToString, "启用 " & LastStats.ModEnabled & " 个"),
            ("Java", LastStats.JavaCount.ToString, "17 及以上 " & LastStats.ModernJava & " 个"),
            ("评分", CInt(Values.Average() * 100) & "%", GradeOf(Values.Average()))
        }
        For i As Integer = 0 To Items.Length - 1
            Dim Cell As New Border With {
                .CornerRadius = New CornerRadius(10),
                .BorderThickness = New Thickness(1),
                .BorderBrush = New SolidColorBrush(Color.FromArgb(38, 60, 70, 86)),
                .Background = New SolidColorBrush(Color.FromArgb(228, 255, 255, 255)),
                .Margin = New Thickness(If(i = 0, 0, 5), 0, If(i = Items.Length - 1, 0, 5), 0),
                .Padding = New Thickness(16, 12, 16, 12)
            }
            Dim Stack As New StackPanel()
            Dim T1 As New TextBlock With {.Text = Items(i).Item1, .FontSize = 11.5, .Opacity = 0.72}
            T1.SetValue(TextBlock.ForegroundProperty, DimBrush)
            Dim T2 As New TextBlock With {.Text = Items(i).Item2, .FontSize = 26, .FontWeight = FontWeights.Bold, .Margin = New Thickness(0, 2, 0, 0)}
            T2.SetValue(TextBlock.ForegroundProperty, If(i = 3, AccentBrush, TextBrush))
            Dim T3 As New TextBlock With {.Text = Items(i).Item3, .FontSize = 11, .Opacity = 0.7, .Margin = New Thickness(0, 2, 0, 0)}
            T3.SetValue(TextBlock.ForegroundProperty, DimBrush)
            Stack.Children.Add(T1)
            Stack.Children.Add(T2)
            Stack.Children.Add(T3)
            Cell.Child = Stack
            Grid.SetColumn(Cell, i)
            PanStats.Children.Add(Cell)
            StatCells.Add(Cell)
        Next
    End Sub

#End Region
#Region "绘制：六边形雷达"

    Private Function ResBrush(key As String, fallback As Color) As Brush
        Try
            Dim b = TryCast(Application.Current.TryFindResource(key), Brush)
            If b IsNot Nothing Then Return b
        Catch
        End Try
        Return New SolidColorBrush(fallback)
    End Function

    Private Function HexPoints(cx As Double, cy As Double, r As Double) As PointCollection
        Dim pts As New PointCollection()
        For i As Integer = 0 To 5
            Dim a As Double = -Math.PI / 2 + i * Math.PI / 3
            pts.Add(New Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a)))
        Next
        Return pts
    End Function

    Private Sub DrawRadar()
        PanHex.Children.Clear()
        BarFills.Clear()
        Dots.Clear()
        AxisLabels.Clear()

        Cx = PanHex.Width / 2
        Cy = PanHex.Height / 2
        R = Math.Min(PanHex.Width, PanHex.Height) / 2 - 66

        '柔光底：让雷达中心有「发光」的层次感
        Dim AccentC As Color = Color.FromRgb(43, 108, 212)
        Dim SB0 = TryCast(AccentBrush, SolidColorBrush)
        If SB0 IsNot Nothing Then AccentC = SB0.Color
        Dim Halo As New Ellipse With {
            .Width = R * 1.9, .Height = R * 1.9,
            .Fill = New RadialGradientBrush(Color.FromArgb(46, AccentC.R, AccentC.G, AccentC.B), Color.FromArgb(0, AccentC.R, AccentC.G, AccentC.B)),
            .IsHitTestVisible = False
        }
        Canvas.SetLeft(Halo, Cx - R * 0.95)
        Canvas.SetTop(Halo, Cy - R * 0.95)
        PanHex.Children.Add(Halo)
        HaloEl = Halo

        HexGroup = New Canvas With {.Width = PanHex.Width, .Height = PanHex.Height}
        PanHex.Children.Add(HexGroup)
        Dim labelLayer As New Canvas With {.Width = PanHex.Width, .Height = PanHex.Height}
        PanHex.Children.Add(labelLayer)

        ' 同心六边形网格
        For k As Integer = 1 To 4
            Dim ring As New Polygon With {
                .Points = HexPoints(Cx, Cy, R * k / 4),
                .Stroke = GridBrush,
                .StrokeThickness = If(k = 4, 1.1, 0.8),
                .Opacity = If(k = 4, 0.55, 0.32),
                .Fill = Brushes.Transparent
            }
            If k = 4 Then ring.StrokeDashArray = New DoubleCollection({4, 3})
            HexGroup.Children.Add(ring)
        Next

        ' 轴线
        For i As Integer = 0 To 5
            Dim a As Double = -Math.PI / 2 + i * Math.PI / 3
            HexGroup.Children.Add(New Line With {
                .X1 = Cx, .Y1 = Cy,
                .X2 = Cx + R * Math.Cos(a),
                .Y2 = Cy + R * Math.Sin(a),
                .Stroke = GridBrush,
                .StrokeThickness = 0.8,
                .Opacity = 0.3
            })
        Next

        ' 数值多边形
        Dim valPts As New PointCollection()
        For i As Integer = 0 To 5
            Dim a As Double = -Math.PI / 2 + i * Math.PI / 3
            Dim rr As Double = R * Math.Max(0.04, Values(i))
            valPts.Add(New Point(Cx + rr * Math.Cos(a), Cy + rr * Math.Sin(a)))
        Next

        Dim accentColor As Color = Color.FromRgb(43, 108, 212)
        Dim sb = TryCast(AccentBrush, SolidColorBrush)
        If sb IsNot Nothing Then accentColor = sb.Color

        Dim fill As New LinearGradientBrush()
        fill.StartPoint = New Point(0, 0)
        fill.EndPoint = New Point(0, 1)
        fill.GradientStops.Add(New GradientStop(Color.FromArgb(110, accentColor.R, accentColor.G, accentColor.B), 0))
        fill.GradientStops.Add(New GradientStop(Color.FromArgb(24, accentColor.R, accentColor.G, accentColor.B), 1))

        HexPoly = New Polygon With {
            .Points = valPts,
            .Fill = fill,
            .Stroke = AccentBrush,
            .StrokeThickness = 2.2,
            .StrokeLineJoin = PenLineJoin.Round
        }
        HexGroup.Children.Add(HexPoly)

        For i As Integer = 0 To 5
            Dim dot As New Ellipse With {
                .Width = 8, .Height = 8,
                .Fill = Brushes.White,
                .Stroke = AccentBrush,
                .StrokeThickness = 2.4
            }
            Canvas.SetLeft(dot, valPts(i).X - 4)
            Canvas.SetTop(dot, valPts(i).Y - 4)
            HexGroup.Children.Add(dot)
            Dots.Add(dot)
        Next

        ' 轴标签
        For i As Integer = 0 To 5
            Dim a As Double = -Math.PI / 2 + i * Math.PI / 3
            Dim lx As Double = Cx + (R + 38) * Math.Cos(a)
            Dim ly As Double = Cy + (R + 38) * Math.Sin(a)
            Dim tb As New TextBlock With {
                .FontSize = 12,
                .TextAlignment = TextAlignment.Center,
                .Width = 100
            }
            Dim runName As New Run(Axes(i) & "  ") With {.Foreground = DimBrush}
            Dim runVal As New Run(CInt(Values(i) * 100) & "%") With {.Foreground = AccentBrush, .FontWeight = FontWeights.Bold}
            tb.Inlines.Add(runName)
            tb.Inlines.Add(runVal)
            Canvas.SetLeft(tb, lx - 50)
            Canvas.SetTop(tb, If(i = 0, ly - 24, ly - 10))
            labelLayer.Children.Add(tb)
            AxisLabels.Add(tb)
        Next

        ' 中心评级
        Dim avg As Double = Values.Average()
        Dim grade As New TextBlock With {
            .Text = GradeOf(avg),
            .FontSize = 19,
            .FontWeight = FontWeights.Bold,
            .TextAlignment = TextAlignment.Center,
            .Width = 190
        }
        grade.SetValue(TextBlock.ForegroundProperty, AccentBrush)
        Canvas.SetLeft(grade, Cx - 95)
        Canvas.SetTop(grade, Cy - 34)
        labelLayer.Children.Add(grade)

        Dim subTb As New TextBlock With {
            .Text = "六边形均值 " & CInt(avg * 100) & "%",
            .FontSize = 10.5,
            .TextAlignment = TextAlignment.Center,
            .Width = 190,
            .Opacity = 0.65
        }
        subTb.SetValue(TextBlock.ForegroundProperty, TextBrush)
        Canvas.SetLeft(subTb, Cx - 95)
        Canvas.SetTop(subTb, Cy + 8)
        labelLayer.Children.Add(subTb)
    End Sub

    Private Function GradeOf(avg As Double) As String
        If avg >= 0.9 Then Return "S+ 六边形战士"
        If avg >= 0.75 Then Return "S 全能型"
        If avg >= 0.6 Then Return "A 进阶型"
        If avg >= 0.45 Then Return "B 成长型"
        If avg >= 0.25 Then Return "C 萌新型"
        Return "D 空壳型"
    End Function

#End Region

#Region "绘制：指标列表"

    Private Sub BuildMetrics(st As UltraStats)
        PanMetrics.Children.Clear()

        Dim details As String() = {
            $"可启动实例 {st.Launchable} 个 · Java {st.JavaCount} 个 · 配置{(If(st.PclIni, "就绪", "缺失"))}",
            $"已识别 {st.VersionCount} 个版本文件夹",
            $"启用 {st.ModEnabled} 个 / 共 {st.ModTotal} 个模组",
            $"{st.ModdedInstances} 个实例带模组",
            $"{st.JavaCount} 个运行时，其中 {st.ModernJava} 个为 17+",
            If(GetBool("UiBackgroundColorful"), "彩蛋背景已开启", "默认主题")
        }

        For i As Integer = 0 To 5
            Dim wrap As New Grid With {.Margin = New Thickness(0, 2, 0, 2)}
            Dim hover As New Border With {
                .CornerRadius = New CornerRadius(8),
                .Background = AccentBrush,
                .Opacity = 0
            }
            wrap.Children.Add(hover)

            Dim content As New StackPanel With {.Margin = New Thickness(10, 7, 10, 7)}

            Dim head As New Grid
            head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(1, GridUnitType.Star)})
            head.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(52)})
            Dim nameTb As New TextBlock With {.Text = Axes(i), .FontSize = 12.5, .FontWeight = FontWeights.Bold}
            nameTb.SetValue(TextBlock.ForegroundProperty, TextBrush)
            Dim pctTb As New TextBlock With {
                .Text = CInt(Values(i) * 100) & "%",
                .FontSize = 12.5,
                .TextAlignment = TextAlignment.Right,
                .FontWeight = FontWeights.Bold
            }
            pctTb.SetValue(TextBlock.ForegroundProperty, AccentBrush)
            Grid.SetColumn(pctTb, 1)
            head.Children.Add(nameTb)
            head.Children.Add(pctTb)
            content.Children.Add(head)

            Dim bar As New Grid With {.Height = 6, .Margin = New Thickness(0, 5, 0, 0)}
            Dim v As Double = Math.Max(0.01, Math.Min(1, Values(i)))
            bar.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(v, GridUnitType.Star)})
            bar.ColumnDefinitions.Add(New ColumnDefinition With {.Width = New GridLength(Math.Max(0.01, 1 - v), GridUnitType.Star)})
            Dim barBg As New Border With {
                .CornerRadius = New CornerRadius(3),
                .Background = New SolidColorBrush(Color.FromArgb(34, 128, 132, 140))
            }
            Grid.SetColumnSpan(barBg, 2)
            Dim barFill As New Border With {
                .CornerRadius = New CornerRadius(3),
                .Background = AccentBrush,
                .RenderTransformOrigin = New Point(0, 0.5),
                .RenderTransform = New ScaleTransform(0, 1)
            }
            bar.Children.Add(barBg)
            bar.Children.Add(barFill)
            content.Children.Add(bar)
            BarFills.Add(barFill)

            Dim detailTb As New TextBlock With {
                .Text = details(i),
                .FontSize = 11,
                .Margin = New Thickness(0, 4, 0, 0),
                .TextWrapping = TextWrapping.Wrap
            }
            detailTb.SetValue(TextBlock.ForegroundProperty, DimBrush)
            content.Children.Add(detailTb)

            wrap.Children.Add(content)
            AttachHover(wrap, hover)
            PanMetrics.Children.Add(wrap)
        Next
    End Sub

    Private Sub AttachHover(wrap As Grid, overlay As Border)
        AddHandler wrap.MouseEnter, Sub(s, e) AnimateOpacity(overlay, 0.12, 150)
        AddHandler wrap.MouseLeave, Sub(s, e) AnimateOpacity(overlay, 0, 220)
    End Sub

    Private Sub BuildSummary(st As UltraStats)
        PanSummary.Children.Clear()

        Dim keyState As String
        Try
            keyState = If(String.IsNullOrWhiteSpace(CurseForgeAPIKey), "未配置", "已配置")
        Catch
            keyState = "未知"
        End Try

        Dim lines As String() = {
            "版本标识：" & VersionDisplay & "（构建 " & VersionCode & "）",
            "Minecraft 文件夹：" & If(st.McPath = "", "未设置", st.McPath),
            "本地环境：版本 " & st.VersionCount & " 个 · 模组 " & st.ModTotal & " 个 · Java " & st.JavaCount & " 个",
            "CurseForge Key：" & keyState,
            "Ultra 特性：六边形战力雷达 · 环境体检 · 自带 Key 管理 · 零数据上传"
        }

        Dim AuthorLine As New TextBlock With {.Text = "作者：Huijui123 · github.com/Huijui12325", .FontSize = 12, .Margin = New Thickness(0, 3, 0, 3)}
        AuthorLine.SetValue(TextBlock.ForegroundProperty, TextBrush)
        PanSummary.Children.Add(AuthorLine)
        Dim BtnAuthor As New MyButton With {.Text = "打开作者主页", .MinWidth = 130, .HorizontalAlignment = HorizontalAlignment.Left, .Margin = New Thickness(0, 10, 0, 0)}
        AddHandler BtnAuthor.Click, Sub(s, ev) OpenWebsite("https://github.com/Huijui12325")
        PanSummary.Children.Add(BtnAuthor)
        For Each line As String In lines
            Dim tb As New TextBlock With {
                .Text = line,
                .FontSize = 12,
                .Margin = New Thickness(0, 3, 0, 3),
                .TextWrapping = TextWrapping.Wrap
            }
            tb.SetValue(TextBlock.ForegroundProperty, TextBrush)
            PanSummary.Children.Add(tb)
        Next
    End Sub

#End Region

#Region "动效"

    Private Sub AnimateOpacity(el As UIElement, target As Double, ms As Integer, Optional delayMs As Integer = 0)
        Dim anim As New DoubleAnimation(target, TimeSpan.FromMilliseconds(ms)) With {
            .EasingFunction = New CubicEase With {.EasingMode = EasingMode.EaseOut},
            .BeginTime = TimeSpan.FromMilliseconds(delayMs)
        }
        el.BeginAnimation(UIElement.OpacityProperty, anim)
    End Sub

    Private Sub AnimateCards()
        Dim cards As FrameworkElement() = {CardHero, PanStats, CardRadar, CardNet, CardProxy, CardPersonal, CardKey, CardInfo}
        Dim anis As New List(Of AniData)
        For i As Integer = 0 To cards.Length - 1
            Dim c = cards(i)
            c.Opacity = 0
            c.RenderTransform = New TranslateTransform(0, 18)
            anis.Add(AaOpacity(c, 1, 240, i * 70, New AniEaseOutFluent(AniEasePower.Weak)))
            anis.Add(AaTranslateY(c, 0, 340, i * 70, New AniEaseOutBack(AniEasePower.Weak)))
        Next
        AniStart(anis, "PageUltra Cards")
    End Sub

    Private Sub AnimateRadar()
        Try
            If HexPoly IsNot Nothing Then
                Dim st As New ScaleTransform(0.18, 0.18) With {.CenterX = Cx, .CenterY = Cy}
                HexPoly.RenderTransform = st
                HexPoly.Opacity = 0
                Dim ease As New CubicEase With {.EasingMode = EasingMode.EaseOut}
                st.BeginAnimation(ScaleTransform.ScaleXProperty, New DoubleAnimation(0.18, 1, TimeSpan.FromMilliseconds(520)) With {.EasingFunction = ease})
                st.BeginAnimation(ScaleTransform.ScaleYProperty, New DoubleAnimation(0.18, 1, TimeSpan.FromMilliseconds(520)) With {.EasingFunction = ease})
                AnimateOpacity(HexPoly, 1, 300, 60)
            End If

            For i As Integer = 0 To Dots.Count - 1
                AnimateOpacity(Dots(i), 1, 220, 260 + i * 35)
                Dots(i).Opacity = 0
            Next

            For i As Integer = 0 To AxisLabels.Count - 1
                AxisLabels(i).Opacity = 0
                AnimateOpacity(AxisLabels(i), 1, 240, 180 + i * 40)
            Next

            For i As Integer = 0 To BarFills.Count - 1
                Dim tf = TryCast(BarFills(i).RenderTransform, ScaleTransform)
                If tf Is Nothing Then Continue For
                Dim ease As New CubicEase With {.EasingMode = EasingMode.EaseOut}
                tf.BeginAnimation(ScaleTransform.ScaleXProperty,
                    New DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(460)) With {
                        .EasingFunction = ease,
                        .BeginTime = TimeSpan.FromMilliseconds(200 + i * 55)
                    })
            Next
            AnimateHalo()
        Catch ex As Exception
            Logger.Warn(ex, "Ultra 面板动效播放失败")
        End Try
    End Sub

#End Region

#Region "代理设置"

    Private Sub BtnProxySave_Click(sender As Object, e As RoutedEventArgs) Handles BtnProxySave.Click
        Dim Host As String = If(TextProxyHost.Text, "").Trim
        Dim Port As Integer
        If Not Integer.TryParse(If(TextProxyPort.Text, "").Trim, Port) OrElse Port <= 0 OrElse Port > 65535 Then
            Hint("端口要填 1-65535 之间的数字，例如 7890", HintType.Red)
            Return
        End If
        If Host.Length = 0 Then
            Hint("先填代理地址，例如 127.0.0.1", HintType.Red)
            Return
        End If
        ModUltra.SaveProxyConfig(True, Host, Port)
        UpdateProxyState()
        Hint($"已启用代理 {Host}:{Port}，之后的网络请求都会走它", HintType.Green)
    End Sub

    Private Sub BtnProxyOff_Click(sender As Object, e As RoutedEventArgs) Handles BtnProxyOff.Click
        ModUltra.SaveProxyConfig(False, "", 0)
        UpdateProxyState()
        Hint("已关闭代理，恢复直连")
    End Sub

    Private Sub BtnProxyTest_Click(sender As Object, e As RoutedEventArgs) Handles BtnProxyTest.Click
        Dim Host As String = If(TextProxyHost.Text, "").Trim
        Dim Port As Integer
        If Not Integer.TryParse(If(TextProxyPort.Text, "").Trim, Port) OrElse Port <= 0 Then
            Hint("先填好地址和端口再测试", HintType.Red)
            Return
        End If
        LabProxyTip.Text = "正在通过代理测试……"
        RunInNewThread(Sub()
                           Dim R1 As String = ModUltra.TestProxy(Host, Port, "https://www.google.com/generate_204", 10000)
                           Dim R2 As String = ModUltra.TestProxy(Host, Port, "https://console.curseforge.com/", 10000)
                           RunInUi(Sub()
                                       LabProxyTip.Text = $"Google：{R1}　|　CurseForge 控制台：{R2}"
                                       If R1.StartsWithF("HTTP") Then
                                           Hint("代理可用，Google 能通！现在可以去申请 Key 了", HintType.Green)
                                       Else
                                           Hint("代理没通，检查地址端口或代理软件是否在运行", HintType.Red)
                                       End If
                                   End Sub)
                       End Sub, "Ultra Proxy Test")
    End Sub

    Private Sub UpdateProxyState()
        Try
            If ModUltra.UltraProxyEnabled AndAlso ModUltra.UltraProxyHost.Length > 0 Then
                LabProxyState.Text = $"当前状态：已启用 → {ModUltra.UltraProxyHost}:{ModUltra.UltraProxyPort}"
                LabProxyState.SetValue(TextBlock.ForegroundProperty, New SolidColorBrush(Color.FromRgb(46, 160, 96)))
            Else
                LabProxyState.Text = "当前状态：未启用（直连）"
                LabProxyState.SetValue(TextBlock.ForegroundProperty, TextBrush)
            End If
            TextProxyHost.Text = ModUltra.UltraProxyHost
            TextProxyPort.Text = If(ModUltra.UltraProxyPort > 0, ModUltra.UltraProxyPort.ToString, "")
            LabProxyTip.Text = "支持本机代理（如 127.0.0.1:7890）或局域网代理（192.168.x.x:7890）。配置保存在 PCL\UltraProxy.json，" &
                               "只影响启动器自身的网络请求，不改系统代理。"
        Catch ex As Exception
            Logger.Warn(ex, "刷新代理状态失败")
        End Try
    End Sub

#End Region
#Region "网络诊断"

    Private Sub BtnNetCheck_Click(sender As Object, e As RoutedEventArgs) Handles BtnNetCheck.Click
        LabCfState.Text = "CurseForge API：检测中……"
        LabMdState.Text = "Modrinth API：检测中……"
        LabLauncherState.Text = "启动器源（Mojang）：检测中……"
        LabMirrorState.Text = "镜像源（BMCLAPI）：检测中……"
        RunInNewThread(Sub()
                           Dim cf As String = ProbeEndpoint("https://api.curseforge.com/v1/games?pageSize=1")
                           Dim md As String = ProbeEndpoint("https://api.modrinth.com/v2/search?limit=1")
                           Dim lm As String = ProbeEndpoint("https://launchermeta.mojang.com/mc/game/version_manifest.json")
                           Dim mm As String = ProbeEndpoint("https://bmclapi2.bangbang93.com/mc/game/version_manifest.json")
                           RunInUi(Sub()
                                       LabCfState.Text = "CurseForge API：" & cf
                                       LabMdState.Text = "Modrinth API：" & md
                                       LabLauncherState.Text = "启动器源（Mojang）：" & lm
                                       LabMirrorState.Text = "镜像源（BMCLAPI）：" & mm
                                       If cf.StartsWithF("不可达") AndAlso Not String.IsNullOrWhiteSpace(CurseForgeAPIKey) Then
                                           Hint("CurseForge 网络不通，Key 再对也用不了；建议先修网络或改用 Modrinth 源", HintType.Red)
                                       End If
                                   End Sub)
                       End Sub, "Ultra Net Check")
    End Sub

    Private Function ProbeEndpoint(url As String) As String
        Try
            NetRequestByLoader(url, 12000, True)
            Return "可达（已授权）"
        Catch ex As Exception
            Dim msg As String = If(ex.Message, "")
            Dim inner As Exception = ex.InnerException
            Dim we = TryCast(ex, System.Net.WebException)
            If we Is Nothing AndAlso inner IsNot Nothing Then we = TryCast(inner, System.Net.WebException)
            Dim hr = If(we IsNot Nothing, TryCast(we.Response, System.Net.HttpWebResponse), Nothing)
            If hr IsNot Nothing Then
                Dim code As Integer = CInt(hr.StatusCode)
                If code = 401 OrElse code = 403 Then Return "可达（未授权，需要 Key）"
                Return "可达（HTTP " & code & "）"
            End If
            If msg.Contains("403") OrElse msg.Contains("Forbidden") Then Return "可达（未授权，需要 Key）"
            Return "不可达：" & msg
        End Try
    End Function

#End Region
#Region "动效：Hero / 数据带 / 呼吸光"

    Private Sub AnimateTranslateY(El As FrameworkElement, Target As Double, Ms As Integer, Optional DelayMs As Integer = 0)
        Dim Tf = TryCast(El.RenderTransform, TranslateTransform)
        If Tf Is Nothing Then
            Tf = New TranslateTransform(0, 12)
            El.RenderTransform = Tf
        End If
        Tf.BeginAnimation(TranslateTransform.YProperty, New DoubleAnimation(Target, TimeSpan.FromMilliseconds(Ms)) With {
            .EasingFunction = New CubicEase With {.EasingMode = EasingMode.EaseOut},
            .BeginTime = TimeSpan.FromMilliseconds(DelayMs)
        })
    End Sub

    Private Sub AnimateHero()
        Try
            ' 徽章：缩放 + 微旋转 + 淡入
            Dim St As New ScaleTransform(0.72, 0.72) With {.CenterX = 80, .CenterY = 80}
            Dim Rt As New RotateTransform(-14, 80, 80)
            Dim Tg As New TransformGroup()
            Tg.Children.Add(St)
            Tg.Children.Add(Rt)
            PanEmblem.RenderTransform = Tg
            PanEmblem.Opacity = 0
            Dim Ease As New CubicEase With {.EasingMode = EasingMode.EaseOut}
            St.BeginAnimation(ScaleTransform.ScaleXProperty, New DoubleAnimation(0.72, 1, TimeSpan.FromMilliseconds(560)) With {.EasingFunction = Ease})
            St.BeginAnimation(ScaleTransform.ScaleYProperty, New DoubleAnimation(0.72, 1, TimeSpan.FromMilliseconds(560)) With {.EasingFunction = Ease})
            Rt.BeginAnimation(RotateTransform.AngleProperty, New DoubleAnimation(-14, 0, TimeSpan.FromMilliseconds(640)) With {.EasingFunction = Ease})
            AnimateOpacity(PanEmblem, 1, 420)

            ' 标题错峰
            LabHeroTitle.Opacity = 0
            LabHeroTitle.RenderTransform = New TranslateTransform(0, 10)
            AnimateOpacity(LabHeroTitle, 1, 320, 110)
            AnimateTranslateY(LabHeroTitle, 0, 420, 110)
            LabHeroSub.Opacity = 0
            AnimateOpacity(LabHeroSub, 1, 320, 210)
            LabHeroHint.Opacity = 0
            AnimateOpacity(LabHeroHint, 1, 320, 300)

            ' 评级徽章：回弹弹出
            BadgeGrade.Opacity = 0
            Dim Bs As New ScaleTransform(0.86, 0.86) With {.CenterX = 100, .CenterY = 45}
            BadgeGrade.RenderTransform = Bs
            Dim Pop As New BackEase With {.Amplitude = 0.4, .EasingMode = EasingMode.EaseOut}
            Bs.BeginAnimation(ScaleTransform.ScaleXProperty, New DoubleAnimation(0.86, 1, TimeSpan.FromMilliseconds(480)) With {.BeginTime = TimeSpan.FromMilliseconds(240), .EasingFunction = Pop})
            Bs.BeginAnimation(ScaleTransform.ScaleYProperty, New DoubleAnimation(0.86, 1, TimeSpan.FromMilliseconds(480)) With {.BeginTime = TimeSpan.FromMilliseconds(240), .EasingFunction = Pop})
            AnimateOpacity(BadgeGrade, 1, 300, 240)
        Catch ex As Exception
            Logger.Warn(ex, "Hero 动效失败")
        End Try
    End Sub

    Private Sub AnimateStats()
        Try
            For i As Integer = 0 To StatCells.Count - 1
                Dim Cell = StatCells(i)
                Cell.Opacity = 0
                Cell.RenderTransform = New TranslateTransform(0, 14)
                AnimateOpacity(Cell, 1, 300, 120 + i * 70)
                AnimateTranslateY(Cell, 0, 420, 120 + i * 70)
            Next
        Catch ex As Exception
            Logger.Warn(ex, "数据带动效失败")
        End Try
    End Sub

    Private Sub AnimateHalo()
        Try
            If HaloEl Is Nothing Then Return
            Dim St As New ScaleTransform(1, 1) With {.CenterX = R * 0.95, .CenterY = R * 0.95}
            HaloEl.RenderTransform = St
            Dim Pulse As New DoubleAnimation(1, 1.06, TimeSpan.FromMilliseconds(2400)) With {
                .AutoReverse = True,
                .RepeatBehavior = RepeatBehavior.Forever,
                .EasingFunction = New SineEase With {.EasingMode = EasingMode.EaseInOut}
            }
            St.BeginAnimation(ScaleTransform.ScaleXProperty, Pulse)
            St.BeginAnimation(ScaleTransform.ScaleYProperty, Pulse.Clone())
        Catch ex As Exception
            Logger.Warn(ex, "光晕动效失败")
        End Try
    End Sub

#End Region





#Region "性能"

    Private Sub UpdatePerfState()
        Try
            Dim P = Process.GetCurrentProcess()
            P.Refresh()
            Dim Ws As Double = P.WorkingSet64 / 1024 / 1024
            Dim Managed As Double = GC.GetTotalMemory(False) / 1024 / 1024
            LabPerfState.Text = $"内存：工作集 {Ws:F0} MB · 托管 {Managed:F0} MB · 线程 {P.Threads.Count} 个"
            Dim CacheDir As String = PathTemp & "Cache"
            Dim CacheSize As Double = 0
            If Directory.Exists(CacheDir) Then
                For Each Ff In Directory.GetFiles(CacheDir, "*", SearchOption.AllDirectories)
                    Try : CacheSize += New FileInfo(Ff).Length : Catch : End Try
                Next
            End If
            LabPerfCache.Text = $"缓存目录：{CacheDir}（{CacheSize / 1024 / 1024:F1} MB）"
        Catch ex As Exception
            LabPerfState.Text = "读取失败：" & ex.Message
        End Try
    End Sub

    Private Sub BtnPerfRefresh_Click(sender As Object, e As RoutedEventArgs) Handles BtnPerfRefresh.Click
        UpdatePerfState()
    End Sub

    Private Sub BtnPerfClearCache_Click(sender As Object, e As RoutedEventArgs) Handles BtnPerfClearCache.Click
        Try
            Dim CacheDir As String = PathTemp & "Cache"
            If Directory.Exists(CacheDir) Then Directory.Delete(CacheDir, True)
            UpdatePerfState()
            Hint("缓存已清理", HintType.Green)
        Catch ex As Exception
            Logger.Warn(ex, "清理缓存失败")
            Hint("清理失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnPerfGc_Click(sender As Object, e As RoutedEventArgs) Handles BtnPerfGc.Click
        GC.Collect()
        GC.WaitForPendingFinalizers()
        GC.Collect()
        UpdatePerfState()
        Hint("已执行内存回收")
    End Sub

#End Region
#Region "主题"

    Private Sub UpdateThemeState()
        Try
            LabThemeState.Text = "当前主题：" & ModUltraTheme.ThemeName(ModUltraTheme.CurrentTheme)
        Catch ex As Exception
            Logger.Warn(ex, "读取主题状态失败")
        End Try
    End Sub

    Private Sub SetTheme(Key As String)
        ModUltraTheme.ApplyTheme(Key)
        ModUltraTheme.Save()
        UpdateThemeState()
        UpdatePerfState()
        Hint("主题已切换：" & ModUltraTheme.ThemeName(Key), HintType.Green)
    End Sub

    Private Sub BtnThemeDefault_Click(sender As Object, e As RoutedEventArgs) Handles BtnThemeDefault.Click
        SetTheme("default")
    End Sub

    Private Sub BtnThemeCool_Click(sender As Object, e As RoutedEventArgs) Handles BtnThemeCool.Click
        SetTheme("cool")
    End Sub

    Private Sub BtnThemeWarm_Click(sender As Object, e As RoutedEventArgs) Handles BtnThemeWarm.Click
        SetTheme("warm")
    End Sub

    Private Sub BtnThemeMono_Click(sender As Object, e As RoutedEventArgs) Handles BtnThemeMono.Click
        SetTheme("mono")
    End Sub

#End Region
#Region "下载加速"

    Private Sub UpdateDownloadState()
        Try
            TxtDlThreads.Text = Settings.Get(Of Integer)("ToolDownloadThread").ToString
            TxtDlSpeed.Text = Settings.Get(Of Integer)("ToolDownloadSpeed").ToString
            Dim Src As Integer = Settings.Get(Of Integer)("ToolDownloadSource")
            ComboDlSource.SelectedIndex = If(Src = 2, 2, If(Src = 0, 1, 0))
            LabDlTip.Text = "默认 63 线程已经很高；NeoForge 卡住时优先切「镜像」源，并把速度上限设为 0。"
        Catch ex As Exception
            Logger.Warn(ex, "读取下载设置失败")
        End Try
    End Sub

    Private Function ApplyDownload(Threads As Integer, Speed As Integer, Source As Integer) As Boolean
        If Threads < 1 OrElse Threads > 256 Then
            Hint("线程数请填 1-256", HintType.Red)
            Return False
        End If
        If Speed < 0 OrElse Speed > 100 Then
            Hint("速度上限请填 0-100（0 为不限速）", HintType.Red)
            Return False
        End If
        Settings.Set("ToolDownloadThread", Threads)
        Settings.Set("ToolDownloadSpeed", Speed)
        Settings.Set("ToolDownloadSource", Source)
        UpdateDownloadState()
        UpdateThemeState()
        UpdatePerfState()
        Return True
    End Function

    Private Sub BtnDlApply_Click(sender As Object, e As RoutedEventArgs) Handles BtnDlApply.Click
        Dim Threads, Speed As Integer
        If Not Integer.TryParse(If(TxtDlThreads.Text, "").Trim, Threads) Then Threads = 63
        If Not Integer.TryParse(If(TxtDlSpeed.Text, "").Trim, Speed) Then Speed = 42
        Dim Src As Integer = If(ComboDlSource.SelectedIndex = 2, 2, If(ComboDlSource.SelectedIndex = 1, 0, 1))
        If ApplyDownload(Threads, Speed, Src) Then Hint("下载参数已应用", HintType.Green)
    End Sub

    Private Sub BtnDlFast_Click(sender As Object, e As RoutedEventArgs) Handles BtnDlFast.Click
        If ApplyDownload(128, 0, 2) Then Hint("已切换到「一键加速」：128 线程 / 镜像源 / 不限速", HintType.Green)
    End Sub

    Private Sub BtnDlDefault_Click(sender As Object, e As RoutedEventArgs) Handles BtnDlDefault.Click
        If ApplyDownload(63, 42, 1) Then Hint("已恢复默认下载参数")
    End Sub

#End Region
#Region "账号"

    Private Sub UpdateAccountState()
        Try
            Dim TypeName As String = "未知"
            Dim Name As String = ""
            Dim Extra As String = ""
            Select Case Settings.Get(Of McLoginType)("LoginType")
                Case McLoginType.Legacy
                    TypeName = "离线"
                    Name = Settings.Get(Of String)("LoginLegacyName").Split("¨")(0).Trim
                Case McLoginType.Auth
                    TypeName = "第三方"
                    Name = Settings.Get(Of String)("LoginAuthEmail").Split("¨")(0).Trim
                    Extra = Settings.Get(Of String)("CacheAuthServerServer")
                Case McLoginType.Ms
                    TypeName = "微软正版"
                    Name = Settings.Get(Of String)("LoginMsEmail").Split("¨")(0).Trim
                Case McLoginType.Nide
                    TypeName = "网易"
            End Select
            If String.IsNullOrWhiteSpace(Name) Then Name = "（未填写）"
            LabAccountState.Text = $"当前账号：{TypeName} · {Name}"
            If Extra <> "" Then LabAccountState.Text &= $"（服务器 {Extra}）"
            LabAccountTip.Text = "切换账号请到「启动」页的登录区；离线账号可随意取名，第三方需填 authlib 兼容服务器地址。"
        Catch ex As Exception
            LabAccountState.Text = "当前账号：读取失败"
            Logger.Warn(ex, "读取账号状态失败")
        End Try
    End Sub

    Private Sub BtnAccountOffline_Click(sender As Object, e As RoutedEventArgs) Handles BtnAccountOffline.Click
        FrmMain.PageChange(FormMain.PageType.Launch)
        Hint("已跳到登录区：选「离线」后填用户名即可")
    End Sub

    Private Sub BtnAccountAuth_Click(sender As Object, e As RoutedEventArgs) Handles BtnAccountAuth.Click
        FrmMain.PageChange(FormMain.PageType.Launch)
        Hint("已跳到登录区：第三方登录需要填 authlib 服务器地址")
    End Sub

    Private Sub BtnAccountMs_Click(sender As Object, e As RoutedEventArgs) Handles BtnAccountMs.Click
        FrmMain.PageChange(FormMain.PageType.Launch)
        Hint("已跳到登录区：微软登录需自备 Client ID")
    End Sub

#End Region
#Region "语言：杂鱼语"

    Private Sub BtnLangToggle_Click(sender As Object, e As RoutedEventArgs) Handles BtnLangToggle.Click
        ModUltraLang.Enabled = Not ModUltraLang.Enabled
        ModUltraLang.Save()
        ModUltraLang.Apply(FrmMain)
        UpdateLangState()
        UpdateAccountState()
        UpdateDownloadState()
        UpdateThemeState()
        UpdatePerfState()
        If ModUltraLang.Enabled Then
            Hint("杂鱼语已开启～杂鱼♡")
        Else
            Hint("已恢复标准中文")
        End If
    End Sub

    Private Sub BtnLangOff_Click(sender As Object, e As RoutedEventArgs) Handles BtnLangOff.Click
        ModUltraLang.Enabled = False
        ModUltraLang.Save()
        ModUltraLang.Apply(FrmMain)
        UpdateLangState()
        UpdateAccountState()
        UpdateDownloadState()
        UpdateThemeState()
        UpdatePerfState()
        Hint("已恢复标准中文")
    End Sub

    Private Sub UpdateLangState()
        Try
            LabLangState.Text = If(ModUltraLang.Enabled, "当前：杂鱼语♡（可随时切回）", "当前：标准中文")
        Catch ex As Exception
            Logger.Warn(ex, "刷新语言状态失败")
        End Try
    End Sub

#End Region
#Region "个性化：自定义背景"

    Private ReadOnly Property PicturesDir As String
        Get
            Return Paths.Base & "PCL\Pictures\"
        End Get
    End Property

    Private Function PictureFiles() As List(Of String)
        Dim Files As New List(Of String)
        Try
            If DirectoryUtils.Exists(PicturesDir) Then
                For Each F In DirectoryUtils.EnumerateFiles(PicturesDir, True)
                    Dim Ext As String = PathUtils.GetExtension(F)
                    If Ext <> "ini" AndAlso Ext <> "db" Then Files.Add(F)
                Next
            End If
        Catch
        End Try
        Return Files
    End Function

    Private Sub UpdateBackState()
        Try
            Dim N As Integer = PictureFiles().Count
            If N > 0 Then
                LabBackState.Text = $"当前背景：已放置 {N} 张（应用时随机选一张）"
                LabBackState.SetValue(TextBlock.ForegroundProperty, New SolidColorBrush(Color.FromRgb(46, 160, 96)))
            Else
                LabBackState.Text = "当前背景：未设置"
                LabBackState.SetValue(TextBlock.ForegroundProperty, TextBrush)
            End If
            LabBackTip.Text = "背景图存放在 PCL\Pictures\，支持 png / jpg / webp / gif；透明度与模糊在「设置 → 界面」里调。"
        Catch ex As Exception
            Logger.Warn(ex, "刷新背景状态失败")
        End Try
    End Sub

    Private Sub BtnPickBack_Click(sender As Object, e As RoutedEventArgs) Handles BtnPickBack.Click
        Try
            Dim Files = Dialogs.SelectFile("选择背景图片", False, filter:={({"png", "jpg", "jpeg", "gif", "webp"}, "常用图片文件")})
            If Files Is Nothing OrElse Not Files.Any() Then Return
            DirectoryUtils.Create(PicturesDir)
            Dim Added As Integer = 0
            For Each F In Files
                FileUtils.Copy(F, PicturesDir & IO.Path.GetFileName(F))
                Added += 1
            Next
            PageSetupUI.BackgroundRefresh(True, True)
            UpdateBackState()
            Hint($"已添加 {Added} 张背景图并应用", HintType.Green)
        Catch ex As Exception
            Logger.Error(ex, "添加背景图片失败")
            Hint("添加背景失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnApplyBack_Click(sender As Object, e As RoutedEventArgs) Handles BtnApplyBack.Click
        PageSetupUI.BackgroundRefresh(True, True)
        UpdateBackState()
    End Sub

    Private Sub BtnClearBack_Click(sender As Object, e As RoutedEventArgs) Handles BtnClearBack.Click
        If MyMsgBox("确定要清空所有自定义背景图吗？此操作不可撤销。", "清空背景",, "取消", IsWarn:=True) <> 1 Then Return
        Try
            DirectoryUtils.Delete(PicturesDir)
            PageSetupUI.BackgroundRefresh(True, True)
            UpdateBackState()
            Hint("背景图已清空", HintType.Green)
        Catch ex As Exception
            Logger.Error(ex, "清空背景图失败")
        End Try
    End Sub

    Private Sub BtnOpenBack_Click(sender As Object, e As RoutedEventArgs) Handles BtnOpenBack.Click
        DirectoryUtils.Create(PicturesDir)
        OpenExplorer(PicturesDir)
    End Sub

#End Region
#Region "CurseForge API Key"

    Private Sub BtnKeyGet_Click(sender As Object, e As RoutedEventArgs) Handles BtnKeyGet.Click
        OpenWebsite("https://console.curseforge.com/")
        Hint("已打开 CurseForge for Studios 控制台：登录 → API Keys → Create API Key，复制生成的 Key 粘贴回来")
    End Sub
    Private Sub BtnKeySave_Click(sender As Object, e As RoutedEventArgs) Handles BtnKeySave.Click
        Dim k As String = If(TextKey.Text, "").Trim
        If k.Length = 0 Then
            Hint("请先粘贴一个 CurseForge API Key 再保存", HintType.Red)
            Return
        End If
        If k.Length < 20 Then
            Hint("这个 Key 看起来不完整，请确认整串都复制进来了", HintType.Red)
            Return
        End If
        CurseForgeAPIKey = k
        If Not k.StartsWith("$2a$10$") Then
            Hint("已保存，但注意：官方 Key 通常以 $2a$10$ 开头，你这段格式可能不对，请用「校验」确认", HintType.Red)
        End If
        UpdateKeyState()
        BuildSummary(LastStats)
        Hint("CurseForge Key 已保存到 PCL\UltraSecret.json", HintType.Green)
    End Sub

    Private Sub BtnKeyClear_Click(sender As Object, e As RoutedEventArgs) Handles BtnKeyClear.Click
        CurseForgeAPIKey = ""
        UpdateKeyState()
        BuildSummary(LastStats)
        Hint("已清除 CurseForge Key")
    End Sub

    Private Sub BtnKeyCheck_Click(sender As Object, e As RoutedEventArgs) Handles BtnKeyCheck.Click
        Dim k As String = ""
        Try
            k = CurseForgeAPIKey
        Catch
        End Try
        If String.IsNullOrWhiteSpace(k) Then
            Hint("还没有保存 Key，无法校验", HintType.Red)
            Return
        End If

        Hint("正在向 CurseForge 校验 Key……")
        RunInNewThread(Sub()
                           Dim ok As Boolean = False
                           Dim msg As String = ""
                           Try
                               ' 请求会自动附带 x-api-key 请求头；403 则说明 Key 无效
                               NetRequestByLoader("https://api.curseforge.com/v1/games?pageSize=1", 15000, True)
                               ok = True
                           Catch ex As Exception
                               msg = ex.Message
                           End Try
                           RunInUi(Sub()
                                       If ok Then
                                           Hint("Key 校验通过，CurseForge 资源搜索已可用！", HintType.Green)
                                       Else
                                           Hint("Key 校验失败：" & msg, HintType.Red)
                                       End If
                                   End Sub)
                       End Sub, "Ultra Key Check")
    End Sub

    Private Sub UpdateKeyState()
        Try
            Dim k As String = CurseForgeAPIKey
            If String.IsNullOrWhiteSpace(k) Then
                LabKeyState.Text = "当前状态：未配置"
                LabKeyState.SetValue(TextBlock.ForegroundProperty, New SolidColorBrush(Color.FromRgb(200, 70, 70)))
                LabKeyTip.Text = "未配置时可以正常使用 Modrinth / 官方源下载；只有 CurseForge 的搜索与下载会被拒绝。" &
                                 "Key 在 console.curseforge.com 免费申请（API Keys → Create Key，填任意项目名即可）。"
            Else
                Dim prefix As String = k.Substring(0, Math.Min(6, k.Length))
                LabKeyState.Text = $"当前状态：已配置（长度 {k.Length}，前缀 {prefix}…）"
                LabKeyState.SetValue(TextBlock.ForegroundProperty, New SolidColorBrush(Color.FromRgb(46, 160, 96)))
                LabKeyTip.Text = "Key 以明文保存在 " & Paths.BaseThenName & "UltraSecret.json，仅存于本机，不会上传。" &
                                 " 点击「校验」会向 CurseForge 发一次只读请求来验证有效性。"
            End If
            TextKey.Text = k
        Catch ex As Exception
            Logger.Warn(ex, "刷新 Key 状态失败")
        End Try
    End Sub

#End Region

End Class
