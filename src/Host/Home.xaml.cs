using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Home : Window
{
    [DllImport("wtsapi32.dll")] static extern bool WTSIsChildSessionsEnabled(out bool enabled);
    [DllImport("wtsapi32.dll")] static extern bool WTSGetChildSessionId(out int id);
    readonly string mcp=Resolution.FileAt("EgoDesktop.Mcp.exe");
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(500)};
    int hostId,child;
    bool enabled,online,manual,waiting;
    DateTime started;
    Resolution? pending,lastSize;
    Resolution actual;
    string said,beforeManual;
    static string Locked=>Loc.Text("Locked");
    public Home()
    {
        InitializeComponent();
        ApplyLanguage();
        SourceInitialized+=delegate {Ui.Caption(this,Palette.Ground,Palette.Ink);};
        Edition.Text=typeof(Home).Assembly.GetName().Version.ToString(3);
        // Typing or picking a size reshapes the drawing before it is applied.
        Sizes.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,new TextChangedEventHandler((_,e)=>{
            if(e.OriginalSource is TextBox box) Draw(box.Text);
        }));
        Sizes.ItemsSource=Resolution.Presets;
        Sizes.Text=Resolution.Read("resolution.txt").ToString();
        Say(Loc.Text("Trust"));
        timer.Tick+=delegate {Refresh();};
        Refresh(); timer.Start();
        Closed+=delegate {timer.Stop();};
    }
    void ApplyLanguage()
    {
        Loc.Apply(this);
        SwitchLanguage.Content=Loc.IsKorean?"English":"한국어";
    }
    void ChangeLanguage(object sender,RoutedEventArgs e)
    {
        if(!Loc.Toggle()){Say(Loc.Text("LanguageError"));return;}
        ApplyLanguage();
        beforeManual=null;
        Say(Loc.Text("Trust"));
        Present();
    }
    void Say(string text)
    {
        said=text;
        Note.Text=Ui.Words(text);
        AutomationProperties.SetName(Note,text);
        UIElementAutomationPeer.FromElement(Note)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
    void Draw(string typed)
    {
        var size=Resolution.Try(typed,out var valid)?valid:actual;
        var screen=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
        Screens.Show(!online?(waiting?SceneState.Connecting:SceneState.Off):manual?SceneState.Manual:SceneState.Agent,
            new(screen.Width,screen.Height),size,size!=actual);
    }
    void Present()
    {
        var (headline,hint,action)=online
            ?manual
                ?(Loc.Text("ManualTitle"),Loc.Text("ManualHint"),Loc.Text("ShowControl"))
                :(Loc.Text("AgentTitle"),Loc.Text("AgentHint"),Loc.Text("Preview"))
            :waiting?(Loc.Text("ConnectingTitle"),Loc.Text("SignIn"),Loc.Text("Connecting"))
            :enabled?(Loc.Text("OffTitle"),Loc.Text("OffHint"),Loc.Text("Start"))
            :(Loc.Text("SetupTitle"),Loc.Text("SetupHint"),Loc.Text("Enable"));
        Headline.Text=headline;
        Hint.Text=Ui.Words(hint);AutomationProperties.SetName(Hint,hint);
        Primary.Content=action;Primary.IsEnabled=!waiting;
        Manual.Visibility=online&&!manual?Visibility.Visible:Visibility.Collapsed;
        Stop.Visibility=hostId>0&&!manual?Visibility.Visible:Visibility.Collapsed;
        Sizes.IsEnabled=Restore.IsEnabled=!manual;
        Apply.IsEnabled=!manual&&!waiting&&!pending.HasValue;
        SizeRow.ToolTip=manual?Locked:Loc.Text("SizeTip");
        // Explain the lock once and leave later feedback alone.
        if(manual && beforeManual==null) {beforeManual=said;Say(Locked);}
        else if(!manual && beforeManual!=null) {if(said==Locked) Say(beforeManual);beforeManual=null;}
        Draw(Sizes.Text);
    }
    void Refresh()
    {
        try {
            if(File.Exists("home.show")){File.Delete("home.show");WindowState=WindowState.Normal;Activate();}
            enabled=WTSIsChildSessionsEnabled(out bool on) && on;
            int previous=hostId;
            hostId=Resolution.HostId();
            online=hostId>0 && File.Exists("display-"+hostId) && WTSGetChildSessionId(out child) && child>0;
            manual=online && File.Exists($"session-{child}.pause");
            if(previous!=0 && hostId==0 && waiting) Say(Loc.Text("Failed"));
            waiting=hostId>0&&!online;
            actual=Resolution.Read(online?"display-"+hostId:"resolution.txt");
            if(!Sizes.IsKeyboardFocusWithin && !Sizes.IsDropDownOpen && !pending.HasValue && lastSize!=actual)
            {
                Sizes.Text=actual.ToString();lastSize=actual;
            }
            if(pending.HasValue && (!File.Exists("resize.pending") || (DateTime.UtcNow-started).TotalSeconds>12)){
                Say(actual==pending.Value?Loc.Text("Applied"):Loc.Text("Rejected"));
                pending=null;
            }
            Present();
        } catch(IOException) {}
    }
    async void Connect(object sender,RoutedEventArgs e)
    {
        try {
            if(!enabled){
                var p=Process.Start(new ProcessStartInfo(Environment.ProcessPath,"--enable"){Verb="runas",UseShellExecute=true});
                await p.WaitForExitAsync();
                Say(p.ExitCode==0?Loc.Text("Enabled"):Loc.Text("EnableFailed"));
            } else if(online) File.WriteAllText("preview-"+hostId,"");
            else {
                if(!SaveSize())return;
                Process.Start(new ProcessStartInfo(Environment.ProcessPath,"--background"){UseShellExecute=false});
                Say(Loc.Text("Pending"));
            }
            Refresh();
        } catch(Exception ex) {Say(ex.Message);}
    }
    void TakeOver(object s,RoutedEventArgs e){if(online) File.WriteAllText($"session-{child}.pause","user");}
    void Disconnect(object s,RoutedEventArgs e){
        if(hostId>0&&!manual) File.WriteAllText("stop-"+hostId,"");
    }
    void Reset(object s,RoutedEventArgs e){Sizes.Text=Resolution.Default.ToString();}
    bool SaveSize(){
        if(!Resolution.Try(Sizes.Text,out var size)){
            Say(Loc.Text("Invalid"));return false;
        }
        if(online){
            if(File.Exists("resize.pending")){Say(Loc.Text("Busy"));return false;}
            pending=size;started=DateTime.UtcNow;size.Save("resize.pending");
            Say(Loc.Text("Resizing"));
        }else{
            size.Save("resolution.txt");Say(Loc.Text("Saved"));
        }
        return true;
    }
    void Change(object sender,RoutedEventArgs e){SaveSize();Refresh();}
    void Copy(string text){
        try {Clipboard.SetText(text);Say(Loc.Text("Copied"));}
        catch(COMException){Say(Loc.Text("ClipboardBusy"));}
    }
    void CopyToml(object sender,RoutedEventArgs e)=>Copy("[mcp_servers.ego-desktop]\ncommand = "+JsonSerializer.Serialize(mcp));
    void CopyJson(object sender,RoutedEventArgs e)=>Copy(JsonSerializer.Serialize(new {mcpServers=new System.Collections.Generic.Dictionary<string,object>{{"ego-desktop",new {command=mcp}}}},new JsonSerializerOptions{WriteIndented=true}));
    async void Check(object sender,RoutedEventArgs e)
    {
        if(!online||manual){Say(manual?Loc.Text("ReturnFirst"):Loc.Text("StartFirst"));return;}
        CheckButton.IsEnabled=false;
        Say(Loc.Text("Checking"));
        try {
            using var p=Process.Start(new ProcessStartInfo(mcp,"--check"){
                CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true});
            var size=(await p.StandardOutput.ReadToEndAsync()).Trim();
            await p.WaitForExitAsync();
            Say(p.ExitCode==0?string.Format(Loc.Text("Passed"),size):Loc.Text("TestFailed"));
        } catch(Exception ex){Say(ex.Message);}
        finally {CheckButton.IsEnabled=true;}
    }
    void Reports(object sender,RoutedEventArgs e){
        var file=Directory.EnumerateDirectories(AppContext.BaseDirectory).Where(d=>Guid.TryParse(Path.GetFileName(d),out _))
            .Select(d=>Path.Combine(d,"report.html")).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if(file==null){Say(Loc.Text("NoReport"));return;}
        Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
    }
}
