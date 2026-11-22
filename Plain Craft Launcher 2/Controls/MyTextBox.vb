Public Class MyTextBox
    Inherits TextBox
    Implements ISettingControl

    '自定义属性

    Public Property HasBackground As Boolean = True
    Public Property ShowValidateResult As Boolean
        Get
            Return CBool(GetValue(ShowValidateResultProperty))
        End Get
        Set(Value As Boolean)
            SetValue(ShowValidateResultProperty, Value)
        End Set
    End Property
    Public Shared ReadOnly ShowValidateResultProperty As DependencyProperty =
        DependencyProperty.Register(NameOf(ShowValidateResult), GetType(Boolean), GetType(MyTextBox),
                                    New PropertyMetadata(True, Sub(Control As MyTextBox, e As DependencyPropertyChangedEventArgs)
                                                                   Control.RefreshValidationPresentation()
                                                               End Sub))
    Public Property CornerRadius As CornerRadius
        Get
            Return GetValue(CornerRadiusProperty)
        End Get
        Set(value As CornerRadius)
            SetValue(CornerRadiusProperty, value)
        End Set
    End Property
    Public Shared ReadOnly CornerRadiusProperty As DependencyProperty =
        DependencyProperty.Register("CornerRadius", GetType(CornerRadius), GetType(MyTextBox), New PropertyMetadata(New CornerRadius(8)))

    '额外控件初始化

    Private ErrorLabel As TextBlock
    Private HintLabel As TextBlock
    Private ErrorVisible As Boolean
    Private ErrorColorActive As Boolean
    Private ReadOnly ValidationAnimationName As String = "MyTextBox Validate " & GetUuid()
    Private MotionSubscribed As Boolean
    Private Sub AttachMotion(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        If Not MotionSubscribed Then
            AddHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
            MotionSubscribed = True
        End If
        '第一次挂载时同步依赖此结果的确认按钮，即使规则结果本身没有变化。
        Dim PreviousResult = ValidateResult
        Validate()
        RefreshValidationPresentation(False)
        RefreshColor() : RefreshTextColor()
        If String.Equals(PreviousResult, ValidateResult, StringComparison.Ordinal) Then RaiseEvent ValidateChanged(Me, EventArgs.Empty)
    End Sub
    Private Sub DetachMotion(sender As Object, e As RoutedEventArgs) Handles Me.Unloaded
        If MotionSubscribed Then RemoveHandler UltraMotion.MotionPreferenceChanged, AddressOf MotionChanged
        MotionSubscribed = False
        AniStop("MyTextBox Color " & Uuid) : AniStop("MyTextBox TextColor " & Uuid) : AniStop(ValidationAnimationName)
    End Sub
    Private Sub MotionChanged(sender As Object, e As EventArgs)
        If Not Dispatcher.CheckAccess() Then
            Dispatcher.BeginInvoke(New Action(Sub() MotionChanged(Me, EventArgs.Empty))) : Return
        End If
        If Not MotionSubscribed Then Return
        RefreshColor() : RefreshTextColor()
        If Not UltraMotion.Enabled Then RefreshValidationPresentation(False)
    End Sub
    Protected Overrides Sub OnTemplateChanged(OldTemplate As ControlTemplate, NewTemplate As ControlTemplate)
        AniStop(ValidationAnimationName)
        ErrorLabel = Nothing
        HintLabel = Nothing
        MyBase.OnTemplateChanged(OldTemplate, NewTemplate)
    End Sub
    Public Overrides Sub OnApplyTemplate()
        MyBase.OnApplyTemplate()
        ErrorLabel = TryCast(GetTemplateChild("labWrong"), TextBlock)
        HintLabel = TryCast(GetTemplateChild("labHint"), TextBlock)
        RefreshHint()
        RefreshValidationPresentation(False)
        RefreshColor()
        RefreshTextColor()
    End Sub

    '事件

    Public Uuid As Integer = GetUuid()
    Public Event ValidateChanged(sender As Object, e As EventArgs)
    Private _ChangedEventList As List(Of RoutedEventHandler)
    Public ReadOnly Property ChangedEventList As List(Of RoutedEventHandler)
        Get
            If _ChangedEventList Is Nothing Then _ChangedEventList = New List(Of RoutedEventHandler)
            Return _ChangedEventList
        End Get
    End Property
    Public Custom Event ValidatedTextChanged As RoutedEventHandler
        AddHandler(value As RoutedEventHandler)
            ChangedEventList.Add(value)
        End AddHandler
        RemoveHandler(value As RoutedEventHandler)
            ChangedEventList.Remove(value)
        End RemoveHandler
        RaiseEvent(sender As Object, e As TextChangedEventArgs)
            For Each handler As RoutedEventHandler In ChangedEventList
                If Not IsNothing(handler) Then handler.Invoke(sender, e)
            Next
        End RaiseEvent
    End Event

    '输入验证

    ''' <summary>
    ''' 输入验证结果。若为空字符串则无错误，否则为第一个错误原因。
    ''' </summary>
    Public Property ValidateResult As String
        Get
            Return GetValue(ValidateResultProperty)
        End Get
        Set(value As String)
            SetValue(ValidateResultProperty, value)
        End Set
    End Property
    Public Shared ReadOnly ValidateResultProperty As DependencyProperty =
        DependencyProperty.Register("ValidateResult", GetType(String), GetType(MyTextBox), New PropertyMetadata("",
        Sub(d As MyTextBox, e As DependencyPropertyChangedEventArgs)
            d.SetValue(IsValidatedPropertyKey, String.IsNullOrEmpty(TryCast(e.NewValue, String)))
            d.RefreshValidationPresentation()
            If d.MotionSubscribed Then d.RaiseValidateChanged()
        End Sub))

    Private Sub RaiseValidateChanged()
        RaiseEvent ValidateChanged(Me, EventArgs.Empty)
    End Sub

    ''' <summary>
    ''' 是否通过了输入验证。
    ''' </summary>
    Public ReadOnly Property IsValidated As Boolean
        Get
            Return GetValue(IsValidatedProperty)
        End Get
    End Property
    Private Shared ReadOnly IsValidatedPropertyKey As DependencyPropertyKey =
        DependencyProperty.RegisterReadOnly("IsValidated", GetType(Boolean), GetType(MyTextBox), New PropertyMetadata(True))
    Public Shared ReadOnly IsValidatedProperty As DependencyProperty = IsValidatedPropertyKey.DependencyProperty

    ''' <summary>
    ''' 输入验证的规则。
    ''' </summary>
    Public Property ValidateRules As ObjectModel.Collection(Of Validate)
        Get
            Return _ValidateRules
        End Get
        Set(Value As ObjectModel.Collection(Of Validate))
            _ValidateRules = If(Value, New ObjectModel.Collection(Of Validate))
            Validate()
        End Set
    End Property
    Private _ValidateRules As New ObjectModel.Collection(Of Validate)
    ''' <summary>
    ''' 进行输入验证。
    ''' </summary>
    Public Sub Validate()
        Dim Result = ModValidate.Validate(Text, ValidateRules)
        If String.Equals(Result, ValidateResult, StringComparison.Ordinal) Then
            '规则结果可能相同，但首次输入仍需显示之前隐藏的错误。
            RefreshValidationPresentation()
        Else
            SetCurrentValue(ValidateResultProperty, Result)
        End If
    End Sub

    ''' <summary>
    ''' 强制显示结果为正常，类似尚未输入过文本的状态。不影响实际的检查结果。
    ''' </summary>
    Public Sub ForceShowAsSuccess()
        IsTextChanged = False
        RefreshValidationPresentation()
    End Sub
    Private Sub RefreshValidationPresentation(Optional AllowAnimation As Boolean = True)
        Dim InvalidInput = Not IsValidated AndAlso IsTextChanged
        If InvalidInput <> ErrorColorActive Then
            ErrorColorActive = InvalidInput
            RefreshColor()
        End If
        Dim Label = ErrorLabel
        If Label Is Nothing Then Return 'OnApplyTemplate 将当前状态直接同步到新模板。
        Dim ShowError = InvalidInput AndAlso ShowValidateResult
        If ShowError AndAlso Label.Text <> ValidateResult Then Label.Text = ValidateResult
        If AllowAnimation AndAlso ErrorVisible = ShowError Then Return
        ErrorVisible = ShowError

        Dim Height = If(ShowError, 21.0, 0.0), Opacity = If(ShowError, 1.0, 0.0)
        If AllowAnimation AndAlso IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled Then
            If ShowError Then Label.Visibility = Visibility.Visible
            Dim Duration = CInt(UltraMotion.Duration(150).TotalMilliseconds)
            Dim Motion = New List(Of AniData) From {
                AaOpacity(Label, Opacity - Label.Opacity, Duration),
                AaHeight(Label, Height - Label.Height, Duration,, New AniEaseOutFluent)
            }
            If Not ShowError Then Motion.Add(AaCode(Sub() Label.Visibility = Visibility.Collapsed,, True))
            AniStart(Motion, ValidationAnimationName)
        Else
            AniStop(ValidationAnimationName)
            Label.Visibility = If(ShowError, Visibility.Visible, Visibility.Collapsed)
            Label.Height = Height
            Label.Opacity = Opacity
        End If
    End Sub

    '提示文本

    ''' <summary>
    ''' 是否已经由用户输入过文本，若尚未输入过，则不显示输入检查的失败。
    ''' </summary>
    Private IsTextChanged As Boolean = False
    Public Property HintText As String
        Get
            Return GetValue(HintTextProperty)
        End Get
        Set(value As String)
            SetValue(HintTextProperty, value)
        End Set
    End Property
    Public Shared ReadOnly HintTextProperty As DependencyProperty =
        DependencyProperty.Register("HintText", GetType(String), GetType(MyTextBox), New PropertyMetadata("",
        Sub(t As MyTextBox, e As DependencyPropertyChangedEventArgs)
            t.RefreshHint()
        End Sub))
    Private Sub RefreshHint()
        If HintLabel IsNot Nothing Then HintLabel.Text = If(Text = "", HintText, "")
    End Sub
    Private Sub MyTextBox_TextChanged(sender As MyTextBox, e As TextChangedEventArgs) Handles Me.TextChanged
        Try
            '改变提示文本
            RefreshHint()
            '改变输入记录
            IsTextChanged = IsLoaded
            '进行输入验证
            Validate()
            If Not IsValidated Then Return
            '改变文本
            RaiseEvent ValidatedTextChanged(sender, e)
        Catch ex As Exception
            Logger.Error(ex, "进行输入验证时出错")
        End Try
    End Sub

    '颜色

    Private Sub RefreshColor() Handles Me.IsEnabledChanged, Me.MouseEnter, Me.MouseLeave, Me.GotFocus, Me.LostFocus
        Try
            '不对 ComboBox 从属进行动画
            If TemplatedParent IsNot Nothing AndAlso TypeOf TemplatedParent Is MyComboBox Then Return
            '判断当前颜色
            Dim ForeColorName As String, BackColorName As String
            Dim AnimationTime As Integer
            If IsEnabled Then
                If IsValidated OrElse Not IsTextChanged Then
                    If IsFocused Then
                        ForeColorName = "UltraProBrushAccent"
                        BackColorName = "UltraProBrushSurfaceRaised"
                        AnimationTime = 10
                    ElseIf IsMouseOver Then
                        ForeColorName = "UltraProBrushAccent"
                        BackColorName = "UltraProBrushSurfaceRaised"
                        AnimationTime = 100
                    Else '未选中
                        ForeColorName = "UltraProBrushBorder"
                        BackColorName = "UltraProBrushSurfaceRaised"
                        AnimationTime = 100
                    End If
                Else
                    ForeColorName = "ColorBrushRedLight"
                    BackColorName = "ColorBrushRedBack"
                    AnimationTime = 200
                End If
            Else
                ForeColorName = "UltraProBrushBorder"
                BackColorName = "UltraProBrushSurface"
                AnimationTime = 200
            End If
            If Not HasBackground Then BackColorName = "ColorBrushTransparent"
            '触发颜色动画
            If IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled Then '防止默认属性变更触发动画
                '有动画
                AniStart({
                         AaColor(Me, BorderBrushProperty, ForeColorName, AnimationTime),
                         AaColor(Me, BackgroundProperty, BackColorName, AnimationTime)
                     }, "MyTextBox Color " & Uuid)
            Else
                '无动画
                AniStop("MyTextBox Color " & Uuid)
                SetResourceReference(BorderBrushProperty, ForeColorName)
                SetResourceReference(BackgroundProperty, BackColorName)
            End If

        Catch ex As Exception
            Logger.Warn(ex, "文本框颜色改变出错")
        End Try
    End Sub
    Private Sub RefreshTextColor() Handles Me.IsEnabledChanged
        Dim Resource = If(IsEnabled, "UltraProBrushText", "UltraProBrushMuted")
        SetResourceReference(CaretBrushProperty, "UltraProBrushAccent")
        If IsLoaded AndAlso AniControlEnabled = 0 AndAlso UltraMotion.Enabled AndAlso Not Text = "" Then
            '有动画
            AniStart({AaColor(Me, ForegroundProperty, Resource, 120)}, "MyTextBox TextColor " & Uuid)
        Else
            '无动画
            AniStop("MyTextBox TextColor " & Uuid)
            SetResourceReference(ForegroundProperty, Resource)
        End If
    End Sub

    '在按下回车时触发自定义事件
    Private Sub MyTextBox_KeyUp(sender As Object, e As KeyEventArgs) Handles Me.KeyUp
        If e.Key = Key.Enter Then RaiseCustomEvent()
    End Sub

#Region "设置"

    Private Sub RefreshSetting(NewValue As String) Implements ISettingControl.RefreshSetting
        Text = NewValue
    End Sub

    Private Function GetCurrentSetting() As String Implements ISettingControl.GetCurrentSetting
        Return Text
    End Function

    Private Sub SaveSetting() Handles Me.ValidatedTextChanged
        SettingService.SaveSetting(Me)
    End Sub

#End Region

End Class
