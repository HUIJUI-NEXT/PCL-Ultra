param([string]$Root,[string]$GifPath)
if(-not $GifPath){$GifPath=Join-Path $PSScriptRoot 'fixtures\gif-disposal.gif'}
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
[Reflection.Assembly]::LoadFrom((Join-Path $Root 'Plain Craft Launcher 2\bin\PCL Ultra.exe'))|Out-Null
$gif=[PCL.UltraGifFrames]::Load($GifPath,[Threading.CancellationToken]::None)
for($i=0;$i -lt $gif.Frames.Count;$i++){
 $frame=$gif.Frames[$i]
 $actual=New-Object byte[] ($frame.PixelWidth*$frame.PixelHeight*4)
 $frame.CopyPixels($actual,$frame.PixelWidth*4,0)
 $expected=[IO.File]::ReadAllBytes($GifPath+'.'+$i+'.bgra')
 if($expected.Length -ne $actual.Length){throw 'Composition dimensions differ'}
 for($p=0;$p -lt $actual.Length;$p+=4){
  if($actual[$p+3] -ne $expected[$p+3]){throw "Alpha mismatch frame $i pixel $($p/4) actual=$($actual[$p+3]) expected=$($expected[$p+3])"}
  if($expected[$p+3] -ne 0){for($c=0;$c -lt 3;$c++){if($actual[$p+$c] -ne $expected[$p+$c]){throw "Color mismatch frame $i pixel $($p/4) channel $c actual=$($actual[$p+$c]) expected=$($expected[$p+$c])"}}}
 }
}
Write-Output ('PASS: GIF composition matches independent Pillow pixel expectations across '+$gif.Frames.Count+' frames')
