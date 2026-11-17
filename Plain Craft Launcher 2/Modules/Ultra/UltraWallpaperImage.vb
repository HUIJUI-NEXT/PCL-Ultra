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
            '先读取尺寸，避免默认把很小的图片放大到2560像素。
            Dim Header = BitmapDecoder.Create(Stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None)
            If Header.Frames.Count = 0 Then Throw New InvalidDataException("图片没有可解码帧。")
            Dim Width = Header.Frames(0).PixelWidth
            Dim Height = Header.Frames(0).PixelHeight
            If Width <= 0 OrElse Height <= 0 OrElse CLng(Width) * Height > 100000000L Then Throw New InvalidDataException("壁纸像素尺寸超过安全解码限制。")
            Token.ThrowIfCancellationRequested()
            Stream.Position = 0
            Dim Result As New BitmapImage
            Result.BeginInit()
            Result.CacheOption = BitmapCacheOption.OnLoad
            Result.StreamSource = Stream
            If Width > 2560 OrElse Height > 2560 Then
                If Width >= Height Then
                    Result.DecodePixelWidth = 2560
                Else
                    Result.DecodePixelHeight = 2560
                End If
            End If
            Result.EndInit()
            Token.ThrowIfCancellationRequested()
            Result.Freeze()
            Return Result
        End Using
    End Function
End Class
