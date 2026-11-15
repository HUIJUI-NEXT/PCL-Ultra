param([string]$Root)
$ErrorActionPreference='Stop'
if (-not $Root) { $Root=Split-Path -Parent $PSScriptRoot }
Add-Type -AssemblyName PresentationFramework
[Reflection.Assembly]::LoadFrom((Join-Path $Root 'Plain Craft Launcher 2\bin\PCL Ultra.exe')) | Out-Null
[PCL.UltraMotion]::ReducedMotion=$true
$dock=New-Object PCL.UltraDock
$titles=[string[]]@(([string][char]0x542F+[char]0x52A8),([string][char]0x4E0B+[char]0x8F7D),([string][char]0x8054+[char]0x673A),([string][char]0x8BBE+[char]0x7F6E),([string][char]0x66F4+[char]0x591A),'Ultra')
$glyphs=[string[]]@([char]0xE768,[char]0xE896,[char]0xE774,[char]0xE713,[char]0xE712,[char]0xE945)
$dock.SetItems($titles,$glyphs)
$dock.HorizontalAlignment='Center'; $dock.VerticalAlignment='Center'
$grid=[Windows.Controls.Grid]::new()
$grid.Background=[Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(39,91,145))
$grid.Children.Add($dock) | Out-Null
$grid.Measure([Windows.Size]::new(760,80)); $grid.Arrange([Windows.Rect]::new(0,0,760,80)); $grid.UpdateLayout()
$dock.SelectItem(3,$false)
$bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new(1520,160,192,192,[Windows.Media.PixelFormats]::Pbgra32)
$bitmap.Render($grid)
$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new(); $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
$dir=Join-Path $Root 'artifacts\previews'; New-Item -ItemType Directory -Force -Path $dir | Out-Null
$path=Join-Path $dir 'navigation-1.1.png'
$stream=[IO.File]::Create($path)
try { $encoder.Save($stream) } finally { $stream.Dispose() }
Write-Output $path
