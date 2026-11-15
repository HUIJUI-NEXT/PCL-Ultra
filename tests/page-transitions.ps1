param([string]$Root)
$ErrorActionPreference='Stop'
if (-not $Root) { $Root=Split-Path -Parent $PSScriptRoot }
Add-Type -AssemblyName PresentationFramework
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach($dll in @('Newtonsoft.Json','ThrottleDebounce')) { [Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$dll.dll")) | Out-Null }
foreach($dll in @('MeloongCore','MeloongCore.Wpf','PCLCS')) { [Reflection.Assembly]::LoadFrom((Join-Path $bin "$dll.dll")) | Out-Null }
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
$app=[Activator]::CreateInstance($asm.GetType('PCL.Application'),$true)
$app.InitializeComponent()
$page=New-Object PCL.MyPageRight
$panel=[Windows.Controls.StackPanel]::new()
$card=New-Object PCL.UltraHomeCard
$panel.Children.Add($card) | Out-Null
$page.Child=$panel
$page.Measure([Windows.Size]::new(700,600))
$page.Arrange([Windows.Rect]::new(0,0,700,600))
[PCL.UltraMotion]::ReducedMotion=$true
for($i=0;$i -lt 5;$i++) {
    $page.PageOnEnter()
    $page.PageOnExit()
    $page.PageOnForceExit()
    if ($page.PageState.ToString() -ne 'Empty') { throw 'Force exit did not clear state' }
    if ($card.HasAnimatedProperties) { throw 'Force exit retained WPF animations' }
    if (-not $card.IsHitTestVisible) { throw 'Force exit left card disabled' }
}
Write-Output 'PASS: five rapid page enter/exit/force-exit cycles restore state and hit testing'
$app.Shutdown()
