param(
    [string]$Root,
    [string]$OutputDirectory,
    [switch]$RunProbe,
    [switch]$RunSoftwareControl,
    [switch]$ABOnly,
    [ValidateRange(1, 15)][double]$DurationSeconds = 2.5
)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent $PSScriptRoot }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path ([IO.Path]::GetTempPath()) ('pcl-render-report-' + [guid]::NewGuid().ToString('N')) }
$Root = [IO.Path]::GetFullPath($Root)
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$projectRoot = Join-Path $Root 'Plain Craft Launcher 2'
$patterns = 'AllowsTransparency|BitmapScalingMode|TextRenderingMode|CacheMode|ProcessRenderMode|RenderCapability|dpiAware|dpiAwareness|ApplicationManifest|UiLauncherTransparent|Public ReadOnly DPI|AaOpacity\(Me|PanBack.RenderTransform = Nothing'
$files = @('FormMain.xaml', 'FormMain.xaml.vb', 'app.manifest', 'app.config', 'Plain Craft Launcher 2.vbproj', 'Application.xaml', 'Modules\Base\ModBase.vb', 'Modules\Ultra\UltraDiagnostics.vb', 'Pages\PageSetup\Settings.vb')
$evidence = foreach ($relative in $files) {
    $path = Join-Path $projectRoot $relative
    $matches = @(Select-String -LiteralPath $path -Pattern $patterns | ForEach-Object { [ordered]@{ Line = $_.LineNumber; Text = $_.Line.Trim() } })
    [ordered]@{ File = $relative; SHA256 = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash; Matches = $matches }
}
$registry = foreach ($path in @('HKCU:\Software\Microsoft\Avalon.Graphics', 'HKLM:\Software\Microsoft\Avalon.Graphics')) {
    $item = Get-ItemProperty -LiteralPath $path -ErrorAction SilentlyContinue
    [ordered]@{ Key = $path; DisableHWAcceleration = $item.DisableHWAcceleration; UseReferenceRasterizer = $item.UseReferenceRasterizer }
}
$adapters = @(Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | Select-Object Name, DriverVersion, VideoModeDescription)
$audit = [ordered]@{ GeneratedUtc = [DateTime]::UtcNow.ToString('o'); Scope = 'Read-only source, GPU driver metadata, two WPF registry flags; no launcher execution, PCL assembly load, account or launcher settings access.'; Source = $evidence; WpfRegistry = $registry; VideoAdapters = $adapters }
$auditPath = Join-Path $OutputDirectory 'source-audit.json'
$audit | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $auditPath -Encoding UTF8
Write-Output ('Source audit: ' + $auditPath)
if (-not $RunProbe -and -not $RunSoftwareControl) { return }

