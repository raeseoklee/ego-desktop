using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

if(args is ["--replay"]){
    try{
        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(4));
        Console.InputEncoding=Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        var request=JsonSerializer.Deserialize<DashboardReplay>(await Console.In.ReadLineAsync(stop.Token)??"")??throw new InvalidDataException();
        // Closing the review window signals cancellation on stdin.
        _=Task.Run(()=>{
            try{Console.In.ReadLine();stop.Cancel();}
            catch(ObjectDisposedException){}
        });
        var result=await DesktopTools.ReplayTargets(request.Id,request.Targets,request,stop.Token);
        Console.WriteLine(result);
    }catch(Exception){Environment.ExitCode=1;}
    return;
}
if (args is ["--check"])
{
    try { Console.WriteLine(await DesktopTools.Check(CancellationToken.None)); }
    catch(Exception e){ Console.Error.WriteLine(e.Message); Environment.ExitCode=1; }
    return;
}
using var connection=Activity.Connect();
ReportStore.Prune();
var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
// Keep the stdio transport quiet for polling clients. Diagnostics stay on stderr.
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<DesktopTools>();
try{await builder.Build().RunAsync();}finally{Activity.Note(Decision.ClientExit);}

[McpServerToolType]
public sealed partial class DesktopTools
{
    private static readonly string Bin = AppContext.BaseDirectory;
    private static readonly int Parent = Process.GetCurrentProcess().SessionId;
    private static readonly SemaphoreSlim Gate = new(1, 1);
    [DllImport("wtsapi32.dll")] private static extern bool WTSGetChildSessionId(out int id);
    [DllImport("wtsapi32.dll")] private static extern bool WTSQuerySessionInformationW(IntPtr server, int id, int cls, out IntPtr data, out int bytes);
    [DllImport("wtsapi32.dll")] private static extern void WTSFreeMemory(IntPtr data);

    static DesktopPolicy ReadPolicy(){
        try{return DesktopPolicy.Load();}
        catch(PolicyReviewRequiredException e){throw new ModelContextProtocol.McpException(e.Message);}
    }

    private static int Child()
    {
        if (!WTSGetChildSessionId(out var id) || id <= 0 || id == Parent ||
            Resolution.HostId()==0 || !File.Exists(Resolution.FileAt("display-"+Resolution.HostId())) ||
            !WTSQuerySessionInformationW(IntPtr.Zero, id, 8, out var state, out _)) return 0;
        try { return Marshal.ReadInt32(state) == 0 ? id : 0; }
        finally { WTSFreeMemory(state); }
    }

    private static string Pause(int id) => Path.Combine(Bin, $"session-{id}.pause");

    [McpServerTool(Name = "session_status", ReadOnly = true), Description("Check selected environment and control owner. Never act during user control.")]
    public static string Status()
    {
        var routes=Routes.Load();
        var policy=ReadPolicy();
        if(routes.Selected!=Backend.Child)return GuestInfo(routes,policy);
        int id = Child();
        return JsonSerializer.Serialize(new
        {
            access=policy.Mode.ToString(),images=policy.Images.ToString(),recording=policy.Recording,maskPasswords=policy.MaskPasswords,
            paused=Activity.Blocked,backend="Child",matrix=routes.Matrix,resize=true,parent = Parent,
            child = id,
            resolution=Resolution.Read(id==0?"resolution.txt":"display-"+Resolution.HostId()).ToString(),
            control = Activity.Blocked?"user":id == 0 ? "offline" : File.Exists(Pause(id)) ? "user" : "agent"
        });
    }

    [McpServerTool(Name = "session_start"), Description("Connect Child or verify the guest already connected by the user. Windows may request authentication.")]
    public static async Task<string> Start(CancellationToken cancellationToken)
    {
        Activity.Check();
        ReadPolicy();
        var routes=Routes.Load();
        if(routes.Selected!=Backend.Child){routes.Require(routes.Selected);return Status();}
        if (Child() != 0) return Status();
        using var process=Process.Start(new ProcessStartInfo(Path.Combine(Bin,"EgoDesktop.exe"),"--background"){
            UseShellExecute=true, WindowStyle=ProcessWindowStyle.Hidden
        });
        for(int i=0;i<480;i++){
            await Task.Delay(250,cancellationToken);
            if(Child()!=0 && i>=10) return Status();
            if(process!.HasExited && Resolution.HostId()==0) break;
        }
        throw new InvalidOperationException("Open Ego Desktop to check Windows setup and sign-in.");
    }

