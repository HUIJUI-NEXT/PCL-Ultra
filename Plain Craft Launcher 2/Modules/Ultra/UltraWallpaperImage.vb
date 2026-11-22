Imports System.IO
Imports System.Threading
Imports System.Windows.Media.Imaging

''' <summary>仅解码本地静态图，在后台创建可跨线程传递的冻结图像。</summary>
Public NotInheritable Class UltraWallpaperImage
    Private Sub New()
    End Sub

    Public Shared Function Load(FilePath As String, Token As CancellationToken) As BitmapSource
        Token.ThrowIfCancellationRequested()
        Using Stream As New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
            If Stream.Length > 64L * 1024 * 1024 Then Throw New InvalidDataException("静态壁纸超过64 MiB限制。")
            '先读取尺寸，避免默认把很小的图片放大到解码尺寸。
            Dim Header = BitmapDecoder.Create(Stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None)
            If Header.Frames.Count = 0 Then Throw New InvalidDataException("图片没有可解码帧。")
            Dim Width = Header.Frames(0).PixelWidth
            Dim Height = Header.Frames(0).PixelHeight
            If Width <= 0 OrElse Height <= 0 OrElse CLng(Width) * Height > 120000000L Then Throw New InvalidDataException("壁纸像素尺寸超过安全解码限制。")
            Dim Orientation As Integer = 1
            Dim Metadata = TryCast(Header.Frames(0).Metadata, BitmapMetadata)
            If Metadata IsNot Nothing Then
                For Each Query In {"/app1/ifd/{ushort=274}", "/ifd/{ushort=274}"}
                    Try
                        Dim Value = Metadata.GetQuery(Query)
                        If Value IsNot Nothing Then Orientation = Convert.ToInt32(Value) : Exit For
                    Catch ex As NotSupportedException
                        'PNGなど、EXIFを持たない形式では既定方向を使う。
                    End Try
                Next
            End If
            Token.ThrowIfCancellationRequested()
            Stream.Position = 0
            Dim Result As New BitmapImage
            Result.BeginInit()
            Result.CacheOption = BitmapCacheOption.OnLoad
            Result.StreamSource = Stream
            '默认按原始分辨率解码；仅在像素总量超过 4000 万时等比缩小，兼顾原画质与大图内存。
            Const MaxPixels As Long = 40000000L
            If CLng(Width) * Height > MaxPixels Then
                Dim Ratio = Math.Sqrt(MaxPixels / (CDbl(Width) * Height))
                Result.DecodePixelWidth = Math.Max(1, CInt(Math.Round(Width * Ratio)))
            End If
            Result.EndInit()
            Token.ThrowIfCancellationRequested()
            Result.Freeze()
            Dim Transform As System.Windows.Media.Matrix
            Select Case Orientation
                Case 2 : Transform = New System.Windows.Media.Matrix(-1, 0, 0, 1, 0, 0)
                Case 3 : Transform = New System.Windows.Media.Matrix(-1, 0, 0, -1, 0, 0)
                Case 4 : Transform = New System.Windows.Media.Matrix(1, 0, 0, -1, 0, 0)
                Case 5 : Transform = New System.Windows.Media.Matrix(0, 1, 1, 0, 0, 0)
                Case 6 : Transform = New System.Windows.Media.Matrix(0, 1, -1, 0, 0, 0)
                Case 7 : Transform = New System.Windows.Media.Matrix(0, -1, -1, 0, 0, 0)
                Case 8 : Transform = New System.Windows.Media.Matrix(0, -1, 1, 0, 0, 0)
                Case Else : Return Result
            End Select
            Dim Oriented As New TransformedBitmap(Result, New System.Windows.Media.MatrixTransform(Transform))
            Oriented.Freeze()
            Return Oriented
        End Using
    End Function
End Class
