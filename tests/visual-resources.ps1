param([string]$Root)
$ErrorActionPreference='Stop'
if (-not $Root) { $Root=Split-Path -Parent $PSScriptRoot }
Add-Type -AssemblyName PresentationFramework
[Reflection.Assembly]::LoadFrom((Join-Path $Root 'Plain Craft Launcher 2\bin\PCL Ultra.exe')) | Out-Null
$themes=[PCL.UltraThemeCatalog]::Presets
if ($themes.Count -ne 160) { throw 'Expected 160 themes' }
if (($themes | Group-Object Key | Where-Object Count -gt 1).Count) { throw 'Duplicate theme keys' }
if (($themes | Group-Object { "$($_.Hue):$($_.Saturation)" } | Where-Object Count -gt 1).Count) { throw 'Duplicate theme color values' }
foreach($t in $themes) { if ($t.Hue -lt 0 -or $t.Hue -gt 360 -or $t.Saturation -lt 0 -or $t.Saturation -gt 100) { throw 'Invalid theme color' } }
$packBase=[Windows.Navigation.BaseUriHelper]::GetBaseUri([Windows.Controls.Border]::new())
$font=[Windows.Media.FontFamily]::new([Uri]::new('pack://application:,,,/'), '/PCL Ultra;component/Resources/Fonts/#Noto Sans CJK SC')
$typeface=[Windows.Media.Typeface]::new($font,[Windows.FontStyles]::Normal,[Windows.FontWeights]::Normal,[Windows.FontStretches]::Normal)
$glyph=$null
if (-not $typeface.TryGetGlyphTypeface([ref]$glyph)) { throw 'Embedded font did not resolve' }
if (-not $glyph.CharacterToGlyphMap.ContainsKey(0x4E2D)) { throw 'Embedded font missing CJK glyph' }
if ([PCL.UltraMotionCatalog]::Count -ne 120) { throw 'Expected 120 motion combinations' }
[PCL.UltraMotion]::ReducedMotion=$true
if ([PCL.UltraMotion]::Duration(240).TotalMilliseconds -ne 0) { throw 'Reduced motion not honored' }
$preview=[Windows.Controls.Border]::new()
$preview.Opacity=0
[PCL.UltraMotionCatalog]::Play($preview,119,0)
if ($preview.Opacity -ne 1) { throw 'Reduced-motion preview did not restore final opacity' }
$window=[Windows.Window]::new()
$window.ShowInTaskbar=$false
$window.Left=-10000; $window.Top=-10000
$window.Width=200; $window.Height=100
$window.Content=$preview
try {
    $window.Show()
    [PCL.UltraMotion]::ReducedMotion=$false
    for($i=0;$i -lt 120;$i++) {
        [PCL.UltraMotionCatalog]::Play($preview,$i,0)
        if (-not $preview.RenderTransform) { throw "Missing transform: $i" }
        if ([string]::IsNullOrWhiteSpace([PCL.UltraMotionCatalog]::PresetName($i))) { throw "Missing label: $i" }
    }
    [PCL.UltraMotionCatalog]::Play($preview,60,0)
    $frame=[Windows.Threading.DispatcherFrame]::new()
    $timer=[Windows.Threading.DispatcherTimer]::new()
    $timer.Interval=[TimeSpan]::FromMilliseconds(750)
    $timer.add_Tick({ $timer.Stop(); $frame.Continue=$false })
    $timer.Start()
    [Windows.Threading.Dispatcher]::PushFrame($frame)
    if (-not $preview.RenderTransform.Value.IsIdentity -or $preview.HasAnimatedProperties) { throw 'Completed motion retained transform or animation clock' }
    [PCL.UltraMotion]::ReducedMotion=$true
    [PCL.UltraMotionCatalog]::Play($preview,0,0)
    if ($preview.Opacity -ne 1 -or $preview.HasAnimatedProperties) { throw 'Reduced-motion reset left animation attached' }
} finally { $window.Close() }
Write-Output 'PASS: 160 themes, embedded CJK glyphs, creation of all 120 motion presets, reduced-motion reset'