    [McpServerTool(Name="session_resize"), Description("Change the child desktop's actual pixel dimensions. Requires an idle agent-controlled desktop. Coordinates change. Take a fresh snapshot afterwards.")]
    public static async Task<string> Resize(int width,int height,CancellationToken cancellationToken)
    {
        Activity.Check();
        if(Routes.Load().Selected!=Backend.Child)throw new InvalidOperationException("Guest size is managed in the guest console");
        if(ReadPolicy().Mode==AccessMode.Observe)throw new UnauthorizedAccessException("Observe mode blocks resizing");
        if(!Resolution.Try($"{width}x{height}",out var size)) throw new ArgumentException("Unsupported display size");
        if(!await Gate.WaitAsync(0,cancellationToken)) throw new InvalidOperationException("Busy");
        try {
            int id=Child();
            var path=Resolution.FileAt("resize.pending");
            if(id==0 || File.Exists(Pause(id)) || File.Exists(path))throw new InvalidOperationException("Desktop unavailable");
            size.Save("resize.pending");
            for(int i=0;i<100 && File.Exists(path);i++) await Task.Delay(120,cancellationToken);
            if(Child()!=id || File.Exists(path) || Resolution.Read("display-"+Resolution.HostId())!=size)
                throw new InvalidOperationException("Display mode not applied. Check session_status.");
            return Status();
        } finally {Gate.Release();}
    }
    [McpServerTool(Name="session_check"), Description("Verify that a worker in the selected desktop sees the reported pixel size without capturing a screen or sending input.")]
    public static async Task<string> Check(CancellationToken cancellationToken)
    {
        if(!await Gate.WaitAsync(0,cancellationToken)) throw new InvalidOperationException("Busy");
        CallToolResult result;
        Routes routes;
        try { routes=Routes.Load(); result=await Execute(routes,routes.Selected,[new Step("measure")],cancellationToken,false); }
        finally { Gate.Release(); }
        var state=routes.Link(routes.Selected)?.Status();
        var expected=routes.Selected==Backend.Child?Resolution.Read("display-"+Resolution.HostId()).ToString():$"{state?.Width}x{state?.Height}";
        if (result.IsError==true || result.Content[0] is not TextContentBlock t || !t.Text.Contains("pixels="+expected+";"))
            throw new InvalidOperationException("Display check failed");
        return expected.ToString();
    }

    [McpServerTool(Name = "session_handoff"), Description("Request manual control for the user. For guests wait for dashboard confirmation. Only the user can return control.")]
    public static string HandOff()
    {
        int id = Child();
        var routes=Routes.Load();
        Activity.Note(Decision.Pause,routes.Selected);
        if(routes.Matrix){
            foreach(var guest in routes.Guests)File.WriteAllText(guest.Pause,"user");
            if(id>0 && id==routes.MatrixChild)File.WriteAllText(Pause(id),"user");
            return Status();
        }
        if(routes.Selected!=Backend.Child){
            File.WriteAllText(routes.Require(routes.Selected).Pause,"user");
            return Status();
        }
        if (id == 0) throw new InvalidOperationException("Session offline");
        File.WriteAllText(Pause(id), "user");
        return Status();
    }

