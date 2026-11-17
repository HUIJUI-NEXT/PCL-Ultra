Imports System.IO
Imports System.Windows.Media
Imports System.Windows.Media.Imaging

''' <summary>WIC GIF局部帧合成，处理透明像素与disposal 0-3；冻结全画布快照。</summary>
Public NotInheritable Class UltraGifFrames
    Public ReadOnly Frames As New List(Of BitmapSource)
    Public ReadOnly Delays As New List(Of Integer)

    Public Shared Sub ValidateBudget(Width As Integer, Height As Integer, Count As Integer)
        If Width <= 0 OrElse Height <= 0 OrElse Count <= 0 Then Throw New InvalidDataException("GIF尺寸或帧数无效。")
        If Count > 120 OrElse Width > 2560 OrElse Height > 2560 Then Throw New InvalidDataException("GIF超过120帧或2560像素边长限制，请改用MP4。")
        Dim PeakEstimate As Long = CLng(Width) * Height * 12L * Count
        If PeakEstimate > 64L * 1024 * 1024 Then Throw New InvalidDataException("GIF预计解码预算超过64 MiB，请改用MP4。")
    End Sub

    Private Shared Function MetadataInteger(Metadata As BitmapMetadata, Query As String, DefaultValue As Integer) As Integer
        If Metadata Is Nothing Then Return DefaultValue
        Try
            Dim Value = Metadata.GetQuery(Query)
            If Value Is Nothing Then Return DefaultValue
            Return Convert.ToInt32(Value, Globalization.CultureInfo.InvariantCulture)
        Catch
            Return DefaultValue
        End Try
    End Function

    Private Shared Function ToBgra(Frame As BitmapSource) As Byte()
        Dim Converted As New FormatConvertedBitmap(Frame, PixelFormats.Bgra32, Nothing, 0)
        Dim Pixels(CInt(CLng(Converted.PixelWidth) * Converted.PixelHeight * 4) - 1) As Byte
        Converted.CopyPixels(Pixels, Converted.PixelWidth * 4, 0)
        Return Pixels
    End Function

    Private Shared Sub Blend(Destination As Byte(), Source As Byte(), DestX As Integer, DestY As Integer, SrcWidth As Integer, SrcHeight As Integer, CanvasWidth As Integer, CanvasHeight As Integer)
        Dim Left As Integer = Math.Max(0, DestX), Top As Integer = Math.Max(0, DestY)
        Dim Right As Integer = Math.Min(CanvasWidth, DestX + SrcWidth), Bottom As Integer = Math.Min(CanvasHeight, DestY + SrcHeight)
        If Right <= Left OrElse Bottom <= Top Then Return
        For Y As Integer = Top To Bottom - 1
            For X As Integer = Left To Right - 1
                Dim S As Integer = ((Y - DestY) * SrcWidth + (X - DestX)) * 4
                Dim D As Integer = (Y * CanvasWidth + X) * 4
                Dim A As Integer = Source(S + 3)
                If A = 0 Then Continue For
                If A = 255 Then
                    Buffer.BlockCopy(Source, S, Destination, D, 4)
                Else
                    Dim Inv As Integer = 255 - A
                    Dim OutA As Integer = A + (Destination(D + 3) * Inv + 127) \ 255
                    For C As Integer = 0 To 2
                        Dim Premultiplied As Integer = Source(S + C) * A + (Destination(D + C) * Destination(D + 3) * Inv + 127) \ 255
                        Destination(D + C) = CByte(Math.Min(255, (Premultiplied + OutA \ 2) \ Math.Max(1, OutA)))
                    Next
                    Destination(D + 3) = CByte(OutA)
                End If
            Next
        Next
    End Sub

    Private Shared Sub SkipBytes(Input As Stream, Count As Integer)
        If Count < 0 OrElse Input.Length - Input.Position < Count Then Throw New InvalidDataException("GIF数据块被截断。")
        Input.Position += Count
    End Sub

    Private Shared Sub SkipSubBlocks(Input As Stream, Token As Threading.CancellationToken)
        Do
            Token.ThrowIfCancellationRequested()
            Dim Size = Input.ReadByte()
            If Size < 0 Then Throw New InvalidDataException("GIF数据块未结束。")
            If Size = 0 Then Return
            SkipBytes(Input, Size)
        Loop
    End Sub

    '仅扫描容器，不调用WIC、不解压像素；先检查完整帧数和局部帧预算。
    Private Shared Function Preflight(Input As Stream, Header As Byte(), Width As Integer, Height As Integer, Token As Threading.CancellationToken) As Integer
        Input.Position = 13
        If (Header(10) And &H80) <> 0 Then SkipBytes(Input, 3 * (1 << ((Header(10) And 7) + 1)))
        Dim Count As Integer = 0
        Do
            Token.ThrowIfCancellationRequested()
            Select Case Input.ReadByte()
                Case &H3B
                    If Count = 0 Then Throw New InvalidDataException("GIF没有图像帧。")
                    Return Count
                Case &H21
                    If Input.ReadByte() < 0 Then Throw New InvalidDataException("GIF扩展块被截断。")
                    SkipSubBlocks(Input, Token)
                Case &H2C
                    Dim Descriptor(8) As Byte
                    If Input.Read(Descriptor, 0, 9) <> 9 Then Throw New InvalidDataException("GIF图像描述被截断。")
                    Dim Left = CInt(Descriptor(0)) Or (CInt(Descriptor(1)) << 8)
                    Dim Top = CInt(Descriptor(2)) Or (CInt(Descriptor(3)) << 8)
                    Dim FrameWidth = CInt(Descriptor(4)) Or (CInt(Descriptor(5)) << 8)
                    Dim FrameHeight = CInt(Descriptor(6)) Or (CInt(Descriptor(7)) << 8)
                    If FrameWidth <= 0 OrElse FrameHeight <= 0 OrElse Left + FrameWidth > Width OrElse Top + FrameHeight > Height Then Throw New InvalidDataException("GIF局部帧超出逻辑画布。")
                    Count += 1
                    ValidateBudget(Width, Height, Count)
                    If (Descriptor(8) And &H80) <> 0 Then SkipBytes(Input, 3 * (1 << ((Descriptor(8) And 7) + 1)))
                    Dim CodeSize = Input.ReadByte()
                    If CodeSize < 2 OrElse CodeSize > 8 Then Throw New InvalidDataException("GIF像素编码参数无效。")
                    SkipSubBlocks(Input, Token)
                Case Else
                    Throw New InvalidDataException("GIF容器不完整或包含无效数据块。")
            End Select
        Loop
    End Function

    Public Shared Function Load(FilePath As String, Token As Threading.CancellationToken) As UltraGifFrames
        Dim Result As New UltraGifFrames
        Using Stream As New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
            If Stream.Length > 64L * 1024 * 1024 Then Throw New InvalidDataException("GIF 文件超过64 MiB限制。")
            Dim Header(12) As Byte
            If Stream.Read(Header, 0, Header.Length) <> Header.Length Then Throw New InvalidDataException("GIF文件头不完整。")
            Dim Signature = System.Text.Encoding.ASCII.GetString(Header, 0, 6)
            If Signature <> "GIF87a" AndAlso Signature <> "GIF89a" Then Throw New InvalidDataException("不是有效的GIF文件。")
            Dim LogicalWidth As Integer = CInt(Header(6)) Or (CInt(Header(7)) << 8)
            Dim LogicalHeight As Integer = CInt(Header(8)) Or (CInt(Header(9)) << 8)
            ValidateBudget(LogicalWidth, LogicalHeight, 1)
            Dim ExpectedCount = Preflight(Stream, Header, LogicalWidth, LogicalHeight, Token)
            Token.ThrowIfCancellationRequested()
            Dim Background(3) As Byte
            Dim BackgroundIndex As Integer = Header(11)
            If (Header(10) And &H80) <> 0 Then
                Stream.Position = 13 + BackgroundIndex * 3
                Dim Red = Stream.ReadByte(), Green = Stream.ReadByte(), Blue = Stream.ReadByte()
                If Blue < 0 Then Throw New InvalidDataException("GIF调色板不完整。")
                Background = New Byte() {CByte(Blue), CByte(Green), CByte(Red), 255}
            End If
            Stream.Position = 0
            Dim Decoder = GifBitmapDecoder.Create(Stream, BitmapCreateOptions.PreservePixelFormat Or BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad)
            Dim Count = Decoder.Frames.Count
            If Count = 0 Then Throw New InvalidDataException("GIF没有可显示帧。")
            Dim CanvasWidth = LogicalWidth
            Dim CanvasHeight = LogicalHeight
            ValidateBudget(CanvasWidth, CanvasHeight, Count)
            Dim FirstMetadata = TryCast(Decoder.Frames(0).Metadata, BitmapMetadata)
            If MetadataInteger(FirstMetadata, "/grctlext/TransparencyFlag", 0) <> 0 AndAlso MetadataInteger(FirstMetadata, "/grctlext/TransparentColorIndex", -1) = BackgroundIndex Then Background = New Byte(3) {}
            Dim Canvas(CInt(CLng(CanvasWidth) * CanvasHeight * 4) - 1) As Byte
            For P As Integer = 0 To Canvas.Length - 1 Step 4
                Buffer.BlockCopy(Background, 0, Canvas, P, 4)
            Next
            Dim PreviousDispose As Integer = 0
            Dim PreviousRect As New Int32Rect(0, 0, 0, 0)
            Dim PreviousRestore As Byte() = Nothing
            For i As Integer = 0 To Count - 1
                Token.ThrowIfCancellationRequested()
                '前一帧 disposal 在当前帧绘制前应用。
                Select Case PreviousDispose
                    Case 2
                        For Y As Integer = Math.Max(0, PreviousRect.Y) To Math.Min(CanvasHeight, PreviousRect.Y + PreviousRect.Height) - 1
                            For X As Integer = Math.Max(0, PreviousRect.X) To Math.Min(CanvasWidth, PreviousRect.X + PreviousRect.Width) - 1
                                Dim P = (Y * CanvasWidth + X) * 4
                                Buffer.BlockCopy(Background, 0, Canvas, P, 4)
                            Next
                        Next
                    Case 3
                        If PreviousRestore IsNot Nothing AndAlso PreviousRestore.Length = Canvas.Length Then Buffer.BlockCopy(PreviousRestore, 0, Canvas, 0, Canvas.Length)
                End Select
                Dim Frame = Decoder.Frames(i)
                Dim Metadata = TryCast(Frame.Metadata, BitmapMetadata)
                Dim Left = MetadataInteger(Metadata, "/imgdesc/Left", 0)
                Dim Top = MetadataInteger(Metadata, "/imgdesc/Top", 0)
                Dim Width = MetadataInteger(Metadata, "/imgdesc/Width", Frame.PixelWidth)
                Dim Height = MetadataInteger(Metadata, "/imgdesc/Height", Frame.PixelHeight)
                Dim Disposal = MetadataInteger(Metadata, "/grctlext/Disposal", 0)
                Dim Delay = MetadataInteger(Metadata, "/grctlext/Delay", 10)
                If Left < 0 OrElse Top < 0 OrElse Width <= 0 OrElse Height <= 0 OrElse CLng(Left) + Width > CanvasWidth OrElse CLng(Top) + Height > CanvasHeight Then Throw New InvalidDataException("GIF局部帧超出逻辑画布。")
                ValidateBudget(Frame.PixelWidth, Frame.PixelHeight, 1)
                Dim Restore = If(Disposal = 3, DirectCast(Canvas.Clone(), Byte()), Nothing)
                Dim Pixels = ToBgra(Frame)
                If Frame.PixelWidth <> Width OrElse Frame.PixelHeight <> Height Then
                    '部分WIC codec返回逻辑全画布合成帧，此时保持其完整画面，不重复裁剪。
                    If Frame.PixelWidth = CanvasWidth AndAlso Frame.PixelHeight = CanvasHeight Then
                        Canvas = Pixels
                    Else
                        Width = Frame.PixelWidth : Height = Frame.PixelHeight
                        Blend(Canvas, Pixels, Left, Top, Width, Height, CanvasWidth, CanvasHeight)
                    End If
                Else
                    Blend(Canvas, Pixels, Left, Top, Width, Height, CanvasWidth, CanvasHeight)
                End If
                Dim Snapshot = BitmapSource.Create(CanvasWidth, CanvasHeight, 96, 96, PixelFormats.Bgra32, Nothing, DirectCast(Canvas.Clone(), Byte()), CanvasWidth * 4)
                Snapshot.Freeze()
                Result.Frames.Add(Snapshot)
                Result.Delays.Add(CInt(Math.Max(20L, Math.Min(60000L, CLng(Delay) * 10))))
                PreviousDispose = Disposal
                PreviousRect = New Int32Rect(Left, Top, Width, Height)
                PreviousRestore = Restore
            Next
        End Using
        Return Result
    End Function
End Class
