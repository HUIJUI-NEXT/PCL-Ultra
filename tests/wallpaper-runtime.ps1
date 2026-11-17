param([string]$Root)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach($n in @('Newtonsoft.Json','ThrottleDebounce')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$n.dll"))|Out-Null}
foreach($n in @('MeloongCore','MeloongCore.Wpf','PCLCS')){[Reflection.Assembly]::LoadFrom((Join-Path $bin "$n.dll"))|Out-Null}
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
$script:dispatcherErrors=New-Object 'System.Collections.Generic.List[string]'
Write-Output 'Stage: application resources'
$app=[Activator]::CreateInstance($asm.GetType('PCL.Application'),$true)
$app.add_DispatcherUnhandledException({param($sender,$eventArgs) $script:dispatcherErrors.Add($eventArgs.Exception.ToString());$eventArgs.Handled=$true})
$app.InitializeComponent()
Write-Output 'Stage: resources ready'
function Pump([int]$ms){
 $frame=[Windows.Threading.DispatcherFrame]::new();$timer=[Windows.Threading.DispatcherTimer]::new();$timer.Interval=[TimeSpan]::FromMilliseconds($ms)
 $timer.add_Tick({$timer.Stop();$frame.Continue=$false}.GetNewClosure());$timer.Start();[Windows.Threading.Dispatcher]::PushFrame($frame)
}
$dir=Join-Path $env:TEMP ('ultra-wallpaper-runtime-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory $dir|Out-Null
$hex='47494638396101000100800000000000FFFFFF21F904000A0000002C000000000100010000020244010021F90400190000002C00000000010001000002024C01003B'
$bytes=New-Object byte[] ($hex.Length/2);for($i=0;$i -lt $bytes.Length;$i++){$bytes[$i]=[Convert]::ToByte($hex.Substring($i*2,2),16)}
$gifPath=Join-Path $dir 'animated.gif';[IO.File]::WriteAllBytes($gifPath,$bytes)
$wallpaper=New-Object PCL.UltraWallpaperHost
$window=[Windows.Window]::new();$window.Width=320;$window.Height=200;$window.Left=-10000;$window.Top=-10000;$window.ShowInTaskbar=$false;$window.Content=$wallpaper
$flags=[Reflection.BindingFlags]'Instance,Public,NonPublic'
function Field($name){$wallpaper.GetType().GetField($name,$flags).GetValue($wallpaper)}
try{
 [PCL.UltraMotion]::ReducedMotion=$false
 $options=New-Object PCL.UltraAppearanceOptions;$options.WallpaperPath=$gifPath;$options.PauseWhenInactive=$false;$options.PauseDuringGame=$false
 Write-Output 'Stage: preview config'
 [PCL.UltraAppearance]::Preview($options)
 Write-Output 'Stage: show window'
 $window.Show()
 Write-Output 'Stage: await GIF'
 for($i=0;$i -lt 60 -and $null -eq (Field 'Gif');$i++){Pump 50;if($script:dispatcherErrors.Count){throw ('Dispatcher failure: '+$script:dispatcherErrors[0])};if(($i%10)-eq 0){Write-Output ("GIF wait $i status="+[PCL.UltraWallpaperStatus]::Message)}}
 if($script:dispatcherErrors.Count){throw ('Wallpaper dispatcher exception: '+$script:dispatcherErrors[0])}
 if($null -eq (Field 'Gif')){throw ('GIF never loaded: '+[PCL.UltraWallpaperStatus]::Message+'; dispatcher='+($script:dispatcherErrors -join ' | '))}
 $timer=Field 'GifTimer'
 if(-not $timer.IsEnabled){throw 'GIF not playing'}
 [PCL.UltraWallpaperStatus]::ManuallyPaused=$true
 if($timer.IsEnabled){throw 'Manual pause did not stop GIF'}
 [PCL.UltraWallpaperStatus]::ManuallyPaused=$false
 if(-not $timer.IsEnabled){throw 'Resume did not restart GIF'}
 [PCL.UltraMotion]::ReducedMotion=$true
 if($timer.IsEnabled){throw 'Reduced motion did not pause GIF'}
 [PCL.UltraMotion]::ReducedMotion=$false
 $wallpaper.Visibility=[Windows.Visibility]::Collapsed
 if($timer.IsEnabled){throw 'Hidden wallpaper retained timer'}
 $wallpaper.Visibility=[Windows.Visibility]::Visible
 $options.WallpaperPath=Join-Path $dir 'missing.png';[PCL.UltraAppearance]::Preview($options)
 if($wallpaper.Visibility -ne [Windows.Visibility]::Collapsed -or $timer.IsEnabled){throw 'Missing file did not fall back'}
 $options.WallpaperPath=$gifPath;[PCL.UltraAppearance]::Preview($options)
 # Immediately switch away while async decode may still be running.
 $options.WallpaperPath='';[PCL.UltraAppearance]::Preview($options);Pump 200
 if($null -ne (Field 'Gif') -or $null -ne (Field 'Still').Source){throw 'Stale decode overwrote newer background'}
 $window.Content=$null;Pump 50
 if((Field 'Attached') -or $timer.IsEnabled -or $null -ne (Field 'DecodeCancellation')){throw 'Unload retained media resources'}
 Write-Output 'PASS: real window GIF load, pause/resume, reduced motion, hidden state, missing file fallback, stale decode rejection and unload cleanup'
}finally{
 $window.Close();[PCL.UltraAppearance]::RevertPreview();[PCL.UltraWallpaperStatus]::ManuallyPaused=$false;$app.Shutdown()
}
