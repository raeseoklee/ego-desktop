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
    const string Locked="직접 제어 중에는 해상도를 바꿀 수 없습니다.";
    public Home()
    {
        InitializeComponent();
        SourceInitialized+=delegate {Ui.Caption(this,Palette.Ground,Palette.Ink);};
        Edition.Text=typeof(Home).Assembly.GetName().Version.ToString(3);
        // Typing or picking a size reshapes the drawing before it is applied.
        Sizes.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,new TextChangedEventHandler((_,e)=>{
            if(e.OriginalSource is TextBox box) Draw(box.Text);
        }));
        Sizes.ItemsSource=Resolution.Presets;
        Sizes.Text=Resolution.Read("resolution.txt").ToString();
        Say("같은 Windows 계정의 파일과 설정을 공유합니다.\n신뢰하는 에이전트만 연결하세요.");
        timer.Tick+=delegate {Refresh();};
        Refresh(); timer.Start();
        Closed+=delegate {timer.Stop();};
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
                ?("직접 제어하고 있습니다","에이전트는 멈춰 있습니다.\n작업을 마치면 제어 화면에서 에이전트에 반환하세요.","제어 화면 보기")
                :("에이전트가 화면을 쓸 수 있습니다","미리보기에서는 보기만 할 수 있습니다.\n조작하려면 직접 제어를 누르세요.","미리보기")
            :waiting?("에이전트 화면을 연결하고 있습니다","Windows 인증 창이 나타나면 로그인하세요.","연결 중…")
            :enabled?("에이전트 화면이 꺼져 있습니다","세션을 시작하면 에이전트가 별도 화면에서 앱을 조작합니다.\n이 PC는 그대로 사용할 수 있습니다.","세션 시작")
            :("처음 한 번만 설정하면 됩니다","에이전트 화면을 만들려면\nWindows 관리자 승인이 필요합니다.","기능 켜기");
        Headline.Text=headline;
        Hint.Text=Ui.Words(hint);AutomationProperties.SetName(Hint,hint);
        Primary.Content=action;Primary.IsEnabled=!waiting;
        Manual.Visibility=online&&!manual?Visibility.Visible:Visibility.Collapsed;
        Stop.Visibility=hostId>0&&!manual?Visibility.Visible:Visibility.Collapsed;
        Sizes.IsEnabled=Restore.IsEnabled=!manual;
        Apply.IsEnabled=!manual&&!waiting&&!pending.HasValue;
        SizeRow.ToolTip=manual?Locked:"목록에서 고르거나 1536x864처럼 입력하세요.";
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
            if(previous!=0 && hostId==0 && waiting) Say("연결하지 못했습니다. 로그아웃한 뒤\n이 PC에서 다시 로그인하고 연결하세요.");
            waiting=hostId>0&&!online;
            actual=Resolution.Read(online?"display-"+hostId:"resolution.txt");
            if(!Sizes.IsKeyboardFocusWithin && !Sizes.IsDropDownOpen && !pending.HasValue && lastSize!=actual)
            {
                Sizes.Text=actual.ToString();lastSize=actual;
            }
            if(pending.HasValue && (!File.Exists("resize.pending") || (DateTime.UtcNow-started).TotalSeconds>12)){
                Say(actual==pending.Value?"해상도를 적용했습니다.\n새 화면에서 좌표를 다시 확인하세요.":"해상도를 바꾸지 못했습니다.\n진행 중인 작업을 마치고 다시 시도하세요.");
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
                Say(p.ExitCode==0?"기능을 켰습니다. 처음 연결할 때\nWindows 로그인이 필요할 수 있습니다.":"기능을 켜지 못했습니다.");
            } else if(online) File.WriteAllText("preview-"+hostId,"");
            else {
                if(!SaveSize())return;
                Process.Start(new ProcessStartInfo(Environment.ProcessPath,"--background"){UseShellExecute=false});
                Say("연결되면 미리보기에서 확인할 수 있습니다.");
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
            Say("1920x1080처럼 입력하세요. 최소 800x600,\n한 변 최대 4096, 총 884만 픽셀입니다.");return false;
        }
        if(online){
            if(File.Exists("resize.pending")){Say("이미 해상도를 바꾸고 있습니다.");return false;}
            pending=size;started=DateTime.UtcNow;size.Save("resize.pending");
            Say("해상도를 바꾸고 있습니다.");
        }else{
            size.Save("resolution.txt");Say("다음 세션에 사용할 해상도를 저장했습니다.");
        }
        return true;
    }
    void Change(object sender,RoutedEventArgs e){SaveSize();Refresh();}
    void Copy(string text){
        try {Clipboard.SetText(text);Say("설정을 복사했습니다. MCP 설정에 붙여넣고\n에이전트 앱을 다시 시작하세요.");}
        catch(COMException){Say("클립보드가 사용 중입니다. 다시 시도하세요.");}
    }
    void CopyToml(object sender,RoutedEventArgs e)=>Copy("[mcp_servers.ego-desktop]\ncommand = "+JsonSerializer.Serialize(mcp));
    void CopyJson(object sender,RoutedEventArgs e)=>Copy(JsonSerializer.Serialize(new {mcpServers=new System.Collections.Generic.Dictionary<string,object>{{"ego-desktop",new {command=mcp}}}},new JsonSerializerOptions{WriteIndented=true}));
    async void Check(object sender,RoutedEventArgs e)
    {
        if(!online||manual){Say(manual?"에이전트에 반환한 뒤 테스트하세요.":"세션을 시작한 뒤 테스트하세요.");return;}
        CheckButton.IsEnabled=false;
        Say("실제 해상도를 확인하고 있습니다.");
        try {
            using var p=Process.Start(new ProcessStartInfo(mcp,"--check"){
                CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true});
            var size=(await p.StandardOutput.ReadToEndAsync()).Trim();
            await p.WaitForExitAsync();
            Say(p.ExitCode==0?$"연결 테스트를 통과했습니다.\n실제 화면은 {size}입니다.":"연결 테스트를 마치지 못했습니다.\n다른 작업이 끝난 뒤 다시 시도하세요.");
        } catch(Exception ex){Say(ex.Message);}
        finally {CheckButton.IsEnabled=true;}
    }
    void Reports(object sender,RoutedEventArgs e){
        var file=Directory.EnumerateDirectories(AppContext.BaseDirectory).Where(d=>Guid.TryParse(Path.GetFileName(d),out _))
            .Select(d=>Path.Combine(d,"report.html")).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if(file==null){Say("아직 실행 보고서가 없습니다.");return;}
        Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
    }
}
