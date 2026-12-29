using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Local
{
    static int passed;
    static void Check(bool ok,string name)
    {
        if(!ok)throw new Exception(name);
        passed++;
    }

    static void Reject(Action action,string name)
    {
        try{action();}
        catch(Exception e) when(e is ArgumentException or InvalidDataException or UnauthorizedAccessException or JsonException or InvalidOperationException){
            passed++;
            return;
        }
        throw new Exception("Expected rejection: "+name);
    }

    static void Contract()
    {
        var app=Environment.ProcessPath!;
        var restricted=DesktopPolicy.Locked with {Mode=AccessMode.Restricted,Apps=[app]};
        var observed=restricted with {Mode=AccessMode.Observe};
        var attach=new Step("attach",pid:42);
        var selector=new Selector(automationId:"test");
        var launch=new Step("launch",path:app);
        Step.ValidateBatch([attach,new("click",selector:selector),new("drag",x:1,y:2,toX:9,toY:7),
            new("scroll",x:0,y:1,delta:-3),new("wait_for",selector:selector,state:"enabled")],true);
        Reject(()=>Step.ValidateBatch([],true),"empty");
        Reject(()=>Step.ValidateBatch([attach,new("start",path:app)],true),"internal operation in batch");
        Reject(()=>Step.ValidateBatch(Enumerable.Repeat(attach,65).ToArray(),true),"oversized batch");
        Reject(()=>new Step("move",x:-1,y:10).Validate(),"negative point");
        Reject(()=>new Step("drag",x:5,y:10,toX:0).Validate(),"missing endpoint");
        Reject(()=>new Step("scroll",x:5,y:10).Validate(),"empty scroll");
        Reject(()=>new Step("invoke",selector:new()).Validate(),"unqualified element");
        Reject(()=>new Step("click",x:0,y:0,selector:selector).Validate(),"ambiguous selector");
        Reject(()=>new Step("wait_for",selector:selector,state:"unknown").Validate(),"unknown condition");
        Reject(()=>new Step("assert_element",selector:selector,state:"value").Validate(),"missing value");
        Reject(()=>new Step("launch",path:@"C:relative.exe").Validate(),"relative path");
        Reject(()=>restricted.Check(launch),"interpreter");
        Reject(()=>observed.Check(launch),"observe launch");
        Reject(()=>restricted.Check(launch with {args="test"}),"restricted arguments");
        Reject(()=>restricted.CheckApp(null),"no process path");
        Reject(()=>restricted.Check(new("capture_window")),"capture off");
        Reject(()=>restricted.Check(new("record")),"record off");
        Reject(()=>(restricted with {Images=ImageScope.Desktop}).Validate(),"restricted full screen");
        Reject(()=>(restricted with {KeepDays=-1}).Validate(),"invalid retention");
        observed.CheckAll([attach,new("snapshot"),new("assert_element",selector:selector)]);
        foreach(var op in new[]{"type","set_value","press","invoke","right_click","double_click","move","scroll","drag","maximize","restore","start","minimize"})
            Reject(()=>observed.Check(new(op)),"observe "+op);
        var allowed=Path.Combine(Environment.SystemDirectory,"charmap.exe");
        if(File.Exists(allowed)){
            (restricted with {Apps=[allowed]}).Check(new("launch",path:allowed));
            Reject(()=>observed.CheckApp(allowed),"attach outside allowlist");
        }
        foreach(var (w,h) in new[]{(800,600),(1080,1920),(3840,2160),(3440,1440)}){
            Check(Resolution.Try($"{w}x{h}",out _),"valid resolution");
            foreach(var scale in new[]{1.0,1.25,1.5,2.0}){
                var (x,y)=Resolution.Fit(640*scale,360*scale,w,h);
                Check(x<=640*scale && y<=360*scale && Math.Abs((double)x/y-(double)w/h)<.02,"scale");
            }
        }
        Check(!Resolution.Try("4096x4096",out _),"pixel limit");
    }

    static void Cleanup(string root)
    {
        string Make(int age){
            var path=Directory.CreateDirectory(Path.Combine(root,Guid.NewGuid().ToString())).FullName;
            foreach(string file in new[]{"report.html","frame-1.jpg","screen-1.png","events.log","done","summary.json"})
                File.WriteAllText(Path.Combine(path,file),"test");
            File.SetLastWriteTimeUtc(Path.Combine(path,"done"),DateTime.UtcNow.AddDays(-age));
            return path;
        }
        string old=Make(10),fresh=Make(1),pending=Make(10);
        File.Delete(Path.Combine(pending,"done"));
        File.WriteAllText(Path.Combine(old,"unrelated.txt"),"keep");
        Check(ReportStore.Purge(root,7)==1,"retention");
        Check(File.Exists(Path.Combine(old,"unrelated.txt")) && Directory.GetFiles(old).Length==1,"foreign file");
        Check(File.Exists(Path.Combine(fresh,"screen-1.png")),"fresh");
        Check(ReportStore.Purge(root,0)==1 && !Directory.Exists(fresh),"explicit clear");
        Check(File.Exists(Path.Combine(pending,"report.html")),"active report");
    }

    static void Layout(string dll,string folder)
    {
        var app=new Application();
        var a=Assembly.LoadFrom(Path.GetFullPath(dll));
        foreach(string lang in new[]{"en","ko"}){
            var loc=a.GetType("Loc")!;
            loc.GetProperty("IsKorean")!.SetValue(null,lang=="ko");
            var w=(Window)Activator.CreateInstance(a.GetType("AccessWindow")!,true)!;
            var panel=(FrameworkElement)w.Content;
            w.Content=null;
            panel.Resources=w.Resources;
            var holder=new Border{Background=w.Background,Child=panel};
            System.Windows.Documents.TextElement.SetFontFamily(holder,w.FontFamily);
            System.Windows.Documents.TextElement.SetFontSize(holder,w.FontSize);
            var observe=(RadioButton)w.FindName("Observe");
            observe.IsChecked=true;
            Check(((RadioButton)w.FindName("NoImages")).IsChecked==true && !((CheckBox)w.FindName("Record")).IsEnabled,"observe defaults");
            Check(!((RadioButton)w.FindName("Entire")).IsEnabled,"full screen disabled");
            Check(((StackPanel)w.FindName("Approval")).Visibility==Visibility.Visible,"allowlist");
            const int width=644,height=680;
            holder.Measure(new Size(width,height));holder.Arrange(new Rect(0,0,width,height));holder.UpdateLayout();
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            image.Render(holder);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
            using var file=File.Create(Path.Combine(folder,"policy-"+lang+".png"));
            png.Save(file);
        }
    }

    [STAThread] static void Main(string[] args)
    {
        AppContext.SetSwitch("Switch.System.Windows.Media.ShouldRenderEvenWhenNoDisplayDevicesAreAvailable",true);
        RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
        var folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"ego-local-"+Guid.NewGuid().ToString("N"))).FullName;
        Contract();
        Cleanup(folder);
        if(args.Length==1)Layout(args[0],folder);
        Console.WriteLine($"PASS {passed} checks. Test files: {folder}");
    }
}
