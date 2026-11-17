Imports System.IO
Imports System.Drawing.Imaging
Imports System.Windows.Media.Imaging

''' <summary>后台解码GIF，GDI+合成帧后转冻结WPF图像；限制内存和帧数。</summary>
Public NotInheritable Class UltraGifFrames
    Public ReadOnly Frames As New List(Of BitmapSource)
    Public ReadOnly Delays As New List(Of Integer)

    Public Shared Function Load(FilePath As String, Token As Threading.CancellationToken) As UltraGifFrames
        Dim Result As New UltraGifFrames
        Using Stream As New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
            If Stream.Length > 64L * 1024 * 1024 Then Throw New InvalidDataException("GIF 文件超过64 MiB限制。")
            Using Image = System.Drawing.Image.FromStream(Stream, True, True)
                Dim Dimension As New FrameDimension(Image.FrameDimensionsList(0))
                Dim Count = Image.GetFrameCount(Dimension)
                If Count > 600 OrElse CLng(Image.Width) * Image.Height * 4 * Count > 128L * 1024 * 1024 Then Throw New InvalidDataException("GIF解码后超过128 MiB或600帧限制，请改用MP4。")
                Dim DelayBytes As Byte() = Nothing
                If Image.PropertyIdList.Contains(&H5100) Then DelayBytes = Image.GetPropertyItem(&H5100).Value
                For i = 0 To Count - 1
                    Token.ThrowIfCancellationRequested()
                    Image.SelectActiveFrame(Dimension, i)
                    Using Bitmap As New System.Drawing.Bitmap(Image.Width, Image.Height, PixelFormat.Format32bppArgb)
                        Using Graphics = System.Drawing.Graphics.FromImage(Bitmap)
                            Graphics.Clear(System.Drawing.Color.Transparent)
                            Graphics.DrawImage(Image, 0, 0, Image.Width, Image.Height)
                        End Using
                        Using Buffer As New MemoryStream
                            Bitmap.Save(Buffer, ImageFormat.Png)
                            Buffer.Position = 0
                            Dim Frame As New BitmapImage
                            Frame.BeginInit()
                            Frame.CacheOption = BitmapCacheOption.OnLoad
                            Frame.StreamSource = Buffer
                            Frame.EndInit()
                            Frame.Freeze()
                            Result.Frames.Add(Frame)
                        End Using
                    End Using
                    Dim Delay = If(DelayBytes IsNot Nothing AndAlso DelayBytes.Length >= (i + 1) * 4, BitConverter.ToInt32(DelayBytes, i * 4), 10)
                    Result.Delays.Add(CInt(Math.Max(20L, Math.Min(60000L, CLng(Delay) * 10))))
                Next
            End Using
        End Using
        Return Result
    End Function
End Class
