Imports System.IO
Imports System.Security.Cryptography
Imports System.Text
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports Newtonsoft.Json.Linq

Public NotInheritable Class UltraProAvatarIdentity
    Public ReadOnly Property Key As String
    Public ReadOnly Property DisplayName As String
    Public ReadOnly Property Provider As String
    Friend ReadOnly Property ProfileId As String
    Public Sub New(AccountKey As String, Caption As String, Kind As String, Optional Profile As String = "")
        Key = AccountKey : DisplayName = Caption : Provider = Kind : ProfileId = Profile
    End Sub
End Class

Public NotInheritable Class UltraProAvatarChangedEventArgs
    Inherits EventArgs
    Public ReadOnly Property Key As String
    Public Sub New(AccountKey As String)
        Key = AccountKey
    End Sub
End Class

''' <summary>只保存启动器头像。角色标识只参与内存哈希，不读取密码或会话令牌。</summary>
Public NotInheritable Class UltraProAvatarStore
    Private Sub New()
    End Sub
    Public Const OutputSize As Integer = 256
    Public Const MaxImportBytes As Long = 10L * 1024 * 1024
    Public Const MaxDimension As Integer = 8192
    Public Const MaxPixels As Long = 24000000
    Private Shared ReadOnly Gate As New Object
    Private NotInheritable Class CachedImage
        Public Stamp As Long
        Public Length As Long
        Public Image As BitmapSource
    End Class
    Private Shared ReadOnly Images As New Dictionary(Of String, CachedImage)(StringComparer.Ordinal)
    Public Shared Event Changed As EventHandler(Of UltraProAvatarChangedEventArgs)

    Public Shared ReadOnly Property RootDirectory As String
        Get
            Return Path.Combine(MeloongCore.Paths.BaseThenName, "Avatars")
        End Get
    End Property
    Private Shared ReadOnly Property IndexPath As String
        Get
            Return Path.Combine(RootDirectory, "avatars.json")
        End Get
    End Property

    Public Shared Function CreateKey(Provider As String, Realm As String, StableId As String) As String
        If String.IsNullOrWhiteSpace(Provider) OrElse String.IsNullOrWhiteSpace(StableId) Then Return Nothing
        Dim Scope = If(Realm, "").Trim().Normalize(NormalizationForm.FormC)
        Dim Address As Uri = Nothing
        If Uri.TryCreate(Scope, UriKind.Absolute, Address) AndAlso (Address.Scheme = "http" OrElse Address.Scheme = "https") Then
            Dim Builder As New UriBuilder(Address) With {.UserName = "", .Password = "", .Query = "", .Fragment = ""}
            Scope = Builder.Uri.GetLeftPart(UriPartial.Path).TrimEnd("/"c)
        Else
            Scope = Scope.ToLowerInvariant()
        End If
        Dim Identity = StableId.Trim().Normalize(NormalizationForm.FormC).ToLowerInvariant()
        Dim Compact = Identity.Replace("-", "")
        If Compact.Length = 32 AndAlso Compact.All(Function(c) Uri.IsHexDigit(c)) Then Identity = Compact
        Dim Input = "pcl-ultra-avatar/v1" & vbLf & Provider.Trim().ToLowerInvariant() & vbLf & Scope & vbLf & Identity
        Using Hash = SHA256.Create()
            Return BitConverter.ToString(Hash.ComputeHash(Encoding.UTF8.GetBytes(Input))).Replace("-", "").ToLowerInvariant()
        End Using
    End Function

    Public Shared Function GetCurrentIdentity() As UltraProAvatarIdentity
        Dim Kind = Settings.Get(Of McLoginType)("LoginType")
        Dim Profile As String = "", Name As String = "", Realm As String = "", Provider As String
        Select Case Kind
            Case McLoginType.Ms
                Provider = "microsoft" : Profile = Settings.Get(Of String)("CacheMsV2Uuid") : Name = Settings.Get(Of String)("CacheMsV2Name")
            Case McLoginType.Auth
                Provider = "authlib" : Profile = Settings.Get(Of String)("CacheAuthUuid") : Name = Settings.Get(Of String)("CacheAuthName")
                Realm = If(McInstanceSelected Is Nothing, Settings.Get(Of String)("CacheAuthServerServer"), Settings.Get(Of String)("VersionServerAuthServer", Instance:=McInstanceSelected))
            Case McLoginType.Nide
                Provider = "nide" : Profile = Settings.Get(Of String)("CacheNideUuid") : Name = Settings.Get(Of String)("CacheNideName")
                Realm = If(McInstanceSelected Is Nothing, Settings.Get(Of String)("CacheNideServer"), Settings.Get(Of String)("VersionServerNide", Instance:=McInstanceSelected))
            Case Else
                Provider = "offline"
                Name = If(Settings.Get(Of String)("LoginLegacyName"), "").Split("¨"c)(0).Trim()
                If (Application.Current Is Nothing OrElse Application.Current.Dispatcher.CheckAccess()) AndAlso FrmLoginLegacy IsNot Nothing Then Name = FrmLoginLegacy.ComboName.Text.Trim()
                Profile = Name
        End Select
        If String.IsNullOrWhiteSpace(Profile) Then Return Nothing
        Return New UltraProAvatarIdentity(CreateKey(Provider, Realm, Profile), If(String.IsNullOrWhiteSpace(Name), "当前游戏角色", Name), Provider, Profile)
    End Function

    Public Shared Function GetCurrentKey() As String
        Return GetCurrentIdentity()?.Key
    End Function

    Private Shared Function ValidKey(Key As String) As Boolean
        Return Key IsNot Nothing AndAlso Key.Length = 64 AndAlso Key.All(Function(c) (c >= "0"c AndAlso c <= "9"c) OrElse (c >= "a"c AndAlso c <= "f"c))
    End Function
    Private Shared Function NewIndex() As JObject
        Dim Result As New JObject
        Result("schema") = 1 : Result("avatars") = New JObject
        Return Result
    End Function
    Private Shared Function ReadIndex() As JObject
        Try
            For Each FileName In {IndexPath, IndexPath & ".bak"}
                If File.Exists(FileName) AndAlso New FileInfo(FileName).Length > 1024 * 1024 Then Return NewIndex()
            Next
            Dim Result = UltraJsonStore.ReadObject(IndexPath)
            If Result.Value(Of Integer?)("schema").GetValueOrDefault(1) <> 1 OrElse Not TypeOf Result("avatars") Is JObject Then Return NewIndex()
            Return Result
        Catch
            Return NewIndex()
        End Try
    End Function
    Private Shared Function ImageName(Index As JObject, Key As String) As String
        Dim Entries = TryCast(Index("avatars"), JObject)
        Dim Entry = If(Entries Is Nothing, Nothing, TryCast(Entries(Key), JObject))
        Dim Token = If(Entry Is Nothing, Nothing, TryCast(Entry("file"), JValue))
        Dim Name As String = If(Token Is Nothing, Nothing, CStr(Token.Value))
        If Name Is Nothing OrElse Name.Length <> 101 OrElse Not Name.StartsWith(Key & ".", StringComparison.Ordinal) OrElse Not Name.EndsWith(".png", StringComparison.Ordinal) Then Return Nothing
        If Not Name.Substring(65, 32).All(Function(c) (c >= "0"c AndAlso c <= "9"c) OrElse (c >= "a"c AndAlso c <= "f"c)) Then Return Nothing
        Return Name
    End Function

    Public Shared Function GetImage(Key As String) As BitmapSource
        If Not ValidKey(Key) Then Return Nothing
        Try
            SyncLock Gate
                Dim Name = ImageName(ReadIndex(), Key)
                If Name Is Nothing Then Return Nothing
                Dim Location = Path.Combine(RootDirectory, Name)
                Dim Info As New FileInfo(Location)
                If Not Info.Exists Then Return Nothing
                Dim Cached As CachedImage = Nothing
                If Images.TryGetValue(Name, Cached) AndAlso Cached.Stamp = Info.LastWriteTimeUtc.Ticks AndAlso Cached.Length = Info.Length Then Return Cached.Image
                Images.Remove(Name)
                Dim Result = LoadImport(Location)
                If Result.PixelWidth <> OutputSize OrElse Result.PixelHeight <> OutputSize Then Return Nothing
                If Images.Count >= 64 Then Images.Clear()
                Images(Name) = New CachedImage With {.Image = Result, .Stamp = Info.LastWriteTimeUtc.Ticks, .Length = Info.Length}
                Return Result
            End SyncLock
        Catch
            Return Nothing
        End Try
    End Function

    Public Shared Function GetCurrentImage() As BitmapSource
        Return If(GetImage(GetCurrentKey()), GetCurrentDefaultImage())
    End Function

    ''' <summary>只组合已载入 MySkin 的脸部缓存；从不启动皮肤加载器或发送请求。</summary>
    Public Shared Function GetCurrentDefaultImage() As BitmapSource
        If Application.Current IsNot Nothing AndAlso Not Application.Current.Dispatcher.CheckAccess() Then Return Nothing
        Try
            Dim Identity = GetCurrentIdentity()
            If Identity Is Nothing Then Return Nothing
            Dim Skin As MySkin = Nothing
            Select Case Settings.Get(Of McLoginType)("LoginType")
                Case McLoginType.Ms : Skin = FrmLoginMsSkin?.Skin
                Case McLoginType.Auth : Skin = FrmLoginAuthSkin?.Skin
                Case McLoginType.Nide : Skin = FrmLoginNideSkin?.Skin
                Case Else : Skin = FrmLoginLegacy?.Skin
            End Select
            If Skin Is Nothing OrElse Skin.Loader Is Nothing OrElse Skin.Loader.State <> LoadState.Finished Then Return Nothing
            Dim SkinId = If(Skin.Loader.Input.Item2, "").Replace("-", "")
            If Identity.Provider <> "offline" AndAlso Not SkinId.Equals(Identity.ProfileId.Replace("-", ""), StringComparison.OrdinalIgnoreCase) Then Return Nothing
            If Identity.Provider = "offline" AndAlso Not If(Skin.Loader.Input.Item1, "").Equals(Identity.DisplayName, StringComparison.OrdinalIgnoreCase) Then Return Nothing
            Dim Face = TryCast(Skin.ImgBack.Source, BitmapSource)
            If Face Is Nothing Then Return Nothing
            Dim Visual As New DrawingVisual
            Using Draw = Visual.RenderOpen()
                Draw.DrawImage(Face, New Rect(18, 18, 220, 220))
                If Skin.ImgFore.Source IsNot Nothing Then Draw.DrawImage(Skin.ImgFore.Source, New Rect(0, 0, OutputSize, OutputSize))
            End Using
            Dim Result As New RenderTargetBitmap(OutputSize, OutputSize, 96, 96, PixelFormats.Pbgra32)
            RenderOptions.SetBitmapScalingMode(Visual, BitmapScalingMode.NearestNeighbor)
            Result.Render(Visual) : Result.Freeze()
            Return Result
        Catch
            Return Nothing
        End Try
    End Function

    Private Shared Sub ValidateSize(Width As Long, Height As Long)
        If Width <= 0 OrElse Height <= 0 OrElse Width > MaxDimension OrElse Height > MaxDimension OrElse Width * Height > MaxPixels Then Throw New InvalidDataException("图片像素过大：每边至多 8192 像素，总计至多 2400 万像素。")
    End Sub
    Private Shared Function Big32(Bytes As Byte(), Offset As Integer) As Long
        Return CLng(Bytes(Offset)) * 16777216L + CLng(Bytes(Offset + 1)) * 65536L + CLng(Bytes(Offset + 2)) * 256L + Bytes(Offset + 3)
    End Function
    Private Shared Sub ValidateHeader(Bytes As Byte())
        If Bytes.Length >= 24 AndAlso Bytes.Take(8).SequenceEqual(New Byte() {137, 80, 78, 71, 13, 10, 26, 10}) Then
            If Encoding.ASCII.GetString(Bytes, 12, 4) <> "IHDR" Then Throw New InvalidDataException("PNG 图片头无效。")
            ValidateSize(Big32(Bytes, 16), Big32(Bytes, 20)) : Return
        End If
        If Bytes.Length >= 4 AndAlso Bytes(0) = 255 AndAlso Bytes(1) = 216 Then
            Dim Position = 2
            Do While Position + 3 < Bytes.Length
                If Bytes(Position) <> 255 Then Exit Do
                Do While Position < Bytes.Length AndAlso Bytes(Position) = 255
                    Position += 1
                Loop
                If Position >= Bytes.Length Then Exit Do
                Dim Marker = CInt(Bytes(Position)) : Position += 1
                If Marker = &HD9 OrElse Marker = &HDA Then Exit Do
                If Marker = &H1 OrElse Marker = &HD8 OrElse (Marker >= &HD0 AndAlso Marker <= &HD7) Then Continue Do
                If Position + 1 >= Bytes.Length Then Exit Do
                Dim Length = CInt(Bytes(Position)) * 256 + Bytes(Position + 1)
                If Length < 2 OrElse Position + Length > Bytes.Length Then Exit Do
                If {&HC0, &HC1, &HC2, &HC3, &HC5, &HC6, &HC7, &HC9, &HCA, &HCB, &HCD, &HCE, &HCF}.Contains(Marker) AndAlso Length >= 8 Then
                    ValidateSize(CInt(Bytes(Position + 5)) * 256 + Bytes(Position + 6), CInt(Bytes(Position + 3)) * 256 + Bytes(Position + 4)) : Return
                End If
                Position += Length
            Loop
        End If
        Throw New InvalidDataException("请选择有效的 PNG 或 JPEG 图片。")
    End Sub

    Public Shared Function LoadImport(FilePath As String) As BitmapSource
        Dim Extension = Path.GetExtension(FilePath).ToLowerInvariant()
        If Not {".png", ".jpg", ".jpeg"}.Contains(Extension) Then Throw New InvalidDataException("仅支持 PNG、JPG 和 JPEG 图片。")
        Dim Bytes As Byte()
        Using Stream As New FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read)
            If Stream.Length <= 0 OrElse Stream.Length > MaxImportBytes Then Throw New InvalidDataException("图片文件必须小于或等于 10 MB。")
            Bytes = New Byte(CInt(Stream.Length) - 1) {}
            Dim Read = 0
            Do While Read < Bytes.Length
                Dim Count = Stream.Read(Bytes, Read, Bytes.Length - Read)
                If Count = 0 Then Throw New InvalidDataException("图片文件读取不完整。")
                Read += Count
            Loop
        End Using
        ValidateHeader(Bytes)
        Try
            Using Memory As New MemoryStream(Bytes, False)
                Dim Decoder = BitmapDecoder.Create(Memory, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad)
                If Decoder.Frames.Count <> 1 Then Throw New InvalidDataException("请选择单帧图片。")
                Dim Result = Decoder.Frames(0)
                ValidateSize(Result.PixelWidth, Result.PixelHeight)
                Result.Freeze() : Return Result
            End Using
        Catch ex As InvalidDataException
            Throw
        Catch ex As Exception
            Throw New InvalidDataException("图片已损坏或无法解码，请换一张 PNG/JPEG 图片。", ex)
        End Try
    End Function

    Public Shared Function CropSquare(Source As BitmapSource, Zoom As Double, OffsetX As Double, OffsetY As Double) As BitmapSource
        If Source Is Nothing Then Throw New ArgumentNullException(NameOf(Source))
        ValidateSize(Source.PixelWidth, Source.PixelHeight)
        Zoom = If(Double.IsNaN(Zoom) OrElse Double.IsInfinity(Zoom), 1, Math.Max(1, Math.Min(4, Zoom)))
        OffsetX = If(Double.IsNaN(OffsetX) OrElse Double.IsInfinity(OffsetX), 0, Math.Max(-1, Math.Min(1, OffsetX)))
        OffsetY = If(Double.IsNaN(OffsetY) OrElse Double.IsInfinity(OffsetY), 0, Math.Max(-1, Math.Min(1, OffsetY)))
        Dim Side = Math.Max(1, CInt(Math.Floor(Math.Min(Source.PixelWidth, Source.PixelHeight) / Zoom)))
        Dim Left = CInt(Math.Floor((Source.PixelWidth - Side) * (OffsetX + 1) / 2))
        Dim Top = CInt(Math.Floor((Source.PixelHeight - Side) * (OffsetY + 1) / 2))
        Dim Cropped As New CroppedBitmap(Source, New Int32Rect(Left, Top, Side, Side))
        Dim Visual As New DrawingVisual
        RenderOptions.SetBitmapScalingMode(Visual, BitmapScalingMode.HighQuality)
        Using Draw = Visual.RenderOpen()
            Draw.DrawImage(Cropped, New Rect(0, 0, OutputSize, OutputSize))
        End Using
        Dim Result As New RenderTargetBitmap(OutputSize, OutputSize, 96, 96, PixelFormats.Pbgra32)
        Result.Render(Visual) : Result.Freeze() : Return Result
    End Function

    Public Shared Sub Save(Key As String, Image As BitmapSource)
        If Not ValidKey(Key) Then Throw New ArgumentException("无效的头像身份。", NameOf(Key))
        Dim Normalized = CropSquare(Image, 1, 0, 0)
        SyncLock Gate
            Directory.CreateDirectory(RootDirectory)
            Dim Name = Key & "." & Guid.NewGuid().ToString("N") & ".png"
            Dim Target = Path.Combine(RootDirectory, Name)
            Dim Temporary = Target & ".tmp"
            Try
                Dim Encoder As New PngBitmapEncoder
                Encoder.Frames.Add(BitmapFrame.Create(Normalized))
                Using Stream As New FileStream(Temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)
                    Encoder.Save(Stream) : Stream.Flush(True)
                End Using
                File.Move(Temporary, Target)
                Dim Index = ReadIndex(), Entry As New JObject
                Entry("file") = Name : Entry("updatedUtc") = Date.UtcNow.ToString("o", Globalization.CultureInfo.InvariantCulture)
                DirectCast(Index("avatars"), JObject)(Key) = Entry
                Try
                    UltraJsonStore.WriteObject(IndexPath, Index)
                Catch
                    File.Delete(Target) : Throw
                End Try
                PruneImages(Key, Name)
            Finally
                If File.Exists(Temporary) Then File.Delete(Temporary)
            End Try
        End SyncLock
        NotifyChanged(Key)
    End Sub

    Public Shared Sub Reset(Key As String)
        If Not ValidKey(Key) Then Throw New ArgumentException("无效的头像身份。", NameOf(Key))
        SyncLock Gate
            Dim Index = ReadIndex()
            DirectCast(Index("avatars"), JObject).Remove(Key)
            UltraJsonStore.WriteObject(IndexPath, Index)
            For Each Image In Directory.EnumerateFiles(RootDirectory, Key & ".*.png")
                Try
                    File.Delete(Image)
                Catch
                End Try
            Next
        End SyncLock
        NotifyChanged(Key)
    End Sub

    Private Shared Sub NotifyChanged(Key As String)
        Try
            RaiseEvent Changed(Nothing, New UltraProAvatarChangedEventArgs(Key))
        Catch
            '存储已成功提交，不让视图的异常把成功保存报告成失败。
            Logger.Warn("本地头像已更新，但某个头像视图未能刷新。")
        End Try
    End Sub

    Private Shared Sub PruneImages(Key As String, Current As String)
        Try
            Dim Previous As String = Nothing
            If File.Exists(IndexPath & ".bak") Then Previous = ImageName(JObject.Parse(File.ReadAllText(IndexPath & ".bak")), Key)
            For Each Image In Directory.EnumerateFiles(RootDirectory, Key & ".*.png")
                Dim Name = Path.GetFileName(Image)
                If Name <> Current AndAlso Name <> Previous Then File.Delete(Image)
            Next
        Catch
            '成功保存的头像不因旧文件回收失败而回滚。
        End Try
    End Sub
End Class