# This temporary executable references only framework assemblies. It never loads PCL.
$probeDirectory = Join-Path ([IO.Path]::GetTempPath()) ('pcl-render-probe-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $probeDirectory | Out-Null
Copy-Item -LiteralPath (Join-Path $projectRoot 'app.manifest') -Destination (Join-Path $probeDirectory 'app.manifest')
$source = @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public static class RenderProbe {
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetThreadDpiAwarenessContext();
    [DllImport("user32.dll")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("dwmapi.dll")] static extern int DwmIsCompositionEnabled(out bool enabled);
    static BitmapSource bitmap;
    static double Percentile(List<double> values, double percentile) {
        if (values.Count == 0) return 0;
        values.Sort(); return Math.Round(values[(int)Math.Ceiling((values.Count - 1) * percentile)], 3);
    }
    static string Awareness() {
        try {
            IntPtr context = GetThreadDpiAwarenessContext();
            if (AreDpiAwarenessContextsEqual(context, new IntPtr(-4))) return "PerMonitorV2";
            if (AreDpiAwarenessContextsEqual(context, new IntPtr(-3))) return "PerMonitor";
            if (AreDpiAwarenessContextsEqual(context, new IntPtr(-2))) return "SystemAware";
            if (AreDpiAwarenessContextsEqual(context, new IntPtr(-1))) return "Unaware";
            return "Other";
        } catch (EntryPointNotFoundException) { return "API unavailable"; }
    }
    static BitmapSource MakeBitmap() {
        const int width=2048, height=1152, stride=width*4;
        byte[] pixels = new byte[stride*height];
        for(int y=0;y<height;y++) for(int x=0;x<width;x++) {
            int p=y*stride+x*4;
            pixels[p]=(byte)((x/3+y/5)%256); pixels[p+1]=(byte)((x/5+y/2)%256);
            pixels[p+2]=(byte)((x+y/3)%256); pixels[p+3]=255;
        }
        BitmapSource result=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,stride);
        result.Freeze(); return result;
    }
    static void Scale(FrameworkElement element, bool nested) {
        ScaleTransform scale = new ScaleTransform(1,1); element.RenderTransform=scale;
        element.RenderTransformOrigin=new Point(.5,.5);
        DoubleAnimation animation=new DoubleAnimation(nested ? .97 : .96,1,TimeSpan.FromMilliseconds(400));
        animation.AutoReverse=true; animation.RepeatBehavior=RepeatBehavior.Forever;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty,animation);
    }
    static Border Scene(BitmapScalingMode mode, bool cache, bool nested, bool surfaceOpacity) {
        Border root=new Border { Margin=new Thickness(12), CornerRadius=new CornerRadius(20), Background=new SolidColorBrush(Color.FromArgb(surfaceOpacity?(byte)217:(byte)255,38,49,66)), UseLayoutRounding=true, SnapsToDevicePixels=true };
        RenderOptions.SetBitmapScalingMode(root,mode);
        TextOptions.SetTextFormattingMode(root,TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(root,TextRenderingMode.Grayscale);
        Grid scene=new Grid(); root.Child=scene;
        scene.Children.Add(new Image { Source=bitmap,Stretch=Stretch.UniformToFill,Opacity=.20 });
        UniformGrid cards=new UniformGrid { Columns=4,Rows=4,Margin=new Thickness(18) }; scene.Children.Add(cards);
        for(int i=0;i<16;i++) {
            Border card=new Border { Margin=new Thickness(6),Padding=new Thickness(12),CornerRadius=new CornerRadius(14),Background=new SolidColorBrush(Color.FromArgb(240,248,250,253)) };
            Grid content=new Grid(); card.Child=content;
            content.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(54) }); content.ColumnDefinitions.Add(new ColumnDefinition());
            content.Children.Add(new Image { Source=bitmap,Width=42,Height=42,Stretch=Stretch.UniformToFill,VerticalAlignment=VerticalAlignment.Center });
            StackPanel text=new StackPanel { VerticalAlignment=VerticalAlignment.Center }; Grid.SetColumn(text,1); content.Children.Add(text);
            text.Children.Add(new TextBlock { Text="Render sample " + i,FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI"),FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=Brushes.MidnightBlue });
            text.Children.Add(new TextBlock { Text="文本 123 · 斜线 / 圆角",FontSize=12,Foreground=Brushes.SlateGray,Margin=new Thickness(0,8,0,0) });
            if(nested) Scale(card,true); cards.Children.Add(card);
        }
        if(cache) root.CacheMode=new BitmapCache(1);
        Scale(root,false); return root;
    }
    static Dictionary<string,object> Run(string name,bool layered,double opacity,BitmapScalingMode mode,bool cache,bool nested,bool surfaceOpacity,double duration,bool identicalBackdrop=false) {
        Window window=new Window { Title="Isolated WPF render diagnostic",Width=1180,Height=760,Left=50,Top=50,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=layered,Opacity=opacity,Background=identicalBackdrop || !layered?Brushes.Black:Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=false,Content=Scene(mode,cache,nested,surfaceOpacity) };
        window.Show(); window.UpdateLayout();
        HwndSource source=PresentationSource.FromVisual(window) as HwndSource;
        IntPtr handle=new WindowInteropHelper(window).Handle;
        uint dpi=0; try { dpi=GetDpiForWindow(handle); } catch(EntryPointNotFoundException) {}
        DpiScale visualDpi=VisualTreeHelper.GetDpi(window);
        Process process=Process.GetCurrentProcess(); process.Refresh(); long privateStart=process.PrivateMemorySize64;
        List<double> intervals=new List<double>(); TimeSpan previous=TimeSpan.MinValue;
        Stopwatch clock=Stopwatch.StartNew(); TimeSpan cpuStart=process.TotalProcessorTime; double collectStart=0; int callbacks=0;
        EventHandler rendering=delegate(object sender,EventArgs e) {
            if(clock.Elapsed.TotalSeconds<.5) return;
            TimeSpan current=((RenderingEventArgs)e).RenderingTime;
            if(current==previous) return;
            if(previous!=TimeSpan.MinValue) intervals.Add((current-previous).TotalMilliseconds);
            else { cpuStart=process.TotalProcessorTime; collectStart=clock.Elapsed.TotalMilliseconds; }
            previous=current; callbacks++;
        };
        CompositionTarget.Rendering+=rendering;
        DispatcherFrame frame=new DispatcherFrame();
        DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background) { Interval=TimeSpan.FromMilliseconds(20) };
        timer.Tick+=delegate { if(clock.Elapsed.TotalSeconds>=duration+.5) frame.Continue=false; };
        timer.Start(); Dispatcher.PushFrame(frame); timer.Stop(); CompositionTarget.Rendering-=rendering;
        double measured=clock.Elapsed.TotalMilliseconds-collectStart;
        double cpu=(process.TotalProcessorTime-cpuStart).TotalMilliseconds; process.Refresh();
        Dictionary<string,object> result=new Dictionary<string,object> {
            {"Name",name},{"AllowsTransparency",layered},{"WindowOpacity",opacity},{"BitmapScalingMode",mode.ToString()},
            {"BitmapCache",cache},{"NestedScale",nested},{"BrushOpacityOnly",surfaceOpacity},
            {"IdenticalOpaqueWindowBackdrop",identicalBackdrop},
            {"RenderTier",RenderCapability.Tier>>16},{"ProcessRenderMode",RenderOptions.ProcessRenderMode.ToString()},
            {"HwndTargetRenderMode",source==null?"No source":source.CompositionTarget.RenderMode.ToString()},
            {"DpiAwareness",Awareness()},{"WindowDpi",dpi},{"VisualDpiScaleX",visualDpi.DpiScaleX},
            {"MeasuredWallMs",Math.Round(measured,2)},{"UniqueRenderingCallbacks",callbacks},
            {"RenderingCallbackRate",Math.Round(callbacks*1000/Math.Max(1,measured),2)},
            {"IntervalP50Ms",Percentile(intervals,.50)},{"IntervalP95Ms",Percentile(intervals,.95)},
            {"IntervalP99Ms",Percentile(intervals,.99)},{"IntervalMaxMs",intervals.Count==0?0:intervals.Max()},
            {"IntervalsOver25Ms",intervals.Count(x=>x>25)},{"IntervalsOver50Ms",intervals.Count(x=>x>50)},
            {"CpuMs",Math.Round(cpu,2)},{"CpuCoreEquivalent",Math.Round(cpu/Math.Max(1,measured),3)},
            {"PrivateBytesStart",privateStart},{"PrivateBytesEnd",process.PrivateMemorySize64}
        };
        window.Close(); return result;
    }
    [STAThread] public static int Main(string[] args) {
        try {
            bool software=args[0]=="software"; if(software) RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
            double duration=Double.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture);
            Application app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown }; bitmap=MakeBitmap();
            bool composition=false; try { DwmIsCompositionEnabled(out composition); } catch(DllNotFoundException) {}
            List<object> results=new List<object>();
            bool ab=args.Length>3 && args[3]=="ab";
            if(ab) {
                results.Add(Run("layered-hq-A1",true,1,BitmapScalingMode.HighQuality,false,false,false,duration,true));
                results.Add(Run("opaque-hq-B1",false,1,BitmapScalingMode.HighQuality,false,false,false,duration,true));
                results.Add(Run("opaque-hq-B2",false,1,BitmapScalingMode.HighQuality,false,false,false,duration,true));
                results.Add(Run("layered-hq-A2",true,1,BitmapScalingMode.HighQuality,false,false,false,duration,true));
            } else {
            results.Add(Run("opaque-hq",false,1,BitmapScalingMode.HighQuality,false,false,false,duration));
            results.Add(Run("layered-hq",true,1,BitmapScalingMode.HighQuality,false,false,false,duration));
            results.Add(Run("layered-whole-opacity-hq",true,.85,BitmapScalingMode.HighQuality,false,false,false,duration));
            results.Add(Run("layered-brush-opacity-hq",true,1,BitmapScalingMode.HighQuality,false,false,true,duration));
            results.Add(Run("layered-lowquality",true,1,BitmapScalingMode.LowQuality,false,false,false,duration));
            results.Add(Run("layered-bitmapcache-hq",true,1,BitmapScalingMode.HighQuality,true,false,false,duration));
            results.Add(Run("layered-nestedscale-hq",true,1,BitmapScalingMode.HighQuality,false,true,false,duration));
            }
            Dictionary<string,object> report=new Dictionary<string,object> {
                {"GeneratedUtc",DateTime.UtcNow.ToString("o")},{"Mode",software?"SoftwareOnly control":"Default automatic selection"},
                {"ClrVersion",Environment.Version.ToString()},{"Is64BitProcess",Environment.Is64BitProcess},
                {"LogicalProcessors",Environment.ProcessorCount},{"RemoteSession",GetSystemMetrics(0x1000)!=0},{"DwmCompositionEnabled",composition},
                {"Caveat","Synthetic scene. CompositionTarget.Rendering callback intervals measure scheduling, not GPU present FPS or proof of per-primitive hardware acceleration. ABBA mode uses identical content, size, window background and animation; only AllowsTransparency changes. The matrix is exploratory, not a controlled performance comparison."},
                {"Cases",results}
            };
            File.WriteAllText(args[1],new JavaScriptSerializer().Serialize(report)); app.Shutdown(); return 0;
        } catch(Exception e) { Console.Error.WriteLine(e.ToString()); return 1; }
    }
}
'@
[IO.File]::WriteAllText((Join-Path $probeDirectory 'probe.cs'), $source, [Text.UTF8Encoding]::new($false))
$project = @'
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
  <PropertyGroup><OutputType>Exe</OutputType><AssemblyName>RenderProbe</AssemblyName><TargetFrameworkVersion>v4.8</TargetFrameworkVersion><OutputPath>out\</OutputPath><PlatformTarget>AnyCPU</PlatformTarget><Prefer32Bit>false</Prefer32Bit><Optimize>true</Optimize><ApplicationManifest>app.manifest</ApplicationManifest></PropertyGroup>
  <ItemGroup><Reference Include="System"/><Reference Include="System.Core"/><Reference Include="System.Web.Extensions"/><Reference Include="WindowsBase"/><Reference Include="PresentationFramework"/><Reference Include="PresentationCore"/><Reference Include="System.Xaml"/><Compile Include="probe.cs"/></ItemGroup>
  <Import Project="$(MSBuildToolsPath)\Microsoft.CSharp.targets"/>
