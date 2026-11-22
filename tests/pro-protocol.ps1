param([string]$Root)
$ErrorActionPreference='Stop'
if (-not $Root) { $Root=Split-Path -Parent $PSScriptRoot }
Add-Type -AssemblyName PresentationFramework
$bin=Join-Path $Root 'Plain Craft Launcher 2\bin'
[Reflection.Assembly]::LoadFrom((Join-Path $Root 'Plain Craft Launcher 2\Resources\Newtonsoft.Json.dll')) | Out-Null
foreach($dll in @('MeloongCore','MeloongCore.Wpf','PCLCS')) { [Reflection.Assembly]::LoadFrom((Join-Path $bin "$dll.dll")) | Out-Null }
[Reflection.Assembly]::LoadFrom((Join-Path $bin 'PCL Ultra.exe')) | Out-Null
$cases=@{
    'example.invalid'='example.invalid:25565'
    'Example.INVALID:25566'='example.invalid:25566'
    '127.0.0.1:25565'='127.0.0.1:25565'
    '[::1]:25566'='[::1]:25566'
    '::1'='[::1]:25565'
}
$count=0
foreach($item in $cases.GetEnumerator()) {
    $parsed=$null; $reason=$null
    if (-not [PCL.UltraServerBrowser]::TryParseAddress($item.Key,[ref]$parsed,[ref]$reason)) { throw "Rejected valid fixture address: $($item.Key): $reason" }
    if ($parsed.Address -ne $item.Value) { throw "Wrong normalized address: $($parsed.Address)" }
    $count++
}
foreach($inputText in @('', 'https://example.invalid', 'example.invalid/path', 'name@host', '[::1]:0', 'host:65536', 'host:-1', 'host:abc', '[::1]:', '[fe80::1%12]:25565', 'host?x=1')) {
    $parsed=$null; $reason=$null
    if ([PCL.UltraServerBrowser]::TryParseAddress($inputText,[ref]$parsed,[ref]$reason)) { throw "Accepted invalid address fixture: $inputText" }
    $count++
}
$authorAccount='Huijui12325@outlook.com'
if (-not [PCL.UltraProWelcome]::MatchesAuthor($true,$true,'https://littleskin.cn/api/yggdrasil',$authorAccount,'Huijui12325')) { throw 'Exact local author fixture failed' }
foreach($server in @('http://littleskin.cn/api/yggdrasil','https://littleskin.cn.evil.invalid/api/yggdrasil','https://littleskin.cn:444/api/yggdrasil','https://user@littleskin.cn/api/yggdrasil','https://littleskin.cn/user/closet','https://littleskin.cn/api/yggdrasil?x=1')) {
    if ([PCL.UltraProWelcome]::MatchesAuthor($true,$true,$server,$authorAccount,'Huijui12325')) { throw 'Accepted wrong local welcome server' }
    $count++
}
if ([PCL.UltraProWelcome]::MatchesAuthor($false,$true,'https://littleskin.cn/api/yggdrasil',$authorAccount,'Huijui12325')) { throw 'Non-auth login matched author' }
if ([PCL.UltraProWelcome]::MatchesAuthor($true,$false,'https://littleskin.cn/api/yggdrasil',$authorAccount,'Huijui12325')) { throw 'Missing session matched author' }
if ([PCL.UltraProWelcome]::MatchesAuthor($true,$true,'https://littleskin.cn/api/yggdrasil','other@example.invalid','Huijui12325')) { throw 'Wrong account matched author' }
if ([PCL.UltraProWelcome]::MatchesAuthor($true,$true,'https://littleskin.cn/api/yggdrasil',$authorAccount,'other')) { throw 'Wrong profile matched author' }
$count+=5
$fixture=@'
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
public sealed class ProStatusFixture : IDisposable {
    readonly TcpListener listener;
    readonly Task worker;
    TcpClient active;
    readonly string mode;
    public readonly int Port;
    public string Failure;
    public int Requests;
    public ProStatusFixture(string testMode) {
        mode=testMode; listener=new TcpListener(IPAddress.Loopback,0); listener.Start();
        Port=((IPEndPoint)listener.LocalEndpoint).Port;
        worker=Task.Run((Action)Serve);
    }
    static int ReadVar(Stream stream) {
        int value=0;
        for(int i=0;i<5;i++) { int b=stream.ReadByte(); if(b<0)throw new EndOfStreamException(); value|=(b&127)<<(7*i); if((b&128)==0)return value; }
        throw new InvalidDataException("bad varint");
    }
    static void WriteVar(Stream stream,int value) {
        uint v=(uint)value; do { byte b=(byte)(v&127);v>>=7;if(v!=0)b|=128;stream.WriteByte(b); }while(v!=0);
    }
    static byte[] ReadFrame(Stream stream) {
        int n=ReadVar(stream);if(n<0||n>65536)throw new InvalidDataException("frame limit");
        byte[] bytes=new byte[n];int offset=0;while(offset<n) {int got=stream.Read(bytes,offset,n-offset);if(got==0)throw new EndOfStreamException();offset+=got;}return bytes;
    }
    static void WriteFrame(Stream stream,byte[] bytes) { WriteVar(stream,bytes.Length);stream.Write(bytes,0,bytes.Length);stream.Flush(); }
    void Serve() {
        try {
            active=listener.AcceptTcpClient();active.ReceiveTimeout=5000;active.SendTimeout=5000;
            using(var stream=active.GetStream()) {
                byte[] hello=ReadFrame(stream);if(hello.Length<5||hello[0]!=0)throw new InvalidDataException("not handshake");
                using(var h=new MemoryStream(hello)) {
                    if(ReadVar(h)!=0)throw new InvalidDataException();ReadVar(h);
                    int hostLength=ReadVar(h);h.Position+=hostLength+2;
                    if(ReadVar(h)!=1||h.Position!=h.Length)throw new InvalidDataException("attempted non-status state");
                }
                byte[] request=ReadFrame(stream);Requests++;
                if(request.Length!=1||request[0]!=0)throw new InvalidDataException("not status-only request");
                if(mode=="oversize") {WriteVar(stream,65537);stream.Flush();return;}
                if(mode=="timeout") {Task.Delay(3400).GetAwaiter().GetResult();return;}
                if(mode=="utf8") {WriteFrame(stream,new byte[]{0,1,255});return;}
                string json="{\"version\":{\"name\":\"fixture\",\"protocol\":47},\"players\":{\"max\":20,\"online\":3},\"description\":{\"text\":\"Fixture\",\"extra\":[{\"text\":\" ready\"}]}}";
                byte[] encoded=Encoding.UTF8.GetBytes(json);
                using(var packet=new MemoryStream()) {WriteVar(packet,0);WriteVar(packet,encoded.Length);packet.Write(encoded,0,encoded.Length);WriteFrame(stream,packet.ToArray());}
                byte[] ping=ReadFrame(stream);Requests++;
                if(ping.Length!=9||ping[0]!=1)throw new InvalidDataException("not ping-only request");
                WriteFrame(stream,ping);
            }
        }catch(Exception e) {if(mode=="ok")Failure=e.GetType().Name+": "+e.Message;}
    }
    public void Dispose() {listener.Stop();if(active!=null)active.Close();try{worker.Wait(4000);}catch{} }
}
'@
$socketAssembly = [System.Net.Sockets.TcpListener].Assembly.Location
$primitiveAssembly = [System.Net.IPAddress].Assembly.Location
$references = @('System.dll', 'System.Core.dll')
foreach ($assembly in @($socketAssembly, $primitiveAssembly)) {
    if ($assembly -and -not $references.Contains($assembly)) { $references += $assembly }
}
Add-Type -TypeDefinition $fixture -Language CSharp -ReferencedAssemblies $references
foreach($mode in @('ok','oversize','utf8','timeout')) {
    $server=[ProStatusFixture]::new($mode)
    try {
        $parsed=$null;$reason=$null
        [PCL.UltraServerBrowser]::TryParseAddress(('127.0.0.1:'+$server.Port),[ref]$parsed,[ref]$reason) | Out-Null
        $watch=[Diagnostics.Stopwatch]::StartNew()
        $task=[PCL.UltraServerBrowser]::ProbeAsync($parsed,[Threading.CancellationToken]::None)
        if (-not $task.Wait(7000)) { throw 'Local status probe failed to finish' }
        $status=$task.GetAwaiter().GetResult();$watch.Stop()
        if ($mode -eq 'ok') {
            if (-not $status.Online -or $status.VersionName -ne 'fixture' -or $status.Protocol -ne 47 -or $status.PlayersOnline -ne 3 -or $status.PlayersMaximum -ne 20 -or $status.LatencyMilliseconds -lt 0) { throw 'Valid local status/latency was not decoded' }
            if ($status.Description -notlike '*ready*' -or $server.Requests -ne 2 -or $server.Failure) { throw 'Status-only protocol fixture failed' }
        } else {
            if ($status.Online) { throw "Malformed/timeout fixture was accepted: $mode" }
            if ($mode -eq 'timeout' -and $watch.ElapsedMilliseconds -gt 5500) { throw 'Status timeout exceeded bounded deadline' }
        }
        $count++
    } finally {$server.Dispose()}
}
Write-Output ("PASS: {0} Pro address, local-welcome and isolated loopback status/latency checks. No user credentials, game launch or public servers used." -f $count)
