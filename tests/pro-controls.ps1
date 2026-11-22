param([string]$Root)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
Add-Type -AssemblyName PresentationFramework
$bin = Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach ($name in @('Newtonsoft.Json','ThrottleDebounce')) { [Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$name.dll")) | Out-Null }
foreach ($name in @('MeloongCore','MeloongCore.Wpf','PCLCS')) { [Reflection.Assembly]::LoadFrom((Join-Path $bin "$name.dll")) | Out-Null }
$asm = [Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
$app = [Activator]::CreateInstance($asm.GetType('PCL.Application'),$true)
$app.InitializeComponent()
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
function Field($target,$name) { $target.GetType().GetField($name,$flags).GetValue($target) }
function KeyEvent($target,$key,$up=$false) {
    $source = [Windows.PresentationSource]::FromVisual($target)
    $event = [Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,$source,0,$key)
    $event.RoutedEvent = if ($up) { [Windows.Input.Keyboard]::KeyUpEvent } else { [Windows.Input.Keyboard]::KeyDownEvent }
    $target.RaiseEvent($event)
}
$window = [Windows.Window]::new()
$window.ShowInTaskbar = $false; $window.Left = -10000; $window.Top = -10000
$window.Width = 700; $window.Height = 280
$stack = [Windows.Controls.StackPanel]::new()
$window.Content = $stack
try {
    [PCL.UltraMotion]::ReducedMotion = $true
    $dock = [PCL.UltraDock]::new()
    $dock.SetItems([string[]]@('Launch','Download','Settings'),[string[]]@([char]0xE768,[char]0xE896,''))
    $expandedWidth = $dock.Width
    $dock.Compact = $true
    if ($dock.Width -ge $expandedWidth) { throw 'Compact dock did not reduce width' }
    $dock.SelectItem(2,$false)
    $dock.Compact = $false
    if ($dock.SelectedIndex -ne 2 -or [Math]::Abs($dock.Width - $expandedWidth) -gt 1) { throw "Compact toggle changed selection or width (selection $($dock.SelectedIndex), width $($dock.Width), expected $expandedWidth)" }
    $stack.Children.Add($dock) | Out-Null
    $button = [PCL.MyButton]::new(); $button.Text = 'Primary'; $button.Height = 34
    $icon = [PCL.MyIconTextButton]::new(); $icon.Text = 'Icon action'
    $stack.Children.Add($button) | Out-Null; $stack.Children.Add($icon) | Out-Null
    $card = [PCL.MyCard]::new(); $card.Title = 'Collapsible'; $card.CanSwap = $true
    $card.SwapControl = [Windows.Controls.StackPanel]::new()
    $card.SwapControl.Children.Add([Windows.Controls.TextBlock]::new()) | Out-Null
    $card.Children.Add($card.SwapControl) | Out-Null
    $stack.Children.Add($card) | Out-Null
    $window.Show(); $window.UpdateLayout()
    $script:buttonClicks = 0; $script:iconClicks = 0
    $button.add_Click({ $script:buttonClicks++ }); $icon.add_Click({ $script:iconClicks++ })
    KeyEvent $button Enter; KeyEvent $icon Enter
    if ($script:buttonClicks -ne 1 -or $script:iconClicks -ne 1) { throw 'Keyboard action did not fire exactly once' }
    KeyEvent $button Space; KeyEvent $icon Space
    if (-not (Field $button 'IsKeyboardDown') -or -not (Field $icon 'IsKeyboardDown')) { throw 'Space did not show pressed state' }
    $button.IsEnabled = $false; $icon.IsEnabled = $false
    if ((Field $button 'IsKeyboardDown') -or (Field $icon 'IsKeyboardDown')) { throw 'Disabled button retained pressed state' }
    KeyEvent $button Enter; KeyEvent $icon Enter
    if ($script:buttonClicks -ne 1 -or $script:iconClicks -ne 1) { throw 'Disabled button executed an action' }
    KeyEvent $card Enter
    if (-not $card.IsSwapped -or $card.SwapControl.Visibility -ne 'Collapsed') { throw 'Reduced-motion keyboard collapse failed' }
    KeyEvent $card Enter
    if ($card.IsSwapped -or $card.SwapControl.Visibility -ne 'Visible') { throw 'Keyboard expand failed' }
    [PCL.UltraMotion]::Intensity = [double]::NaN
    if ([PCL.UltraMotion]::Intensity -ne 1) { throw 'Motion intensity accepted NaN' }
    [PCL.UltraMotion]::Intensity = 0
    if ([PCL.UltraMotion]::Enabled -or [PCL.UltraMotion]::Duration(200).TotalMilliseconds -ne 0) { throw 'Zero intensity did not disable transitions' }
    [PCL.UltraMotion]::ApplyOpacity($button,0.6,160,0)
    if ($button.Opacity -ne 0.6 -or $button.HasAnimatedProperties) { throw 'Reduced-motion opacity left an active clock' }
    $stack.Children.Clear()
    foreach ($control in @($button,$icon,$card,$dock)) {
        $control.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.FrameworkElement]::UnloadedEvent))
    }
    if ((Field $button 'MotionSubscribed') -or (Field $icon 'MotionSubscribed') -or (Field $card 'AppearanceSubscribed') -or (Field $dock '_MotionSubscribed') -or (Field $dock '_RenderingAttached')) { throw 'Unloaded controls retained global callbacks' }
    Write-Output 'PASS: compact navigation, keyboard activation, disabled cancellation, card collapse, motion bounds and unloaded callback cleanup'
} finally {
    [PCL.UltraMotion]::Intensity = 1
    $window.Close()
    $app.Shutdown()
}
