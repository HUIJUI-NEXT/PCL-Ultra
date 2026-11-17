param([string]$Root)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Drawing
[Reflection.Assembly]::LoadFrom((Join-Path $Root 'Plain Craft Launcher 2\bin\PCL Ultra.exe'))|Out-Null
$dir=Join-Path $env:TEMP ('ultra-media-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir|Out-Null
foreach($ext in @('png','jpg')){
 $path=Join-Path $dir ('fixture.'+$ext)
 $image=[Drawing.Bitmap]::new(24,12);$g=[Drawing.Graphics]::FromImage($image);$g.Clear([Drawing.Color]::CornflowerBlue)
 $format=if($ext -eq 'png'){[Drawing.Imaging.ImageFormat]::Png}else{[Drawing.Imaging.ImageFormat]::Jpeg}
 $image.Save($path,$format);$g.Dispose();$image.Dispose()
 $frame=[PCL.UltraWallpaperImage]::Load($path,[Threading.CancellationToken]::None)
 if(-not $frame.IsFrozen -or $frame.PixelWidth -ne 24 -or $frame.PixelHeight -ne 12){throw 'Static image unexpectedly resized or unfrozen'}
 $file=[IO.File]::Open($path,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None);$file.Dispose()
}
$gifPath=Join-Path $dir 'fixture.gif'
# Deterministic GIF89a fixture: two 1x1 black/white frames, 100ms and 250ms.
$hex='47494638396101000100800000000000FFFFFF21F904000A0000002C000000000100010000020244010021F90400190000002C00000000010001000002024C01003B'
$bytes=New-Object byte[] ($hex.Length/2)
for($i=0;$i -lt $bytes.Length;$i++){$bytes[$i]=[Convert]::ToByte($hex.Substring($i*2,2),16)}
[IO.File]::WriteAllBytes($gifPath,$bytes)
$gif=[PCL.UltraGifFrames]::Load($gifPath,[Threading.CancellationToken]::None)
Write-Output ('Decoded frames='+$gif.Frames.Count+' delays='+($gif.Delays -join ','))
$decoder=[Windows.Media.Imaging.GifBitmapDecoder]::new([Uri]::new($gifPath),[Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat,[Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
foreach($f in $decoder.Frames){Write-Output ('Fixture delay='+$f.Metadata.GetQuery('/grctlext/Delay'))}
if($gif.Frames.Count -ne 2 -or $gif.Delays[0] -ne 100 -or $gif.Delays[1] -ne 250){throw 'GIF timing or frame count mismatch'}
if(-not $gif.Frames[0].IsFrozen){throw 'GIF frame not frozen'}
$cts=[Threading.CancellationTokenSource]::new();$cts.Cancel();$cancelled=$false
try{[PCL.UltraGifFrames]::Load($gifPath,$cts.Token)|Out-Null}catch{$cancelled=$true}finally{$cts.Dispose()}
if(-not $cancelled){throw 'Cancelled decode was accepted'}
$input=New-Object PCL.UltraAppearanceOptions
$input.CardOpacity=[double]::NaN;$input.WallpaperShade=9;$input.WallpaperVolume=-2;$input.WallpaperFit='invalid'
$output=[PCL.UltraAppearance]::Normalize($input)
if($output.CardOpacity -ne 0.94 -or $output.WallpaperShade -ne 1 -or $output.WallpaperVolume -ne 0 -or $output.WallpaperFit -ne 'UniformToFill'){throw 'Appearance validation failed'}
Write-Output ('PASS: PNG/JPEG frozen frames, released file locks, GIF delays, decode cancellation and appearance bounds. '+$dir)
