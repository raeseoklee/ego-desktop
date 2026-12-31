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
        Step.ValidateBatch([attach,new("focus"),new("click",selector:selector),new("drag",x:1,y:2,toX:9,toY:7),
            new("scroll",x:0,y:1,delta:-3),new("wait_for",selector:selector,state:"enabled")],true);
        Reject(()=>Step.ValidateBatch([attach,new("wait",ms:30000),new("wait",ms:20000)],true),"50 second limit");
        Step.ValidateBatch([attach,new("wait",ms:30000),new("wait_for",selector:selector,state:"visible",ms:30000)],true);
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
        var approved=launch with {path=Path.Combine(Environment.SystemDirectory,"notepad.exe")};
        var guest=restricted with {Apps=[],GuestApps=[approved.path]};
        guest.Check(approved,true);
        guest.ForGuest().Check(approved);
        var split=guest with {HyperVApps=[]};
        split.Target(Backend.Sandbox).Check(approved,true);
        Reject(()=>split.Target(Backend.HyperV).Check(approved,true),"guest isolation");
        var pinned=guest.ForGuest() with {Fingerprints=new(){[approved.path]=new string('0',64)}};
        Reject(()=>pinned.Check(approved),"executable changed");
        Check(MaskZone.Parse("10, 20, 100, 50").Width==100,"custom mask");
        Reject(()=>MaskZone.Parse("1,2,-3,4"),"invalid region");
        Reject(()=>guest.Check(approved),"guest approval must not allow a local launch");
        Reject(()=>restricted.Check(launch,true),"host approval must not allow a guest launch");
        var id=Guid.NewGuid();
        var route=new GuestLink(Backend.Sandbox,id,Guid.Empty,"Sandbox");
        Reject(()=>new Routes(Backend.Sandbox,[route,route],true).Validate(),"duplicate links");
        Reject(()=>new Routes(Backend.HyperV,[route with {Kind=Backend.HyperV}],false).Validate(),"VM without ID");
        Reject(()=>new Routes((Backend)3,[],false).Validate(),"unknown environment");
        long now=DateTime.UtcNow.Ticks;
        var state=new GuestStatus(id,now,1024,768,false,false,1);
        Check(state.Valid(id,now),"fresh guest");
        Check(!state.Valid(Guid.NewGuid(),now) && !state.Valid(id,now+TimeSpan.TicksPerSecond*11),"wrong or stale heartbeat");
        var request=new GuestRequest(id,Guid.NewGuid(),now,observed,[attach]);
        var reply=new GuestResult(id,request.Run,"ok",new("ego-desktop/1","PASS",0,["attach"],15,0),[],[]);
        Exchange.ValidateReply(request,reply);
        Reject(()=>Exchange.ValidateReply(request,reply with {Run=Guid.NewGuid()}),"foreign run");
        Reject(()=>Exchange.ValidateReply(request,reply with {Screens=[[0]]}),"unexpected screen");
        Reject(()=>Exchange.ValidateReply(request,reply with {Summary=reply.Summary with {operations=["click"]}}),"foreign operation");
        Reject(()=>restricted.Check(launch),"interpreter");
        Reject(()=>observed.Check(launch),"observe launch");
        Reject(()=>restricted.Check(launch with {args="test"}),"restricted arguments");
        foreach(var key in new[]{"LWin+R","Menu+Tab","91+R","ControlKey+Escape","ControlKey+ShiftKey+Escape","LWin, RWin"})
            Reject(()=>restricted.Check(new("press",key:key)),"restricted shortcut "+key);
        foreach(var key in new[]{"ControlKey+S","ShiftKey+Tab","Escape","Enter","ControlKey+ShiftKey+Left"})
            restricted.Check(new("press",key:key));
        Reject(()=>restricted.CheckApp(null),"no process path");
        Reject(()=>restricted.Check(new("capture_window")),"capture off");
        Reject(()=>restricted.Check(new("record")),"record off");
        Reject(()=>(restricted with {Images=ImageScope.Desktop}).Validate(),"restricted full screen");
        Reject(()=>(restricted with {KeepDays=-1}).Validate(),"invalid retention");
        observed.CheckAll([attach,new("snapshot"),new("assert_element",selector:selector)]);
        foreach(var op in new[]{"focus","type","set_value","press","invoke","right_click","double_click","move","scroll","drag","maximize","restore","start","minimize"})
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
        foreach(var area in new[]{new System.Drawing.Rectangle(-1920,0,1920,1040),
            new System.Drawing.Rectangle(0,-1080,1080,1024),new System.Drawing.Rectangle(1600,40,800,480)}){
            var fit=DisplayLayout.FitWorkArea(new System.Drawing.Rectangle(600,50,1000,615),area);
            Check(area.Contains(fit),"monitor work area");
            Check(DisplayLayout.FitWorkArea(fit,area)==fit,"stable window placement");
        }
    }

    static void Gestures()
    {
        var start=new System.Drawing.Point(400,100);
        var end=new System.Drawing.Point(1,600);
        int down=0,up=0,elapsed=0;
        var last=start;
        DragGesture.Run(start,end,353,()=>down++,p=>last=p,()=>up++,ms=>elapsed+=ms);
        Check(down==1 && up==1 && elapsed==353 && last==end,"drag endpoints");
        Reject(()=>DragGesture.Run(start,end,500,()=>down++,p=>throw new InvalidOperationException("lost focus"),
            ()=>up++,ms=>{}),"lost foreground");
        Check(down==2 && up==2,"release on lost foreground");
        try{
            DragGesture.Run(start,end,500,()=>down++,p=>throw new OperationCanceledException(),()=>up++,ms=>{});
        }catch(OperationCanceledException){}
        Check(down==3 && up==3,"release during takeover");
        Reject(()=>DragGesture.Run(start,end,100,()=>throw new InvalidOperationException(),p=>{},()=>up++,ms=>{}),"blocked down");
        Check(up==3,"no release on blocked press");
    }

    static void Mask()
    {
        var crop=new System.Drawing.Rectangle(120,30,160,90);
        var first=PasswordMask.Region(crop,124.8,36.5,160.2,48.1);
        var last=PasswordMask.Region(crop,266,96,322,150);
        Check(first==new System.Drawing.Rectangle(0,2,45,21),"outward rounding and margin");
        Check(last.Right==160 && last.Bottom==90,"clipped region");
        Reject(()=>PasswordMask.Region(crop,5,5,5,10),"empty mask");
        Reject(()=>PasswordMask.Region(crop,double.NaN,5,10,10),"non-finite mask");
        using var image=new System.Drawing.Bitmap(160,90);
        using(var g=System.Drawing.Graphics.FromImage(image)){
            g.Clear(System.Drawing.Color.White);
            PasswordMask.Apply(g,[first,last,PasswordMask.Region(crop,0,0,5,5)]);
        }
        using var stream=new MemoryStream();
        image.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
        stream.Position=0;
        using var decoded=new System.Drawing.Bitmap(stream);
        for(int y=0;y<decoded.Height;y++)for(int x=0;x<decoded.Width;x++){
            var expected=first.Contains(x,y)||last.Contains(x,y)?System.Drawing.Color.Black:System.Drawing.Color.White;
            if(decoded.GetPixel(x,y).ToArgb()!=expected.ToArgb())throw new Exception("mask pixel mismatch");
        }
        Check(true,"PNG mask before and after motion");
    }

    static void Replay()
    {
        var field=new Selector(automationId:"editor");
        Step[] steps=[new("launch",path:Environment.ProcessPath!,args:"private-argument"),
            new("attach",pid:123456789),new("set_value",text:"private-value",selector:field),
            new("assert_element",selector:field,state:"value",text:"private-value"),
            new("press",key:"ControlKey+S"),new("snapshot",state:"private-unused")];
        var json=JsonSerializer.Serialize(Template.Create("fixture",steps,DesktopPolicy.Legacy));
        Check(!json.Contains("private-") && !json.Contains("123456789") && !json.Contains("ControlKey"),"saved fields");
        var template=JsonSerializer.Deserialize<Template>(json)!;
        Check(Template.Parse(template.Export()).Digest()==template.Digest(),"scenario editor round trip");
        Reject(()=>Template.Parse((template with {arguments=[2]}).Export()),"unexpected launch argument");
        Reject(()=>Template.Parse((template with {steps=[new("attach",pid:73)],arguments=[]}).Export()),"saved PID rejected");
        Reject(()=>Template.Parse((template with {steps=[new("attach"),new("type",text:"private")],arguments=[]}).Export()),"literal input rejected");
        ScenarioInput[] inputs=[new(5,"Enter"),new(2,"42"),new(3,"new"),new(1,"changed"),new(4,"new")];
        var bound=template.Bind(inputs);
        Step.ValidateBatch(bound,true);
        Check(bound[0].args=="changed" && bound[1].pid==42 && bound[4].key=="Enter","rebind by index");
        Check(bound[2].text=="new" && bound[3].text=="new" && bound[3].state=="value","assert rebinding");
        Check(JsonSerializer.Serialize(template)==json,"immutable replay");
        Reject(()=>template.Bind([..inputs,new(6,"unused")]),"unused input");
        Reject(()=>template.Bind([..inputs,new(2,"43")]),"duplicate input");
        Reject(()=>template.Bind(inputs[1..]),"missing input");
        inputs[1]=new(2,"-1");
        Reject(()=>Step.ValidateBatch(template.Bind(inputs),true),"invalid rebound PID");
        Reject(()=>DesktopPolicy.Locked.CheckAll(bound),"changed policy");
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

    static void SetupChecks(string folder)
    {
        var exe=Environment.ProcessPath!;
        var path=Path.Combine(folder,"sample-client.json");
        var client=new ClientSetup("example",path,"mcpServers");
        var original="""{"mcpServers":{"other":{"command":"example"}},"theme":"user"}""";
        var added=client.Merge(original,exe);
        using var doc=JsonDocument.Parse(added);
        var servers=doc.RootElement.GetProperty("mcpServers");
        Check(servers.GetProperty("ego-desktop").GetProperty("command").GetString()==exe,"MCP registration path");
        Check(servers.GetProperty("other").GetProperty("command").GetString()=="example","keep existing server");
        Check(doc.RootElement.GetProperty("theme").GetString()=="user","preserve preferences");
        Reject(()=>client.Merge(added,exe),"no duplicate MCP entry");
        Reject(()=>client.Merge("{//comment\n}",exe),"preserve unsupported JSON");
        Reject(()=>client.Merge("{\"a\":true,\"a\":false}",exe),"duplicate JSON keys");
        var code=client with {Group="servers"};
        Check(code.Merge("{}",exe).Contains("stdio"),"stdio registration");
        var toml=client with {Group="toml"};
        var config=toml.Merge("model = 'other'",exe);
        Check(config.Contains("[mcp_servers.ego-desktop]") && config.Contains("model = 'other'"),"append TOML");
        Reject(()=>toml.Merge(config,exe),"no duplicate TOML entry");
        File.WriteAllText(path,original);
        client.Register(exe);
        Check(File.ReadAllText(Directory.GetFiles(folder,"sample-client.json.ego-*.bak").Single())==original,"exact client backup");
        Reject(()=>client.Register(exe),"refuse duplicate registration");
        var prefs=new Preferences(1,DesktopPolicy.FirstUse,"1920x1080",true,false);
        JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(prefs))!.Validate();
        Reject(()=>(prefs with {Size="1x2"}).Validate(),"invalid restored size");
        Reject(()=>(prefs with {Format=0}).Validate(),"invalid snapshot version");
    }

    static void UpdateChecks()
    {
        byte[] bytes=[1,2,3,4];
        var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
        var expected=new Release(new Version(0,12,3),bytes.Length,hash);
        var json=JsonSerializer.Serialize(new{tag_name="v0.12.3",immutable=true,draft=false,prerelease=false,
            assets=new[]{new{name=expected.Name,state="uploaded",browser_download_url=expected.Download,
                digest="sha256:"+hash,size=bytes.Length}}});
        Check(Release.Parse(json)==expected,"release metadata");
        Check(expected.Version>new Version(0,9,10),"numeric version order");
        foreach(var (before,after) in new[]{("true","false"),("false","true"),("v0.12.3","v0.12.3-rc"),
            ("win-x64","win-arm64"),("github.com","example.org"),("sha256","sha1"),("uploaded","open")})
            Reject(()=>Release.Parse(json.Replace(before,after)),"untrusted release "+after);
        Check(Updates.IsNewer(Updates.Current)==Updates.DisplayVersion.Contains("-beta."),"only beta offers matching stable version");
        Check(!Updates.IsNewer(new Version(0,0,0)) && Updates.IsNewer(new Version(999,0,0)),"stable version ordering");
        foreach(var invalid in new[]{json.Replace("v0.12.3","v0.12.3-beta.1"),json.Replace("\"prerelease\":false","\"prerelease\":true")}){
            try{Release.Parse(invalid);Check(false,"beta excluded");}
            catch(InvalidDataException){Check(true,"beta excluded");}
        }
        Check(Updates.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com/a")),"GitHub asset redirect");
        foreach(string url in new[]{"http://release-assets.githubusercontent.com/a","https://release-assets.githubusercontent.com.example.org/a","https://example.org","file:///test"})
            Check(!Updates.AllowedRedirect(new Uri(url)),"reject redirect");
        void Copy(byte[] input){
            using var source=new MemoryStream(input);
            using var target=new MemoryStream();
            Updates.CopyVerified(source,target,expected,new Progress<double>(),default).GetAwaiter().GetResult();
            Check(target.ToArray().SequenceEqual(bytes),"verified bytes");
        }
        Copy(bytes);
        Reject(()=>Copy([1,2,3]),"truncated update");
        Reject(()=>Copy([1,2,3,4,5]),"excess update");
        Reject(()=>Copy([1,2,3,5]),"wrong digest");
    }

    static void TestGuestDashboard(Assembly assembly,Window home)
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var link=new GuestLink(Backend.Sandbox,Guid.NewGuid(),Guid.Empty,"Local sample");
        Directory.CreateDirectory(link.Input(""));
        Directory.CreateDirectory(link.Output(""));
        var type=home.GetType();
        var links=(System.Collections.IDictionary)type.GetField("guests",flags)!.GetValue(home)!;
        var kind=Enum.Parse(assembly.GetType("Backend")!,"Sandbox");
        links.Add(kind,JsonSerializer.Deserialize(JsonSerializer.Serialize(link),assembly.GetType("GuestLink")!)!);
        var bitmap=BitmapSource.Create(16,9,96,96,PixelFormats.Bgr24,null,new byte[16*9*3],16*3);
        var encoder=new JpegBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var image=File.Create(link.Output("frame.jpg")))encoder.Save(image);
        void Refresh(bool paused){
            Exchange.Write(link.Output("status.json"),new GuestStatus(link.Id,DateTime.UtcNow.Ticks,1600,900,paused,!paused,1));
            type.GetMethod("Refresh",flags)!.Invoke(home,null);
        }
        Refresh(false);
        Check(((Image)home.FindName("Miniature")).Source!=null,"decode guest preview");
        Check(((TextBlock)home.FindName("FrameSize")).Text.Contains("1600"),"show native pixels");
        type.GetMethod("PauseGuest",flags)!.Invoke(home,null);
        var primary=(Button)home.FindName("Primary");
        Check(link.Paused && !primary.IsEnabled,"wait for pause acknowledgement");
        Refresh(true);
        Check(primary.IsEnabled,"confirmed user control");
        type.GetMethod("ConnectGuest",flags)!.Invoke(home,null);
        Check(!link.Paused,"dashboard can resume");
        type.GetMethod("PauseGuest",flags)!.Invoke(home,null);
        Check(link.Paused && !Routes.Load().Matrix,"pause revokes comparison and pauses guest");
        File.WriteAllText(Path.Combine(link.Folder,"failed"),"VMLogin");
        type.GetMethod("Refresh",flags)!.Invoke(home,null);
        Check(!links.Contains(kind) && Exchange.Read<GuestControl>(link.Input("control.json"),4096).Stop,
            "failed guest disconnects even with a fresh status");
    }

    static void Render(Window window,string file,int width,int height){
        var panel=(FrameworkElement)window.Content;
        panel.Measure(new Size(width,height));panel.Arrange(new Rect(0,0,width,height));panel.UpdateLayout();
        var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        image.Render(panel);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using var output=File.Create(file);
        png.Save(output);
        Check(output.Length>2000,"render "+Path.GetFileName(file));
    }

    static void Layout(string dll,string folder)
    {
        var app=new Application();
        var a=Assembly.LoadFrom(Path.GetFullPath(dll));
        AppContext.SetSwitch("EgoDesktop.DarkMode",Environment.GetEnvironmentVariable("EGO_TEST_DARK")=="1");
        a.GetType("Palette")!.GetMethod("ApplyTheme",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,[app]);
        foreach(string lang in new[]{"en","ko"}){
            var loc=a.GetType("Loc")!;
            loc.GetProperty("IsKorean")!.SetValue(null,lang=="ko");
            var home=(Window)Activator.CreateInstance(a.GetType("Home")!,true)!;
            var target=(ComboBox)home.FindName("Target");
            Check(target.Items.Count==3 && target.SelectedIndex==0,"default environment");
            Render(home,Path.Combine(folder,"home-"+lang+".png"),1000,615);
            target.SelectedIndex=1;
            Check(((Grid)home.FindName("SizeRow")).Visibility==Visibility.Collapsed &&
                ((TextBlock)home.FindName("NativeSize")).Text.Length>0,"native guest size");
            Check(!((CheckBox)home.FindName("Multi")).IsEnabled,"no comparison without two targets");
            TestGuestDashboard(a,home);
            target.SelectedIndex=0;
            Check(((Grid)home.FindName("SizeRow")).Visibility==Visibility.Visible,"restore child controls");
            home.Close();
            var library=(Window)Activator.CreateInstance(a.GetType("LibraryWindow")!,true)!;
            library.GetType().GetMethod("New",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(library,[null,null]);
            var editor=(TextBox)library.FindName("Editor");
            Check(Template.Parse(editor.Text).steps.Length==2,"editable starter scenario");
            Render(library,Path.Combine(folder,"library-"+lang+".png"),1000,620);
            editor.Clear();
            var left=BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,new byte[8],8);
            var right=BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,new byte[]{0,0,0,0,4,2,1,0},8);
            var diff=((BitmapSource,int))library.GetType().GetMethod("Difference",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,[left,right])!;
            Check(diff.Item2==1,"pixel difference");
            library.Close();
            var update=(Window)Activator.CreateInstance(a.GetType("UpdateWindow")!,true)!;
            Check(((Button)update.FindName("Install")).Visibility==Visibility.Collapsed,"no install before check");
            Check(((CheckBox)update.FindName("Automatic")).Content is string,"update language");
            var installed=a.GetName().Version!;
            var version=new Version(installed.Major,installed.Minor,installed.Build+1);
            var offer=Activator.CreateInstance(a.GetType("Release")!,version,100L,new string('0',64));
            const BindingFlags instance=BindingFlags.Instance|BindingFlags.NonPublic;
            update.GetType().GetField("offer",instance)!.SetValue(update,offer);
            update.GetType().GetMethod("Status",instance)!.Invoke(update,["NewVersion","UpdateHint"]);
            Check(((TextBlock)update.FindName("Headline")).Text.Contains(version.ToString()),"offered version");
            ((Button)update.FindName("Install")).Visibility=Visibility.Visible;
            var content=(FrameworkElement)update.Content;
            update.Content=null;
            content.Resources=update.Resources;
            var background=new Border{Background=update.Background,Child=content};
            System.Windows.Documents.TextElement.SetFontFamily(background,update.FontFamily);
            System.Windows.Documents.TextElement.SetFontSize(background,update.FontSize);
            background.Measure(new Size(490,double.PositiveInfinity));
            Check(background.DesiredSize.Width<=490 && background.DesiredSize.Height<500,"update layout");
            var h=(int)Math.Ceiling(background.DesiredSize.Height);
            background.Arrange(new Rect(0,0,490,h));background.UpdateLayout();
            var preview=new RenderTargetBitmap(490,h,96,96,PixelFormats.Pbgra32);
            preview.Render(background);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(preview));
            using(var output=File.Create(Path.Combine(folder,"updates-"+lang+".png")))encoder.Save(output);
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
        var file=Path.Combine(folder,"access.json");
        try{
            Check(DesktopPolicy.LoadApproved(file).Mode==AccessMode.Restricted,"clean settings");
            DesktopPolicy.FirstUse.SaveApproved(file);
            var original=File.ReadAllBytes(file);
            Check(DesktopPolicy.LoadApproved(file).Mode==AccessMode.Restricted,"saved restricted policy");
            foreach(var edited in new[]{DesktopPolicy.Legacy,DesktopPolicy.FirstUse with {Images=ImageScope.Window},
                DesktopPolicy.FirstUse with {SandboxApps=[@"C:\Test\example.exe"]}}){
                File.WriteAllText(file,JsonSerializer.Serialize(edited));
                Reject(()=>DesktopPolicy.LoadApproved(file),"reject unconfirmed permissions");
            }
            File.Delete(file);
            Reject(()=>DesktopPolicy.LoadApproved(file),"missing approved policy");
            DesktopPolicy.Locked.SaveApproved(file);
            Check(DesktopPolicy.LoadApproved(file).Mode==AccessMode.Observe,"reviewed settings");
            File.WriteAllBytes(file,original);
            Reject(()=>DesktopPolicy.LoadApproved(file),"reject old settings");
        }finally{Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(DashboardApproval.KeyFor(folder),false);}
        Contract();
        Gestures();
        Replay();
        Mask();
        UpdateChecks();
        SetupChecks(folder);
        Cleanup(folder);
        if(args.Length==1)Layout(args[0],folder);
        Console.WriteLine($"PASS {passed} checks. Test files: {folder}");
    }
}
