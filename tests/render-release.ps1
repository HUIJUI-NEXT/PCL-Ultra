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
$dir=Join-Path $Root 'docs\screenshots\v1.1';New-Item -ItemType Directory -Force $dir|Out-Null
function Render($element,$name,$width,$height){
 $surface=[Windows.Controls.Border]::new();$surface.Background=[Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(242,245,250));$surface.Padding=[Windows.Thickness]::new(24);$surface.Child=$element
 $surface.Measure([Windows.Size]::new($width,$height));$surface.Arrange([Windows.Rect]::new(0,0,$width,$height));$surface.UpdateLayout()
 $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new($width,$height,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bmp.Render($surface)
 $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp));$stream=[IO.File]::Create((Join-Path $dir $name));try{$encoder.Save($stream)}finally{$stream.Dispose()}
 Write-Output ('Rendered '+$name)
}
$page=New-Object PCL.PageUltra
$flags=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$page.GetType().GetMethod('UpdateThemeState',$flags).Invoke($page,@())|Out-Null
$card=$page.FindName('CardTheme');$card.Parent.Children.Remove($card)
$palette=$page.FindName('PanThemePalette');$parent=$palette.Parent
while($parent -and $parent -isnot [Windows.Controls.Expander]){$parent=[Windows.LogicalTreeHelper]::GetParent($parent)}
if($parent){$parent.IsExpanded=$true}
Render $card 'appearance-studio.png' 1100 740
$homeCard=New-Object PCL.UltraHomeCard;$homeCard.SetState($null,$null,$false)
Render $homeCard 'home-card.png' 1000 280
$resource=New-Object PCL.PageResource
Render $resource 'resource-search.png' 900 520
$app.Shutdown()
