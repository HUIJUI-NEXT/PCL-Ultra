param([string]$Root)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Xaml
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
foreach($name in @('Newtonsoft.Json','ThrottleDebounce')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$name.dll"))|Out-Null}
foreach($name in @('MeloongCore','MeloongCore.Wpf','PCLCS')){[Reflection.Assembly]::LoadFrom((Join-Path $bin "$name.dll"))|Out-Null}
$fixtureRoot=Join-Path $env:TEMP 'PCL-Hex-Shared-Controls-Isolated'
New-Item -ItemType Directory -Path $fixtureRoot -Force|Out-Null
[MeloongCore.Main]::Init('PCL-Hex-Shared-Controls-Isolated')
[MeloongCore.ConfigProviders]::Default=[MeloongCore.JsonConfigProvider]::new((Join-Path $fixtureRoot 'settings.json'))
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe'))
$app=[Activator]::CreateInstance($asm.GetType('PCL.Application'),$true);$app.InitializeComponent()
[PCL.Settings]::Entries['SystemSystemCache'].Set((Join-Path $fixtureRoot 'cache'),$null)
[PCL.UltraMotion]::ReducedMotion=$true
$flags=[Reflection.BindingFlags]'Public,NonPublic,Instance'
$checks=0
function Layout-Control($control,[double]$width=300,[double]$height=100){
    # An unattached offscreen control has no logical-tree implicit style lookup.
    if($control.Style -eq $null -and $app.Resources.Contains($control.GetType())){$control.Style=$app.Resources[$control.GetType()]}
    $control.Measure([Windows.Size]::new($width,$height));$control.Arrange([Windows.Rect]::new(0,0,$width,$height));$control.ApplyTemplate()|Out-Null;$control.UpdateLayout()
}
function Assert-RoundedSurface($surface,[double]$minimum,[string]$label){
    if($surface.GetType() -ne [Windows.Controls.Border]){throw "$label must use a plain Border, without polygon geometry"}
    if($surface.CornerRadius.TopLeft -lt $minimum -or $surface.CornerRadius.TopRight -lt $minimum -or $surface.CornerRadius.BottomLeft -lt $minimum -or $surface.CornerRadius.BottomRight -lt $minimum){throw "$label lost rounded corners"}
}
function Get-VisualTextBlocks($node){
    if($node -is [Windows.Controls.TextBlock]){Write-Output $node}
    for($i=0;$i -lt [Windows.Media.VisualTreeHelper]::GetChildrenCount($node);$i++){
        Get-VisualTextBlocks ([Windows.Media.VisualTreeHelper]::GetChild($node,$i))
    }
}
try{
    foreach($theme in @('frost','graphite','porcelain')){
        $options=[PCL.UltraAppearanceOptions]::new();$options.MaterialPreset=$theme
        [PCL.UltraProDesign]::Apply($app,$options)
        [PCL.UltraProLegacyTheme]::Apply($app,$options)
        $box=[PCL.MyTextBox]::new();$box.HintText='Fixture placeholder'
        Layout-Control $box
        Assert-RoundedSurface ($box.Template.FindName('border',$box)) 8 'Text input'
        if($box.Template.FindName('PART_ContentHost',$box) -eq $null){throw 'Text editing host missing'}
        if($box.Template.FindName('labHint',$box).Text -ne 'Fixture placeholder'){throw 'Text placeholder lost'}
        $box.Text='Unicode 你好';$box.Select(1,4)
        if($box.SelectedText -ne 'nico'){throw 'Text selection semantics changed'}
        $box.ValidateRules.Add([PCL.ValidateNullOrWhiteSpace]::new())
        $box.Validate()
        if(-not $box.IsValidated){throw 'Valid fixture rejected'}
        $script:lastValidation=$null;$script:validationChanges=0
        $box.add_ValidateChanged({param($sender,$args)$script:validationChanges++;$script:lastValidation=$sender.ValidateResult})
        $box.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.FrameworkElement]::LoadedEvent))
        if($script:validationChanges -ne 1 -or $script:lastValidation -ne ''){throw 'Loaded validation did not publish the initial result'}
        $other=[PCL.MyTextBox]::new();$other.ValidateResult='Another input error'
        $other.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.FrameworkElement]::LoadedEvent))
        $other.ValidateResult='Other input'
        $other.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.FrameworkElement]::UnloadedEvent))
        if($script:validationChanges -ne 1){throw 'Other input notified this text box subscriber'}
        $oldHint=$box.Template.FindName('labHint',$box);$oldTemplate=$box.Template
        $box.Template=$null;$box.Template=$oldTemplate;Layout-Control $box
        if($box.Text -ne 'Unicode 你好' -or $box.ValidateRules.Count -ne 1){throw 'Retemplating lost input or validation rules'}
        if([Object]::ReferenceEquals($oldHint,$box.Template.FindName('labHint',$box))){throw 'Retemplating did not replace template children'}
        $box.GetType().GetField('IsTextChanged',$flags).SetValue($box,$true)
        $box.ValidateResult='First invalid value'
        $wrong=$box.Template.FindName('labWrong',$box)
        if($wrong.Visibility -ne [Windows.Visibility]::Visible -or $wrong.Height -ne 21 -or $wrong.Opacity -ne 1){throw 'Reduced-motion validation did not reach visible final state'}
        $box.ValidateResult='Latest invalid value'
        if($wrong.Text -ne 'Latest invalid value' -or $script:validationChanges -ne 3 -or $script:lastValidation -ne $wrong.Text){throw 'Changed invalid message was not synchronized to the label and confirmation subscriber'}
        $box.ValidateResult='Latest invalid value'
        if($script:validationChanges -ne 3){throw 'Unchanged validation result sent a redundant notification'}
        $box.ShowValidateResult=$false
        if($wrong.Visibility -ne [Windows.Visibility]::Collapsed -or $box.IsValidated){throw 'Disabling detail did not preserve the invalid result'}
        $box.ShowValidateResult=$true
        if($wrong.Visibility -ne [Windows.Visibility]::Visible -or $wrong.Text -ne 'Latest invalid value'){throw 'Re-enabling detail did not restore the current error'}
        $box.Template=$null
        $box.ValidateResult='While no template'
        $box.Template=$oldTemplate;Layout-Control $box
        $nextWrong=$box.Template.FindName('labWrong',$box)
        if([Object]::ReferenceEquals($wrong,$nextWrong) -or $wrong.Text -ne 'Latest invalid value' -or $nextWrong.Text -ne 'While no template' -or $nextWrong.Visibility -ne [Windows.Visibility]::Visible){throw 'The current error did not transfer cleanly to the replacement template'}
        $wrong=$nextWrong
        $box.ValidateResult=''
        if($wrong.Visibility -ne [Windows.Visibility]::Collapsed -or $wrong.Height -ne 0){throw 'Reduced-motion validation did not clear error state'}
        $box.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.FrameworkElement]::UnloadedEvent))
        $box.ValidateResult='Detached error'
        if($script:validationChanges -ne 5){throw 'Unloaded editor notified a live confirmation subscriber'}
        $box.ValidateResult='';$box.IsEnabled=$false
        if($box.Foreground.Color -ne $app.Resources['UltraProBrushMuted'].Color){throw 'Disabled text color is not semantic muted'}
        $box.IsEnabled=$true;$box.HasBackground=$false
        $box.GetType().GetMethod('RefreshColor',$flags).Invoke($box,@())|Out-Null
        if($box.Background.Color.A -ne 0){throw 'HasBackground=False no longer transparent'}
        $checks+=19

        $combo=[PCL.MyComboBox]::new();$combo.IsEditable=$true;$combo.HintText='Editable fixture';$combo.Text='initial'
        Layout-Control $combo
        Assert-RoundedSurface ($combo.Template.FindName('border',$combo)) 8 'Combo input'
        Assert-RoundedSurface ($combo.Template.FindName('dropDownBorder',$combo)) 8 'Combo popup'
        $editor=$combo.Template.FindName('PART_EditableTextBox',$combo)
        if(-not ($editor -is [PCL.MyTextBox])){throw 'Editable ComboBox lost MyTextBox integration'}
        $before=$editor.ChangedEventList.Count
        $combo.OnApplyTemplate();$combo.OnApplyTemplate()
        if($editor.ChangedEventList.Count -ne $before){throw 'Retemplating duplicated editable text event forwarding'}
        $script:forwarded=0
        $combo.add_TextChanged({param($sender,$args)$script:forwarded++})
        $combo.Text='changed fixture'
        if($combo.Text -ne 'changed fixture' -or $script:forwarded -ne 1){throw "Editable forwarding changed or duplicated ($script:forwarded)"}
        $popup=$combo.Template.FindName('PART_Popup',$combo)
        if($popup.PopupAnimation -ne [Windows.Controls.Primitives.PopupAnimation]::None){throw 'Combo popup animates with reduced motion'}
        $combo.IsEnabled=$false
        if($combo.Foreground.Color -ne $app.Resources['UltraProBrushMuted'].Color){throw 'Combo disabled foreground unreadable'}
        $combo.IsEnabled=$true;$combo.IsEditable=$false
        Layout-Control $combo
        $forwarder=$combo.GetType().GetField('EditableChangedHandler',$flags).GetValue($combo)
        if($editor.ChangedEventList.Contains($forwarder)){throw 'Old editor retained forwarding handler after template replacement'}
        $combo.Items.Add('First')|Out-Null;$combo.Items.Add('Second')|Out-Null;$combo.SelectedIndex=1
        if($combo.Text -ne 'Second'){throw 'Noneditable selection behavior changed'}
        $checks+=9

        foreach($editable in @($false,$true)){
            $native=[Windows.Controls.ComboBox]::new();$native.IsEditable=$editable
            $native.Items.Add('Native first')|Out-Null;$native.Items.Add('Native selected')|Out-Null
            $native.SelectedIndex=1
            Layout-Control $native 260 42
            Assert-RoundedSurface ($native.Template.FindName('border',$native)) 8 'Native combo input'
            $nativeDrop=$native.Template.FindName('dropDownBorder',$native)
            Assert-RoundedSurface $nativeDrop 8 'Native combo popup'
            if($native.Foreground.Color -ne $app.Resources['UltraProBrushText'].Color){throw 'Native combo selected foreground does not match material'}
            if($nativeDrop.MinWidth -lt ($native.ActualWidth-1)){throw "Native combo popup narrower than control ($($nativeDrop.MinWidth) < $($native.ActualWidth))"}
            $nativeDrop.Measure([Windows.Size]::new([double]::PositiveInfinity,320))
            if($nativeDrop.DesiredSize.Width -lt ($native.ActualWidth-1)){throw 'Native combo measured popup width below control width'}
            if($editable){
                $nativeEditor=$native.Template.FindName('PART_EditableTextBox',$native)
                if(-not ($nativeEditor -is [Windows.Controls.TextBox])){throw 'Native editable combo lost its editing host'}
                $native.Text='Native typed'
                if($nativeEditor.Text -ne 'Native typed' -or $native.Text -ne 'Native typed'){throw 'Native editable combo text not synchronized'}
            }else{
                $selectedTexts=@(Get-VisualTextBlocks $native|Where-Object Text -eq 'Native selected')
                if($selectedTexts.Count -lt 1){throw 'Native combo selected content is not rendered'}
                foreach($text in $selectedTexts){if($text.Foreground.Color -ne $app.Resources['UltraProBrushText'].Color){throw 'Native combo selected content unreadable on current material'}}
            }
            $checks+=7
        }
        $nativeOption=[Windows.Controls.ComboBoxItem]::new();$nativeOption.Content='Native hover option'
        Layout-Control $nativeOption 240 36
        Assert-RoundedSurface ($nativeOption.Template.FindName('ItemBorder',$nativeOption)) 6 'Native combo option'
        $highlightKey=[Windows.Controls.ComboBoxItem].GetField('IsHighlightedPropertyKey',[Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
        $setReadOnly=[Windows.DependencyObject].GetMethod('SetValue',$flags,$null,[type[]]@([Windows.DependencyPropertyKey],[object]),$null)
        $setReadOnly.Invoke($nativeOption,@($highlightKey,$true))|Out-Null
        if(-not $nativeOption.IsHighlighted -or $nativeOption.Background.Color -ne $app.Resources['UltraProBrushAccentSoft'].Color){throw 'Native option hover state lost material highlight'}
        $nativeOption.IsEnabled=$false
        if($nativeOption.Foreground.Color -ne $app.Resources['UltraProBrushMuted'].Color){throw 'Native disabled option foreground not muted'}
        $checks+=3

        $item=[PCL.MyComboBoxItem]::new();$item.Content='Option';$item.IsSelected=$true
        Layout-Control $item 240 36
        Assert-RoundedSurface ($item.Template.FindName('ItemBorder',$item)) 6 'Compact combo item'
        if($item.Background.Color -ne $app.Resources['UltraProBrushAccentSoft'].Color){throw 'Selected option does not use semantic highlight'}
        $item.IsEnabled=$false
        if($item.Opacity -gt 0.5 -or $item.Foreground.Color -ne $app.Resources['UltraProBrushMuted'].Color){throw 'Disabled selected option not visibly disabled'}
        $checks+=3

        $row=[PCL.MyListItem]::new();$row.Title='Fixture row';$row.Info='Fixture detail';$row.Type=[PCL.MyListItem+CheckType]::CheckBox
        Layout-Control $row 360 52
        Assert-RoundedSurface $row.RectBack 9 'List row hover'
        if(-not $row.Focusable){throw 'Interactive list item not keyboard focusable'}
        $script:rowClicks=0;$row.add_Click({param($sender,$args)$script:rowClicks++})
        $activate=$row.GetType().GetMethod('ActivateItem',$flags)
        $clickArgs=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,[Environment]::TickCount,[Windows.Input.MouseButton]::Left)
        $activate.Invoke($row,@($row,$clickArgs))|Out-Null
        if(-not $row.Checked -or $script:rowClicks -ne 1){throw 'List activation lost Click or Check behavior'}
        $clickArgs=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,[Environment]::TickCount,[Windows.Input.MouseButton]::Left)
        $activate.Invoke($row,@($row,$clickArgs))|Out-Null
        if($row.Checked -or $script:rowClicks -ne 2){throw 'List checkbox second activation incorrect'}
        $row.IsEnabled=$false
        $activate.Invoke($row,@($row,$clickArgs))|Out-Null
        if($script:rowClicks -ne 2 -or $row.Checked){throw 'Disabled row executed an action'}
        if($row.Foreground.Color -ne $app.Resources['UltraProBrushMuted'].Color){throw 'Disabled row does not use semantic text'}
        if($row.LabInfo.Foreground.Color -ne $app.Resources['UltraProBrushMuted'].Color){throw 'List detail does not use semantic text'}
        $checks+=7
    }
    $outer=[PCL.MyScrollViewer]::new()
    $inner=[Windows.Controls.ScrollViewer]::new();$inner.Height=48
    $panel=[Windows.Controls.StackPanel]::new()
    $panel.Children.Add($inner)|Out-Null
    $tall=[Windows.Controls.Border]::new();$tall.Height=400
    $panel.Children.Add($tall)|Out-Null
    $outer.Content=$panel
    Layout-Control $outer 320 120
    if($outer.ScrollBar -eq $null -or $outer.ScrollableHeight -le 0){throw 'Detached viewer did not apply its scroll template'}
    $oldBar=$outer.ScrollBar
    $template=$outer.Template
    $outer.Template=$null;$outer.Template=$template
    Layout-Control $outer 320 120
    if($outer.ScrollBar -eq $null -or [Object]::ReferenceEquals($oldBar,$outer.ScrollBar)){throw 'Retemplated viewer retained the old scrollbar'}
    $checks+=2

    [PCL.UltraMotion]::ReducedMotion=$false
    if([PCL.UltraMotion]::Enabled){
        $groupName=$outer.GetType().GetField('ScrollAnimationName',$flags).GetValue($outer)
        try{
            $outer.PerformVerticalOffsetDelta(-120)
            if([PCL.ModAnimation]::AniIsRun($groupName)){throw 'Wheel at the top edge started an empty animation'}
            $outer.PerformVerticalOffsetDelta(10000)
            if(-not [PCL.ModAnimation]::AniIsRun($groupName)){throw 'Scroll destination was not scheduled'}
            $group=[PCL.ModAnimation]::AniGroups[$groupName]
            $outer.PerformVerticalOffsetDelta(120)
            if(-not [Object]::ReferenceEquals($group,[PCL.ModAnimation]::AniGroups[$groupName])){throw 'Wheel input repeatedly restarted an unchanged boundary destination'}
            $changeArgs=[Windows.Controls.ScrollChangedEventArgs].GetConstructors($flags)[0].Invoke(@(
                [Windows.Vector]::new(0,10),[Windows.Vector]::new(0,10),[Windows.Size]::new(320,400),
                [Windows.Vector]::new(0,20),[Windows.Size]::new(320,48),[Windows.Vector]::new(0,0)))
            $changeArgs.RoutedEvent=[Windows.Controls.ScrollViewer]::ScrollChangedEvent
            $inner.RaiseEvent($changeArgs)
            if(-not [Object]::ReferenceEquals($group,[PCL.ModAnimation]::AniGroups[$groupName])){throw 'Nested scroll changed the outer viewer destination'}
            $checks+=4
        }finally{
            [PCL.ModAnimation]::AniStop($groupName)
        }
    }
    [PCL.UltraMotion]::ReducedMotion=$true

    foreach($name in @('PageSetupLaunch','PageSetupSystem','PageSetupUI','PageDownloadInstall','PageResource','PageInstanceOverall','PageSelectRight')){
        $page=[Activator]::CreateInstance($asm.GetType('PCL.'+$name))
        foreach($width in @(600,1000)){
            $page.Measure([Windows.Size]::new($width,800));$page.Arrange([Windows.Rect]::new(0,0,$width,800));$page.UpdateLayout()
            if([double]::IsNaN($page.DesiredSize.Width) -or [double]::IsInfinity($page.DesiredSize.Height)){throw "Invalid shared-control page layout: $name/$width"}
            $checks++
        }
    }
    Write-Output ("PASS: {0} shared rounded input/list validation, template lifecycle, single event forwarding, disabled state, reduced-motion and 600/1000 page-layout checks. Settings/config and cache were isolated under TEMP; no user settings or files were written." -f $checks)
}finally{$app.Shutdown()}
