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
    bool enabled,online,manual,waiting,working;
    DateTime started;
    long launchDeadline;
    Resolution? pending,lastSize;
    Resolution actual=Resolution.Default;
    string said,beforeManual;
    static string Locked=>Loc.Text("Locked");
    public Home()
    {
        InitializeComponent();
        Ui.WatchWorkArea(this);
        _=System.Threading.Tasks.Task.Run(ReportStore.Prune);
        ApplyLanguage();
        SourceInitialized+=delegate {ListenForPower();Ui.Caption(this,Palette.Ground,Palette.Ink);};
        var checks=new System.Threading.CancellationTokenSource();
        Loaded+=delegate{_=Updates.Monitor(ShowUpdate,checks.Token);};
        Closed+=delegate{checks.Cancel();};
        // Show the configured size before connecting and the actual size while online.
        Sizes.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,new TextChangedEventHandler((_,e)=>{
            if(e.OriginalSource is TextBox box) Draw(box.Text);
        }));
        Sizes.ItemsSource=Resolution.Presets;
        Sizes.Text=Resolution.Read("resolution.txt").ToString();
        Say(Loc.Text("Trust"));
        InitTargets();
        Intro.Visibility=File.Exists(SetupDone)?Visibility.Collapsed:Visibility.Visible;
        if(Recovery.Interrupted())Say(Loc.Text("FailedUpdate"));
        timer.Tick+=delegate {Refresh();};
        Refresh(); timer.Start();
        IsVisibleChanged+=delegate {SyncFeed();};
        StateChanged+=delegate {
            if(WindowState==WindowState.Minimized){
                StopFeed();
                Draw(Sizes.Text);
            }else Refresh();
        };
        Viewport.SizeChanged+=delegate {
            var area=new Rect(Viewport.RenderSize);
            Viewport.Clip=new System.Windows.Media.RectangleGeometry(area,7,7);
        };
        Closing+=async (_,e)=>{
            timer.Stop();
            CloseGuests();
            StopFeed();
            if(pendingFeeds.IsCompleted)return;
            e.Cancel=true;
            Hide();
            await pendingFeeds;
            Close();
        };
    }
    void ApplyLanguage()
    {
        Loc.Apply(this);
        SwitchLanguage.Content=Loc.IsKorean?"English":"한국어";
        ShowUpdate(available);
        ShowPolicy();
    }
    void ChangeLanguage(object sender,RoutedEventArgs e)
    {
        if(!Loc.Toggle()){Say(Loc.Text("LanguageError"));return;}
        ApplyLanguage();
        beforeManual=null;
        Say(Loc.Text(selected==Backend.Child?"Trust":"GuestWarning"));
        Refresh();
    }
    void Say(string text)
    {
        said=text;
        Note.Text=Ui.Words(text);
        AutomationProperties.SetName(Note,text);
        UIElementAutomationPeer.FromElement(Note)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
    void Present()
    {
        var (headline,hint,action)=online
            ?manual
                ?(Loc.Text("ManualTitle"),Loc.Text("ManualHint"),Loc.Text("ShowControl"))
                :(Loc.Text(working?"WorkingTitle":"AgentTitle"),Loc.Text("AgentHint"),Loc.Text("Preview"))
            :waiting?(Loc.Text("ConnectingTitle"),Loc.Text("SignIn"),Loc.Text("Connecting"))
            :enabled?(Loc.Text("OffTitle"),Loc.Text("OffHint"),Loc.Text("Start"))
            :(Loc.Text("SetupTitle"),Loc.Text("SetupHint"),Loc.Text("Enable"));
        Headline.Text=headline;
        Hint.Text=Ui.Words(hint);AutomationProperties.SetName(Hint,hint);
        Primary.Content=action;Primary.IsEnabled=!waiting;
        Primary.Visibility=online&&!manual?Visibility.Collapsed:Visibility.Visible;
        Manual.Visibility=online&&!manual?Visibility.Visible:Visibility.Collapsed;
        Stop.Visibility=hostId>0&&!manual?Visibility.Visible:Visibility.Collapsed;
        Sizes.IsEnabled=Restore.IsEnabled=!manual;
        Apply.IsEnabled=!manual&&!waiting&&!pending.HasValue;
        SizeRow.ToolTip=manual?Locked:Loc.Text("SizeTip");
        // Explain the lock once and leave later feedback alone.
        if(selected==Backend.Child && manual && beforeManual==null) {beforeManual=said;Say(Locked);}
        else if(!manual && beforeManual!=null) {if(said==Locked) Say(beforeManual);beforeManual=null;}
        Draw(Sizes.Text);
    }
    void Refresh()
    {
        try {
            if(File.Exists("home.show")){File.Delete("home.show");WindowState=WindowState.Normal;Activate();}
            PumpGuests();
            ShowClients();
            if(WindowState==WindowState.Minimized)return;
            if(selected!=Backend.Child){GuestRefresh();return;}
            enabled=WTSIsChildSessionsEnabled(out bool on) && on;
            int previous=hostId;
            hostId=Resolution.HostId();
            online=hostId>0 && File.Exists("display-"+hostId) && WTSGetChildSessionId(out child) && child>0;
            if(online && said==Loc.Text("Pending"))Say(Loc.Text("Trust"));
            manual=online && File.Exists($"session-{child}.pause");
            working=online && !manual && Lease.IsWorking(child);
            if(hostId!=0)launchDeadline=0;
            if(hostId==0 && waiting && (previous!=0 || launchDeadline!=0 && Environment.TickCount64>=launchDeadline)){
                launchDeadline=0;
                Say(Loc.Text("Failed"));
            }
            waiting=!online && (hostId>0 || launchDeadline!=0);
            actual=Resolution.Read(online?"display-"+hostId:"resolution.txt");
            if(!Sizes.IsKeyboardFocusWithin && !Sizes.IsDropDownOpen && !pending.HasValue && lastSize!=actual)
            {
                Sizes.Text=actual.ToString();lastSize=actual;
            }
            if(pending.HasValue && (!File.Exists("resize.pending") || (DateTime.UtcNow-started).TotalSeconds>12)){
                Say(actual==pending.Value?Loc.Text("Applied"):Loc.Text("Rejected"));
                pending=null;
            }
            SyncFeed();
            Present();
        } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {StopFeed();Say(Loc.Text("ConnectionIO"));}
    }
    async void Connect(object sender,RoutedEventArgs e)
    {
        try {
            if(selected!=Backend.Child){ConnectGuest();return;}
            if(!enabled){
                var p=Process.Start(new ProcessStartInfo(Environment.ProcessPath,"--enable"){Verb="runas",UseShellExecute=true});
                await p.WaitForExitAsync();
                Say(p.ExitCode==0?Loc.Text("Enabled"):Loc.Text("EnableFailed"));
            } else if(online) OpenPreview(sender,e);
            else {
                if(!SaveSize())return;
                using var launched=Process.Start(new ProcessStartInfo(Environment.ProcessPath,"--background"){UseShellExecute=false});
                launchDeadline=Environment.TickCount64+10000;
                Say(Loc.Text("Pending"));
            }
            Refresh();
        } catch(Exception ex) {Say(ex.Message);}
    }
    void TakeOver(object s,RoutedEventArgs e){if(selected!=Backend.Child){PauseGuest();return;}if(Multi.IsChecked==true)Revoke();if(online) File.WriteAllText($"session-{child}.pause","user");}
    void Disconnect(object s,RoutedEventArgs e){
        if(selected!=Backend.Child){DropGuest(selected);Refresh();return;}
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
    void Copy(string text,string message="Copied"){
        try {Clipboard.SetText(text);Say(Loc.Text(message));}
        catch(COMException){Say(Loc.Text("ClipboardBusy"));}
    }
    void CopyPath(object sender,RoutedEventArgs e)=>Copy(mcp,"PathCopied");
    void CopyToml(object sender,RoutedEventArgs e)=>Copy(McpToml(mcp));
    void CopyJson(object sender,RoutedEventArgs e)=>Copy(McpJson(mcp));
    static string McpToml(string path)=>"[mcp_servers.ego-desktop]\ncommand = \""+path.Replace("\\","\\\\")+"\"";
    static string McpJson(string path)=>JsonSerializer.Serialize(new {
        mcpServers=new System.Collections.Generic.Dictionary<string,object>{
            ["ego-desktop"]=new {command=path,args=Array.Empty<string>()}
        }
    },new JsonSerializerOptions{WriteIndented=true});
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
    void ShowPolicy(){
        try{Permissions.Tag=Loc.Text(DesktopPolicy.Load().Mode.ToString());}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException){
            Permissions.Tag=Loc.Text("PolicyInvalid");
        }
    }
    void Access(object sender,RoutedEventArgs e){
        if(new AccessWindow{Owner=sender as Window??this}.ShowDialog()==true){
            ShowPolicy();
            Revoke();
            Activity.Note(Decision.AccessChanged);
            Say(Loc.Text("PolicySaved"));
            _=System.Threading.Tasks.Task.Run(ReportStore.Prune);
        }
    }
    Release available;
    internal void ShowUpdate(Release release){
        available=release;
        Edition.Text=release==null?Updates.Current.ToString():string.Format(Loc.Text("UpdateBadge"),release.Version);
        Edition.Foreground=release==null?Palette.Sub:Palette.Agent;
        Edition.FontWeight=release==null?FontWeights.Normal:FontWeights.Bold;
        AutomationProperties.SetName(Edition,Edition.Text);
    }
    void OpenReleases(object sender,RoutedEventArgs e){
        if(new UpdateWindow{Owner=this}.ShowDialog()==true)Close();
    }
    LibraryWindow library;
    void Library(object sender,RoutedEventArgs e){
        if(library!=null){library.WindowState=WindowState.Normal;library.Activate();return;}
        library=new LibraryWindow{Owner=this};
        library.Closed+=delegate{library=null;};
        library.Show();
    }
    void Reports(object sender,RoutedEventArgs e){
        var file=ReportStore.Completed(AppContext.BaseDirectory)
            .Select(d=>Path.Combine(d.FullName,"report.html")).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if(file==null){Say(Loc.Text("NoReport"));return;}
        Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
    }
}
