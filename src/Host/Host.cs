using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using System.Windows.Threading;
using AxMSTSCLib;
class Host : Window
{
    [DllImport("wtsapi32.dll")] static extern bool WTSGetChildSessionId(out int id);
    [DllImport("wtsapi32.dll")] static extern bool WTSIsChildSessionsEnabled(out bool enabled);
    readonly AxMsRdpClient10NotSafeForScripting rdp = new AxMsRdpClient10NotSafeForScripting();
    readonly TextBlock status = new TextBlock { Margin = new Thickness(12) };
    readonly int parent = Process.GetCurrentProcess().SessionId;
    void Log(string message)
    {
        status.Text = message;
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
        back.Content = interactive ? "Return to agent" : "Take over";
        Log(interactive ? "Manual control | Agent paused" : "Live preview | Read only");
        WindowStyle = WindowStyle.SingleBorderWindow;
        Opacity = 1; ShowInTaskbar = true; ShowActivated = true;
        WindowState = WindowState.Normal; Show(); Activate();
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
        Title = "ego-desktop  /  Child Session";
        Width = 990; Height = 680; ShowActivated = false; ShowInTaskbar = false; WindowStyle = WindowStyle.None; WindowStartupLocation = WindowStartupLocation.CenterScreen; Opacity = 0;
        var panel = new DockPanel();

        back.Click += delegate { if (manual == null) RequestControl(); else ReturnControl(); };
        var bar = new DockPanel();
        DockPanel.SetDock(back, Dock.Right); bar.Children.Add(back);
        DockPanel.SetDock(bar, Dock.Top); panel.Children.Add(bar);
        tray.Icon = System.Drawing.SystemIcons.Application;
        tray.Text = "ego-desktop | Agent";
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Live preview", null, delegate { ShowDesktop(false); });
        menu.Items.Add("Take over", null, delegate { RequestControl(); });
        menu.Items.Add("Return to agent", null, delegate { if (manual != null) ReturnControl(); });
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { RequestControl(); };
        DockPanel.SetDock(status, Dock.Top); bar.Children.Add(status);
        var view = new WindowsFormsHost { Child = rdp };
        panel.Children.Add(view); Content = panel;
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
                rdp.Server = "localhost"; rdp.AdvancedSettings7.EnableCredSspSupport = true; rdp.ColorDepth = 32; rdp.DesktopWidth = 1024; rdp.DesktopHeight = 768;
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
                    PollControl();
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
            tray.Dispose();
            if (manual != null) { manual.Dispose(); File.Delete(pause); }
            if (rdp.Connected == 1) rdp.Disconnect();
        };
    }
    [STAThread]
    static void Main()
    {
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
        new Application().Run(new Host());
    }
}
