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
$sample=[Windows.Controls.TextBlock]::new()
$sample.Style=$app.Resources[[Windows.Controls.TextBlock]]
if ([Windows.Media.TextOptions]::GetTextFormattingMode($sample).ToString() -ne 'Ideal') { throw 'Text formatting style not applied' }
if ([Windows.Media.TextOptions]::GetTextRenderingMode($sample).ToString() -ne 'ClearType') { throw 'Native text antialiasing style not applied' }
if (-not $sample.UseLayoutRounding -or -not $sample.SnapsToDevicePixels) { throw 'Text pixel alignment not applied' }
foreach($preset in [PCL.UltraThemeCatalog]::Presets) {
    [PCL.ModUltraTheme]::ApplyTheme($preset.Key)
    if ([PCL.ModUltraTheme]::CurrentTheme -ne $preset.Key) { throw 'Theme key not applied' }
    foreach($lightness in @(48,54)) {
        $color=[PCL.UltraContrast]::TitleColor($preset.Hue,$preset.Saturation,$lightness)
        $overlay=[Windows.Media.Color]::FromRgb([byte][Math]::Round($color.R*231.0/255+24),[byte][Math]::Round($color.G*231.0/255+24),[byte][Math]::Round($color.B*231.0/255+24))
        if ([PCL.UltraContrast]::WhiteRatio($overlay) -lt 5.0) { throw 'Title bar contrast below threshold' }
    }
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
$keyboardWindow=[Windows.Window]::new()
$keyboardWindow.ShowInTaskbar=$false; $keyboardWindow.Left=-10000; $keyboardWindow.Top=-10000
$keyboardWindow.Width=200; $keyboardWindow.Height=90; $keyboardWindow.Content=$button
try {
    $keyboardWindow.Show()
    $button.Focus() | Out-Null
    [Windows.Input.Keyboard]::Focus($button) | Out-Null
    $source=[Windows.PresentationSource]::FromVisual($button)
    foreach($key in @([Windows.Input.Key]::Enter,[Windows.Input.Key]::Space)) {
        $eventArgs=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,$source,0,$key)
        $eventArgs.RoutedEvent=[Windows.Input.Keyboard]::KeyDownEvent
        $button.RaiseEvent($eventArgs)
        if (-not $eventArgs.Handled) { throw 'Button key event not consumed' }
    }
    if ($script:clickCount -ne 1) { throw 'Space key-down activated the button before release' }
    $eventArgs=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,$source,0,[Windows.Input.Key]::Space)
    $eventArgs.RoutedEvent=[Windows.Input.Keyboard]::KeyUpEvent
    $button.RaiseEvent($eventArgs)
    if (-not $eventArgs.Handled) { throw 'Space key-up event not consumed' }
    if ($script:clickCount -ne 2) { throw 'Keyboard activation did not raise exactly two clicks' }
    $button.IsEnabled=$false
    $eventArgs=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,$source,0,[Windows.Input.Key]::Enter)
    $eventArgs.RoutedEvent=[Windows.Input.Keyboard]::KeyDownEvent
    $button.RaiseEvent($eventArgs)
    if ($script:clickCount -ne 2) { throw 'Disabled button handled keyboard activation' }
} finally { $keyboardWindow.Close() }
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
        $page.SelectProSection(0)
        $page.GetType().GetMethod('UpdateThemeState',$flags).Invoke($page,@()) | Out-Null
        $palette=$page.FindName('PanThemePalette')
        if ($palette.Children.Count -ne 156) { throw 'Theme palette controls missing' }
        $search=$page.FindName('TextThemeSearch')
        $search.Text='spectrum-35-2'
        $visible=@($palette.Children | Where-Object Visibility -eq ([Windows.Visibility]::Visible))
        if ($visible.Count -ne 1) { throw 'Theme search did not isolate the requested key' }
        $search.Text='no-such-palette'
        if (@($palette.Children | Where-Object Visibility -eq ([Windows.Visibility]::Visible)).Count -ne 0) { throw 'Theme search empty state failed' }
        $search.Text=''
        if (@($palette.Children | Where-Object Visibility -eq ([Windows.Visibility]::Visible)).Count -ne 156) { throw 'Clearing theme search did not restore palette' }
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
        $search=$page.FindName('TextSearchName')
        $source=$page.FindName('ComboSearchSource')
        foreach($w in @($search,$source,$versionBox)) {
            $w.Measure([Windows.Size]::new(220,100)); if ([double]::IsNaN($w.DesiredSize.Width)) { throw 'Search control invalid size' }
        }
    }
    foreach($width in @(560,900)) {
        $page.Measure([Windows.Size]::new($width,700))
        $page.Arrange([Windows.Rect]::new(0,0,$width,700))
        if ([double]::IsNaN($page.DesiredSize.Width)) { throw "Invalid layout: $pageName" }
        $page.UpdateLayout()
        $namesToCheck=@()
        if ($pageName -eq 'PageUltra') { $namesToCheck=@('CardAppearance','CardTheme','ComboMotionPreset','MotionPreview') }
        if ($pageName -eq 'PageResource') { $namesToCheck=@('TextSearchName','TextSearchVersion','ComboSearchSource','ComboSearchTag','BtnSearchRun') }
        foreach($controlName in $namesToCheck) {
            $control=$page.FindName($controlName)
            if ($control.Visibility -ne [Windows.Visibility]::Visible) { continue }
            if ($control.ActualWidth -le 0) { throw "Unmeasured control: $pageName/$controlName at width $width" }
            $bounds=$control.TransformToAncestor($page).TransformBounds([Windows.Rect]::new(0,0,$control.ActualWidth,$control.ActualHeight))
            if ($bounds.Left -lt -1 -or $bounds.Right -gt ($width+1)) { throw "Horizontal clipping: $pageName/$controlName at width $width ($bounds)" }
        }
    }
    Write-Output ('Layout loaded: '+$pageName)
}
Write-Output 'PASS: compiled resources, home narrow layout, task failure/retry and sixteen page constructors/layouts'
foreach($dialogName in @('MyMsgText','MyMsgInput','MyMsgSelect')) {
    $converter=New-Object PCL.ModMain+MyMsgBoxConverter
    $converter.Title='Dialog layout test'; $converter.Text='Readable body text for dialog regression.'
    $converter.Button1='Continue'; $converter.Button2='Cancel'
    if ($dialogName -eq 'MyMsgSelect') { $converter.Content=@() } else { $converter.Content='' }
    $constructor=$asm.GetType('PCL.'+$dialogName).GetConstructors()[0]
    $arguments=New-Object object[] 1
    $arguments[0]=$converter.PSObject.BaseObject
    $dialog=$constructor.Invoke($arguments)
    $dialog.Measure([Windows.Size]::new(760,600))
    $dialog.Arrange([Windows.Rect]::new(0,0,$dialog.DesiredSize.Width,$dialog.DesiredSize.Height))
    $border=$dialog.FindName('PanBorder')
    if ($border.CornerRadius.TopLeft -ne 18) { throw "Dialog surface not updated: $dialogName" }
    if ($dialog.FindName('LabTitle').Text -ne $converter.Title) { throw "Dialog initialization incomplete: $dialogName" }
}
Write-Output 'PASS: text, input and selection dialog construction and surface layout'
$app.Shutdown()
