param([string]$Root)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
foreach($name in @('Newtonsoft.Json','ThrottleDebounce')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$name.dll"))|Out-Null}
foreach($name in @('MeloongCore','MeloongCore.Wpf','PCLCS')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\bin\$name.dll"))|Out-Null}
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $Root 'Plain Craft Launcher 2\bin\PCL Ultra.exe'))
function Version($project,$id,$file,$deps='[]',$game='1.20.1',$loader='fabric'){
 return ,([Newtonsoft.Json.Linq.JObject]::Parse(@"
{"id":"$id","project_id":"$project","name":"$project version","version_number":"1.0","version_type":"release","date_published":"2026-01-01T00:00:00Z","loaders":["$loader"],"game_versions":["$game"],"files":[{"primary":true,"filename":"$file","url":"https://cdn.modrinth.com/data/$project/versions/$id/$file","size":3,"hashes":{"sha1":"a9993e364706816aba3e25717850c26c9cd0d89d"}}],"dependencies":$deps}
"@))
}
$script:projects=@{}
$script:versions=@{}
$fetch=[Func[string,Newtonsoft.Json.Linq.JToken]]{
 param($url)
 if($url -match '/project/([^/]+)/version\?'){
  $id=$Matches[1];if(-not $script:projects.ContainsKey($id)){throw "Unknown project $id"}
  return ,$script:projects[$id]
 }
 if($url -match '/v2/version/([^/]+)$'){return ,$script:versions[$Matches[1]]}
 throw "Unexpected URL: $url"
}
$rootVersion=Version 'root' 'vroot' 'root.jar' '[{"dependency_type":"required","project_id":"P7dR8mSH","version_id":"vapi"}]'
$api=Version 'P7dR8mSH' 'vapi' 'fabric-api.jar'
$script:projects['root']=[Newtonsoft.Json.Linq.JArray]::Parse('['+$rootVersion.ToString()+']')
$script:projects['P7dR8mSH']=[Newtonsoft.Json.Linq.JArray]::Parse('['+$api.ToString()+']')
$script:versions['vapi']=$api
$planner=[PCL.UltraBatchMods]::new($fetch)
$plan=$planner.BuildPlan('https://modrinth.com/mod/root','1.20.1','fabric',[Threading.CancellationToken]::None)
if(-not $plan.CanDownload -or $plan.Items.Count -ne 2){throw ('Required dependency plan failed: '+($plan.Errors -join ';'))}
if(-not @($plan.Items|Where-Object ProjectId -eq 'P7dR8mSH').Count){throw 'Fabric API was incorrectly omitted'}
$validPlan=$plan
$testDir=Join-Path $env:TEMP ('ultra-batch-install-'+[guid]::NewGuid().ToString('N'))
$stage=Join-Path $testDir 'stage';$target=Join-Path $testDir 'mods'
New-Item -ItemType Directory -Path $stage,$target|Out-Null
foreach($item in $validPlan.Items){[IO.File]::WriteAllText((Join-Path $stage $item.FileName),'abc',[Text.UTF8Encoding]::new($false))}
[IO.File]::WriteAllText((Join-Path $target 'root.jar'),'original')
$blocked=$false
try{[PCL.UltraBatchInstall]::Commit($validPlan,$stage,$target,[Threading.CancellationToken]::None)}catch{$blocked=$true}
if(-not $blocked -or [IO.File]::ReadAllText((Join-Path $target 'root.jar')) -ne 'original' -or (Get-ChildItem $target).Count -ne 1){throw 'Existing file overwrite guard failed'}
$corruptTarget=Join-Path $testDir 'corrupt-target'
$corruptFile=Join-Path $stage $validPlan.Items[1].FileName
[IO.File]::WriteAllText($corruptFile,'bad',[Text.UTF8Encoding]::new($false))
$rejected=$false
try{[PCL.UltraBatchInstall]::Commit($validPlan,$stage,$corruptTarget,[Threading.CancellationToken]::None)}catch{$rejected=$true}
if(-not $rejected -or (Test-Path -LiteralPath $corruptTarget)){throw 'Corrupt batch wrote files before all hashes passed'}
[IO.File]::WriteAllText($corruptFile,'abc',[Text.UTF8Encoding]::new($false))
$cleanTarget=Join-Path $testDir 'clean-mods'
[PCL.UltraBatchInstall]::Commit($validPlan,$stage,$cleanTarget,[Threading.CancellationToken]::None)
if((Get-ChildItem $cleanTarget).Count -ne 2){throw 'Validated batch installation incomplete'}
foreach($item in $validPlan.Items){if([IO.File]::ReadAllText((Join-Path $cleanTarget $item.FileName)) -ne 'abc'){throw 'Installed content mismatch'}}
$bad=$planner.BuildPlan('https://evil.example/mod/root','1.20.1','fabric',[Threading.CancellationToken]::None)
if($bad.CanDownload -or $bad.Errors.Count -eq 0){throw 'Foreign URL accepted'}
$bad=$planner.BuildPlan('root','latest','fabric',[Threading.CancellationToken]::None)
if($bad.CanDownload){throw 'Ambiguous MC version accepted'}
$script:projects['wrong']=[Newtonsoft.Json.Linq.JArray]::Parse('['+(Version 'wrong' 'vwrong' 'wrong.jar' '[]' '1.21.1').ToString()+']')
$bad=$planner.BuildPlan('wrong','1.20.1','fabric',[Threading.CancellationToken]::None)
if($bad.CanDownload -or $bad.Errors.Count -eq 0){throw 'Wrong MC version accepted'}
$script:projects['collision']=[Newtonsoft.Json.Linq.JArray]::Parse('['+(Version 'collision' 'vother' 'root.jar').ToString()+']')
$bad=$planner.BuildPlan("root`ncollision",'1.20.1','fabric',[Threading.CancellationToken]::None)
if($bad.CanDownload){throw 'Duplicate filename accepted'}
$script:projects['unsafe']=[Newtonsoft.Json.Linq.JArray]::Parse('['+(Version 'unsafe' 'vunsafe' '../bad.jar').ToString()+']')
$bad=$planner.BuildPlan('unsafe','1.20.1','fabric',[Threading.CancellationToken]::None)
if($bad.CanDownload){throw 'Unsafe filename accepted'}
$script:projects['root']=[Newtonsoft.Json.Linq.JArray]::Parse('['+(Version 'root' 'vroot' 'root.jar' '[{"dependency_type":"required","project_id":"wrong","version_id":"vwrong"}]').ToString()+']')
$script:versions['vwrong']=Version 'wrong' 'vwrong' 'wrong.jar' '[]' '1.21.1'
$bad=$planner.BuildPlan('root','1.20.1','fabric',[Threading.CancellationToken]::None)
if($bad.CanDownload){throw 'Incompatible pinned dependency accepted'}
Write-Output 'PASS: batch plan exact MC/loader, pinned required Fabric API, foreign URL rejection, version mismatch, filename collision and unsafe path blocking'
