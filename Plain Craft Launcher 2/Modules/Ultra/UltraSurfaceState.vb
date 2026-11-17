Imports System.ComponentModel

''' <summary>让共享材质笔刷保持可更新，WPF不能冻结带绑定的笔刷。</summary>
Public NotInheritable Class UltraSurfaceState
    Implements INotifyPropertyChanged
    Private CurrentValue As Double = 0.94
    Public Property Value As Double
        Get
            Return CurrentValue
        End Get
        Set(NewValue As Double)
            If CurrentValue = NewValue Then Return
            CurrentValue = NewValue
            RaiseEvent PropertyChanged(Me, New PropertyChangedEventArgs(NameOf(Value)))
        End Set
    End Property
    Public Event PropertyChanged As PropertyChangedEventHandler Implements INotifyPropertyChanged.PropertyChanged
End Class
