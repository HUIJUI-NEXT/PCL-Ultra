param([string]$Root)
$ErrorActionPreference='Stop'
if (-not $Root) { $Root=Split-Path -Parent $PSScriptRoot }
Add-Type -AssemblyName PresentationFramework
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $Root 'Plain Craft Launcher 2\bin\PCL Ultra.exe'))
$app=[Activator]::CreateInstance($asm.GetType('PCL.Application'),$true)
$app.InitializeComponent()
$dir=Join-Path $Root 'artifacts\previews\typography'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
# Escape source text so Windows PowerShell 5.1 can run this UTF-8 script without a BOM.
$cjk=-join (0x7248,0x672C,0x7BA1,0x7406,0x0020,0x4E0B,0x8F7D,0x0020,0x8BBE,0x7F6E | ForEach-Object { [char]$_ })
$russian=-join (0x041D,0x0430,0x0441,0x0442,0x0440,0x043E,0x0439,0x043A,0x0438 | ForEach-Object { [char]$_ })
$surface=[Windows.Controls.Border]::new()
$surface.Width=760; $surface.Height=240; $surface.Padding=[Windows.Thickness]::new(24)
$surface.Background=[Windows.Media.Brushes]::White
$rows=[Windows.Controls.StackPanel]::new()
$surface.Child=$rows
foreach($size in @(12,13,14,16,20)) {
    $text=[Windows.Controls.TextBlock]::new()
    $text.Style=$app.Resources[[Windows.Controls.TextBlock]]
    $text.FontSize=$size; $text.Margin=[Windows.Thickness]::new(0,0,0,10)
    $text.Text="$size px | $cjk | PCL Ultra 1.1.0 | $russian"
    $rows.Children.Add($text) | Out-Null
}
$surface.Measure([Windows.Size]::new(760,240)); $surface.Arrange([Windows.Rect]::new(0,0,760,240)); $surface.UpdateLayout()
foreach($scale in @(1,1.25,1.5,2)) {
    $dpi=96*$scale
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new([int](760*$scale),[int](240*$scale),$dpi,$dpi,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($surface)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $path=Join-Path $dir ("text-"+[int](100*$scale)+'.png')
    $stream=[IO.File]::Create($path)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
    Write-Output ('Rendered '+$dpi+' DPI: '+$path)
}
$app.Shutdown()
