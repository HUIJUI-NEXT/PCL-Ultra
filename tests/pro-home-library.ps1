param([string]$Root, [string]$ScreenshotDirectory, [switch]$IsolatedFixture)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
$Root = [IO.Path]::GetFullPath($Root)
if (-not $IsolatedFixture) {
    $fixtureCopy = Join-Path ([IO.Path]::GetTempPath()) ('pcl-safe-page-' + [guid]::NewGuid().ToString('N'))
    $copyBin = Join-Path $fixtureCopy 'Plain Craft Launcher 2\bin'
    $copyResources = Join-Path $fixtureCopy 'Plain Craft Launcher 2\Resources'
    New-Item -ItemType Directory -Path $copyBin,$copyResources | Out-Null
    Copy-Item -Path (Join-Path $Root 'Plain Craft Launcher 2\bin\*.dll'),(Join-Path $Root 'Plain Craft Launcher 2\bin\PCL Ultra.exe') -Destination $copyBin
    Copy-Item -LiteralPath (Join-Path $Root 'Plain Craft Launcher 2\Resources\Newtonsoft.Json.dll'),(Join-Path $Root 'Plain Craft Launcher 2\Resources\ThrottleDebounce.dll') -Destination $copyResources
    $scriptCopy = Join-Path $fixtureCopy ([IO.Path]::GetFileName($PSCommandPath))
    Copy-Item -LiteralPath $PSCommandPath -Destination $scriptCopy
    $childArguments = @('-NoProfile','-STA','-ExecutionPolicy','Bypass','-File',$scriptCopy,'-Root',$fixtureCopy,'-IsolatedFixture')
    if ($ScreenshotDirectory) { $childArguments += @('-ScreenshotDirectory',[IO.Path]::GetFullPath($ScreenshotDirectory)) }
    & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" @childArguments
    if ($LASTEXITCODE -ne 0) { throw 'Isolated page fixture failed.' }
    Write-Output ('Retained isolated page fixture: ' + $fixtureCopy)
    return
}
[AppDomain]::CurrentDomain.SetData('APPBASE',$Root)
if (-not [AppContext]::BaseDirectory.StartsWith($Root,[StringComparison]::OrdinalIgnoreCase)) { throw 'Fixture APPBASE escaped temporary copy.' }
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Xaml
$bin = Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach ($name in @('Newtonsoft.Json','ThrottleDebounce')) { [Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$name.dll")) | Out-Null }
foreach ($name in @('MeloongCore','MeloongCore.Wpf','PCLCS')) { [Reflection.Assembly]::LoadFrom((Join-Path $bin "$name.dll")) | Out-Null }
$asm = [Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
[MeloongCore.Main]::Init('PCL-Pro-Isolated-Page-Test')
[MeloongCore.ConfigProviders]::Default = [MeloongCore.JsonConfigProvider]::new((Join-Path ([MeloongCore.Paths]::BaseThenName) 'core-config.json'))
foreach ($entry in [PCL.Settings]::Entries.Values) {
    if ($entry.Source -eq [PCL.Settings+Sources]::Instance) { continue }
    $entry.Source = [PCL.Settings+Sources]::Normal; $entry.Encrypted = $false; $entry.OnChanged = $null
    $entry.Set($entry.DefaultValue,$null)
}
[PCL.Settings]::Entries['SystemSystemCache'].Set((Join-Path $Root 'isolated-cache'),$null)
if (-not [MeloongCore.Paths]::BaseThenName.StartsWith($Root,[StringComparison]::OrdinalIgnoreCase)) { throw 'Fixture config escaped temporary copy.' }
$app = [Activator]::CreateInstance($asm.GetType('PCL.Application'),$true)
$app.InitializeComponent()
# Resource initialization only: explicitly remove both automatic launch paths.
$startupMethod = $app.GetType().GetMethod('Application_Startup',[Reflection.BindingFlags]'Instance,NonPublic')
$startupHandler = [Delegate]::CreateDelegate([Windows.StartupEventHandler],$app,$startupMethod)
$app.remove_Startup($startupHandler)
[Windows.Application].GetField('_startupUri',[Reflection.BindingFlags]'Instance,NonPublic').SetValue($app,$null)
if ($app.StartupUri) { throw 'Fixture retained launcher StartupUri.' }
Write-Output ('Safe isolated page config: ' + [MeloongCore.Paths]::BaseThenName + '; launcher Startup removed; no Show/Run/Dispatcher frame.')
[PCL.UltraMotion]::ReducedMotion = $true
$instanceFlags = [Reflection.BindingFlags]'Instance,NonPublic,Public'
$staticFlags = [Reflection.BindingFlags]'Static,NonPublic,Public'
$libraryType = $asm.GetType('PCL.PageSelectRight')
$entryType = $libraryType.GetNestedType('LibraryEntry',[Reflection.BindingFlags]::NonPublic)
$entryCtor = $entryType.GetConstructors($instanceFlags)[0]
$matches = $libraryType.GetMethod('MatchesSearch',$staticFlags)
$filter = $libraryType.GetMethod('MatchesFilter',$staticFlags)
$module = $asm.GetType('PCL.ModMinecraft')
$selectedField = $module.GetField('_McInstanceSelected',$staticFlags)
$listField = $module.GetField('McInstanceList',$staticFlags)
$oldSelected = $selectedField.GetValue($null)
$oldList = $listField.GetValue($null)
$oldAppearance = [PCL.UltraAppearance]::Current
$count = 0
function Initialize-ProVirtualItems($node) {
    if ($node.GetType().Name.StartsWith('MyVirtualizingElement')) {
        $node = $node.GetType().GetMethod('Init').Invoke($node,@())
    }
    if ($node -is [PCL.MyCard]) {
        $node.MainTextBlock | Out-Null
        # Offscreen controls do not receive Loaded; mirror only the card's safe
        # material refresh, without starting page loaders or application startup.
        [PCL.MyCard].GetMethod('RefreshAppearance',$instanceFlags).Invoke($node,@($node,[EventArgs]::Empty)) | Out-Null
    }
    $children = @()
    for ($i=0; $i -lt [Windows.Media.VisualTreeHelper]::GetChildrenCount($node); $i++) { $children += [Windows.Media.VisualTreeHelper]::GetChild($node,$i) }
    foreach ($child in $children) { Initialize-ProVirtualItems $child }
}
function Assert-RoundedVisualTree($node) {
    if ($node.GetType().Name -eq 'UltraHexSurface') { throw 'Visible workspace retained a polygon surface' }
    for ($i=0; $i -lt [Windows.Media.VisualTreeHelper]::GetChildrenCount($node); $i++) {
        Assert-RoundedVisualTree ([Windows.Media.VisualTreeHelper]::GetChild($node,$i))
    }
}
function New-ProHomeFixture {
    $selectedField.SetValue($null,$fabric)
    $fixturePage = [PCL.PageLaunchRight]::new()
    $fixturePage.RenderDashboardInstance($fabric,$false,$false)
    $fixturePage.RenderDashboardAccount($null,'隔离测试',$false)
    $fixturePage.FindName('PanHint').Visibility = [Windows.Visibility]::Collapsed
    Initialize-ProVirtualItems $fixturePage
    return $fixturePage
}
function New-ProLibraryFixture([bool]$Filled) {
    $fixtureList = [Activator]::CreateInstance($listField.FieldType)
    if ($Filled) {
        $normalList = New-Object 'System.Collections.Generic.List[PCL.ModMinecraft+McInstance]'
        $normalList.Add($fabric)
        $fixtureList.Add([PCL.ModMinecraft+McInstanceCardType]::Star,$normalList)
        $errorList = New-Object 'System.Collections.Generic.List[PCL.ModMinecraft+McInstance]'
        $errorList.Add($broken)
        $fixtureList.Add([PCL.ModMinecraft+McInstanceCardType]::Error,$errorList)
    }
    $listField.SetValue($null,$fixtureList)
    $fixturePage = [PCL.PageSelectRight]::new()
    $fixturePage.FindName('PanAllBack').Visibility = [Windows.Visibility]::Visible
    $fixturePage.FindName('PanLoad').Visibility = [Windows.Visibility]::Collapsed
    foreach ($caption in @('按分类','名称升序','名称降序','Minecraft 版本')) { $fixturePage.FindName('ComboSort').Items.Add($caption) | Out-Null }
    foreach ($caption in @('全部实例','仅收藏','模组实例','原版与快照','需要检查')) { $fixturePage.FindName('ComboFilter').Items.Add($caption) | Out-Null }
    $fixturePage.FindName('ComboSort').SelectedIndex = 0
    $fixturePage.FindName('ComboFilter').SelectedIndex = 0
    if (-not $Filled) { $fixturePage.FindName('SearchBox').Text = 'missing' }
    $libraryType.GetMethod('RenderLibrary',$instanceFlags).Invoke($fixturePage,@()) | Out-Null
    Initialize-ProVirtualItems $fixturePage
    return $fixturePage
}
try {
    # Use in-memory metadata and a nonexistent test path. Do not select through the
    # public setter: that setter intentionally persists the user's selected game.
    $fixtureRoot = Join-Path $env:TEMP ('pcl-pro-readonly-fixture-' + [guid]::NewGuid().ToString('N'))
    $fabric = [PCL.ModMinecraft+McInstance]::new((Join-Path $fixtureRoot 'versions\Fabric Adventure'))
    $fabric.Info = 'Minecraft 1.21.4 Fabric'
    $fabric.State = [PCL.ModMinecraft+McInstance+McInstanceState]::Fabric
    $fabric.IsStar = $true
    $versionType = $fabric.GetType().GetProperty('Version').PropertyType
    $fabric.Version = [Activator]::CreateInstance($versionType,@('1.21.4',$true))
    $fabric.Version.ModLoaderVersions.Add([PCLCS.ModLoaders]::Fabric,'0.16.10')
    $fabric.Logo = 'pack://application:,,,/images/Blocks/Grass.png'
    $entry = $entryCtor.Invoke(@($fabric,'收藏'))
    foreach ($query in @('fabric','1.21.4','1.21.4 FABRIC','Adventure 1.21.4','')) {
        if (-not $matches.Invoke($null,@($entry,$query))) { throw "Expected search match: $query" }
        $count++
    }
    foreach ($query in @('1.20.1','Forge missing','no-such-instance')) {
        if ($matches.Invoke($null,@($entry,$query))) { throw "Unexpected search match: $query" }
        $count++
    }
    foreach ($i in @(0,1,2)) { if (-not $filter.Invoke($null,@($entry,$i))) { throw "Expected filter match: $i" }; $count++ }
    foreach ($i in @(3,4)) { if ($filter.Invoke($null,@($entry,$i))) { throw "Unexpected filter match: $i" }; $count++ }
    $broken = [PCL.ModMinecraft+McInstance]::new((Join-Path $fixtureRoot 'versions\Broken fixture'))
    $broken.State = [PCL.ModMinecraft+McInstance+McInstanceState]::Error
    $broken.Info = 'Missing fixture JSON'
    $broken.Logo = 'pack://application:,,,/images/Blocks/RedstoneBlock.png'
    $brokenEntry = $entryCtor.Invoke(@($broken,'需要检查'))
    if (-not $filter.Invoke($null,@($brokenEntry,4))) { throw 'Error filter omitted broken fixture' }
    if ($filter.Invoke($null,@($brokenEntry,2))) { throw 'Error fixture included in modded filter' }
    if (-not $matches.Invoke($null,@($brokenEntry,'fixture JSON'))) { throw 'Error information not searchable' }
    $count += 3

    $selectedField.SetValue($null,$fabric)
    $tile = [PCL.UltraProInstanceTile]::new($fabric,$false,'模组实例')
    $badge = $tile.GetType().GetField('SelectionText',$instanceFlags).GetValue($tile)
    if (-not $badge.Text.Contains('当前实例')) { throw 'Selected instance badge not rendered' }
    $selectedField.SetValue($null,$null)
    $tile.GetType().GetMethod('RefreshSelection',$instanceFlags).Invoke($tile,@($null,[EventArgs]::Empty)) | Out-Null
    if ($badge.Text.Contains('当前实例')) { throw 'Selected instance badge did not clear' }
    $count += 2

    $homeCard = [PCL.UltraHomeCard]::new()
    $homeCard.SetState('Fabric Adventure','Minecraft 1.21.4 Fabric',$false)
    $description = $homeCard.GetType().GetField('DescriptionText',$instanceFlags).GetValue($homeCard)
    if ($description.Text -ne 'Fabric Adventure') { throw 'Home card did not use instance metadata' }
    $homeCard.SetState($null,$null,$false)
    if ($description.Text -eq 'Fabric Adventure') { throw 'Home card did not reset empty state' }
    $homeCard.SetState('Broken fixture','Missing fixture JSON',$true)
    $primary = $homeCard.GetType().GetField('PrimaryAction',$instanceFlags).GetValue($homeCard)
    if ($primary.Text -ne '检查实例目录') { throw 'Broken home card did not expose inspection action' }
    $count += 3

    # Swap only the in-memory dictionary. No files, accounts or game processes.
    $emptyList = [Activator]::CreateInstance($listField.FieldType)
    $listField.SetValue($null,$emptyList)
    $library = [Activator]::CreateInstance($libraryType)
    $library.FindName('PanAllBack').Visibility = [Windows.Visibility]::Visible
    $library.FindName('PanLoad').Visibility = [Windows.Visibility]::Collapsed
    foreach ($caption in @('按分类','名称升序','名称降序','Minecraft 版本')) { $library.FindName('ComboSort').Items.Add($caption) | Out-Null }
    foreach ($caption in @('全部实例','仅收藏','模组实例','原版与快照','需要检查')) { $library.FindName('ComboFilter').Items.Add($caption) | Out-Null }
    $library.FindName('ComboSort').SelectedIndex = 0
    $library.FindName('ComboFilter').SelectedIndex = 0
    $render = $libraryType.GetMethod('RenderLibrary',$instanceFlags)
    $render.Invoke($library,@()) | Out-Null
    if ($library.FindName('PanEmpty').Visibility -ne [Windows.Visibility]::Visible) { throw 'Library empty state not visible' }
    if ($library.FindName('BtnCopyResults').IsEnabled) { throw 'Empty library allowed copying nonexistent results' }
    $count += 2
    $library.FindName('SearchBox').Text = 'missing'
    $render.Invoke($library,@()) | Out-Null
    if ($library.FindName('LabEmptyTitle').Text -ne '没有匹配的实例') { throw 'Search empty-state message incorrect' }
    if ($library.FindName('BtnClearSearch').Visibility -ne [Windows.Visibility]::Visible) { throw 'Search reset action missing' }
    $count += 2
    $populatedLibrary = New-ProLibraryFixture $true
    $resultField = $libraryType.GetField('ResultNames',$instanceFlags)
    $search = $populatedLibrary.FindName('SearchBox')
    $searchHint = $populatedLibrary.FindName('LabLibrarySearchHint')
    $clearQuery = $populatedLibrary.FindName('BtnClearLibraryQuery')
    if ($searchHint.Visibility -ne 'Visible' -or $clearQuery.Visibility -ne 'Collapsed') { throw 'Empty library search did not show a watermark' }
    $search.Text = '1.21.4　FABRIC'
    $populatedLibrary.FindName('ComboFilter').SelectedIndex = 1
    $render.Invoke($populatedLibrary,@()) | Out-Null
    if ($resultField.GetValue($populatedLibrary).Count -ne 1 -or $resultField.GetValue($populatedLibrary)[0] -ne $fabric.Name) { throw 'Full-width-space search returned wrong results' }
    if ($searchHint.Visibility -ne 'Collapsed' -or $clearQuery.Visibility -ne 'Visible') { throw 'Typed text did not replace the search watermark and show the clear action' }
    $clearQuery.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
    if ($search.Text -ne '' -or $populatedLibrary.FindName('ComboFilter').SelectedIndex -ne 1) { throw 'Clearing the search keyword removed the selected filter or left text behind' }
    $populatedLibrary.FindName('ComboFilter').SelectedIndex = 0
    $render.Invoke($populatedLibrary,@()) | Out-Null
    if ($populatedLibrary.FindName('BtnResetToolbar').IsEnabled) { throw 'Clearing unrestricted filters remained actionable' }
    $count += 5
    if ($resultField.GetValue($populatedLibrary).Count -ne 2) { throw 'Populated library omitted fixture instances' }
    if ($populatedLibrary.FindName('PanMain').Margin.Left -ne 25) { throw 'Library lost upstream 25px page rhythm' }
    if (@($populatedLibrary.FindName('PanInstanceResults').Children | Where-Object { $_ -is [PCL.MyCard] }).Count -lt 1) { throw 'Compact library should group instances in native PCL cards' }
    $viewSwitch=$libraryType.GetMethod('BtnView_Click',$instanceFlags)
    $viewSwitch.Invoke($populatedLibrary,@($populatedLibrary.FindName('BtnViewGrid'),[Windows.RoutedEventArgs]::new())) | Out-Null
    if (@($populatedLibrary.FindName('PanInstanceResults').Children | Where-Object { $_ -is [Windows.Controls.Primitives.UniformGrid] }).Count -lt 1) { throw 'Grid view switch did not retain the alternative instance view' }
    $viewSwitch.Invoke($populatedLibrary,@($populatedLibrary.FindName('BtnViewCompact'),[Windows.RoutedEventArgs]::new())) | Out-Null
    $count+=3
    $populatedLibrary.FindName('ComboFilter').SelectedIndex = 1
    $render.Invoke($populatedLibrary,@()) | Out-Null
    if ($resultField.GetValue($populatedLibrary).Count -ne 1 -or $resultField.GetValue($populatedLibrary)[0] -ne $fabric.Name) { throw 'Favorite UI filter returned wrong results' }
    $populatedLibrary.FindName('ComboFilter').SelectedIndex = 4
    $render.Invoke($populatedLibrary,@()) | Out-Null
    if ($resultField.GetValue($populatedLibrary).Count -ne 1 -or $resultField.GetValue($populatedLibrary)[0] -ne $broken.Name) { throw 'Error UI filter returned wrong results' }
    $populatedLibrary.FindName('ComboFilter').SelectedIndex = 0
    $populatedLibrary.FindName('SearchBox').Text = '1.21.4 FABRIC'
    $render.Invoke($populatedLibrary,@()) | Out-Null
    if ($resultField.GetValue($populatedLibrary).Count -ne 1 -or $resultField.GetValue($populatedLibrary)[0] -ne $fabric.Name) { throw 'Combined UI search returned wrong results' }
    $populatedLibrary.FindName('SearchBox').Clear()
    $populatedLibrary.FindName('ComboSort').SelectedIndex = 1
    $render.Invoke($populatedLibrary,@()) | Out-Null
    if ($resultField.GetValue($populatedLibrary)[0] -ne $broken.Name) { throw 'Ascending name sort incorrect' }
    $populatedLibrary.FindName('ComboSort').SelectedIndex = 2
    $render.Invoke($populatedLibrary,@()) | Out-Null
    if ($resultField.GetValue($populatedLibrary)[0] -ne $fabric.Name) { throw 'Descending name sort incorrect' }
    $count += 6

    foreach ($theme in @('frost','graphite')) {
      $options = [PCL.UltraAppearanceOptions]::new()
      $options.MaterialPreset = $theme
      [PCL.UltraAppearance]::Preview($options)
      $homePage = New-ProHomeFixture
      $library = New-ProLibraryFixture $false
      $populatedLibrary = New-ProLibraryFixture $true
      foreach ($page in @($homePage,$library,$populatedLibrary)) {
        foreach ($width in @(420,560,900)) {
            $page.Measure([Windows.Size]::new($width,780))
            $page.Arrange([Windows.Rect]::new(0,0,$width,780))
            $page.UpdateLayout()
            Initialize-ProVirtualItems $page
            $page.UpdateLayout()
            Assert-RoundedVisualTree $page
            $count++
            $names = if ($page -is [PCL.PageLaunchRight]) { @('CardProWelcome','BtnProLaunch','BtnProLibrary','BtnProDiscover','BtnProTasks') } else { @('SearchBox','ComboSort','ComboFilter','BtnViewGrid','BtnViewCompact') }
            foreach ($name in $names) {
                $control = $page.FindName($name)
                if ($control.Visibility -ne [Windows.Visibility]::Visible) { continue }
                if ($control.ActualWidth -le 0) { throw "Unmeasured control: $name at $width" }
                $bounds = $control.TransformToAncestor($page).TransformBounds([Windows.Rect]::new(0,0,$control.ActualWidth,$control.ActualHeight))
                if ($bounds.Left -lt -1 -or $bounds.Right -gt ($width+1)) { throw "Horizontal clipping: $name at $width ($bounds)" }
                $count++
            }
            if ($page -is [PCL.PageLaunchRight]) {
                $quickActions = $page.FindName('PanProQuickActions')
                $expected = if ($quickActions.ActualWidth -lt 590) { 1 } elseif ($quickActions.ActualWidth -lt 850) { 2 } else { 3 }
                if ($quickActions.Columns -ne $expected) { throw "Home quick actions not responsive at $width" }
            } else {
                $selection = $page.FindName('PanLibrarySelectionLayout')
                $actions = $page.FindName('PanLibrarySelectedActions')
                if ([Windows.Controls.Grid]::GetRow($actions) -ne [int]($selection.ActualWidth -lt 680)) {
                    throw "Selected instance actions did not reflow at $width"
                }
                $count++
            }
        }
      }
    }
    if ($ScreenshotDirectory) {
        New-Item -ItemType Directory -Path $ScreenshotDirectory -Force | Out-Null
        foreach ($theme in @('frost','graphite')) {
          $options = [PCL.UltraAppearanceOptions]::new()
          $options.MaterialPreset = $theme
          [PCL.UltraAppearance]::Preview($options)
          Write-Output ('THEME=' + $theme + '; Surface=' + $app.Resources['UltraProBrushSurface'].Color)
          $homePage = New-ProHomeFixture
          $library = New-ProLibraryFixture $false
          $filledLibrary = New-ProLibraryFixture $true
          foreach ($item in @(@('home',$homePage),@('library-empty',$library),@('library',$filledLibrary))) {
            $page = $item[1]
            foreach ($width in @(420,980)) {
            $captureHeight = if ($width -lt 600) { 1900 } elseif ($item[0] -eq 'library') { 1520 } else { 1280 }
            $page.Measure([Windows.Size]::new($width,$captureHeight)); $page.Arrange([Windows.Rect]::new(0,0,$width,$captureHeight)); $page.UpdateLayout()
            Initialize-ProVirtualItems $page
            $page.UpdateLayout()
            $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($width,$captureHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32)
            $canvas = [Windows.Media.DrawingVisual]::new()
            $drawing = $canvas.RenderOpen()
            $drawing.DrawRectangle($app.Resources['UltraProBrushCanvas'],$null,[Windows.Rect]::new(0,0,$width,$captureHeight))
            $drawing.Close()
            $bitmap.Render($canvas)
            $bitmap.Render($page)
            $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
            $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
            $path = Join-Path $ScreenshotDirectory ('pro-' + $item[0] + '-' + $theme + '-' + $width + '.png')
            $stream = [IO.File]::Create($path)
            try { $encoder.Save($stream) } finally { $stream.Dispose() }
            Write-Output ('SCREENSHOT=' + $path)
            }
          }
        }
    }
    if (Test-Path -LiteralPath $fixtureRoot) { throw 'Read-only fixture unexpectedly created files' }
    Write-Output ("PASS: {0} home/library search, filter, selection, empty-state and narrow-layout checks. No user game directories or credentials modified." -f $count)
} finally {
    $selectedField.SetValue($null,$oldSelected)
    $listField.SetValue($null,$oldList)
    [PCL.UltraAppearance]::Preview($oldAppearance)
    $app.Shutdown()
}