    [McpServerTool(Name = "desktop_run"), Description("Run 1–64 ordered selected desktop steps. The whole batch has a 50-second limit including launches and waits. Each wait is at most 30000 ms. Split longer work across calls. Start with launch(path,args) or attach(pid). Use focus after launch/attach before foreground actions. It may restore the window and click its exposed title bar. Use maximize/minimize/restore, snapshot, move/click/right_click/double_click(x,y), scroll(x,y,delta signed notches, positive up), drag(x,y,toX,toY,ms), type(text), press(key), wait(ms), record/stop_record, capture_window or capture (whole screen). find/click/invoke/set_value(text)/assert_element/wait_for(ms) take selector {automationId or name, optional controlType}. State: visible, absent, enabled, disabled, checked, unchecked or value with text. Coordinates use target pixels. Check session_status for local permissions.")]
    public static async Task<CallToolResult> Run(Step[] steps, CancellationToken cancellationToken)
    {
        try{Step.ValidateBatch(steps,true);}
        catch(BatchTimeException e){throw new ModelContextProtocol.McpException(e.Message);}
        var routes=Routes.Load();
        if (!await Gate.WaitAsync(0, cancellationToken)) throw new InvalidOperationException("Busy");
        try {
            var currentPolicy=ReadPolicy();
            var consent=AppConsent.Review(routes,currentPolicy,steps);
            (consent?.Apply(currentPolicy)??currentPolicy).Target(routes.Selected).CheckAll(steps,routes.Selected!=Backend.Child);
            return await Execute(routes,routes.Selected,steps,cancellationToken,false,consent:consent);
        }
        finally { Gate.Release(); }
    }

    private static async Task<CallToolResult> RunWorker(Step[] steps, CancellationToken token,Func<bool> allowed,Guid runId,AppConsent? consent)
    {
        var policyVersion=File.GetLastWriteTimeUtc(DesktopPolicy.FileName);
        var policy=ReadPolicy();
        (consent?.Apply(policy)??policy).CheckAll(steps);
        int id = Child();
        if (id == 0 || File.Exists(Pause(id))) throw new InvalidOperationException("Session offline or under user control");
        string run = runId.ToString(), name = "EgoWorker-" + run;
        string dir = Path.Combine(Bin, run), input = Path.Combine(dir, "steps.json");
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)!)!;
        service.Connect();
        dynamic folder = service.GetFolder(@"\");
        dynamic def = service.NewTask(0);
        using var identity = WindowsIdentity.GetCurrent();
        def.Principal.UserId = identity.Name;
        def.Principal.LogonType = 3;
        def.Settings.ExecutionTimeLimit = "PT1M";
        def.Settings.DisallowStartIfOnBatteries = false;
        dynamic action = def.Actions.Create(0);
        action.Path = Path.Combine(Bin, "Worker.exe");
        action.Arguments = $"{id} {Parent} {run}";
        dynamic task = folder.RegisterTaskDefinition(name, def, 2, identity.Name, null, 3);
        try
        {
            Directory.CreateDirectory(dir);
            if(consent!=null)Exchange.Write(Path.Combine(dir,"grant.json"),consent);
            await File.WriteAllTextAsync(input, JsonSerializer.Serialize(steps), token);
            if (!allowed() || id != Child() || File.Exists(Pause(id))) throw new InvalidOperationException("Session changed");
            dynamic instance = task.RunEx(null, 4, id, null);
            string done = Path.Combine(dir, "done");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(50));
            try { while (!File.Exists(done)){if(!allowed())timeout.Cancel();await Task.Delay(100, timeout.Token);} }
            catch (OperationCanceledException)
            {
                // Allow cooperative cleanup (especially mouse-up) before terminating a stalled worker.
                File.WriteAllText(Path.Combine(dir,"cancel"),"");
                for(int i=0;i<30 && !File.Exists(done);i++)await Task.Delay(50);
                if(!File.Exists(done))instance.Stop();
                throw;
            }
            if(File.GetLastWriteTimeUtc(DesktopPolicy.FileName)!=policyVersion)
                throw new OperationCanceledException("Access settings changed during execution");
            var result = new CallToolResult
            {
                IsError = File.ReadAllText(done) != "ok",
                Content = [new TextContentBlock { Text = $"runId={run}\n"+File.ReadAllText(Path.Combine(dir, "events.log")) }]
            };
            foreach (var image in Directory.GetFiles(dir, "screen-*.png").OrderBy(f => int.Parse(Path.GetFileNameWithoutExtension(f)[7..])))
                result.Content.Add(ImageContentBlock.FromBytes(File.ReadAllBytes(image), "image/png"));
            return result;
        }
        finally
        {
            try { File.Delete(input);File.Delete(Path.Combine(dir,"grant.json")); }
            finally { folder.DeleteTask(name, 0); }
        }
    }
}
