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

if (args is ["--check"])
{
    try { Console.WriteLine(await DesktopTools.Check(CancellationToken.None)); }
    catch(Exception e){ Console.Error.WriteLine(e.Message); Environment.ExitCode=1; }
    return;
}
var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<DesktopTools>();
await builder.Build().RunAsync();

public record Step(string op, string? path = null, string? args = null, int pid = 0,
    int x = 0, int y = 0, string? text = null, string? key = null, int ms = 0);

[McpServerToolType]
public sealed class DesktopTools
{
    private static readonly string Bin = AppContext.BaseDirectory;
    private static readonly int Parent = Process.GetCurrentProcess().SessionId;
    private static readonly SemaphoreSlim Gate = new(1, 1);
    [DllImport("wtsapi32.dll")] private static extern bool WTSGetChildSessionId(out int id);
    [DllImport("wtsapi32.dll")] private static extern bool WTSQuerySessionInformationW(IntPtr server, int id, int cls, out IntPtr data, out int bytes);
    [DllImport("wtsapi32.dll")] private static extern void WTSFreeMemory(IntPtr data);

    private static int Child()
    {
        if (!WTSGetChildSessionId(out var id) || id <= 0 || id == Parent ||
            Resolution.HostId()==0 || !File.Exists(Resolution.FileAt("display-"+Resolution.HostId())) ||
            !WTSQuerySessionInformationW(IntPtr.Zero, id, 8, out var state, out _)) return 0;
        try { return Marshal.ReadInt32(state) == 0 ? id : 0; }
        finally { WTSFreeMemory(state); }
    }

    private static string Pause(int id) => Path.Combine(Bin, $"session-{id}.pause");

    [McpServerTool(Name = "session_status", ReadOnly = true), Description("Check child session and control owner. Never act during user control.")]
    public static string Status()
    {
        int id = Child();
        return JsonSerializer.Serialize(new
        {
            parent = Parent,
            child = id,
            resolution=Resolution.Read(id==0?"resolution.txt":"display-"+Resolution.HostId()).ToString(),
            control = id == 0 ? "offline" : File.Exists(Pause(id)) ? "user" : "agent"
        });
    }

    [McpServerTool(Name = "session_start"), Description("Connect the hidden local child desktop. Windows may request authentication.")]
    public static async Task<string> Start(CancellationToken cancellationToken)
    {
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
    [McpServerTool(Name="session_check"), Description("Verify that a worker in the child session sees the requested pixel size without capturing a screen or sending input.")]
    public static async Task<string> Check(CancellationToken cancellationToken)
    {
        var result=await RunWorker([new Step("measure")], cancellationToken);
        var expected=Resolution.Read("display-"+Resolution.HostId());
        if (result.IsError==true || result.Content[0] is not TextContentBlock t || !t.Text.Contains("pixels="+expected+";"))
            throw new InvalidOperationException("Child display check failed");
        return expected.ToString();
    }

    [McpServerTool(Name = "session_handoff"), Description("Request manual control for the user. Opens the child window. Only the user can return control.")]
    public static string HandOff()
    {
        int id = Child();
        if (id == 0) throw new InvalidOperationException("Session offline");
        File.WriteAllText(Pause(id), "user");
        return Status();
    }

    [McpServerTool(Name = "desktop_run"), Description("Run ordered child-only actions. Begin with launch(path, args) or attach(pid). Then maximize, minimize, restore, snapshot (UIA), click(x,y), type(text), press(key e.g. ControlKey+S), wait(ms), record (start a local recording while focused), stop_record or capture / capture_window (PNG). Use trusted programs only. Captures include the whole child screen.")]
    public static async Task<CallToolResult> Run(Step[] steps, CancellationToken cancellationToken)
    {
        if (steps.Length is < 1 or > 64 || steps[0].op is not ("launch" or "attach"))
            throw new ArgumentException("Start with launch or attach. Limit 64 steps.");
        if (!await Gate.WaitAsync(0, cancellationToken)) throw new InvalidOperationException("Busy");
        try { return await RunWorker(steps, cancellationToken); }
        finally { Gate.Release(); }
    }

    private static async Task<CallToolResult> RunWorker(Step[] steps, CancellationToken token)
    {
        int id = Child();
        if (id == 0 || File.Exists(Pause(id))) throw new InvalidOperationException("Session offline or under user control");
        string run = Guid.NewGuid().ToString(), name = "EgoWorker-" + run;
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
            await File.WriteAllTextAsync(input, JsonSerializer.Serialize(steps), token);
            if (id != Child() || File.Exists(Pause(id))) throw new InvalidOperationException("Session changed");
            dynamic instance = task.RunEx(null, 4, id, null);
            string done = Path.Combine(dir, "done");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(50));
            try { while (!File.Exists(done)) await Task.Delay(100, timeout.Token); }
            catch (OperationCanceledException) { instance.Stop(); throw; }
            var result = new CallToolResult
            {
                IsError = File.ReadAllText(done) != "ok",
                Content = [new TextContentBlock { Text = File.ReadAllText(Path.Combine(dir, "events.log")) }]
            };
            foreach (var image in Directory.GetFiles(dir, "screen-*.png").OrderBy(f => int.Parse(Path.GetFileNameWithoutExtension(f)[7..])))
                result.Content.Add(ImageContentBlock.FromBytes(File.ReadAllBytes(image), "image/png"));
            return result;
        }
        finally
        {
            try { File.Delete(input); }
            finally { folder.DeleteTask(name, 0); }
        }
    }
}
