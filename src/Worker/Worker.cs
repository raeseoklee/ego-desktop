using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text.Json;
using System.Windows.Automation;
using System.Windows.Forms;

#pragma warning disable 0649 // Populated by System.Text.Json
class Step
{
    public string op, path, args, text, key;
    public int pid, x, y, ms;
}
#pragma warning restore 0649
class Worker
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int flags);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int mode);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] input, int size);
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input
    {
        [FieldOffset(0)] public int type;
        [FieldOffset(8)] public ushort key;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public int flags;
        [FieldOffset(20)] public int mouseFlags;
    }
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Bounds rect);
    [StructLayout(LayoutKind.Sequential)] struct Bounds { public int Left, Top, Right, Bottom; }
    static string dir;
    static int session, seq;
    static Process app;
    static Lease lease;
    static Evidence evidence;
    static void Log(string line) { File.AppendAllText(Path.Combine(dir, "events.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + line + Environment.NewLine); }
    static void Pause(int ms)
    {
        if (ms < 0 || ms > 30000) throw new ArgumentException("Bad delay");
        for (int i = 0; i < ms; i += 50) { lease.Check(); evidence.Sample(() => Window(true)); Thread.Sleep(Math.Min(50, ms - i)); }
    }
    static IntPtr Window(bool active)
    {
        lease.Check();
        if (app == null || app.HasExited || app.SessionId != session) throw new Exception("No live target in this session");
        app.Refresh();
        IntPtr h = app.MainWindowHandle;
        int pid;
        if (h == IntPtr.Zero || GetWindowThreadProcessId(h, out pid) == 0 || pid != app.Id) throw new Exception("Target window unavailable");
        var foreground = GetForegroundWindow();
        if (foreground != IntPtr.Zero && GetWindowThreadProcessId(foreground, out int owner) != 0 && owner == app.Id)
            return foreground;
        if (active) throw new Exception("Lost foreground");
        return h;
    }
    static void Send(params Input[] items)
    {
        lease.Check();
        if (SendInput((uint)items.Length, items, 40) != items.Length) throw new Exception("Input failed");
    }
    static void Press(string chord)
    {
        var keys = chord.Split('+');
        var events = new Input[2 * keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            Keys k;
            if (!Enum.TryParse<Keys>(keys[i], true, out k) || (int)k < 1 || (int)k > 254) throw new Exception("Invalid key");
            events[i] = new Input { type = 1, key = (ushort)k };
            events[events.Length - 1 - i] = new Input { type = 1, key = (ushort)k, flags = 2 };
        }
        Window(true); Send(events);
    }
    static void Execute(Step s)
    {
        lease.Check();
        switch (s.op)
        {
            case "measure":
                var pixels = Screen.PrimaryScreen.Bounds;
                Log($"pixels={pixels.Width}x{pixels.Height};");
                break;
            case "start":
            case "launch":
                if (!Path.IsPathRooted(s.path) || !File.Exists(s.path)) throw new Exception("Use an absolute executable path");
                app = Process.Start(new ProcessStartInfo(s.path, s.args ?? "") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(s.path) });
                Log("launched pid=" + app.Id);
                if (s.op == "start") break;
                for (int i = 0; i < 100; i++) { app.Refresh(); if (app.HasExited || app.MainWindowHandle != IntPtr.Zero) break; Pause(100); }
                Window(false); break;
            case "attach":
                app = Process.GetProcessById(s.pid);
                Window(false);
                if (!string.IsNullOrEmpty(s.path) && !string.Equals(app.MainModule.FileName, s.path, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Unexpected executable");
                Log("attached pid=" + s.pid);
                break;
            case "minimize": ShowWindowAsync(Window(false), 6); break;
            case "restore":
            case "maximize":
                var target = Window(false);
                ShowWindowAsync(target, s.op == "maximize" ? 3 : 9);
                Pause(300);
                // Bring the requested window above other non-topmost apps in the child only.
                if ((GetWindowLong(target, -20) & 8) == 0)
                {
                    // Windows can place a background process behind the shell. Restore its normal band immediately.
                    if (!SetWindowPos(target, new IntPtr(-1), 0, 0, 0, 0, 3)) throw new Exception("Cannot raise target");
                    if (!SetWindowPos(target, new IntPtr(-2), 0, 0, 0, 0, 3)) throw new Exception("Cannot restore z-order");
                }
                break;
            case "record": Window(true); evidence.Record(true); break;
            case "stop_record": evidence.Record(false); break;
            case "wait": Pause(s.ms); break;
            case "click":
                var p = new Point(s.x, s.y);
                var h = Window(false);
                int covering;
                GetWindowThreadProcessId(WindowFromPoint(p), out covering);
                if (covering != app.Id) throw new Exception("Click blocked by PID " + covering);
                var hit = GetAncestor(WindowFromPoint(p), 2);
                if (hit != IntPtr.Zero && GetWindowThreadProcessId(hit, out int owner) != 0 && owner == app.Id) h = hit;
                if (GetAncestor(WindowFromPoint(p), 2) != h || !SetCursorPos(p.X, p.Y) || Cursor.Position != p || GetAncestor(WindowFromPoint(p), 2) != h) throw new Exception("Pointer outside target, expected " + h + " found " + GetAncestor(WindowFromPoint(p), 2) + " cursor " + Cursor.Position);
                Send(new Input { mouseFlags = 2 }, new Input { mouseFlags = 4 }); break;
            case "type":
                foreach (char c in s.text)
                {
                    Window(true);
                    Send(new Input { type = 1, scan = c, flags = 4 }, new Input { type = 1, scan = c, flags = 6 });
                }
                break;
            case "press": Press(s.key); break;
            case "snapshot":
                var root = AutomationElement.FromHandle(Window(false));
                var nodes = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                foreach (AutomationElement node in nodes)
                {
                    var a = node.Current;
                    if (!a.IsOffscreen && !a.IsPassword && !a.BoundingRectangle.IsEmpty)
                        Log(a.ControlType.ProgrammaticName + " " + a.AutomationId + " " + a.Name + " " + a.BoundingRectangle);
                }
                break;
            case "capture_window":
            case "capture":
                Window(true);
                Rectangle bounds = Screen.PrimaryScreen.Bounds;
                if (s.op == "capture_window")
                {
                    if (!GetWindowRect(Window(true), out var r)) throw new Exception("Cannot measure target");
                    bounds = Rectangle.Intersect(bounds, Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
                }
                string file = Path.Combine(dir, "screen-" + (++seq) + ".png");
                using (var b = new Bitmap(bounds.Width, bounds.Height))
                {
                    using (var g = Graphics.FromImage(b)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                    Window(true); b.Save(file, ImageFormat.Png);
                }
                Log(file); break;
            default: throw new Exception("Unknown operation " + s.op);
        }
        Log(s.op + " ok"); Pause(180);
    }
    [MTAThread]
    static void Main(string[] args)
    {
        session = Process.GetCurrentProcess().SessionId;
        if (args.Length is not (3 or 4) || session<=0 || !int.TryParse(args[0],out int target) || session!=target
            || !int.TryParse(args[1],out int parent) || session==parent) return;
        if(args.Length==4){
            if(parent<=0 || args[3]!="--thumbnail" || !Guid.TryParse(args[2],out Guid channel))return;
            SetProcessDPIAware();
            try {Thumbnail.Run(parent,channel);}
            catch(Exception e) when(e is IOException or TimeoutException or UnauthorizedAccessException
                or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or ExternalException) {}
            return;
        }
        dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.Parse(args[2]).ToString());
        evidence = new Evidence(dir, session);
        string error = null;
        string result = "failed";
        try
        {
            SetProcessDPIAware();
            Log("session=" + session);
            using (lease = new Lease(session))
            {
                var steps = JsonSerializer.Deserialize<Step[]>(File.ReadAllText(Path.Combine(dir, "steps.json")), new JsonSerializerOptions { IncludeFields = true });
                using var activity=Array.Exists(steps,s=>s.op!="measure")?Lease.MarkWorking(session):null;
                foreach (var s in steps) { evidence.Begin(s); Execute(s); }
            }
            result = "ok";
        }
        catch (Exception e) { error = e.Message; Log("STOP " + error); }
        try { evidence.Finish(error); Log(Path.Combine(dir, "report.html")); }
        catch (Exception e) { Log("Report failed " + e.Message); result = "failed"; }
        File.WriteAllText(Path.Combine(dir, "result"), result);
        File.Move(Path.Combine(dir, "result"), Path.Combine(dir, "done"));
    }
}
