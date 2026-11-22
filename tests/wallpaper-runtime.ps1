param([string]$Root, [string]$Mp4Path)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach($n in @('Newtonsoft.Json','ThrottleDebounce')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$n.dll"))|Out-Null}
foreach($n in @('MeloongCore','MeloongCore.Wpf','PCLCS')){[Reflection.Assembly]::LoadFrom((Join-Path $bin "$n.dll"))|Out-Null}
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
$script:dispatcherErrors=New-Object 'System.Collections.Generic.List[string]'
# A real Dispatcher pumps Startup: never instantiate PCL.Application here.
# It registers production Startup/StartupUri and would treat powershell.exe as the launcher.
$app=[Windows.Application]::new()
$app.ShutdownMode=[Windows.ShutdownMode]::OnExplicitShutdown
[Windows.Application]::ResourceAssembly=$asm
$app.add_DispatcherUnhandledException({param($sender,$eventArgs) [Console]::Error.WriteLine($eventArgs.Exception.ToString());$script:dispatcherErrors.Add($eventArgs.Exception.ToString());$eventArgs.Handled=$true})
Write-Output 'Stage: isolated WPF host ready (no launcher Startup)'
function Pump([int]$ms){
 $frame=[Windows.Threading.DispatcherFrame]::new();$timer=[Windows.Threading.DispatcherTimer]::new();$timer.Interval=[TimeSpan]::FromMilliseconds($ms)
 $timer.add_Tick({$timer.Stop();$frame.Continue=$false}.GetNewClosure());$timer.Start();[Windows.Threading.Dispatcher]::PushFrame($frame)
}
$dir=Join-Path $env:TEMP ('ultra-wallpaper-runtime-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory $dir|Out-Null
$mp4Fixture=$null
if($Mp4Path -and (Test-Path -LiteralPath $Mp4Path)){
 $mp4Fixture=Join-Path $dir 'sample.mp4'
 Copy-Item -LiteralPath $Mp4Path -Destination $mp4Fixture
}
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
 if(-not $timer.IsEnabled){throw 'Page switch paused the wallpaper'}
 $wallpaper.Visibility=[Windows.Visibility]::Visible
 $options.WallpaperPath=Join-Path $dir 'missing.png';[PCL.UltraAppearance]::Preview($options)
 if($wallpaper.Visibility -ne [Windows.Visibility]::Collapsed -or $timer.IsEnabled){throw 'Missing file did not fall back'}
 $options.WallpaperPath=$gifPath;[PCL.UltraAppearance]::Preview($options)
 # Immediately switch away while async decode may still be running.
 $options.WallpaperPath='';[PCL.UltraAppearance]::Preview($options);Pump 200
 if($null -ne (Field 'Gif') -or $null -ne (Field 'Still').Source){throw 'Stale decode overwrote newer background'}
 $window.Content=$null;Pump 50
 if((Field 'Attached') -or $timer.IsEnabled -or $null -ne (Field 'DecodeCancellation')){throw 'Unload retained media resources'}
 if($mp4Fixture){
  $window.Content=$wallpaper;Pump 50
  $options.WallpaperPath=$mp4Fixture
  [PCL.UltraAppearance]::Preview($options)
  for($i=0;$i -lt 150 -and -not (Field 'VideoOpened');$i++){
   Pump 100
   if(-not (Field 'PlayingVideo')){throw ('MP4 rejected: '+[PCL.UltraWallpaperStatus]::Message)}
  }
  if(-not (Field 'VideoOpened')){throw 'MP4 MediaOpened timeout'}
  $video=Field 'Video'
  Pump 500
  $start=$video.Position.TotalMilliseconds;Pump 600
  $end=$video.Position.TotalMilliseconds
  if($end -le $start){throw 'MP4 position did not advance'}
  [PCL.UltraWallpaperStatus]::ManuallyPaused=$true;Pump 150
  $paused=$video.Position.TotalMilliseconds;Pump 400
  if([Math]::Abs($video.Position.TotalMilliseconds-$paused) -gt 100){throw 'MP4 continued advancing while paused'}
  [PCL.UltraWallpaperStatus]::ManuallyPaused=$false;Pump 500
  if($video.Position.TotalMilliseconds -le $paused){throw 'MP4 failed to resume'}
  $window.WindowState=[Windows.WindowState]::Minimized;Pump 150
  $minimized=$video.Position.TotalMilliseconds;Pump 400
  if([Math]::Abs($video.Position.TotalMilliseconds-$minimized) -gt 100){throw 'Minimized MP4 continued playing'}
  $window.WindowState=[Windows.WindowState]::Normal;Pump 400
  if($video.Position.TotalMilliseconds -le $minimized){throw 'MP4 failed to resume after minimize'}
  if($video.NaturalDuration.HasTimeSpan -and $video.NaturalDuration.TimeSpan.TotalSeconds -gt 2){
   $duration=$video.NaturalDuration.TimeSpan.TotalSeconds
   $video.Position=[TimeSpan]::FromSeconds($duration-0.4)
   Pump 1800
   if($video.Position.TotalSeconds -gt ($duration-1)){throw 'MP4 did not loop after MediaEnded'}
  }
  Write-Output ('PASS: MP4 opened '+$video.NaturalVideoWidth+'x'+$video.NaturalVideoHeight+', position advanced '+$start+' -> '+$end+' ms, pause/resume, minimize and loop')
  $options.WallpaperPath=$gifPath;[PCL.UltraAppearance]::Preview($options)
  $options.WallpaperPath=$mp4Fixture;[PCL.UltraAppearance]::Preview($options)
  $replacement=Field 'Video'
  if([Object]::ReferenceEquals($video,$replacement)){throw 'Video source change reused old event owner'}
  $video.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MediaElement]::MediaEndedEvent))
  $video.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.MediaElement]::MediaOpenedEvent))
  if(-not [Object]::ReferenceEquals((Field 'Video'),$replacement) -or -not (Field 'PlayingVideo')){throw 'Old video callback changed replacement'}
  for($i=0;$i -lt 100 -and -not (Field 'VideoOpened');$i++){Pump 100}
  if(-not (Field 'VideoOpened')){throw 'Replacement video did not open'}
  $video=$replacement
  Write-Output 'PASS: rapid media switch creates a distinct player and ignores old callbacks'
  $window.Content=$null;Pump 150
  if((Field 'Attached') -or (Field 'PlayingVideo') -or $null -ne $video.Source){throw 'MP4 unload retained media'}
  $exclusive=[IO.File]::Open($mp4Fixture,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None);$exclusive.Dispose()
  Write-Output 'PASS: MP4 unload and exclusive file reopen'
  Write-Output 'Stage: reattach before corrupt media'
  $window.Content=$wallpaper;Pump 50
  Write-Output 'Stage: prepare corrupt media'
  $bad=Join-Path $dir 'invalid.mp4';[IO.File]::WriteAllText($bad,'invalid media')
  $options.WallpaperPath=$bad;[PCL.UltraAppearance]::Preview($options)
  Write-Output 'Stage: await corrupt media callback'
  Write-Output ('Corrupt state: playing='+(Field 'PlayingVideo')+' visible='+$wallpaper.Visibility+' status='+[PCL.UltraWallpaperStatus]::Message)
  for($i=0;$i -lt 100 -and (Field 'PlayingVideo');$i++){Pump 100}
  Write-Output 'Stage: corrupt wait complete'
  if((Field 'PlayingVideo') -or $wallpaper.Visibility -ne [Windows.Visibility]::Collapsed){throw 'Corrupt MP4 did not fall back'}
  Write-Output 'Stage: preview recovery GIF'
  $options.WallpaperPath=$gifPath;[PCL.UltraAppearance]::Preview($options)
  Write-Output 'Stage: await recovery GIF'
  for($i=0;$i -lt 60 -and $null -eq (Field 'Gif');$i++){Pump 50}
  if($null -eq (Field 'Gif') -or -not (Field 'GifTimer').IsEnabled){throw 'Valid GIF failed after corrupt video'}
  $window.Content=$null;Pump 100
  Write-Output 'PASS: corrupt MP4 fallback and subsequent GIF recovery'
 }
 Write-Output 'PASS: real window GIF load, pause/resume, reduced motion, hidden state, missing file fallback, stale decode rejection and unload cleanup'
}catch{
 [Console]::Error.WriteLine($_.Exception.ToString())
 [Console]::Error.WriteLine($_.ScriptStackTrace)
 throw
}finally{
 $window.Close();[PCL.UltraAppearance]::RevertPreview();[PCL.UltraWallpaperStatus]::ManuallyPaused=$false;$app.Shutdown()
}
