Imports System
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Imaging
Imports MeloongCore
Imports Newtonsoft.Json.Linq
Imports PCL

Module ProAvatarTest
    Private Count As Integer
    Private ReadOnly Flags As BindingFlags = BindingFlags.Instance Or BindingFlags.NonPublic Or BindingFlags.Public
    Private Sub Check(Value As Boolean, Message As String)
        If Not Value Then Throw New Exception(Message)
        Count += 1
    End Sub
    Private Sub Reject(Action As Action, Message As String)
        Dim Rejected As Boolean
        Try
            Action()
        Catch
            Rejected = True
        End Try
        Check(Rejected, Message)
    End Sub
    Private Function Fixture() As BitmapSource
        Dim Visual As New DrawingVisual
        Using Draw = Visual.RenderOpen()
            Draw.DrawRectangle(Brushes.Red, Nothing, New Rect(0, 0, 100, 100))
            Draw.DrawRectangle(Brushes.Blue, Nothing, New Rect(100, 0, 100, 100))
        End Using
        Dim Result As New RenderTargetBitmap(200, 100, 96, 96, PixelFormats.Pbgra32)
        Result.Render(Visual) : Result.Freeze() : Return Result
    End Function
    Private Function PortraitFixture() As BitmapSource
        Dim Visual As New DrawingVisual
        Using Draw = Visual.RenderOpen()
            Draw.DrawRectangle(New LinearGradientBrush(Color.FromRgb(29, 81, 111), Color.FromRgb(33, 163, 163), 45), Nothing, New Rect(0, 0, 256, 256))
            Draw.DrawEllipse(New SolidColorBrush(Color.FromRgb(222, 242, 240)), Nothing, New Point(128, 100), 42, 46)
            Draw.DrawEllipse(New SolidColorBrush(Color.FromRgb(222, 242, 240)), Nothing, New Point(128, 245), 90, 90)
        End Using
        Dim Result As New RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32)
        Result.Render(Visual) : Result.Freeze() : Return Result
    End Function
    Private Sub WriteImage(Image As BitmapSource, FilePath As String, Optional Jpeg As Boolean = False)
        Dim Encoder As BitmapEncoder = If(Jpeg, DirectCast(New JpegBitmapEncoder, BitmapEncoder), New PngBitmapEncoder)
        Encoder.Frames.Add(BitmapFrame.Create(Image))
        Using Stream = File.Create(FilePath)
            Encoder.Save(Stream)
        End Using
    End Sub
    Private Function Pixel(Image As BitmapSource) As Color
        Dim Normalized As New FormatConvertedBitmap(Image, PixelFormats.Bgra32, Nothing, 0)
        Dim Bytes(3) As Byte
        Normalized.CopyPixels(New Int32Rect(128, 128, 1, 1), Bytes, 4, 0)
        Return Color.FromArgb(Bytes(3), Bytes(2), Bytes(1), Bytes(0))
    End Function
    Private Sub RenderEditor(Editor As UltraProAvatarEditor, Output As String)
        Dim Content = DirectCast(Editor.Content, FrameworkElement)
        Content.Measure(New Size(620, 690)) : Content.Arrange(New Rect(0, 0, 620, 690)) : Content.UpdateLayout()
        Check(Content.DesiredSize.Width <= 621 AndAlso Content.DesiredSize.Height <= 691, "Avatar editor content overflow")
        Dim Bitmap As New RenderTargetBitmap(620, 690, 96, 96, PixelFormats.Pbgra32)
        Bitmap.Render(Content)
        Dim Visual As New DrawingVisual
        Using Draw = Visual.RenderOpen()
            Draw.DrawRectangle(DirectCast(System.Windows.Application.Current.Resources("UltraProBrushCanvas"), Brush), Nothing, New Rect(0, 0, 620, 690))
            Draw.DrawImage(Bitmap, New Rect(0, 0, 620, 690))
        End Using
        Dim Composite As New RenderTargetBitmap(620, 690, 96, 96, PixelFormats.Pbgra32)
        Composite.Render(Visual) : WriteImage(Composite, Output)
    End Sub
    <STAThread>
    Sub Main(Args As String())
        Try
            MeloongCore.Main.Init("PCL-Pro-Avatar-Isolated")
            ConfigProviders.Default = New JsonConfigProvider(Path.Combine(Paths.BaseThenName, "core-config.json"))
            For Each Entry In Settings.Entries.Values
                If Entry.Source = Settings.Sources.Instance Then Continue For
                Entry.Source = Settings.Sources.Normal : Entry.Encrypted = False : Entry.OnChanged = Nothing
                Entry.Set(Entry.DefaultValue, Nothing)
            Next
            Settings.Entries("SystemSystemCache").Set(Path.Combine(Paths.Base, "isolated-cache"), Nothing)
            Dim App = DirectCast(Activator.CreateInstance(GetType(PCL.Application), True), PCL.Application)
            App.InitializeComponent() : UltraMotion.ReducedMotion = True : UltraAppearance.ApplyResources()
            Check(Path.GetFullPath(UltraProAvatarStore.RootDirectory).StartsWith(Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), StringComparison.OrdinalIgnoreCase), "Avatar storage escaped isolated copy")
            Dim KeyA = UltraProAvatarStore.CreateKey("authlib", "https://EXAMPLE.invalid/api/", "00112233-4455-6677-8899-AABBCCDDEEFF")
            Dim KeyB = UltraProAvatarStore.CreateKey("authlib", "https://other.invalid/api", "00112233445566778899aabbccddeeff")
            Check(KeyA = UltraProAvatarStore.CreateKey("AUTHLIB", "https://example.invalid/api", "00112233445566778899aabbccddeeff"), "Stable identity normalization failed")
            Check(KeyA <> KeyB, "Identical UUIDs on different identity servers collided")
            Check(KeyA.Length = 64 AndAlso KeyA.All(Function(c) Uri.IsHexDigit(c)), "Storage key was not a SHA256 hash")
            Check(UltraProAvatarStore.CreateKey("offline", "", " FixtureRole ") = UltraProAvatarStore.CreateKey("offline", "", "fixturerole"), "Offline role normalization failed")
            Check(UltraProAvatarStore.CreateKey("offline", "", "") Is Nothing, "Empty identity was accepted")
            Check(UltraProAvatarStore.GetImage("..\escape") Is Nothing, "Invalid image key was not rejected")
            Reject(Sub() UltraProAvatarStore.Reset("..\escape"), "Invalid reset key was accepted")
            Dim Input = Path.Combine(Paths.Base, "fixture.png"), Jpeg = Path.Combine(Paths.Base, "fixture.jpg")
            WriteImage(Fixture(), Input) : WriteImage(Fixture(), Jpeg, True)
            Dim Loaded = UltraProAvatarStore.LoadImport(Input)
            Check(Loaded.IsFrozen AndAlso Loaded.PixelWidth = 200, "Import was not loaded and frozen")
            Using LockTest As New FileStream(Input, FileMode.Open, FileAccess.ReadWrite, FileShare.None)
                Check(LockTest.CanWrite, "Imported image kept its source file locked")
            End Using
            Check(UltraProAvatarStore.LoadImport(Jpeg).PixelHeight = 100, "JPEG import failed")
            Dim Left = UltraProAvatarStore.CropSquare(Loaded, 2, -1, 0), Right = UltraProAvatarStore.CropSquare(Loaded, 2, 1, 0)
            Check(Left.PixelWidth = 256 AndAlso Left.PixelHeight = 256 AndAlso Left.IsFrozen, "Canonical avatar size or thread safety incorrect")
            Check(Pixel(Left).R > 240 AndAlso Pixel(Right).B > 240, "Pan/zoom crop selected wrong image region")
            Check(UltraProAvatarStore.CropSquare(Loaded, Double.NaN, Double.PositiveInfinity, Double.NaN).PixelWidth = 256, "Non-finite crop parameters were not normalized")
            Dim TooLarge = Path.Combine(Paths.Base, "too-large.png")
            Using Stream = File.Create(TooLarge)
                Stream.SetLength(UltraProAvatarStore.MaxImportBytes + 1)
            End Using
            Reject(Sub() UltraProAvatarStore.LoadImport(TooLarge), "Oversized file was accepted")
            Dim HugeHeader = New Byte() {137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82, 0, 0, 32, 1, 0, 0, 0, 1}
            Dim Huge = Path.Combine(Paths.Base, "huge-dimensions.png") : File.WriteAllBytes(Huge, HugeHeader)
            Reject(Sub() UltraProAvatarStore.LoadImport(Huge), "Oversized dimensions reached the decoder")
            Dim Broken = Path.Combine(Paths.Base, "broken.png") : File.WriteAllText(Broken, "not an image")
            Reject(Sub() UltraProAvatarStore.LoadImport(Broken), "Corrupt image was accepted")
            Dim LastChanged As String = Nothing, Events As Integer
            AddHandler UltraProAvatarStore.Changed, Sub(sender, e)
                                                      LastChanged = e.Key : Events += 1
                                                  End Sub
            UltraProAvatarStore.Save(KeyA, Left) : UltraProAvatarStore.Save(KeyB, Right)
            Check(Events = 2 AndAlso LastChanged = KeyB, "Avatar change notification incorrect")
            Check(Pixel(UltraProAvatarStore.GetImage(KeyA)).R > 240 AndAlso Pixel(UltraProAvatarStore.GetImage(KeyB)).B > 240, "Per-account avatars leaked between identities")
            Dim IndexPath = Path.Combine(UltraProAvatarStore.RootDirectory, "avatars.json")
            Dim Json = File.ReadAllText(IndexPath)
            Check(Not Json.Contains("example.invalid") AndAlso Not Json.Contains("00112233") AndAlso Not Json.Contains("FixtureRole"), "Avatar metadata persisted raw identity data")
            Check(File.Exists(IndexPath & ".bak"), "Atomic configuration backup missing")
            Check(Not Directory.EnumerateFiles(UltraProAvatarStore.RootDirectory, "*.tmp").Any(), "Avatar save left temporary files")
            File.WriteAllText(IndexPath, "broken json")
            Check(UltraProAvatarStore.GetImage(KeyA) IsNot Nothing, "Damaged index did not recover its valid backup")
            UltraProAvatarStore.Save(KeyB, Right)
            Dim Index = JObject.Parse(File.ReadAllText(IndexPath))
            Dim ImageName = CStr(Index("avatars")(KeyB)("file"))
            File.WriteAllText(Path.Combine(UltraProAvatarStore.RootDirectory, ImageName), "damaged png")
            Check(UltraProAvatarStore.GetImage(KeyB) Is Nothing, "Damaged avatar did not fall back safely")
            File.Delete(Path.Combine(UltraProAvatarStore.RootDirectory, ImageName))
            Check(UltraProAvatarStore.GetImage(KeyB) Is Nothing, "Missing avatar file did not fall back safely")
            UltraProAvatarStore.Reset(KeyA)
            Check(UltraProAvatarStore.GetImage(KeyA) Is Nothing, "Restore default retained the custom image")
            Check(Not Directory.EnumerateFiles(UltraProAvatarStore.RootDirectory, KeyA & ".*.png").Any(), "Restore default retained custom revisions")
            Settings.Entries("LoginType").Set(ModLaunch.McLoginType.Legacy, Nothing)
            Settings.Entries("LoginLegacyName").Set("FixtureRole", Nothing)
            Dim CurrentKey = UltraProAvatarStore.GetCurrentKey()
            Check(CurrentKey = UltraProAvatarStore.CreateKey("offline", "", "FixtureRole"), "Current offline role mapped to wrong key")
            UltraProAvatarStore.Save(CurrentKey, PortraitFixture())
            Dim Identity = UltraProAvatarStore.GetCurrentIdentity()
            Dim Editor As New UltraProAvatarEditor(Identity)
            Dim PreviewCard = DirectCast(Editor.Content, Grid).Children.Cast(Of FrameworkElement)().Single(Function(Item) Grid.GetRow(Item) = 2)
            Check(TypeOf PreviewCard Is Border AndAlso Not TypeOf PreviewCard Is UltraHexSurface AndAlso DirectCast(PreviewCard, Border).CornerRadius.TopLeft > 0, "Avatar editor main card was not rounded")
            Dim SaveButton = DirectCast(Editor.GetType().GetField("SaveButton", Flags).GetValue(Editor), Button)
            SaveButton.ApplyTemplate()
            Dim ButtonSurface = VisualTreeHelper.GetChild(SaveButton, 0)
            Check(TypeOf ButtonSurface Is Border AndAlso Not TypeOf ButtonSurface Is UltraHexSurface AndAlso DirectCast(ButtonSurface, Border).CornerRadius.TopLeft > 0, "Avatar editor button template was not rounded")
            Dim PreviewFrame = DirectCast(Editor.GetType().GetField("Preview", Flags).GetValue(Editor), Border)
            Check(Not TypeOf PreviewFrame Is UltraHexSurface AndAlso PreviewFrame.CornerRadius.TopLeft = 32 AndAlso TypeOf PreviewFrame.Clip Is RectangleGeometry, "Avatar preview did not use a rounded clipped image frame")
            Settings.Entries("LoginLegacyName").Set("OtherFixtureRole", Nothing)
            Check(Editor.AccountKey = CurrentKey AndAlso Editor.AccountKey <> UltraProAvatarStore.GetCurrentKey(), "Open editor did not keep its captured identity")
            Editor.GetType().GetMethod("CommitSelection", Flags).Invoke(Editor, Nothing)
            Check(LastChanged = CurrentKey AndAlso UltraProAvatarStore.GetImage(UltraProAvatarStore.GetCurrentKey()) Is Nothing, "Saving after account switch wrote to the wrong identity")
            Dim View As New UltraProAvatarView
            View.Measure(New Size(64, 64)) : View.Arrange(New Rect(0, 0, 64, 64)) : View.UpdateLayout()
            Check(View.CornerRadius.TopLeft = 32 AndAlso TypeOf View.Clip Is RectangleGeometry, "Global avatar view was not circular with a clipped image")
            View.RefreshCurrent()
            Check(DirectCast(View.GetType().GetField("Picture", Flags).GetValue(View), Image).Source Is Nothing, "Another role inherited a previous avatar")
            Settings.Entries("LoginLegacyName").Set("FixtureRole", Nothing) : View.RefreshCurrent()
            Check(DirectCast(View.GetType().GetField("Picture", Flags).GetValue(View), Image).Source IsNot Nothing, "Avatar view did not restore current role image")
            View.RaiseEvent(New RoutedEventArgs(FrameworkElement.LoadedEvent))
            View.RaiseEvent(New RoutedEventArgs(FrameworkElement.UnloadedEvent))
            Check(Not CBool(View.GetType().GetField("Attached", Flags).GetValue(View)), "Avatar view retained global subscriptions")
            Dim LoginPage As New PageLoginLegacy
            DirectCast(LoginPage.FindName("ComboName"), MyComboBox).Text = "FixtureRole" : ModMain.FrmLoginLegacy = LoginPage
            Dim Skin = DirectCast(LoginPage.FindName("Skin"), MySkin)
            DirectCast(Skin.FindName("ImgBack"), Image).Source = Left
            PageLaunchLeft.SkinLegacy.Input = ("FixtureRole", "")
            GetType(ModLoader.LoaderBase).GetField("_State", Flags).SetValue(PageLaunchLeft.SkinLegacy, ModBase.LoadState.Finished)
            Dim DefaultFace = UltraProAvatarStore.GetCurrentDefaultImage()
            Check(DefaultFace IsNot Nothing AndAlso DefaultFace.IsFrozen AndAlso DefaultFace.PixelWidth = 256, "Existing Minecraft skin face was not available as the default")
            UltraProAvatarStore.Reset(CurrentKey)
            Check(UltraProAvatarStore.GetCurrentImage() IsNot Nothing, "Restore default did not display the cached Minecraft face")
            Check(PageLaunchLeft.SkinLegacy.State = ModBase.LoadState.Finished AndAlso PageLaunchLeft.SkinLegacy.Input.Item1 = "FixtureRole", "Default face lookup restarted or changed the skin loader")
            If Args.Length > 0 AndAlso Not String.IsNullOrWhiteSpace(Args(0)) Then
                Directory.CreateDirectory(Args(0))
                RenderEditor(Editor, Path.Combine(Args(0), "avatar-editor-rounded.png"))
            End If
            Console.WriteLine("PASS: " & Count & " isolated avatar identity, decode bounds, crop, atomic store, fallback, capture and lifecycle checks; no login or skin upload.")
            App.Shutdown()
        Catch ex As Exception
            Console.Error.WriteLine(ex.ToString()) : Environment.ExitCode = 1
        End Try
    End Sub
End Module
