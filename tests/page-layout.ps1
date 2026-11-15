param([string]$Root)
$ErrorActionPreference='Stop'
if (-not $Root) { $Root=Split-Path -Parent $PSScriptRoot }
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Xaml
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach($dll in @('Newtonsoft.Json','ThrottleDebounce')) { [Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$dll.dll")) | Out-Null }
foreach($dll in @('MeloongCore','MeloongCore.Wpf','PCLCS')) { [Reflection.Assembly]::LoadFrom((Join-Path $bin "$dll.dll")) | Out-Null }
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
# Initialize the actual compiled resource dictionary without running Application.Startup.
$app=[Activator]::CreateInstance($asm.GetType('PCL.Application'),$true)
$app.InitializeComponent()
[PCL.UltraMotion]::ReducedMotion=$true
foreach($preset in [PCL.UltraThemeCatalog]::Presets) {
    [PCL.ModUltraTheme]::ApplyTheme($preset.Key)
    if ([PCL.ModUltraTheme]::CurrentTheme -ne $preset.Key) { throw 'Theme key not applied' }
    foreach($key in @('ColorBrush1','ColorBrush3','ColorBrush7','ColorObject4')) {
        if (-not $app.Resources.Contains($key)) { throw "Missing theme resource: $key" }
    }
}
$flags=[Reflection.BindingFlags]'Instance,NonPublic,Public'
$homeCard=New-Object PCL.UltraHomeCard
foreach($width in @(320,480,720)) {
    $homeCard.SetState('Example instance','Ready',$false)
    $homeCard.Measure([Windows.Size]::new($width,1000))
    $homeCard.Arrange([Windows.Rect]::new(0,0,$width,$homeCard.DesiredSize.Height))
    if ($homeCard.DesiredSize.Width -gt ($width+1)) { throw "Home card overflow at $width" }
}
$homeCard.SetState('Example instance','Ready',$false)
$description=$homeCard.GetType().GetField('DescriptionText',$flags).GetValue($homeCard)
if ($description.Text -ne 'Example instance') { throw 'Selected instance not displayed' }
$selectedTitle=$homeCard.Title
$homeCard.SetState($null,$null,$false)
if ($homeCard.Title -eq $selectedTitle -or $description.Text -eq 'Example instance') { throw 'Home empty-state did not reset' }
$button=New-Object PCL.MyButton
$script:clickCount=0
$button.add_Click({param($sender,$eventArgs) $script:clickCount++})
$source=[Windows.Interop.HwndSource]::new(0,0,0,0,0,'Ultra button test',[IntPtr]::Zero)
try {
    foreach($key in @([Windows.Input.Key]::Enter,[Windows.Input.Key]::Space)) {
        $eventArgs=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,$source,0,$key)
        $eventArgs.RoutedEvent=[Windows.Input.Keyboard]::KeyDownEvent
        $button.GetType().GetMethod('Button_KeyDown',$flags).Invoke($button,@($button,$eventArgs)) | Out-Null
        if (-not $eventArgs.Handled) { throw 'Button key event not consumed' }
    }
    if ($script:clickCount -ne 2) { throw 'Keyboard activation did not raise exactly two clicks' }
    $button.IsEnabled=$false
    $button.GetType().GetMethod('Button_KeyDown',$flags).Invoke($button,@($button,$eventArgs)) | Out-Null
    if ($script:clickCount -ne 2) { throw 'Disabled button handled keyboard activation' }
} finally { $source.Dispose() }
$card=New-Object PCL.UltraTaskCard
$loaderType=$asm.GetType('PCL.ModLoader+LoaderTask`2').MakeGenericType([string],[string])
$loader=[Activator]::CreateInstance($loaderType,@('Layout test', $null, $null, [Threading.ThreadPriority]::Normal))
$loaderBase=$asm.GetType('PCL.ModLoader+LoaderBase')
$tasks=New-Object 'System.Collections.Generic.List[PCL.ModLoader+LoaderBase]'
$tasks.Add($loader)
$card.UpdateTask($loader,$tasks)
$rows=$card.GetType().GetField('Rows',$flags).GetValue($card)
if ($rows.Children.Count -ne 2) { throw 'Task row not created' }
$stateField=$loaderBase.GetField('_State',$flags)
$stateType=$stateField.FieldType
$stateField.SetValue($loader,[Enum]::Parse($stateType,'Failed'))
$loader.Error=[Exception]::new('Regression failure')
$card.UpdateTask($loader,$tasks)
if ($rows.Children.Count -ne 1 -or -not $rows.Children[0].Text.Contains('Regression failure')) { throw 'Failure detail not displayed' }
$stateField.SetValue($loader,[Enum]::Parse($stateType,'Loading'))
$card.UpdateTask($loader,$tasks)
if ($rows.Children.Count -ne 2) { throw 'Retry did not rebuild rows' }
foreach($pageName in @('PageUltra','PageOtherAbout','PageSetupUI','PageSetupLaunch','PageSetupSystem','PageInstanceSetup','PageInstanceOverall','PageInstanceMod','PageInstanceExport','PageSpeedRight','PageDownloadInstall','PageOtherHelp','PageOtherHelpDetail','PageLaunchRight','PageSelectRight','PageResource')) {
    $page=[Activator]::CreateInstance($asm.GetType('PCL.'+$pageName))
    if ($pageName -eq 'PageUltra') {
        $page.GetType().GetMethod('UpdateThemeState',$flags).Invoke($page,@()) | Out-Null
        $palette=$page.FindName('PanThemePalette')
        if ($palette.Children.Count -ne 48) { throw 'Theme palette controls missing' }
        $motion=$page.FindName('ComboMotionPreset')
        if ($motion.Items.Count -ne 120) { throw 'Motion selector controls missing' }
    }
    if ($pageName -eq 'PageResource') {
        $kind=$page.GetType().GetProperty('PageType').PropertyType
        $page.PageType=[Enum]::Parse($kind,'Mod')
        $versionBox=$page.FindName('TextSearchVersion')
        $versionBox.Text='1.21.4'
        $page.GetType().GetMethod('UpdateSearchLoaderVisibility',$flags).Invoke($page,@()) | Out-Null
        if ([Windows.Controls.Grid]::GetColumnSpan($versionBox) -ne 2) { throw 'Version/loader columns overlap' }
        $versionBox.Text='all'
        $page.GetType().GetMethod('UpdateSearchLoaderVisibility',$flags).Invoke($page,@()) | Out-Null
        if ([Windows.Controls.Grid]::GetColumnSpan($versionBox) -ne 5) { throw 'Version field did not reclaim full row' }
    }
    foreach($width in @(560,900)) {
        $page.Measure([Windows.Size]::new($width,700))
        $page.Arrange([Windows.Rect]::new(0,0,$width,700))
        if ([double]::IsNaN($page.DesiredSize.Width)) { throw "Invalid layout: $pageName" }
    }
    Write-Output ('Layout loaded: '+$pageName)
}
Write-Output 'PASS: compiled resources, home narrow layout, task failure/retry and sixteen page constructors/layouts'
$app.Shutdown()
