param([string]$Root,[string]$GifPath)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Drawing
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach($n in @('Newtonsoft.Json','ThrottleDebounce')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$n.dll"))|Out-Null}
foreach($n in @('MeloongCore','MeloongCore.Wpf','PCLCS')){[Reflection.Assembly]::LoadFrom((Join-Path $bin "$n.dll"))|Out-Null}
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
$app=[Activator]::CreateInstance($asm.GetType('PCL.Application'),$true);$app.InitializeComponent()
$stream=[IO.File]::OpenRead($GifPath)
try{$decoder=[Windows.Media.Imaging.GifBitmapDecoder]::new($stream,[Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat,[Windows.Media.Imaging.BitmapCacheOption]::OnLoad)}finally{$stream.Dispose()}
Write-Output ('WIC canvas '+$decoder.Frames[0].PixelWidth+'x'+$decoder.Frames[0].PixelHeight+' frames='+$decoder.Frames.Count)
for($i=0;$i -lt $decoder.Frames.Count;$i++){
 $f=$decoder.Frames[$i];Write-Output ("WIC[$i]="+$f.PixelWidth+'x'+$f.PixelHeight)
 $metadata=$f.Metadata -as [Windows.Media.Imaging.BitmapMetadata]
 if($metadata){foreach($q in @('/imgdesc/Left','/imgdesc/Top','/imgdesc/Width','/imgdesc/Height','/grctlext/Disposal','/grctlext/Delay')){try{Write-Output ("$i $q="+$metadata.GetQuery($q))}catch{Write-Output ("$i $q=<missing>")}}}
}
$gdi=[Drawing.Image]::FromFile($GifPath)
Write-Output ('GDI canvas '+$gdi.Width+'x'+$gdi.Height)
$dim=[Drawing.Imaging.FrameDimension]::new($gdi.FrameDimensionsList[0])
for($i=0;$i -lt $gdi.GetFrameCount($dim);$i++){$gdi.SelectActiveFrame($dim,$i);Write-Output ("GDI[$i]="+$gdi.Width+'x'+$gdi.Height)}
$gdi.Dispose();$app.Shutdown()
