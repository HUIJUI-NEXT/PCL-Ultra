param([string]$Root, [switch]$IsolatedFixture)
$ErrorActionPreference='Stop'
if (-not $Root) { $Root=Split-Path -Parent $PSScriptRoot }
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
    & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" @childArguments
    if ($LASTEXITCODE -ne 0) { throw 'Isolated page fixture failed.' }
    Write-Output ('Retained isolated page fixture: ' + $fixtureCopy)
    return
}
[AppDomain]::CurrentDomain.SetData('APPBASE',$Root)
if (-not [AppContext]::BaseDirectory.StartsWith($Root,[StringComparison]::OrdinalIgnoreCase)) { throw 'Fixture APPBASE escaped temporary copy.' }
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Xaml
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach($name in @('Newtonsoft.Json','ThrottleDebounce')) { [Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$name.dll"))|Out-Null }
foreach($name in @('MeloongCore','MeloongCore.Wpf','PCLCS')) { [Reflection.Assembly]::LoadFrom((Join-Path $bin "$name.dll"))|Out-Null }
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
[MeloongCore.Main]::Init('PCL-Pro-Isolated-Page-Test')
[MeloongCore.ConfigProviders]::Default = [MeloongCore.JsonConfigProvider]::new((Join-Path ([MeloongCore.Paths]::BaseThenName) 'core-config.json'))
foreach ($entry in [PCL.Settings]::Entries.Values) {
    if ($entry.Source -eq [PCL.Settings+Sources]::Instance) { continue }
    $entry.Source = [PCL.Settings+Sources]::Normal; $entry.Encrypted = $false; $entry.OnChanged = $null
    $entry.Set($entry.DefaultValue,$null)
}
[PCL.Settings]::Entries['SystemSystemCache'].Set((Join-Path $Root 'isolated-cache'),$null)
if (-not [MeloongCore.Paths]::BaseThenName.StartsWith($Root,[StringComparison]::OrdinalIgnoreCase)) { throw 'Fixture config escaped temporary copy.' }
$app=[Activator]::CreateInstance($asm.GetType('PCL.Application'),$true)
$app.InitializeComponent()
# Resource initialization only: explicitly remove both automatic launch paths.
$startupMethod = $app.GetType().GetMethod('Application_Startup',[Reflection.BindingFlags]'Instance,NonPublic')
$startupHandler = [Delegate]::CreateDelegate([Windows.StartupEventHandler],$app,$startupMethod)
$app.remove_Startup($startupHandler)
[Windows.Application].GetField('_startupUri',[Reflection.BindingFlags]'Instance,NonPublic').SetValue($app,$null)
if ($app.StartupUri) { throw 'Fixture retained launcher StartupUri.' }
Write-Output ('Safe isolated page config: ' + [MeloongCore.Paths]::BaseThenName + '; launcher Startup removed; no Show/Run/Dispatcher frame.')
[PCL.UltraMotion]::ReducedMotion=$true
$flags=[Reflection.BindingFlags]'Instance,NonPublic,Public'
$module=$asm.GetType('PCL.ModMinecraft')
$selected=$module.GetField('_McInstanceSelected',[Reflection.BindingFlags]'Static,NonPublic')
$oldSelected=$selected.GetValue($null)
$checks=0
try {
    # Metadata-only fixtures. Never invoke public selection, favorite, deletion,
    # login or launch operations, all of which intentionally alter real state.
    $fixtureRoot=Join-Path $env:TEMP ('pcl-pro-workspace-readonly-'+[guid]::NewGuid().ToString('N'))
    $instance=[PCL.ModMinecraft+McInstance]::new((Join-Path $fixtureRoot 'versions\Workspace Fabric 1.21.4'))
    $instance.State=[PCL.ModMinecraft+McInstance+McInstanceState]::Fabric
    $instance.Info='Minecraft 1.21.4 · Fabric'
    $instance.Version=[PCLCS.McVersion]::new('1.21.4',$true)
    $instance.Version.ModLoaderVersions.Add([PCLCS.ModLoaders]::Fabric,'0.16.10')
    $instance.Logo='pack://application:,,,/images/Blocks/Grass.png'
    $instance.IsStar=$true
    $broken=[PCL.ModMinecraft+McInstance]::new((Join-Path $fixtureRoot 'versions\Broken fixture'))
    $broken.State=[PCL.ModMinecraft+McInstance+McInstanceState]::Error
    $broken.Info='Fixture JSON is missing'
    if ([PCL.UltraProWorkspaceUi]::VersionCaption($instance) -ne '1.21.4') { throw 'Version metadata incorrect' }
    if ([PCL.UltraProWorkspaceUi]::LoaderCaption($instance) -ne 'Fabric') { throw 'Loader metadata incorrect' }
    if ([PCL.UltraProWorkspaceUi]::CanManage($broken)) { throw 'Broken instance allowed management' }
    if ([PCL.UltraProWorkspaceUi]::CanManage($null)) { throw 'Missing instance allowed management' }
    $checks+=4
    if (-not [PCL.UltraProWorkspaceUi]::IsPixelArtIcon('pack://application:,,,/images/Blocks/Grass.png')) { throw 'Built-in Minecraft pixel art lost nearest-neighbor policy' }
    if ([PCL.UltraProWorkspaceUi]::IsPixelArtIcon('C:\fixture\custom-avatar.png')) { throw 'Custom image incorrectly treated as Minecraft pixel art' }
    if ([PCL.UltraProWorkspaceUi]::IsPixelArtIcon('https://example.invalid/photo.png')) { throw 'Generic image incorrectly treated as Minecraft pixel art' }
    $checks+=3
    foreach($theme in @('frost','graphite','porcelain')) {
        $options=[PCL.UltraAppearanceOptions]::new();$options.MaterialPreset=$theme
        [PCL.UltraProDesign]::Apply($app,$options)
        [PCL.UltraProLegacyTheme]::Apply($app,$options)
        $page=[PCL.PageLaunchRight]::new()
        foreach($name in @('BtnProInstanceSettings','BtnProOpenFolder','BtnProMods','BtnProFavorite','BtnProCopyPath','BtnProAvatar')) {
            if ($page.FindName($name).IsEnabled) { throw "First-frame dashboard enabled $name before metadata was bound" }
            $checks++
        }
        $firstLibrary=[PCL.PageSelectRight]::new()
        foreach($name in @('BtnSelectedSettings','BtnSelectedFolder')) {
            if ($firstLibrary.FindName($name).IsEnabled) { throw "First-frame library enabled $name before metadata was bound" }
            $checks++
        }
        $page.FindName('PanHint').Visibility=[Windows.Visibility]::Collapsed
        $page.RenderDashboardInstance($null,$false,$false)
        $page.RenderDashboardAccount($null,'',$false)
        if ($page.FindName('BtnProLaunch').Text -ne '前往游戏库') { throw 'Empty dashboard launch action incorrect' }
        if ($page.FindName('CardProRecent').Visibility -ne [Windows.Visibility]::Collapsed) { throw 'Empty dashboard displayed inactive instance tools' }
        $checks++
        foreach($name in @('BtnProInstanceSettings','BtnProOpenFolder','BtnProMods','BtnProFavorite','BtnProCopyPath')) {
            if ($page.FindName($name).IsEnabled) { throw "Empty dashboard enabled $name" }
            $checks++
        }
        if ($page.FindName('LabProAccount').Text -ne '尚未选择角色') { throw 'No-account state not explicit' }
        if ($page.FindName('BtnProAccount').Text -ne '选择或登录账号') { throw 'No-account action incorrect' }
        if ($page.FindName('BtnProAvatar').IsEnabled) { throw 'No-account state enabled avatar editor' }
        $page.RenderDashboardAvatar($null)
        if ($page.FindName('LabProAvatarFallback').Visibility -ne [Windows.Visibility]::Visible) { throw 'Missing avatar did not use fallback' }
        $avatarImage=[Windows.Media.DrawingImage]::new([Windows.Media.GeometryDrawing]::new([Windows.Media.Brushes]::CadetBlue,$null,[Windows.Media.RectangleGeometry]::new([Windows.Rect]::new(0,0,20,20))))
        $page.RenderDashboardAvatar($avatarImage)
        if ($page.FindName('ImgProAvatar').Source -ne $avatarImage -or $page.FindName('LabProAvatarFallback').Visibility -ne [Windows.Visibility]::Collapsed) { throw 'Avatar render interface lost the provided image' }
        $page.RenderDashboardAvatar($null)
        if (-not ($page.FindName('CardProWelcome') -is [PCL.MyCard])) { throw 'Home must use the native PCL card and separate shadow chrome' }
        if ([Math]::Abs($page.FindName('CardProWelcome').CornerRadius.TopLeft - 18) -gt 0.01) { throw 'Home card rounded radius contract changed' }
        foreach($name in @('PanProSession','CardProRecent')) {
            if (-not ($page.FindName($name) -is [PCL.MyCard]) -or $page.FindName($name).MainChrome -eq $null) { throw "Secondary surface lost native PCL card chrome: $name" }
            if ($page.FindName($name).CornerRadius.TopLeft -lt 14 -or $page.FindName($name).CornerRadius.TopLeft -gt 18) { throw "Secondary card radius outside modern PCL range: $name" }
            $checks++
        }
        $checks+=2
        $checks+=3
        if ($page.FindName('PanMain').Margin.Left -ne 25 -or $page.FindName('PanMain').Margin.Right -ne 25) { throw 'Home lost upstream 25px page rhythm' }
        $pathParent=[Windows.Media.VisualTreeHelper]::GetParent($page.FindName('LabProPath'))
        if (-not ($page.FindName('LabProPath').Parent -is [Windows.Controls.Expander]) -or $page.FindName('LabProPath').Parent.IsExpanded) { throw 'Instance path should remain available in collapsed details' }
        $checks+=2
        $selected.SetValue($null,$instance)
        $page.RenderDashboardInstance($instance,$false,$false)
        $page.RenderDashboardAccount('TestPlayer','隔离测试角色',$false)
        $instanceIcon = $page.FindName('PanProInstanceIcon').Children[0]
        $originalSource = $instanceIcon.Child.Source
        $originalPixels = New-Object byte[] ($originalSource.PixelWidth * $originalSource.PixelHeight * 4)
        $originalSource.CopyPixels($originalPixels, $originalSource.PixelWidth * 4, 0)
        $page.RenderDashboardInstance($instance,$false,$false)
        if (-not [Object]::ReferenceEquals($instanceIcon,$page.FindName('PanProInstanceIcon').Children[0])) { throw 'Unchanged dashboard unnecessarily rebuilt the instance icon' }
        $oldLogo = $instance.Logo
        try {
            $instance.Logo = 'pack://application:,,,/images/Blocks/RedstoneBlock.png'
            $page.RenderDashboardInstance($instance,$false,$false)
            $updatedIcon = $page.FindName('PanProInstanceIcon').Children[0]
            if ([Object]::ReferenceEquals($instanceIcon,$updatedIcon)) { throw 'Dashboard kept a stale icon after instance logo changed' }
            $updatedSource = $updatedIcon.Child.Source
            $updatedPixels = New-Object byte[] ($updatedSource.PixelWidth * $updatedSource.PixelHeight * 4)
            $updatedSource.CopyPixels($updatedPixels, $updatedSource.PixelWidth * 4, 0)
            if ([Convert]::ToBase64String($originalPixels) -eq [Convert]::ToBase64String($updatedPixels)) { throw 'Dashboard did not render the updated instance logo pixels' }
        } finally {
            $instance.Logo = $oldLogo
            $page.RenderDashboardInstance($instance,$false,$false)
        }
        $checks+=3
        if ($page.FindName('LabProInstance').Text -ne $instance.Name) { throw 'Dashboard instance is not metadata-driven' }
        if ($page.FindName('LabProPath').Text -ne $instance.PathVersion) { throw 'Dashboard instance path incorrect' }
        if ($page.FindName('LabProAccount').Text -ne 'TestPlayer') { throw 'Dashboard role incorrect' }
        if (-not $page.FindName('LabProAccountKind').Text.Contains('本地缓存')) { throw 'Cached role incorrectly presented as authenticated' }
        if ($page.FindName('PanProMetadata').Children.Count -ne 3) { throw 'Version/loader/favorite metadata missing' }
        if ($page.FindName('CardProRecent').Visibility -ne [Windows.Visibility]::Visible) { throw 'Dashboard did not restore tools for a selected instance' }
        $checks++
        foreach($name in @('BtnProInstanceSettings','BtnProOpenFolder','BtnProMods','BtnProFavorite','BtnProCopyPath')) {
            if (-not $page.FindName($name).IsEnabled) { throw "Valid dashboard disabled $name" }
            $checks++
        }
        $checks+=5
        $page.RenderDashboardInstance($instance,$true,$false)
        if ($page.FindName('BtnProLaunch').Text -ne '查看启动进度') { throw 'Launching dashboard did not show progress action' }
        $page.RenderDashboardInstance($instance,$false,$true)
        if ($page.FindName('LabProRuntime').Text -ne 'Minecraft 正在运行') { throw 'Running dashboard status incorrect' }
        $page.RenderDashboardInstance($broken,$false,$false)
        if ($page.FindName('BtnProLaunch').Text -ne '检查实例目录') { throw 'Broken instance did not offer inspection' }
        if ($page.FindName('BtnProInstanceSettings').IsEnabled -or $page.FindName('BtnProMods').IsEnabled) { throw 'Broken instance exposed unsafe configuration actions' }
        if (-not $page.FindName('LabProDescription').Text.Contains('Fixture JSON')) { throw 'Broken instance lost diagnostic metadata' }
        foreach($name in @('BtnProOpenFolder','BtnProCopyPath','BtnProFavorite')) {
            if (-not $page.FindName($name).IsEnabled) { throw "Broken instance unnecessarily disabled $name" }
            $checks++
        }
        $checks+=5
        # Add and remove one unique metadata-only lock entry. No worker is started.
        $lockType=$asm.GetType('PCL.ModMinecraft+McInstanceLock')
        $lockMap=$lockType.GetField('LockedPaths',[Reflection.BindingFlags]'Static,NonPublic').GetValue($null)
        $lockKey=[MeloongCore.PathUtils]::ForCompare($instance.PathVersion)
        if (-not $lockMap.TryAdd($lockKey,$null)) { throw 'Unique fixture path was already locked' }
        try {
            $page.RenderDashboardInstance($instance,$false,$false)
            foreach($name in @('BtnProLaunch','BtnProInstanceSettings','BtnProMods','BtnProFavorite')) {
                if ($page.FindName($name).IsEnabled) { throw "Locked dashboard enabled $name" }
                $checks++
            }
            foreach($name in @('BtnProOpenFolder','BtnProCopyPath')) {
                if (-not $page.FindName($name).IsEnabled) { throw "Locked dashboard disabled read-only action $name" }
                $checks++
            }
            if ($page.FindName('LabProStatus').Text -ne '实例正在修改') { throw 'Locked dashboard status incorrect' }
            if ([PCL.UltraProWorkspaceUi]::CanManage($instance)) { throw 'Locked instance allowed management' }
            $lockedTile=[PCL.UltraProInstanceTile]::new($instance,$false,'锁定测试')
            foreach($fieldName in @('SelectAction','FavoriteAction')) {
                if ($lockedTile.GetType().GetField($fieldName,$flags).GetValue($lockedTile).IsEnabled) { throw "Locked tile enabled $fieldName" }
                $checks++
            }
            $lockedMenu=$lockedTile.GetType().GetMethod('CreateMenu',$flags).Invoke($lockedTile,@())
            foreach($item in $lockedMenu.Items) {
                if ($item -is [Windows.Controls.MenuItem] -and $item.Header -in @('选为当前实例','实例详情与设置','管理模组','取消收藏','删除实例…') -and $item.IsEnabled) { throw 'Locked tile exposed a mutating context action' }
            }
            $checks+=3
        } finally {
            $ignoredWorker=$null
            $lockMap.TryRemove($lockKey,[ref]$ignoredWorker)|Out-Null
        }
        $page.RenderDashboardInstance($instance,$false,$false)
        foreach($width in @(420,560,860,900,1180)) {
            $page.Measure([Windows.Size]::new($width,900));$page.Arrange([Windows.Rect]::new(0,0,$width,900));$page.UpdateLayout()
            $hero=$page.FindName('PanProHero');$session=$page.FindName('PanProSession')
            $stacked=$hero.ActualWidth -lt 760
            if ([Windows.Controls.Grid]::GetRow($session) -ne [int]$stacked) { throw "Dashboard session layout wrong at $width" }
            foreach($name in @('CardProWelcome','PanProSession','BtnProLaunch','BtnProAccount','BtnProLibrary','BtnProDiscover','BtnProStudio')) {
                $control=$page.FindName($name)
                $bounds=$control.TransformToAncestor($page).TransformBounds([Windows.Rect]::new(0,0,$control.ActualWidth,$control.ActualHeight))
                if ($control.ActualWidth -le 0 -or $bounds.Left -lt -1 -or $bounds.Right -gt ($width+1)) { throw "Workspace horizontal clipping: $theme/$name/$width ($bounds)" }
                $checks++
            }
            $checks++
        }
        foreach($compact in @($false,$true)) {
            $tile=[PCL.UltraProInstanceTile]::new($instance,$compact,'模组实例')
            if ($tile.GetType().BaseType -ne [Windows.Controls.Border] -or $tile.CornerRadius.TopLeft -ne 16) { throw 'Instance tile must be a rounded Border with radius 16' }
            $menu=$tile.GetType().GetMethod('CreateMenu',$flags).Invoke($tile,@())
            $headers=@($menu.Items|Where-Object {$_ -is [Windows.Controls.MenuItem]}|ForEach-Object Header)
            foreach($header in @('选为当前实例','实例详情与设置','管理模组','打开实例目录','复制实例路径','复制实例名称','取消收藏','删除实例…')) {
                if ($headers -notcontains $header) { throw "Missing real context action: $header" }
                $checks++
            }
            foreach($width in @(310,460)) {
                $tile.Measure([Windows.Size]::new($width,1000));$tile.Arrange([Windows.Rect]::new(0,0,$width,$tile.DesiredSize.Height));$tile.UpdateLayout()
                if ($tile.DesiredSize.Width -gt ($width+1)) { throw "Tile horizontal overflow at $width" }
                $checks++
            }
        }
        $badTile=[PCL.UltraProInstanceTile]::new($broken,$false,'需要检查')
        $badMenu=$badTile.GetType().GetMethod('CreateMenu',$flags).Invoke($badTile,@())
        foreach($item in $badMenu.Items) {
            if ($item -is [Windows.Controls.MenuItem] -and $item.Header -in @('选为当前实例','实例详情与设置','管理模组') -and $item.IsEnabled) { throw 'Broken tile context action incorrectly enabled' }
        }
        $checks++
        $button=[PCL.UltraProActionButton]::new('隔离动作',[char]0xE768,$null,$true)
        $button.Measure([Windows.Size]::new(250,80));$button.Arrange([Windows.Rect]::new(0,0,200,44));$button.ApplyTemplate()|Out-Null;$button.UpdateLayout()
        if (-not ($button -is [Windows.Controls.Button])) { throw 'Action lost native keyboard semantics' }
        if ([Windows.Automation.AutomationProperties]::GetName($button) -ne '隔离动作') { throw 'Action accessible name missing' }
        if ($button.Template.FindName('Chrome',$button) -eq $null) { throw 'Semantic action template did not instantiate' }
        $buttonChrome=$button.Template.FindName('Chrome',$button)
        if ($buttonChrome.GetType() -ne [Windows.Controls.Border] -or $buttonChrome.CornerRadius.TopLeft -lt 8 -or $buttonChrome.CornerRadius.TopLeft -gt 10) { throw 'Action must use a plain rounded Border with radius 8-10' }
        if ($button.Background.Color -ne $app.Resources['UltraProBrushAccentSoft'].Color -or $button.Foreground.Color -ne $app.Resources['UltraProBrushAccent'].Color) { throw 'Primary action lost original PCL accent hierarchy' }
        $checks++
        $checks++
        $checks+=3
    }
    if (Test-Path -LiteralPath $fixtureRoot) { throw 'Metadata-only test created fixture files' }
    Write-Output ("PASS: {0} second-round dashboard, account-empty, real metadata, semantic button, context-menu and responsive-layout assertions. No login, launch, favorite or delete actions executed." -f $checks)
} finally {
    $selected.SetValue($null,$oldSelected)
    $app.Shutdown()
}
