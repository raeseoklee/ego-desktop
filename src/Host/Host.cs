using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using System.Windows.Threading;
using AxMSTSCLib;
partial class Host : Window
{
    [DllImport("wtsapi32.dll")] static extern bool WTSGetChildSessionId(out int id);
    [DllImport("wtsapi32.dll")] static extern bool WTSIsChildSessionsEnabled(out bool enabled);
    readonly AxMsRdpClient10NotSafeForScripting rdp = new AxMsRdpClient10NotSafeForScripting();
    readonly TextBlock status = new TextBlock { Margin = new Thickness(12) };
    readonly int parent = Process.GetCurrentProcess().SessionId;
    void Log(string message)
    {

        File.AppendAllText("host.log", DateTime.Now.ToString("s") + " " + message + Environment.NewLine);
    }
    bool initialized, stopping;
    int child;
    Lease manual;
    string pause;
    readonly System.Windows.Forms.NotifyIcon tray = new System.Windows.Forms.NotifyIcon();
    readonly Button back = new Button { Margin = new Thickness(6), Padding = new Thickness(12, 4, 12, 4) };
    void ShowDesktop(bool interactive)
    {
        if (child == 0 || (manual != null && !interactive)) return;
        rdp.Enabled = interactive;
        back.Content = interactive ? "에이전트에 반환" : "직접 제어";
        status.Text=interactive?"●   직접 제어":"●   미리보기";
        status.Foreground=interactive?Brush("#FDDC96"):Brush("#5DE9C4");
        LayoutDesktop();
        Log(interactive ? "Manual control | Agent paused" : "Live preview | Read only");
        WindowStyle = WindowStyle.SingleBorderWindow;
        Opacity = 1; ShowInTaskbar = true; ShowActivated = true;
        if (!IsVisible || WindowState==WindowState.Minimized) WindowState=WindowState.Normal;
        Show(); Activate();
        if(interactive) rdp.Focus();
    }
    void RequestControl()
    {
        if (child == 0) return;
        if (manual != null) { WindowState = WindowState.Normal; Activate(); return; }
        File.WriteAllText(pause, "user");
    }
    void ReturnControl()
    {
        Hide();
        ShowInTaskbar = false;
        if (manual != null) { manual.Dispose(); manual = null; }

        if (pause != null) File.Delete(pause);
        tray.Text = "ego-desktop | Agent";
        Log("Agent control available");
    }
    void PollControl()
    {
        if (child == 0) return;

        if (manual != null || !File.Exists(pause)) return;
        try { manual = new Lease(child, true); } catch (IOException) { return; }
        tray.Text = "ego-desktop | Manual";
        ShowDesktop(true);
    }

    Host()
    {
        Title = "Ego Desktop";
        Width = 990; Height = 680; ShowActivated = false; ShowInTaskbar = false; WindowStyle = WindowStyle.None; WindowStartupLocation = WindowStartupLocation.CenterScreen; Opacity = 0;
        var panel = new DockPanel();
        BuildViewer(panel);
        tray.Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath);
        Content=panel;

        back.Click += delegate { if (manual == null) RequestControl(); else ReturnControl(); };
        tray.Text = "ego-desktop | Agent";
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Ego Desktop 열기",null,delegate {OpenHome();});
        menu.Items.Add("미리보기", null, delegate { ShowDesktop(false); });
        menu.Items.Add("직접 제어", null, delegate { RequestControl(); });
        menu.Items.Add("에이전트에 반환", null, delegate { if (manual != null) ReturnControl(); });
        menu.Items.Add("연결 종료",null,delegate {if(manual==null){stopping=true;Close();}});
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { ShowDesktop(false); };
        ContentRendered += delegate
        {
            if (initialized) return;
            initialized = true;
            try
            {
                bool enabled;
                if (!WTSIsChildSessionsEnabled(out enabled) || !enabled) throw new Exception("Run ChildSessions.ps1 first.");
                object yes = true;
                var ext = (MSTSCLib.IMsRdpExtendedSettings)rdp.GetOcx();
                ext.set_Property("ConnectToChildSession", ref yes);
                if (!true.Equals(ext.get_Property("ConnectToChildSession"))) throw new Exception("Child mode unavailable");
                rdp.Server = "localhost"; rdp.AdvancedSettings7.EnableCredSspSupport = true; rdp.ColorDepth = 32; rdp.DesktopWidth = desktop.Width; rdp.DesktopHeight = desktop.Height;
                rdp.AdvancedSettings2.PerformanceFlags = 0x180;
                rdp.AdvancedSettings2.SmartSizing = true;
                rdp.AdvancedSettings6.RedirectClipboard = false;
                rdp.AdvancedSettings6.RedirectDrives = false;
                rdp.OnConnected += delegate { Log("Connected"); };
                rdp.OnLoginComplete += delegate { Log("Login complete"); };
                rdp.OnDisconnected += (s, e) => { Log("Disconnected " + e.discReason + " / " + rdp.ExtendedDisconnectReason); if (IsLoaded) Dispatcher.BeginInvoke(new Action(delegate { stopping = true; Close(); })); };
                rdp.OnFatalError += (s, e) => Log("Fatal " + e.errorCode);
                Log("Parent " + parent + " | Connecting to child...");
                Log("size " + rdp.Width + "x" + rdp.Height + " server " + rdp.Server); Hide(); rdp.Connect();
                int last = -1;
                string stop = "stop-" + Process.GetCurrentProcess().Id;
                string preview = "preview-" + Process.GetCurrentProcess().Id;
                if (File.Exists(stop)) File.Delete(stop);
                if (File.Exists(preview)) File.Delete(preview);
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                timer.Tick += delegate
                {
                    if (File.Exists(stop)) { timer.Stop(); File.Delete(stop); stopping = true; Close(); return; }
                    if (child != 0 && File.Exists(preview)) { File.Delete(preview); ShowDesktop(false); }
                    try {PollDisplay(); PollControl();} catch(IOException) {}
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
            if (manual != null) { manual.Dispose(); File.Delete(pause); }
            if (rdp.Connected == 1) rdp.Disconnect();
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
