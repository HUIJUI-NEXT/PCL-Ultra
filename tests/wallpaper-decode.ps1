param([string]$Root)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
foreach ($name in @('Newtonsoft.Json','ThrottleDebounce')) {
    [Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$name.dll")) | Out-Null
}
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
$oriented=[PCL.UltraWallpaperImage]::Load((Join-Path $PSScriptRoot 'fixtures\orientation-6.jpg'),[Threading.CancellationToken]::None)
if($oriented.PixelWidth -ne 12 -or $oriented.PixelHeight -ne 24 -or -not $oriented.IsFrozen){throw 'JPEG EXIF orientation not applied'}
$gifPath=Join-Path $dir 'fixture.gif'
# Deterministic GIF89a fixture: two 1x1 black/white frames, 100ms and 250ms.
$hex='47494638396101000100800000000000FFFFFF21F904000A0000002C000000000100010000020244010021F90400190000002C00000000010001000002024C01003B'
$bytes=New-Object byte[] ($hex.Length/2)
for($i=0;$i -lt $bytes.Length;$i++){$bytes[$i]=[Convert]::ToByte($hex.Substring($i*2,2),16)}
[IO.File]::WriteAllBytes($gifPath,$bytes)
$gif=[PCL.UltraGifFrames]::Load($gifPath,[Threading.CancellationToken]::None)
if($gif.Frames.Count -ne 2 -or $gif.Delays[0] -ne 100 -or $gif.Delays[1] -ne 250){throw 'GIF timing or frame count mismatch'}
if(-not $gif.Frames[0].IsFrozen){throw 'GIF frame not frozen'}
$cts=[Threading.CancellationTokenSource]::new();$cts.Cancel();$cancelled=$false
try{[PCL.UltraGifFrames]::Load($gifPath,$cts.Token)|Out-Null}catch{$cancelled=$true}finally{$cts.Dispose()}
if(-not $cancelled){throw 'Cancelled decode was accepted'}
# A 240-frame 2560-square GIF must fail before any frame allocation.
$overBudget=$false
try{[PCL.UltraGifFrames]::ValidateBudget(2560,2560,240)|Out-Null}catch{$overBudget=$true}
if(-not $overBudget){throw 'Oversized GIF passed the memory budget'}
# Container preflight must reject excess frames before the invalid LZW reaches WIC.
$header=[byte[]]@(71,73,70,56,57,97,1,0,1,0,128,0,0,0,0,0,255,255,255)
$block=[byte[]]@(44,0,0,0,0,1,0,1,0,0,2,1,255,0)
$many=Join-Path $dir 'too-many-frames.gif'
$buffer=[IO.MemoryStream]::new();$buffer.Write($header,0,$header.Length)
for($i=0;$i -lt 121;$i++){$buffer.Write($block,0,$block.Length)}
$buffer.WriteByte(59);[IO.File]::WriteAllBytes($many,$buffer.ToArray());$buffer.Dispose()
$rejected=$false
try{[PCL.UltraGifFrames]::Load($many,[Threading.CancellationToken]::None)|Out-Null}catch{
 $cause=$_.Exception
 while($cause.InnerException){$cause=$cause.InnerException}
 $rejected=$cause.Message.Contains('120')
}
if(-not $rejected){throw 'Container frame budget was not rejected before pixel decoding'}
$input=New-Object PCL.UltraAppearanceOptions
$input.CardOpacity=[double]::NaN;$input.WallpaperShade=9;$input.WallpaperVolume=-2;$input.WallpaperFit='invalid'
$output=[PCL.UltraAppearance]::Normalize($input)
if($output.CardOpacity -ne 0.94 -or $output.WallpaperShade -ne 1 -or $output.WallpaperVolume -ne 0 -or $output.WallpaperFit -ne 'UniformToFill'){throw 'Appearance validation failed'}
Write-Output ('PASS: PNG/JPEG frozen frames, released file locks, GIF delays, decode cancellation and appearance bounds. '+$dir)
