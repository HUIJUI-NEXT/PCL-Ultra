Public Class LazyLoadBehavior

    ''' <summary>
    ''' 指定首次进入 ScrollViewer 的可视范围时执行的操作。
    ''' </summary>
    Public Shared Sub OnFirstEnterScrollViewerViewport(obj As DependencyObject, value As Action)
        obj.SetValue(IsInViewportProperty, value)
    End Sub

    Private Shared ReadOnly IsInViewportProperty As DependencyProperty =
        DependencyProperty.RegisterAttached("IsInViewport", GetType(Action), GetType(LazyLoadBehavior),
        New PropertyMetadata(Nothing, AddressOf OnIsInViewportChanged))
    Private Shared ReadOnly SubscriptionProperty As DependencyProperty =
        DependencyProperty.RegisterAttached("Subscription", GetType(ViewportSubscription), GetType(LazyLoadBehavior))
    Private Shared ReadOnly ScrollContextProperty As DependencyProperty =
        DependencyProperty.RegisterAttached("ScrollContext", GetType(ScrollContext), GetType(LazyLoadBehavior))

    Private Shared Sub OnIsInViewportChanged(d As DependencyObject, e As DependencyPropertyChangedEventArgs)
        Dim Element = TryCast(d, FrameworkElement)
        If Element Is Nothing Then Return
        '重新指定或清除动作时，也要释放仍在等待进入视口的旧订阅。
        TryCast(Element.GetValue(SubscriptionProperty), ViewportSubscription)?.Disconnect()
        If e.NewValue Is Nothing Then Return
        Dim Subscription As New ViewportSubscription(Element, DirectCast(e.NewValue, Action))
        Element.SetValue(SubscriptionProperty, Subscription)
        Subscription.Start()
    End Sub

    Private NotInheritable Class ViewportSubscription
        Private ReadOnly Element As FrameworkElement
        Private ReadOnly Callback As Action
        Private Scroll As ScrollViewer
        Private LayoutAttached As Boolean
        Private Disconnected As Boolean
        Private DirectLayoutAttached As Boolean
        Private Context As ScrollContext
        Private ReadOnly IsPlaceholder As Boolean

        Public Sub New(Element As FrameworkElement, Callback As Action)
            Me.Element = Element
            Me.Callback = Callback
            IsPlaceholder = IsOwnedPlaceholder(Element.GetType())
        End Sub

        Public Sub Start()
            AddHandler Element.Loaded, AddressOf OnLoaded
            AddHandler Element.Unloaded, AddressOf OnUnloaded
            If Element.IsLoaded Then OnLoaded(Element, Nothing)
        End Sub

        Private Sub OnLoaded(sender As Object, e As RoutedEventArgs)
            If Disconnected Then Return
            Dim CurrentScroll = FindParentScrollViewer(Element)
            If Not Object.ReferenceEquals(CurrentScroll, Scroll) Then DetachLayout()
            Scroll = CurrentScroll
            AttachLayout()
            'Loaded 时已有布局的元素也需要立即检查，不能等下一次无关布局。
            CheckViewport(Nothing)
        End Sub

        Private Sub AttachLayout()
            If LayoutAttached Then Return
            If Scroll Is Nothing Then
                '尚未放进滚动容器的通用元素保留原来的发现路径。
                AddHandler Element.LayoutUpdated, AddressOf OnDirectLayoutUpdated
                DirectLayoutAttached = True
            Else
                Context = TryCast(Scroll.GetValue(ScrollContextProperty), ScrollContext)
                If Context Is Nothing Then
                    Context = New ScrollContext(Scroll)
                    Scroll.SetValue(ScrollContextProperty, Context)
                End If
                Context.Add(Me)
            End If
            LayoutAttached = True
        End Sub

        Private Sub OnUnloaded(sender As Object, e As RoutedEventArgs)
            DetachLayout()
            Scroll = Nothing
        End Sub

        Private Sub DetachLayout()
            If Not LayoutAttached Then Return
            If DirectLayoutAttached Then
                RemoveHandler Element.LayoutUpdated, AddressOf OnDirectLayoutUpdated
                DirectLayoutAttached = False
            End If
            If Context IsNot Nothing Then
                Dim Previous = Context
                Context = Nothing
                Previous.Remove(Me)
            End If
            LayoutAttached = False
        End Sub

        Public Sub Disconnect()
            If Disconnected Then Return
            Disconnected = True
            DetachLayout()
            RemoveHandler Element.Loaded, AddressOf OnLoaded
            RemoveHandler Element.Unloaded, AddressOf OnUnloaded
            Scroll = Nothing
            If Object.ReferenceEquals(Element.GetValue(SubscriptionProperty), Me) Then Element.ClearValue(SubscriptionProperty)
        End Sub

        Private Sub OnDirectLayoutUpdated(sender As Object, e As EventArgs)
            If Disconnected Then Return
            OnLoaded(Element, Nothing)
        End Sub

        Public Function BelongsTo(Owner As ScrollContext) As Boolean
            Return Not Disconnected AndAlso Object.ReferenceEquals(Context, Owner)
        End Function

        Public Function CheckViewport(Parents As Dictionary(Of StackPanel, ParentTranslation)) As Boolean
            If Disconnected OrElse Not Element.IsLoaded OrElse Not Element.IsVisible OrElse Element.RenderSize.Width < Double.Epsilon OrElse Scroll Is Nothing Then Return False
            Dim ViewportWidth = Scroll.ViewportWidth
            Dim ViewportHeight = Scroll.ViewportHeight
            If ViewportWidth <= 0 OrElse ViewportHeight <= 0 Then Return False
            Dim Bounds As Rect
            Dim OwnerChanged As Boolean
            Try
                If Not TryParentBounds(Parents, Bounds, OwnerChanged) AndAlso Not OwnerChanged Then
                    Bounds = Element.TransformToAncestor(Scroll).TransformBounds(New Rect(New Point(0, 0), Element.RenderSize))
                End If
            Catch ex As InvalidOperationException
                OwnerChanged = True
            Catch ex As ArgumentException
                OwnerChanged = True
            End Try
            If OwnerChanged Then
                Dim CurrentScroll = FindParentScrollViewer(Element)
                If Object.ReferenceEquals(CurrentScroll, Scroll) Then Return False
                DetachLayout()
                Scroll = CurrentScroll
                AttachLayout()
                Return CheckViewport(Nothing)
            End If
            If Not New Rect(0, 0, ViewportWidth, ViewportHeight).IntersectsWith(Bounds) Then Return False
            '先释放订阅再执行用户动作；替换元素或动作抛出异常都不能留下失效回调。
            Disconnect()
            Callback.Invoke()
            Return True
        End Function

        Private Function TryParentBounds(Parents As Dictionary(Of StackPanel, ParentTranslation), ByRef Bounds As Rect, ByRef OwnerChanged As Boolean) As Boolean
            If Parents Is Nothing OrElse Not IsPlaceholder OrElse Not HasPlainGeometry(Element) Then Return False
            Dim Parent = TryCast(VisualTreeHelper.GetParent(Element), StackPanel)
            If Parent Is Nothing OrElse Parent.Orientation <> Orientation.Vertical Then Return False
            Dim Translation As ParentTranslation = Nothing
            If Not Parents.TryGetValue(Parent, Translation) Then
                Translation = ParentTranslation.Create(Parent, Scroll)
                Parents.Add(Parent, Translation)
            End If
            OwnerChanged = Translation.OwnerChanged
            If OwnerChanged OrElse Not Translation.CanUse Then Return False
            '每轮实时读取局部偏移和尺寸，不跨轮缓存条目位置、顺序或可见性。
            Dim Offset = VisualTreeHelper.GetOffset(Element)
            Bounds = New Rect(New Point(Offset.X + Translation.X, Offset.Y + Translation.Y), Element.RenderSize)
            Return True
        End Function
    End Class

    Private NotInheritable Class ScrollContext
        Private ReadOnly Owner As ScrollViewer
        Private ReadOnly Pending As New List(Of ViewportSubscription)
        Private Checking As Boolean
        Private Detached As Boolean

        Public Sub New(Owner As ScrollViewer)
            Me.Owner = Owner
            AddHandler Owner.LayoutUpdated, AddressOf OnLayoutUpdated
        End Sub
        Public Sub Add(Subscription As ViewportSubscription)
            Pending.Add(Subscription)
        End Sub
        Public Sub Remove(Subscription As ViewportSubscription)
            Pending.Remove(Subscription)
            If Pending.Count <> 0 OrElse Detached Then Return
            Detached = True
            RemoveHandler Owner.LayoutUpdated, AddressOf OnLayoutUpdated
            If Object.ReferenceEquals(Owner.GetValue(ScrollContextProperty), Me) Then Owner.ClearValue(ScrollContextProperty)
        End Sub
        Private Sub OnLayoutUpdated(sender As Object, e As EventArgs)
            If Checking OrElse Detached Then Return
            Checking = True
            Try
                '每个 ScrollViewer 每轮只有一个监听；同一父 StackPanel 只求一次祖先变换。
                Dim Parents As New Dictionary(Of StackPanel, ParentTranslation)
                For Each Subscription In Pending.ToArray()
                    If Not Subscription.BelongsTo(Me) Then Continue For
                    '回调可重排或改变祖先；随后条目必须重新取得本轮父变换。
                    If Subscription.CheckViewport(Parents) Then Parents.Clear()
                Next
            Finally
                Checking = False
            End Try
        End Sub
    End Class

    Private NotInheritable Class ParentTranslation
        Public CanUse As Boolean
        Public OwnerChanged As Boolean
        Public X As Double
        Public Y As Double

        Public Shared Function Create(Parent As StackPanel, Owner As ScrollViewer) As ParentTranslation
            Dim Result As New ParentTranslation
            If Not Object.ReferenceEquals(FindParentScrollViewer(Parent), Owner) Then
                Result.OwnerChanged = True
                Return Result
            End If
            Dim Node As DependencyObject = Parent
            Do
                Dim Framework = TryCast(Node, FrameworkElement)
                If Framework Is Nothing OrElse Not HasPlainGeometry(Framework, False) Then Return Result
                If Object.ReferenceEquals(Node, Owner) Then Exit Do
                Node = VisualTreeHelper.GetParent(Node)
                If Node Is Nothing Then Return Result
            Loop
            Dim ParentTransform = TryCast(Parent.TransformToAncestor(Owner), Transform)
            If ParentTransform Is Nothing Then Return Result
            Dim Matrix = ParentTransform.Value
            If Matrix.M11 <> 1 OrElse Matrix.M22 <> 1 OrElse Matrix.M12 <> 0 OrElse Matrix.M21 <> 0 Then Return Result
            Result.CanUse = True
            Result.X = Matrix.OffsetX : Result.Y = Matrix.OffsetY
            Return Result
        End Function
    End Class

    Private Shared Function HasPlainGeometry(Element As FrameworkElement, Optional RequireIdentityVisual As Boolean = True) As Boolean
        If Element.FlowDirection <> FlowDirection.LeftToRight Then Return False
        Dim Render = Element.RenderTransform
        If Render IsNot Nothing AndAlso (Not Render.Value.IsIdentity OrElse Render.HasAnimatedProperties) Then Return False
        Dim Layout = Element.LayoutTransform
        If Layout IsNot Nothing AndAlso (Not Layout.Value.IsIdentity OrElse Layout.HasAnimatedProperties) Then Return False
        If Not RequireIdentityVisual Then Return True
        Dim Transform = VisualTreeHelper.GetTransform(Element)
        Return Transform Is Nothing OrElse (Transform.Value.IsIdentity AndAlso Not Transform.HasAnimatedProperties)
    End Function

    Private Shared Function IsOwnedPlaceholder(Type As Type) As Boolean
        Do While Type IsNot Nothing
            If Type Is GetType(MyVirtualizingElement) OrElse (Type.IsGenericType AndAlso Type.GetGenericTypeDefinition() Is GetType(MyVirtualizingElement(Of ))) Then Return True
            Type = Type.BaseType
        Loop
        Return False
    End Function

    Private Shared Function FindParentScrollViewer(d As DependencyObject) As ScrollViewer
        While d IsNot Nothing
            If TypeOf d Is ScrollViewer Then Return CType(d, ScrollViewer)
            d = VisualTreeHelper.GetParent(d)
        End While
        Return Nothing
    End Function

End Class
