param([string]$Root)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
foreach($name in @('Newtonsoft.Json','ThrottleDebounce')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$name.dll"))|Out-Null}
foreach($name in @('MeloongCore','MeloongCore.Wpf','PCLCS')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\bin\$name.dll"))|Out-Null}
[Reflection.Assembly]::LoadFrom((Join-Path $Root 'Plain Craft Launcher 2\bin\PCL Ultra.exe'))|Out-Null
$app=[Windows.Application]::new()
try {
    # Set() below only changes this process's cache. Never call Save/Settings.Set,
    # open the launcher, pump Startup, or read any persisted account settings.
    foreach($entry in [PCL.Settings]::Entries.Values){if($entry.Source -ne [PCL.Settings+Sources]::Instance){$entry.Set($entry.DefaultValue,$null)}}
    foreach($strength in @(0,300,600)){
        [PCL.Settings]::Entries['UiLauncherTransparent'].Set($strength,$null)
        $menu=[Windows.Controls.ContextMenu]::new();$menu.Opacity=0.35
        $item=[PCL.MyMenuItem]::new();$item.Header='Fixture menu';$menu.Items.Add($item)|Out-Null
        $item.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.FrameworkElement]::LoadedEvent))
        if($menu.Opacity -ne 1){throw "Material strength $strength faded popup text"}
        $item.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.FrameworkElement]::UnloadedEvent))
    }
    Write-Output 'PASS: 3 material strengths retain popup content opacity; process-local cached defaults only, no settings saves or launcher Startup.'
} finally {$app.Shutdown()}
