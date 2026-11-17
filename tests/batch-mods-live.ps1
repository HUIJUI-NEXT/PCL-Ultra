param([string]$Root,[switch]$DownloadToTemp)
$ErrorActionPreference='Stop'
if(-not $Root){$Root=Split-Path -Parent $PSScriptRoot}
Add-Type -AssemblyName PresentationFramework
foreach($n in @('Newtonsoft.Json','ThrottleDebounce')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\Resources\$n.dll"))|Out-Null}
foreach($n in @('MeloongCore','MeloongCore.Wpf','PCLCS')){[Reflection.Assembly]::LoadFrom((Join-Path $Root "Plain Craft Launcher 2\bin\$n.dll"))|Out-Null}
[Reflection.Assembly]::LoadFrom((Join-Path $Root 'Plain Craft Launcher 2\bin\PCL Ultra.exe'))|Out-Null
$fetch=[Func[string,Newtonsoft.Json.Linq.JToken]]{
 param($url)
 $response=Invoke-WebRequest -UseBasicParsing -Uri $url -Headers @{'User-Agent'='HuiJui-forge/PCL-Ultra metadata integration test'} -TimeoutSec 25
 return ,([Newtonsoft.Json.Linq.JToken]::Parse($response.Content))
}
$planner=[PCL.UltraBatchMods]::new($fetch)
$plan=$planner.BuildPlan("https://modrinth.com/mod/sodium`nhttps://modrinth.com/mod/fabric-api",'1.20.1','fabric',[Threading.CancellationToken]::None)
if(-not $plan.CanDownload){throw ('Live metadata matching failed: '+($plan.Errors -join '; '))}
foreach($item in $plan.Items){Write-Output ($item.ProjectId+' '+$item.VersionId+' '+$item.FileName+' '+$item.Size+' B')}
Write-Output ('PASS live Modrinth metadata plan: '+$plan.Items.Count+' files')
if($DownloadToTemp){
 $dir=Join-Path $env:TEMP ('ultra-live-batch-'+[guid]::NewGuid().ToString('N'))
 $stage=Join-Path $dir 'stage';$target=Join-Path $dir 'mods'
 New-Item -ItemType Directory $stage|Out-Null
 foreach($item in $plan.Items){Invoke-WebRequest -UseBasicParsing -Uri $item.DownloadUrl -Headers @{'User-Agent'='HuiJui-forge/PCL-Ultra integration test'} -OutFile (Join-Path $stage $item.FileName) -TimeoutSec 60}
 [PCL.UltraBatchInstall]::Commit($plan,$stage,$target,[Threading.CancellationToken]::None)
 if((Get-ChildItem -LiteralPath $target -File).Count -ne $plan.Items.Count){throw 'Live temporary install count mismatch'}
 Write-Output ('PASS downloaded and hash-verified temporary batch installation: '+$target)
}else{Write-Output 'Metadata only: no JAR downloads or installation'}