</Project>
'@
[IO.File]::WriteAllText((Join-Path $probeDirectory 'probe.csproj'), $project, [Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $probeDirectory 'app.config'), '<configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup></configuration>')
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'MSBuild was not found.' }
& $msbuild (Join-Path $probeDirectory 'probe.csproj') /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Isolated rendering probe failed to compile.' }
$modes = @(); if ($RunProbe) { $modes += 'default' }; if ($RunSoftwareControl) { $modes += 'software' }
foreach ($mode in $modes) {
    $resultPath = Join-Path $OutputDirectory ('probe-' + $mode + '.json')
    $durationArgument = $DurationSeconds.ToString([Globalization.CultureInfo]::InvariantCulture)
    $matrixArgument = if ($ABOnly) { 'ab' } else { 'matrix' }
    & (Join-Path $probeDirectory 'out\RenderProbe.exe') $mode $resultPath $durationArgument $matrixArgument
    if ($LASTEXITCODE -ne 0) { throw ('Isolated rendering probe failed: ' + $mode) }
    $result = Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json
    Write-Output ($result.Mode + ' | remote=' + $result.RemoteSession + ' | DWM=' + $result.DwmCompositionEnabled)
    $result.Cases | Select-Object Name, RenderTier, ProcessRenderMode, HwndTargetRenderMode, WindowDpi, DpiAwareness, RenderingCallbackRate, IntervalP95Ms, CpuCoreEquivalent | Format-Table -AutoSize | Out-String -Width 240 | Write-Output
    Write-Output ('Probe report: ' + $resultPath)
}
Write-Output ('Retained isolated framework-only probe: ' + $probeDirectory)
