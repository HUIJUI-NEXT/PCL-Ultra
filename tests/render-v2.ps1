param([string]$Root)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach($n in @('Newtonsoft.Json','ThrottleDebounce')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$n.dll"))|Out-Null}
foreach($n in @('MeloongCore','MeloongCore.Wpf','PCLCS')){[Reflection.Assembly]::LoadFrom((Join-Path $bin "$n.dll"))|Out-Null}
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
$app=[Activator]::CreateInstance($asm.GetType('PCL.Application'),$true);$app.InitializeComponent()
[PCL.UltraMotion]::ReducedMotion=$true
[PCL.UltraAppearance]::ApplyResources()
$dir=Join-Path $Root 'docs\screenshots\v2';New-Item -ItemType Directory -Force -Path $dir|Out-Null
function Render($element,$name,$width,$height){
 $surface=[Windows.Controls.Border]::new();$surface.Background=[Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(234,240,249));$surface.Padding=[Windows.Thickness]::new(24);$surface.Child=$element
 $surface.Measure([Windows.Size]::new($width,$height));$surface.Arrange([Windows.Rect]::new(0,0,$width,$height));$surface.UpdateLayout()
 $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new($width,$height,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bmp.Render($surface)
 $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp));$stream=[IO.File]::Create((Join-Path $dir $name));try{$encoder.Save($stream)}finally{$stream.Dispose()}
 Write-Output ('Rendered '+$name)
}
$editor=New-Object PCL.UltraAppearanceEditor
$flags=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$editor.GetType().GetMethod('LoadValues',$flags).Invoke($editor,@())|Out-Null
Render $editor 'wallpaper-material.png' 1000 1120
$batch=New-Object PCL.UltraBatchModsPanel
$inputBox=$batch.GetType().GetField('Input',$flags).GetValue($batch)
$inputBox.Text="https://modrinth.com/mod/sodium`nhttps://modrinth.com/mod/fabric-api"
Render $batch 'batch-mods.png' 1000 570
$diag=New-Object PCL.UltraDiagnosticsPanel
$diag.GetType().GetField('Report',$flags).GetValue($diag).Text=[PCL.UltraDiagnostics]::CreateReport()
Render $diag 'diagnostics.png' 1000 510
$app.Shutdown()
