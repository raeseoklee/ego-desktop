using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using System.Windows.Threading;
partial class Host : Window
{
    [DllImport("wtsapi32.dll")] static extern bool WTSGetChildSessionId(out int id);
    [DllImport("wtsapi32.dll")] static extern bool WTSIsChildSessionsEnabled(out bool enabled);
    readonly ChildRdp rdp = new();
    readonly TextBlock status = new TextBlock();
    readonly int parent = Process.GetCurrentProcess().SessionId;
    void Log(string message)
    {

        File.AppendAllText("host.log", DateTime.Now.ToString("s") + " " + message + Environment.NewLine);
    }
    bool initialized, stopping;
    int child;
    Lease manual;
    string pause;
    readonly Button back = new Button();
    void ShowDesktop(bool interactive)
    {
        if (child == 0 || (manual != null && !interactive)) return;
        rdp.Enabled = interactive;
        PaintBar(interactive);
        LayoutDesktop();
        Log(interactive ? "Manual control | Agent paused" : "Live preview | Read only");
        WindowStyle = WindowStyle.SingleBorderWindow;
        Opacity = 1; ShowInTaskbar = true; ShowActivated = true;
        if (!IsVisible || WindowState==WindowState.Minimized) WindowState=WindowState.Normal;
        FitWindow();
        Show(); Activate();
        FitWindow();
        if(interactive) rdp.Focus();
    }
    void RequestControl()
    {
        if (child == 0) return;
        if (manual != null) { WindowState = WindowState.Normal; Activate(); return; }
        Activity.Note(Decision.Pause,Backend.Child);
        File.WriteAllText(pause, "user");
    }
    void ReturnControl()
    {
        Hide();
        ShowInTaskbar = false;
        if (manual != null) { manual.Dispose(); manual = null; }

        if (pause != null){File.Delete(pause);Activity.Note(Decision.Resume,Backend.Child);}
        ShowDriver(false);
        Log("Agent control available");
    }
    void PollControl()
    {
        if (child == 0) return;

        if (manual != null || !File.Exists(pause)) return;
        try { manual = new Lease(child, true); } catch (IOException) { return; }
        ShowDriver(true);
        ShowDesktop(true);
    }

    Host()
    {
        Title = "Ego Desktop";
        Width = 990; Height = 680; ShowActivated = false; ShowInTaskbar = false; WindowStyle = WindowStyle.None; WindowStartupLocation = WindowStartupLocation.CenterScreen; Opacity = 0;
        var panel = new DockPanel();
        BuildViewer(panel);
        BuildTray();
        Content=panel;

        back.Click += delegate { if (manual == null) RequestControl(); else ReturnControl(); };
        ContentRendered += delegate
        {
            if (initialized) return;
            initialized = true;
            try
            {
                bool enabled;
                if (!WTSIsChildSessionsEnabled(out enabled) || !enabled) throw new Exception("Run ChildSessions.ps1 first.");
                rdp.Configure(desktop.Width,desktop.Height);
                rdp.Connected += delegate { Log("Connected"); };
                rdp.LoginComplete += delegate { Log("Login complete"); };
                rdp.Disconnected += reason => { Log("Disconnected " + reason + " / " + rdp.DisconnectReason); if (IsLoaded) Dispatcher.BeginInvoke(new Action(delegate { stopping = true; Close(); })); };
                rdp.FatalError += error => Log("Fatal " + error);
                Log("Parent " + parent + " | Connecting to child...");
                Log("size " + rdp.Width + "x" + rdp.Height + " server localhost"); Hide(); rdp.Connect();
                int last = -1;
                string stop = "stop-" + Process.GetCurrentProcess().Id;
                string preview = "preview-" + Process.GetCurrentProcess().Id;
                if (File.Exists(stop)) File.Delete(stop);
                if (File.Exists(preview)) File.Delete(preview);
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                int languageTicks=0;
                timer.Tick += delegate
                {
                    if (File.Exists(stop)) { timer.Stop(); File.Delete(stop); stopping = true; Close(); return; }
                    if (child != 0 && File.Exists(preview)) { File.Delete(preview); ShowDesktop(manual!=null); }
                    if(++languageTicks>=6){
                        languageTicks=0;
                        if(working && IsVisible)glow?.RefreshMotion();
                        if(Loc.Refresh()){
                            Loc.Apply(this);
                            PaintBar(manual!=null);
                            ShowDriver(manual!=null);
                            RefreshMenu();
                        }
                    }
                    try {PollDisplay(); PollControl();} catch(IOException) {}
                    UpdateActivity();
                    int id;
                    if (WTSGetChildSessionId(out id) && id > 0 && id != parent && id != last)
                    {
                        last = id; child = id; pause = "session-" + id + ".pause"; tray.Visible = true; Log("Parent " + parent + " | Child " + id);
                    }
                };
                timer.Start();
            }
            catch (Exception ex) { Log(ex.ToString()); stopping=true; Close(); }
        };
        Closing += (s, e) =>
        {
            if (IsVisible && initialized && !stopping) { e.Cancel = true; Dispatcher.BeginInvoke(new Action(ReturnControl)); return; }
            resizing?.Dispose();
            tray.Dispose();
            agentIcon.Dispose();manualIcon.Dispose();workingIcon.Dispose();
            if (manual != null) { manual.Dispose(); File.Delete(pause); }
            if (rdp.IsConnected) rdp.Disconnect();
        };
    }
    [STAThread]
    static void Main(string[] args)
    {
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
        if(args.Length==1 && args[0]=="--enable") {Environment.ExitCode=WTSEnableChildSessions(true)?0:1;return;}
        bool service=Array.IndexOf(args,"--background")>=0;
        using var guard=new System.Threading.Mutex(true,@"Local\EgoDesktop-"+(service?"Host":"Home"),out bool first);
        if(!first) {if(!service)File.WriteAllText("home.show","");return;}
        var app=new Application();
        Palette.ApplyTheme(app);
        if(service) {
            File.WriteAllText("host.pid",Environment.ProcessId.ToString());
            File.Delete("resize.pending");
            File.Delete("display-"+Environment.ProcessId);
            try {app.Run(new Host());} finally {File.Delete("host.pid");File.Delete("display-"+Environment.ProcessId);}
        }
        else app.Run(new Home());
    }
    [DllImport("wtsapi32.dll")] static extern bool WTSEnableChildSessions(bool enabled);
    static void OpenHome()
    {
        Process.Start(new ProcessStartInfo(Environment.ProcessPath){ UseShellExecute=false });
    }
}
