param([string]$Root)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName PresentationCore
$bin = Join-Path $Root 'Plain Craft Launcher 2\bin'
[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe')) | Out-Null
$dock = New-Object PCL.UltraDock
$dock.SetItems([string[]]@('Launch','Download','Settings','Ultra'), [string[]]@('','','',''))
$dock.Measure([Windows.Size]::new(800,40))
$dock.Arrange([Windows.Rect]::new(0,0,800,40))
$dock.SelectItem(3,$false)
if ($dock.SelectedIndex -ne 3) { throw 'Select last item failed' }
$dock.SetVisibleItems([bool[]]@(1,0,1,1))
if ($dock.IsItemVisible(1)) { throw 'Hidden item remained visible' }
$dock.SelectItem(1,$true)
if ($dock.SelectedIndex -ne 3) { throw 'User selected hidden item' }
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$thumb=$dock.GetType().GetField('Thumb',$flags).GetValue($dock)
$thumb.RenderTransform.X=22
$dock.SelectItem(3,$false)
if ($thumb.RenderTransform.X -eq 22) { throw 'Same-item snap failed' }
$dock.SetItemText(3,'Ultra Dashboard')
$dock.SetVisibleItems([bool[]]@(0,0,0,0))
if ($thumb.Visibility -ne [Windows.Visibility]::Collapsed) { throw 'Empty dock thumb visible' }
$dock.SetVisibleItems([bool[]]@(1,1,1,1))
if ($thumb.Visibility -ne [Windows.Visibility]::Visible) { throw 'Restored dock thumb hidden' }
$window=[Windows.Window]::new()
$window.ShowInTaskbar=$false; $window.Left=-10000; $window.Top=-10000
$window.Width=700; $window.Height=90; $window.Content=$dock
try {
    $window.Show()
    $dock.SelectItem(0,$false)
    [PCL.UltraMotion]::ReducedMotion=$true
    $dock.GetType().GetMethod('OnRendering',$flags).Invoke($dock,@($null,[EventArgs]::Empty)) | Out-Null
    if ($thumb.RenderTransform.HasAnimatedProperties -or $thumb.HasAnimatedProperties) { throw 'Reduced motion did not stop active dock transition' }
    [PCL.UltraMotion]::ReducedMotion=$false
    $window.Content=$null
    $dock.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.FrameworkElement]::UnloadedEvent))
    $attached=$dock.GetType().GetField('_RenderingAttached',$flags).GetValue($dock)
    if ($attached) { throw 'Dock leaked rendering callback after unload' }
    $window.Content=$dock
    $dock.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.FrameworkElement]::LoadedEvent))
    $dock.SelectItem(3,$false)
    if ($dock.SelectedIndex -ne 3) { throw 'Reloaded dock selection failed' }
} finally { $window.Close() }
Write-Output 'PASS: Dock selection, hidden-item rejection, same-item snap, relayout, empty state and unload/reload lifecycle'
