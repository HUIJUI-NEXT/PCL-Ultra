Imports System.Windows.Shapes
Imports System.Windows.Documents
Imports System.Windows.Media.Animation

''' <summary>
''' PCL Ultra Pro 工具页：本地环境体检、性能设置、网络诊断与下载兼容选项。
''' 所有数值均由本地真实数据计算（版本、模组、整合包、Java、启动就绪度、外观配置），不做假数据填充。
''' 动效统一使用 PCL 原生动画引擎（AniStart）与 WPF 缓动，遵守全局动画开关。
''' </summary>
Public Class PageUltra

    Private ReadOnly Axes As String() = {"启动", "版本", "模组", "整合", "Java", "外观"}
    Private Values As Double() = New Double(5) {}
    Private LastStats As UltraEnvironmentSnapshot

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

    Private RefreshGeneration As Integer
    Private BuiltTheme As String = ""
    Private WorkspaceChanging As Boolean

#Region "初始化与入口"

    Private Sub PageUltra_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        ResolveBrushes()
        PanBack.ScrollToHome()
        Refresh()
        UpdateKeyState()
        UpdateProxyState()
        UpdateBackState()
        UpdateLangState()
        UpdateAccountState()
        UpdateDownloadState()
        If StudioNavigator.SelectedIndex < 0 Then ShowWorkspace(-1)
        '卡片入场由 MyPageRight 统一调度，避免两套动画同时覆盖 RenderTransform。
    End Sub

    Public Sub SelectProSection(Index As Integer)
        ShowWorkspace(Math.Max(0, Math.Min(5, Index)))
    End Sub

    Public Sub ShowWorkbench()
        ShowWorkspace(-1)
    End Sub

    Private Sub Studio_SizeChanged(sender As Object, e As SizeChangedEventArgs) Handles StudioWorkspaceHost.SizeChanged
        If StudioToolsIndex IsNot Nothing Then StudioToolsIndex.Columns = If(e.NewSize.Width >= 850, 3, 2)
    End Sub

    Private Sub ShowWorkspace(Index As Integer)
        If StudioWorkspaceHost Is Nothing Then Return
        WorkspaceChanging = True
        Try
            Dim Sections As FrameworkElement() = {WorkspaceAppearance, WorkspaceMods, WorkspaceNetwork, WorkspaceAccount, WorkspaceDiagnostics, WorkspaceAdvanced}
            WorkspaceOverview.Visibility = If(Index < 0, Visibility.Visible, Visibility.Collapsed)
            For SectionIndex = 0 To Sections.Length - 1
                Sections(SectionIndex).Visibility = If(SectionIndex = Index, Visibility.Visible, Visibility.Collapsed)
            Next
            StudioNavigator.SelectedIndex = Index + 1
            BtnStudioHome.IsEnabled = Index >= 0
            If Index = 0 Then UpdateThemeState()
            If Index = 5 Then UpdatePerfState()
            PanBack.ScrollToHome()
        Finally
            WorkspaceChanging = False
        End Try
    End Sub

    Private Sub StudioNavigator_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If WorkspaceChanging OrElse StudioNavigator Is Nothing OrElse StudioNavigator.SelectedIndex < 0 Then Return
        ShowWorkspace(StudioNavigator.SelectedIndex - 1)
    End Sub

    Private Sub StudioHome_Click(sender As Object, e As MouseButtonEventArgs)
        ShowWorkspace(-1)
    End Sub

    Private Sub WorkspaceTile_Click(sender As Object, e As RoutedEventArgs)
        Dim Tile = TryCast(sender, FrameworkElement)
        Dim Index As Integer
        If Tile IsNot Nothing AndAlso Integer.TryParse(CStr(Tile.Tag), Index) Then ShowWorkspace(Index)
    End Sub

    Private Sub OpenProAbout(sender As Object, e As MouseButtonEventArgs) Handles BtnProAbout.Click
        FrmMain.PageChange(FormMain.PageType.Other, FormMain.PageSubType.OtherAbout)
    End Sub

    Private Sub OpenProHelp(sender As Object, e As MouseButtonEventArgs) Handles BtnProHelp.Click
        FrmMain.PageChange(FormMain.PageType.Other, FormMain.PageSubType.OtherHelp)
    End Sub

    Private Sub OpenProDonate(sender As Object, e As MouseButtonEventArgs) Handles BtnProDonate.Click
        '赞助页放在 GitHub Pages 上，避免启动器内置支付相关逻辑
        OpenWebsite("https://huijui123neo.github.io/donate-site/")
    End Sub



    Private Sub BtnMultiplayer_Click(sender As Object, e As RoutedEventArgs) Handles BtnMultiplayer.Click
        UltraProMultiplayerWindow.ShowFor(Windows.Window.GetWindow(Me))
    End Sub

    Private Sub BtnUltraRefresh_Click(sender As Object, e As RoutedEventArgs) Handles BtnUltraRefresh.Click
        ModUltra.InvalidateCache()
        Refresh()
        Hint("正在扫描本地环境……")
    End Sub

    Public Async Sub Refresh()
        RefreshGeneration += 1
        Dim Generation = RefreshGeneration
        BtnUltraRefresh.IsEnabled = False
        BtnUltraRefresh.Text = "正在扫描…"
        LabWorkspaceStatus.Text = "正在读取本地实例、模组与 Java；你可以继续使用其他工具。"
        Dim SwAll As Stopwatch = Stopwatch.StartNew()
        Try
            Dim McKey As String = ""
            Try : McKey = McFolderSelected : Catch : End Try
            Dim Sw As Stopwatch = Stopwatch.StartNew()
            Dim JavaEntries = Configs.JavaList.Get().ToList()
            Dim JavaCount = JavaEntries.Count
            Dim ModernCount = JavaEntries.Where(Function(j) j.Version IsNot Nothing AndAlso j.Version.Major >= 17).Count()
            Dim CacheKey = McKey & "|" & JavaCount & "|" & ModernCount
            Dim Result = Await System.Threading.Tasks.Task.Run(Function() ModUltra.GetCached(Of UltraEnvironmentSnapshot)(CacheKey, 10000, Function() UltraEnvironmentService.Collect(McKey, JavaCount, ModernCount)))
            If Generation <> RefreshGeneration OrElse Not IsLoaded Then Return
            LastStats = Result
            LabStudioInstances.Text = Result.VersionCount.ToString()
            LabStudioMods.Text = Result.ModTotal.ToString()
            LabStudioJava.Text = Result.JavaCount.ToString()
            LabWorkspaceStatus.Text = "本地摘要已更新 · " & DateTime.Now.ToString("HH:mm") & " · 数据是文件清点，不代表启动成功率。"
            Sw.Stop()
            ResolveBrushes()

            ' 缓存命中时复用已构建的视觉树，只重放动效：切页近乎零成本
            Dim NeedRebuild As Boolean = (Not _Built) OrElse (_BuiltMcKey <> McKey) OrElse (Not ModUltra.LastCacheHit) OrElse BuiltTheme <> ModUltraTheme.CurrentTheme
            If NeedRebuild Then
                BuildSummary(LastStats)
                _Built = True
                _BuiltMcKey = McKey
                BuiltTheme = ModUltraTheme.CurrentTheme
            End If

            SwAll.Stop()
            Logger.Info($"Ultra 面板就绪：数据 {Sw.ElapsedMilliseconds} ms（{(If(ModUltra.LastCacheHit, "缓存命中", "磁盘扫描"))}），渲染 {SwAll.ElapsedMilliseconds - Sw.ElapsedMilliseconds} ms，重建={NeedRebuild}")
        Catch ex As Exception
            Logger.Warn(ex, "刷新 Ultra 面板失败")
            If Generation = RefreshGeneration Then LabWorkspaceStatus.Text = "本地摘要读取失败。点击「刷新摘要」重试，其他工具仍可使用。"
        Finally
            If Generation = RefreshGeneration Then
                BtnUltraRefresh.IsEnabled = True
                BtnUltraRefresh.Text = "刷新摘要"
            End If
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

    Private Function Score(st As UltraEnvironmentSnapshot) As Double()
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
            Cell.SetResourceReference(Border.BackgroundProperty, "UltraAuxiliarySurface")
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

    Private Sub BuildMetrics(st As UltraEnvironmentSnapshot)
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

    Private Sub BuildSummary(st As UltraEnvironmentSnapshot)
        PanSummary.Children.Clear()
        If st.McPath Is Nothing Then
            PanSummary.Children.Add(New TextBlock With {.Text = "本地环境摘要尚未完成。可点击顶部刷新摘要后重试，其他设置不受影响。", .TextWrapping = TextWrapping.Wrap})
            Return
        End If

        Dim keyState As String
        Try
            keyState = If(String.IsNullOrWhiteSpace(CurseForgeAPIKey), "未配置（公开/镜像可用性取决于来源和服务授权）", "已配置（可选兼容Key）")
        Catch
            keyState = "未知"
        End Try

        Dim lines As String() = {
            "版本标识：" & VersionDisplay & "（构建 " & VersionCode & "）",
            "Minecraft 文件夹：" & If(st.McPath = "", "未设置", st.McPath),
            "本地环境：版本 " & st.VersionCount & " 个 · 模组 " & st.ModTotal & " 个 · Java " & st.JavaCount & " 个",
            "CurseForge 兼容Key：" & keyState,
            "性能数据为本机文件清点，不代表模组兼容性或启动成功率"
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
        UltraMotion.ApplyOpacity(el, target, ms, delayMs)
    End Sub

    Private Sub AnimateCards()
        Dim cards As FrameworkElement() = {CardHero, PanStats, CardRadar, CardNet, CardProxy, CardPersonal, CardKey, CardInfo}
        AniStop("PageUltra Cards")
        For i As Integer = 0 To cards.Length - 1
            UltraMotionCatalog.Play(cards(i), Settings.Get(Of Integer)("UltraMotionPreset"), Math.Min(160, i * 25))
        Next
    End Sub

    Private Sub AnimateRadar()
        If Not UltraMotion.Enabled Then
            If HexPoly IsNot Nothing Then
                HexPoly.BeginAnimation(UIElement.OpacityProperty, Nothing)
                HexPoly.Opacity = 1
                HexPoly.RenderTransform = Transform.Identity
            End If
            For Each Dot In Dots
                Dot.BeginAnimation(UIElement.OpacityProperty, Nothing)
                Dot.Opacity = 1
            Next
            For Each Label In AxisLabels
                Label.BeginAnimation(UIElement.OpacityProperty, Nothing)
                Label.Opacity = 1
            Next
            For Each Bar In BarFills
                Bar.RenderTransform = Transform.Identity
            Next
            AnimateHalo()
            Return
        End If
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
        If Not ModUltra.SaveProxyConfig(True, Host, Port) Then
            Hint("代理配置未保存，请检查地址、端口或文件夹权限。", HintType.Red)
            Return
        End If
        UpdateProxyState()
        Hint($"已启用代理 {Host}:{Port}，已应用到启动器的默认网络请求", HintType.Green)
    End Sub

    Private Sub BtnProxyOff_Click(sender As Object, e As RoutedEventArgs) Handles BtnProxyOff.Click
        If Not ModUltra.SaveProxyConfig(False, "", 0) Then
            Hint("代理配置未保存，请检查文件夹权限。", HintType.Red)
            Return
        End If
        UpdateProxyState()
        Hint("已关闭自定义代理，恢复系统默认设置")
    End Sub

    Private Sub BtnProxyTest_Click(sender As Object, e As RoutedEventArgs) Handles BtnProxyTest.Click
        If Not BtnProxyTest.IsEnabled Then Return
        Dim Host As String = If(TextProxyHost.Text, "").Trim
        Dim Port As Integer
        If Not Integer.TryParse(If(TextProxyPort.Text, "").Trim, Port) OrElse Not ModUltra.IsValidProxy(Host, Port) Then
            Hint("先填好地址和端口再测试", HintType.Red)
            Return
        End If
        BtnProxyTest.IsEnabled = False
        BtnProxyTest.Text = "测试中…"
        LabProxyTip.Text = $"正在通过 {Host}:{Port} 测试……"
        RunInNewThread(Sub()
                           Dim R1 As String, R2 As String
                           Try
                               R1 = ModUltra.TestProxy(Host, Port, "https://www.google.com/generate_204", 10000)
                               R2 = ModUltra.TestProxy(Host, Port, "https://console.curseforge.com/", 10000)
                           Catch ex As Exception
                               RunInUi(Sub()
                                           LabProxyTip.Text = "代理测试未完成：" & ex.Message & "；可修改配置后重试。"
                                           BtnProxyTest.IsEnabled = True
                                           BtnProxyTest.Text = "重新测试"
                                       End Sub)
                               Return
                           End Try
                           RunInUi(Sub()
                                       LabProxyTip.Text = $"{Host}:{Port} · Google：{R1}　|　CurseForge 控制台：{R2}"
                                       BtnProxyTest.IsEnabled = True
                                       BtnProxyTest.Text = "重新测试"
                                       If R1 = "HTTP 204" OrElse R1 = "HTTP 200" Then
                                           Hint("该测试端点经代理可达；其他资源源站仍取决于服务状态。", HintType.Green)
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
                LabProxyState.Text = "当前状态：未启用（系统默认）"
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

    Private Async Sub BtnNetCheck_Click(sender As Object, e As RoutedEventArgs) Handles BtnNetCheck.Click
        If Not BtnNetCheck.IsEnabled Then Return
        BtnNetCheck.IsEnabled = False
        BtnNetCheck.Text = "正在检测…"
        LabNetProgress.Text = "正在并行请求 4 个资源端点，单个端点可能需要十几秒。"
        LabCfState.Text = "CurseForge API：检测中……"
        LabMdState.Text = "Modrinth API：检测中……"
        LabLauncherState.Text = "启动器源（Mojang）：检测中……"
        LabMirrorState.Text = "镜像源（BMCLAPI）：检测中……"
        Try
            Dim Urls = {"https://api.curseforge.com/v1/mods/search?gameId=432&pageSize=1", "https://api.modrinth.com/v2/search?limit=1", "https://launchermeta.mojang.com/mc/game/version_manifest.json", "https://bmclapi2.bangbang93.com/mc/game/version_manifest.json"}
            Dim Results = Await System.Threading.Tasks.Task.WhenAll(Urls.Select(Function(url) System.Threading.Tasks.Task.Run(Function() ProbeEndpoint(url))))
            LabCfState.Text = "CurseForge API：" & Results(0)
            LabMdState.Text = "Modrinth API：" & Results(1)
            LabLauncherState.Text = "启动器源（Mojang）：" & Results(2)
            LabMirrorState.Text = "镜像源（BMCLAPI）：" & Results(3)
            LabNetProgress.Text = "检测已完成。结果反映当前网络与服务响应；授权失败不等于网络不可达。"
        Catch ex As Exception
            Logger.Warn(ex, "网络诊断失败")
            LabCfState.Text = "检测未完成，请重试。"
            LabNetProgress.Text = "检测未完成，可重新检测；已显示的其他结果会保留。"
        Finally
            BtnNetCheck.IsEnabled = True
            BtnNetCheck.Text = "重新检测"
        End Try
    End Sub

    Private Function ProbeEndpoint(url As String) As String
        Try
            Dim Endpoint As Uri = Nothing
            If Uri.TryCreate(url, UriKind.Absolute, Endpoint) AndAlso Endpoint.Host.Equals("api.curseforge.com", StringComparison.OrdinalIgnoreCase) Then
                DlModRequest(url)
                Return "资源请求链路成功（可能经由MCIM镜像）"
            End If
            NetRequestByLoader(url, 12000, True)
            Return "可达（请求成功）"
        Catch ex As Exception
            Dim msg As String = If(ex.Message, "")
            Dim inner As Exception = ex.InnerException
            Dim we = TryCast(ex, System.Net.WebException)
            If we Is Nothing AndAlso inner IsNot Nothing Then we = TryCast(inner, System.Net.WebException)
            Dim hr = If(we IsNot Nothing, TryCast(we.Response, System.Net.HttpWebResponse), Nothing)
            If hr IsNot Nothing Then
                Dim code As Integer = CInt(hr.StatusCode)
                If code = 401 OrElse code = 403 Then Return "服务端可达，但该接口拒绝当前请求（HTTP " & code & "）"
                Return "可达（HTTP " & code & "）"
            End If
            If msg.Contains("403") OrElse msg.Contains("Forbidden") Then Return "服务端可达，但该接口未授权；可切换镜像"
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
        If Not UltraMotion.Enabled Then
            For Each El As FrameworkElement In {PanEmblem, LabHeroTitle, LabHeroSub, LabHeroHint, BadgeGrade}
                El.BeginAnimation(UIElement.OpacityProperty, Nothing)
                El.Opacity = 1
                El.RenderTransform = Transform.Identity
            Next
            Return
        End If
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
        If Not UltraMotion.Enabled Then
            For Each Cell In StatCells
                Cell.BeginAnimation(UIElement.OpacityProperty, Nothing)
                Cell.Opacity = 1
                Cell.RenderTransform = Transform.Identity
            Next
            Return
        End If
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

    Private Sub PageUltra_Unloaded(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        RefreshGeneration += 1
        If HaloEl IsNot Nothing Then HaloEl.RenderTransform = Transform.Identity
    End Sub

    Private Sub AnimateHalo()
        Try
            If HaloEl Is Nothing Then Return
            If Not UltraMotion.Enabled Then
                HaloEl.RenderTransform = Transform.Identity
                Return
            End If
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

    Private Sub MotionPresetChanged(sender As Object, e As SelectionChangedEventArgs)
        If Not IsLoaded OrElse ComboMotionPreset.SelectedIndex < 0 Then Return
        Settings.Set("UltraMotionPreset", ComboMotionPreset.SelectedIndex)
        UltraMotionCatalog.Play(MotionPreview, ComboMotionPreset.SelectedIndex)
    End Sub

    Private Sub ReducedMotionChanged(sender As Object, e As RoutedEventArgs)
        If Not IsLoaded Then Return
        Settings.Set("UltraReducedMotion", CheckReducedMotion.IsChecked.GetValueOrDefault())
        If UltraMotion.ReducedMotion Then
            UltraMotionCatalog.Play(MotionPreview, 0)
            AnimateHero()
            AnimateStats()
            AnimateRadar()
        End If
    End Sub

    Private Sub UpdateThemeState()
        Try
            CheckReducedMotion.IsChecked = Settings.Get(Of Boolean)("UltraReducedMotion")
            If ComboMotionPreset.Items.Count = 0 Then
                For i = 0 To UltraMotionCatalog.Count - 1
                    ComboMotionPreset.Items.Add(UltraMotionCatalog.PresetName(i))
                Next
                ComboMotionPreset.SelectedIndex = Math.Max(0, Math.Min(UltraMotionCatalog.Count - 1, Settings.Get(Of Integer)("UltraMotionPreset")))
            End If
            If PanThemePalette.Children.Count = 0 Then
                For Each Preset In UltraThemeCatalog.Presets.Skip(4)
                    Dim Key = Preset.Key
                    Dim Button As New MyButton With {.Text = Preset.Name, .Width = 92, .Height = 32, .Margin = New Thickness(0, 0, 8, 8), .ToolTip = Preset.Name & " · H" & Preset.Hue, .Tag = Key}
                    AddHandler Button.Click, Sub(sender, e) SetTheme(Key)
                    Dim Swatch As New Border With {.Width = 92, .Height = 4, .CornerRadius = New CornerRadius(2), .Background = New SolidColorBrush(CType(New MyColor().FromHSL2(Preset.Hue, Preset.Saturation, 48), Color)), .Margin = New Thickness(0, 0, 8, 5)}
                    Dim Tile As New StackPanel With {.Tag = Preset.Name & " " & Preset.Key & " H" & Preset.Hue}
                    Tile.Children.Add(Swatch)
                    Tile.Children.Add(Button)
                    PanThemePalette.Children.Add(Tile)
                Next
            End If
            For Each Tile As StackPanel In PanThemePalette.Children
                Dim Button = DirectCast(Tile.Children(1), MyButton)
                Button.ColorType = If(CStr(Button.Tag) = ModUltraTheme.CurrentTheme, MyButton.ColorState.Highlight, MyButton.ColorState.Normal)
            Next
            Dim Defaults = {BtnThemeDefault, BtnThemeCool, BtnThemeWarm, BtnThemeMono}
            Dim Keys = {"default", "cool", "warm", "mono"}
            For i = 0 To Defaults.Length - 1
                Defaults(i).ColorType = If(Keys(i) = ModUltraTheme.CurrentTheme, MyButton.ColorState.Highlight, MyButton.ColorState.Normal)
            Next
            LabThemeState.Text = "当前主题：" & ModUltraTheme.ThemeName(ModUltraTheme.CurrentTheme)
            FilterThemePalette(Nothing, Nothing)
        Catch ex As Exception
            Logger.Warn(ex, "读取主题状态失败")
        End Try
    End Sub

    Private Sub FilterThemePalette(sender As Object, e As TextChangedEventArgs)
        If PanThemePalette Is Nothing OrElse TextThemeSearch Is Nothing OrElse LabThemeMatches Is Nothing Then Return
        Dim Query = If(TextThemeSearch.Text, "").Trim()
        Dim Matches As Integer = 0
        For Each Tile As FrameworkElement In PanThemePalette.Children
            Dim Visible = Query = "" OrElse CStr(Tile.Tag).IndexOf(Query, StringComparison.OrdinalIgnoreCase) >= 0
            Tile.Visibility = If(Visible, Visibility.Visible, Visibility.Collapsed)
            If Visible Then Matches += 1
        Next
        LabThemeMatches.Text = If(Matches = 0, "没有匹配的配色，试试名称或色相数字。", "展开区匹配 " & Matches & " / " & PanThemePalette.Children.Count & " 套；四个常用配色始终显示。")
    End Sub

    Private Sub SetTheme(Key As String)
        ModUltraTheme.ApplyTheme(Key)
        Dim Saved As Boolean = ModUltraTheme.Save()
        UpdateThemeState()
        UpdatePerfState()
        Refresh()
        If Saved Then
            Hint("主题已保存：" & ModUltraTheme.ThemeName(Key), HintType.Green)
        Else
            Hint("主题已预览，但保存失败；请检查启动器目录权限。", HintType.Red)
        End If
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
            TxtDlThreads.Text = NetTaskThreadLimit.ToString()
            Dim Cap = NetTaskSpeedLimitHigh
            TxtDlSpeed.Text = If(Cap < 0, "0", (Cap / 1048576.0).ToString("0.0", Globalization.CultureInfo.InvariantCulture))
            Dim Src As Integer = Settings.Get(Of Integer)("ToolDownloadSource")
            ComboDlSource.SelectedIndex = If(Src = 2, 2, If(Src = 0, 1, 0))
            LabDlTip.Text = "速度单位为 MiB/s；0 表示不限速。并发越高不一定越快，限速会向下取到支持的档位。"
        Catch ex As Exception
            Logger.Warn(ex, "读取下载设置失败")
        End Try
    End Sub

    Private Function ApplyDownload(Threads As Integer, Speed As Double, Source As Integer) As Boolean
        If Threads < 1 OrElse Threads > 256 Then
            Hint("线程数请填 1–256", HintType.Red)
            Return False
        End If
        If Double.IsNaN(Speed) OrElse Double.IsInfinity(Speed) OrElse Speed < 0 OrElse Speed > 20 OrElse (Speed > 0 AndAlso Speed < 0.1) Then
            Hint("速度上限请填 0（不限速）或 0.1–20 MiB/s", HintType.Red)
            Return False
        End If
        Dim SpeedIndex As Integer
        If Speed = 0 Then
            SpeedIndex = 42
        ElseIf Speed <= 1.5 Then
            SpeedIndex = Math.Max(0, CInt(Math.Floor(Speed * 10 + 0.0000001)) - 1)
        ElseIf Speed <= 10 Then
            SpeedIndex = CInt(Math.Floor(Speed * 2 + 0.0000001)) + 11
        Else
            SpeedIndex = CInt(Math.Floor(Speed + 0.0000001)) + 21
        End If
        Settings.Set("ToolDownloadThread", Threads - 1)
        Settings.Set("ToolDownloadSpeed", SpeedIndex)
        Settings.Set("ToolDownloadSource", Source)
        UpdateDownloadState()
        Return True
    End Function

    Private Sub BtnDlApply_Click(sender As Object, e As RoutedEventArgs) Handles BtnDlApply.Click
        Dim Threads As Integer, Speed As Double
        If Not Integer.TryParse(If(TxtDlThreads.Text, "").Trim(), Threads) OrElse
           Not Double.TryParse(If(TxtDlSpeed.Text, "").Trim(), Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, Speed) Then
            Hint("请输入有效的线程数和速度上限；小数使用点号。", HintType.Red)
            Return
        End If
        Dim Src As Integer = If(ComboDlSource.SelectedIndex = 2, 2, If(ComboDlSource.SelectedIndex = 1, 0, 1))
        If ApplyDownload(Threads, Speed, Src) Then Hint("下载参数已应用", HintType.Green)
    End Sub

    Private Sub BtnDlFast_Click(sender As Object, e As RoutedEventArgs) Handles BtnDlFast.Click
        If ApplyDownload(16, 0, 1) Then Hint("已应用稳健预设：16 并发、自动选源、不限速；实际速度取决于网络和服务器。", HintType.Green)
    End Sub

    Private Sub BtnDlDefault_Click(sender As Object, e As RoutedEventArgs) Handles BtnDlDefault.Click
        If ApplyDownload(64, 0, 1) Then Hint("已恢复默认下载参数：64 并发、自动选源、不限速")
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
                    Name = Settings.Get(Of String)("CacheAuthName")
                    Extra = Settings.Get(Of String)("CacheAuthServerServer")
                Case McLoginType.Ms
                    TypeName = "微软正版"
                    Name = Settings.Get(Of String)("CacheMsV2Name")
                Case McLoginType.Nide
                    TypeName = "统一通行证"
                    Name = Settings.Get(Of String)("CacheNideName")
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
        FrmMain.ShowProAccountPanel()
        Hint("已打开账号面板：选「离线」后填用户名即可")
    End Sub

    Private Sub BtnAccountAuth_Click(sender As Object, e As RoutedEventArgs) Handles BtnAccountAuth.Click
        FrmMain.ShowProAccountPanel()
        Hint("已打开账号面板：第三方登录需要填 authlib 服务器地址")
    End Sub

    Private Sub BtnAccountMs_Click(sender As Object, e As RoutedEventArgs) Handles BtnAccountMs.Click
        FrmMain.ShowProAccountPanel()
        Hint("已打开账号面板：微软登录需自备 Client ID")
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
            LabBackTip.Text = "这是旧版静态图片库，保留在V2壁纸底层作为回退。清除V2壁纸或解码失败后可见。GIF/MP4和卡片透明度请使用上方「壁纸与透明度」。"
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
        Hint("已打开 CurseForge 可选开发者 Key 控制台；无需Key的搜索/镜像路径仍会尝试。", HintType.Blue)
    End Sub
    Private Sub BtnKeySave_Click(sender As Object, e As RoutedEventArgs) Handles BtnKeySave.Click
        Dim k As String = If(TextKey.Text, "").Trim
        If k.Length = 0 Then
            CurseForgeAPIKey = ""
            UpdateKeyState()
            BuildSummary(LastStats)
            Hint("已清除可选Key；系统仍会尝试公开搜索和镜像源。", HintType.Green)
            Return
        End If
        If k.Length < 20 OrElse k.Length > 512 OrElse k.Contains(vbCr) OrElse k.Contains(vbLf) Then
            Hint("这个 Key 看起来不完整，请确认整串都复制进来了", HintType.Red)
            Return
        End If
        CurseForgeAPIKey = k
        UpdateKeyState()
        BuildSummary(LastStats)
        Hint("可选Key已应用到本次会话；常规搜索不要求先填写。", HintType.Green)
    End Sub

    Private Sub BtnKeyClear_Click(sender As Object, e As RoutedEventArgs) Handles BtnKeyClear.Click
        CurseForgeAPIKey = ""
        UpdateKeyState()
        BuildSummary(LastStats)
        Hint("已清除 CurseForge Key")
    End Sub

    Private Sub BtnKeyCheck_Click(sender As Object, e As RoutedEventArgs) Handles BtnKeyCheck.Click
        If Not BtnKeyCheck.IsEnabled Then Return
        Dim k As String = ""
        Try
            k = CurseForgeAPIKey
        Catch
        End Try
        If String.IsNullOrWhiteSpace(k) Then
            Hint("当前未配置Key；公开/镜像请求仍可尝试，官方受限接口可能返回未授权。", HintType.Blue)
            Return
        End If

        BtnKeyCheck.IsEnabled = False
        BtnKeySave.IsEnabled = False
        BtnKeyClear.IsEnabled = False
        BtnKeyCheck.Text = "校验中…"
        LabKeyState.Text = "正在请求官方测试端点……"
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
                                       BtnKeyCheck.IsEnabled = True
                                       BtnKeySave.IsEnabled = True
                                       BtnKeyClear.IsEnabled = True
                                       BtnKeyCheck.Text = "校验"
                                       UpdateKeyState()
                                       If ok Then
                                           LabKeyTip.Text = "官方测试端点请求成功，不代表所有资源或镜像均可用。"
                                           Hint("该官方端点请求成功；不代表所有资源或镜像均可用。", HintType.Green)
                                       Else
                                           LabKeyTip.Text = "官方端点校验未通过。可检查网络或授权后重试；公开搜索与镜像仍会按下载策略尝试。"
                                           Hint("Key 校验失败：" & msg, HintType.Red)
                                       End If
                                   End Sub)
                       End Sub, "Ultra Key Check")
    End Sub

    Private Sub UpdateKeyState()
        Try
            Dim k As String = CurseForgeAPIKey
            If String.IsNullOrWhiteSpace(k) Then
                LabKeyState.Text = "当前状态：未配置（无需阻止搜索）"
                LabKeyState.SetValue(TextBlock.ForegroundProperty, TextBrush)
                LabKeyTip.Text = "PCL会按下载源设置尝试MCIM镜像或官方请求。若当前公开接口返回未授权，个人开发者Key可作为可选兼容项；这不代表所有CurseForge端点无Key可用。"
            Else
                LabKeyState.Text = "已配置可选兼容Key"
                LabKeyState.SetValue(TextBlock.ForegroundProperty, New SolidColorBrush(Color.FromRgb(46, 160, 96)))
                LabKeyTip.Text = "Key仅用于官方端点明确需要授权时的兼容回退，公开/镜像搜索仍由下载源策略决定；保存在本机配置中，请勿截图或分享。"
            End If
            TextKey.Text = ""
        Catch ex As Exception
            Logger.Warn(ex, "刷新 Key 状态失败")
        End Try
    End Sub

#End Region

End Class
