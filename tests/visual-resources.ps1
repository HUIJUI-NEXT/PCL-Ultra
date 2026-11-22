param([string]$Root)
$ErrorActionPreference='Stop'
if (-not $Root) { $Root=Split-Path -Parent $PSScriptRoot }
Add-Type -AssemblyName PresentationFramework
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach($name in @('Newtonsoft.Json','ThrottleDebounce')) { [Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$name.dll")) | Out-Null }
foreach($name in @('MeloongCore','MeloongCore.Wpf','PCLCS')) { [Reflection.Assembly]::LoadFrom((Join-Path $bin "$name.dll")) | Out-Null }
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
$app=[Activator]::CreateInstance($asm.GetType('PCL.Application'),$true)
$app.InitializeComponent()
[Windows.Application].GetField('_startupUri',[Reflection.BindingFlags]'Instance,NonPublic').SetValue($app,$null)
$startup=$asm.GetType('PCL.Application').GetMethod('Application_Startup',[Reflection.BindingFlags]'Instance,NonPublic')
$app.remove_Startup([Delegate]::CreateDelegate([Windows.StartupEventHandler],$app,$startup))
function Get-ActualFontRuns($drawing) {
    if($drawing -is [Windows.Media.GlyphRunDrawing]) { Write-Output $drawing.GlyphRun }
    if($drawing -is [Windows.Media.DrawingGroup]) { foreach($child in $drawing.Children) { Get-ActualFontRuns $child } }
}
function Assert-ActualBodyFont([string]$Kind) {
    foreach($weight in @([Windows.FontWeights]::Normal,[Windows.FontWeights]::SemiBold,[Windows.FontWeights]::Bold)) {
        $label=[Windows.Controls.TextBlock]::new()
        $label.Text=([char]0x542F).ToString()+[char]0x52A8+' PCL Ultra 1.21.4'
        $label.FontFamily=$app.Resources['UltraBodyFont'];$label.FontSize=13;$label.FontWeight=$weight
        $label.Language=[Windows.Markup.XmlLanguage]::GetLanguage('zh-CN')
        [Windows.Media.TextOptions]::SetTextFormattingMode($label,[Windows.Media.TextFormattingMode]::Display)
        $label.Measure([Windows.Size]::new(600,80));$label.Arrange([Windows.Rect]::new(0,0,600,80));$label.UpdateLayout()
        $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new(600,80,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($label)
        $runs=@(Get-ActualFontRuns ([Windows.Media.VisualTreeHelper]::GetDrawing($label)))
        if(-not $runs.Count){throw 'Actual body resource rendered no glyph runs'}
        foreach($run in $runs) {
            $family=$run.GlyphTypeface.FamilyNames.Values -join ';'
            if($Kind -eq 'embedded') {
                if($run.GlyphTypeface.FontUri.ToString() -notmatch 'notosanscjksc-regular.otf'){throw ('Embedded resource silently fell back: '+$family)}
            } elseif($Kind -eq 'misans') {
                $uri=$run.GlyphTypeface.FontUri.ToString()
                $expectedWeight=if($weight -eq [Windows.FontWeights]::Normal){380}else{630}
                if($uri -notmatch '/resources/fonts/misans/MiSans-(Medium|Bold)\.ttf' -or $run.GlyphTypeface.StyleSimulations -ne [Windows.Media.StyleSimulations]::None -or $run.GlyphTypeface.Weight.ToOpenTypeWeight() -ne $expectedWeight){throw ('MiSans resource resolved to an unexpected physical face: '+$uri)}
            } elseif($Kind -eq 'sarasa-ui') {
                if($run.GlyphTypeface.FontUri.ToString() -notmatch '/resources/fonts/sarasa/sarasauisc-.*\.ttf' -or $run.GlyphTypeface.StyleSimulations -ne [Windows.Media.StyleSimulations]::None -or $run.GlyphTypeface.Weight.ToOpenTypeWeight() -ne $weight.ToOpenTypeWeight()){throw ('Sarasa resource lost physical packaged weight: '+$family)}
            } elseif($family -notmatch 'Segoe UI|Microsoft YaHei UI' -or $run.GlyphTypeface.StyleSimulations -ne [Windows.Media.StyleSimulations]::None) { throw ('Native body glyph fallback or simulated weight: '+$family) }
        }
    }
}
$themes=[PCL.UltraThemeCatalog]::Presets
if ($themes.Count -ne 160) { throw 'Expected 160 themes' }
if (($themes | Group-Object Key | Where-Object Count -gt 1).Count) { throw 'Duplicate theme keys' }
if (($themes | Group-Object { "$($_.Hue):$($_.Saturation)" } | Where-Object Count -gt 1).Count) { throw 'Duplicate theme color values' }
foreach($t in $themes) { if ($t.Hue -lt 0 -or $t.Hue -gt 360 -or $t.Saturation -lt 0 -or $t.Saturation -gt 100) { throw 'Invalid theme color' } }
Assert-ActualBodyFont 'misans'
$app.Resources['UltraBodyFont']=[PCL.UltraTypography]::GetBodyFont('sarasa-ui')
Assert-ActualBodyFont 'sarasa-ui'
$app.Resources['UltraBodyFont']=[PCL.UltraTypography]::GetBodyFont('embedded')
Assert-ActualBodyFont 'embedded'
$app.Resources['UltraBodyFont']=[PCL.UltraTypography]::GetBodyFont('system')
Assert-ActualBodyFont 'system'
$app.Resources['UltraBodyFont']=[PCL.UltraTypography]::GetBodyFont('misans')
Assert-ActualBodyFont 'misans'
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
Write-Output 'PASS: 160 themes, MiSans/Sarasa physical packaged glyphs, native/legacy font options, creation of all 120 motion presets, reduced-motion reset'
$app.Shutdown()
