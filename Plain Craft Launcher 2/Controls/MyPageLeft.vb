Public Class MyPageLeft
    Inherits Grid
    Private Uuid As Integer = GetUuid()

    Private Shared Sub SettleControlTransform(Item As FrameworkElement)
        '列表项拥有自己的按压缩放；页面动效不能把它替换成平移或矩阵。
        Item.RenderTransform = If(TypeOf Item Is MyListItem, DirectCast(New ScaleTransform(1, 1), Transform), Transform.Identity)
    End Sub

    Private Sub SettlePageTransforms()
        RenderTransform = Transform.Identity
        If AnimatedControl Is Nothing Then Return
        For Each Item As FrameworkElement In GetAllAnimControls(True)
            SettleControlTransform(Item)
            If TypeOf Item Is MyListItem Then CType(Item, MyListItem).IsMouseOverAnimationEnabled = True
        Next
    End Sub

    Private Sub CancelPageAnimationOnUnload(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        AniStop("PageLeft PageChange " & Uuid)
        SettlePageTransforms()
    End Sub

    '执行逐个进入动画的控件
    Public Property AnimatedControl As String '需要在 Loaded 之后才能获取到控件，所以不能用 Binding 直接绑定（#6664）
        Get
            Return GetValue(AnimatedControlProperty)
        End Get
        Set(value As String)
            SetValue(AnimatedControlProperty, value)
        End Set
    End Property
    Public Shared ReadOnly AnimatedControlProperty As DependencyProperty = DependencyProperty.Register("AnimatedControl", GetType(String), GetType(MyPageLeft), New PropertyMetadata(Nothing))

    Public Sub TriggerShowAnimation()
        If Not UltraMotion.Enabled Then
            AniStop("PageLeft PageChange " & Uuid)
            Opacity = 1 : RenderTransform = Transform.Identity
            If AnimatedControl IsNot Nothing Then
                For Each Item As FrameworkElement In GetAllAnimControls(True)
                    Item.Opacity = If(TypeOf Item Is TextBlock, 0.6, 1)
                    SettleControlTransform(Item)
                    If TypeOf Item Is MyListItem Then CType(Item, MyListItem).IsMouseOverAnimationEnabled = True
                Next
            End If
            Return
        End If
        AniStop("PageLeft PageChange " & Uuid)
        If AnimatedControl Is Nothing Then
            RenderTransform = New TranslateTransform(0, 6)
            Opacity = 0
            AniStart({
                AaTranslateY(Me, -6, 160,, New AniEaseOutFluent),
                AaOpacity(Me, 1, 120),
                AaCode(Sub() RenderTransform = Transform.Identity,, True)
            }, "PageLeft PageChange " & Uuid)
        Else
            Dim AniList As New List(Of AniData)
            Dim Index As Integer = 0
            For Each Element As FrameworkElement In GetAllAnimControls(True)
                Element = MyVirtualizingElement.TryInit(Element)
                If Element.Visibility = Visibility.Collapsed OrElse Index >= 10 Then
                    Element.Opacity = If(TypeOf Element Is TextBlock, 0.6, 1)
                    SettleControlTransform(Element)
                    If TypeOf Element Is MyListItem Then CType(Element, MyListItem).IsMouseOverAnimationEnabled = True
                    Continue For
                End If
                Dim Target = Element
                Dim Delay = Math.Min(48, Index * 6)
                Target.Opacity = 0
                Dim IsListItem = TypeOf Target Is MyListItem
                Target.RenderTransform = If(IsListItem, DirectCast(New ScaleTransform(1, 1), Transform), New TranslateTransform(-6, 0))
                If TypeOf Target Is MyListItem Then CType(Target, MyListItem).IsMouseOverAnimationEnabled = False
                AniList.Add(AaOpacity(Target, If(TypeOf Target Is TextBlock, 0.6, 1), 120, Delay))
                If Not IsListItem Then AniList.Add(AaTranslateX(Target, 6, 160, Delay, New AniEaseOutFluent))
                AniList.Add(AaCode(Sub()
                                       SettleControlTransform(Target)
                                       If TypeOf Target Is MyListItem Then
                                           CType(Target, MyListItem).IsMouseOverAnimationEnabled = True
                                           CType(Target, MyListItem).RefreshColor(Me, EventArgs.Empty)
                                       End If
                                   End Sub, Delay + 160))
                Index += 1
            Next
            AniStart(AniList, "PageLeft PageChange " & Uuid)
        End If
    End Sub
    Public Sub TriggerHideAnimation()
        AniStop("PageLeft PageChange " & Uuid)
        If Not UltraMotion.Enabled Then
            Opacity = 0 : SettlePageTransforms()
            Return
        End If
        If AnimatedControl Is Nothing Then
            RenderTransform = New TranslateTransform()
            AniStart({
                AaTranslateY(Me, -3, 80,, New AniEaseInFluent),
                AaOpacity(Me, -Opacity, 80),
                AaCode(AddressOf SettlePageTransforms,, True)
            }, "PageLeft PageChange " & Uuid)
        Else
            Dim AniList As New List(Of AniData)
            Dim Index As Integer = 0
            For Each Element As FrameworkElement In GetAllAnimControls()
                If Index < 10 Then
                    Dim Delay = Math.Min(42, Index * 6)
                    Element.RenderTransform = If(TypeOf Element Is MyListItem, DirectCast(New ScaleTransform(1, 1), Transform), New TranslateTransform())
                    AniList.Add(AaOpacity(Element, -Element.Opacity, 60, Delay))
                    If Not TypeOf Element Is MyListItem Then AniList.Add(AaTranslateX(Element, -3, 60, Delay))
                Else
                    Element.Opacity = 0 : SettleControlTransform(Element)
                End If
                Index += 1
            Next
            AniList.Add(AaCode(AddressOf SettlePageTransforms,, True))
            AniStart(AniList, "PageLeft PageChange " & Uuid)
        End If
    End Sub

    '遍历获取所有需要生成动画的控件
    Private Function GetAllAnimControls(Optional IgnoreInvisibility As Boolean = False) As List(Of FrameworkElement)
        Dim AllControls As New List(Of FrameworkElement)
        GetAllAnimControls(FindName(AnimatedControl), AllControls, IgnoreInvisibility)
        Return AllControls
    End Function
    Private Sub GetAllAnimControls(Element As FrameworkElement, ByRef AllControls As List(Of FrameworkElement), IgnoreInvisibility As Boolean)
        If Not IgnoreInvisibility AndAlso Element.Visibility = Visibility.Collapsed Then Return
        If TypeOf Element Is MyTextButton Then
            AllControls.Add(Element)
        ElseIf TypeOf Element Is MyListItem Then
            AllControls.Add(Element)
        ElseIf TypeOf Element Is ContentControl Then
            GetAllAnimControls(CType(Element, ContentControl).Content, AllControls, IgnoreInvisibility)
        ElseIf TypeOf Element Is Panel Then
            For Each Element2 As FrameworkElement In CType(Element, Panel).Children
                GetAllAnimControls(Element2, AllControls, IgnoreInvisibility)
            Next
        Else
            AllControls.Add(Element)
        End If
    End Sub

End Class
