using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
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
    public Home()
    {
        InitializeComponent();
        Logo.Source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
            System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath).Handle,Int32Rect.Empty,
            System.Windows.Media.Imaging.BitmapSizeOptions.FromWidthAndHeight(64,64));
        Sizes.ItemsSource=Resolution.Presets;
        Sizes.Text=Resolution.Read("resolution.txt").ToString();
        Note.Text="같은 Windows 계정의 파일과 설정을 공유합니다. 신뢰하는 에이전트만 연결하세요.";
        timer.Tick+=delegate {Refresh();};
        Refresh(); timer.Start();
        Closed+=delegate {timer.Stop();};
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
            if(previous!=0 && hostId==0 && waiting) Note.Text="연결하지 못했습니다. Windows에서 로그아웃 후 다시 로그인하고 로컬에서 연결해 보세요.";
            waiting=hostId>0&&!online;
            State.Text=online ? (manual?"●   직접 제어 중":"●   연결됨    /    세션 "+child):waiting?"●   연결 중":"○   연결 안 됨";
            Headline.Text=online?(manual?"직접 화면을 조작하고 있습니다":"에이전트 데스크톱이 준비됐습니다"):waiting?"Windows에 연결하는 중입니다":enabled?"에이전트 데스크톱 시작":"첫 연결을 준비하세요";
            Hint.Text=online?"미리보기는 읽기 전용입니다. 직접 제어하면 자동 입력이 중단됩니다.":waiting?"Windows 인증 창이 표시되면 직접 로그인하세요.":enabled?"별도 화면에서 앱을 실행하는 동안 이 PC를 계속 사용할 수 있습니다.":"Windows 자식 세션 기능을 켜려면 관리자 승인이 한 번 필요합니다.";
            Primary.Content=online?(manual?"제어 화면 보기":"미리보기"):waiting?"연결 중…":enabled?"세션 시작":"기능 켜기";
            Primary.IsEnabled=!waiting;
            Manual.Visibility=online&&!manual?Visibility.Visible:Visibility.Collapsed;
            Stop.Visibility=hostId>0&&!manual?Visibility.Visible:Visibility.Collapsed;
            var actual=Resolution.Read(online?"display-"+hostId:"resolution.txt");
            if(!Sizes.IsKeyboardFocusWithin && !Sizes.IsDropDownOpen && !pending.HasValue && lastSize!=actual)
            {
                Sizes.Text=actual.ToString();lastSize=actual;
            }
            Current.Text=(online?"현재  ":"시작 시  ")+actual.ToString().Replace("x"," × ");
            if(pending.HasValue && (!File.Exists("resize.pending") || (DateTime.UtcNow-started).TotalSeconds>12)){
                Note.Text=actual==pending.Value?"해상도를 적용했습니다. 새 화면에서 좌표를 다시 확인하세요.":"변경하지 못했습니다. 자동화나 직접 제어를 마친 후 다시 시도하세요.";
                pending=null;
            }
            Apply.IsEnabled=!manual&&!waiting&&!pending.HasValue;
        } catch(IOException) {}
    }
    async void Connect(object sender,RoutedEventArgs e)
    {
        try {
            if(!enabled){
                var p=Process.Start(new ProcessStartInfo(Environment.ProcessPath,"--enable"){Verb="runas",UseShellExecute=true});
                await p.WaitForExitAsync();
                Note.Text=p.ExitCode==0?"기능을 켰습니다. 처음 연결할 때 Windows 로그인이 필요할 수 있습니다.":"기능을 활성화할 수 없습니다.";
            } else if(online) File.WriteAllText("preview-"+hostId,"");
            else {
                if(!SaveSize())return;
                Process.Start(new ProcessStartInfo(Environment.ProcessPath,"--background"){UseShellExecute=false});
                Note.Text="연결이 완료되면 미리보기를 눌러 확인할 수 있습니다.";
            }
            Refresh();
        } catch(Exception ex) {Note.Text=ex.Message;}
    }
    void TakeOver(object s,RoutedEventArgs e){if(online) File.WriteAllText($"session-{child}.pause","user");}
    void Disconnect(object s,RoutedEventArgs e){
        if(hostId>0&&!manual) File.WriteAllText("stop-"+hostId,"");
    }
    void Reset(object s,RoutedEventArgs e){Sizes.Text=Resolution.Default.ToString();}
    bool SaveSize(){
        if(!Resolution.Try(Sizes.Text,out var size)){
            Note.Text="예: 1920x1080 · 최소 800×600, 한 변 최대 4096, 총 884만 픽셀 이하";return false;
        }
        if(online){
            if(File.Exists("resize.pending")){Note.Text="해상도 변경이 진행 중입니다.";return false;}
            pending=size;started=DateTime.UtcNow;size.Save("resize.pending");
            Note.Text="해상도를 변경하는 중입니다.";
        }else{
            size.Save("resolution.txt");Note.Text="다음 세션에 사용할 해상도를 저장했습니다.";
        }
        return true;
    }
    void Change(object sender,RoutedEventArgs e){SaveSize();Refresh();}
    void Copy(string text){
        try {Clipboard.SetText(text);Note.Text="클립보드에 복사했습니다. MCP 설정에 붙여넣고 에이전트 앱을 다시 시작하세요.";}
        catch(COMException){Note.Text="클립보드가 사용 중입니다. 다시 시도하세요.";}
    }
    void CopyToml(object sender,RoutedEventArgs e)=>Copy("[mcp_servers.ego-desktop]\ncommand = "+JsonSerializer.Serialize(mcp));
    void CopyJson(object sender,RoutedEventArgs e)=>Copy(JsonSerializer.Serialize(new {mcpServers=new System.Collections.Generic.Dictionary<string,object>{{"ego-desktop",new {command=mcp}}}},new JsonSerializerOptions{WriteIndented=true}));
    async void Check(object sender,RoutedEventArgs e)
    {
        if(!online||manual){Note.Text="세션을 시작하고 직접 제어를 반환한 뒤 테스트하세요.";return;}
        CheckButton.IsEnabled=false;
        Note.Text="입력과 캡처 없이 실제 Windows 해상도를 확인하는 중입니다.";
        try {
            using var p=Process.Start(new ProcessStartInfo(mcp,"--check"){
                CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true});
            var size=(await p.StandardOutput.ReadToEndAsync()).Trim();
            await p.WaitForExitAsync();
            Note.Text=p.ExitCode==0?"연결 테스트 통과   ·   실제 화면 "+size:"테스트 실패. 다른 작업이 끝난 뒤 다시 시도하세요.";
        } catch(Exception ex){Note.Text=ex.Message;}
        finally {CheckButton.IsEnabled=true;}
    }
    void Reports(object sender,RoutedEventArgs e){
        var file=Directory.EnumerateDirectories(AppContext.BaseDirectory).Where(d=>Guid.TryParse(Path.GetFileName(d),out _))
            .Select(d=>Path.Combine(d,"report.html")).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if(file==null){Note.Text="아직 실행 보고서가 없습니다.";return;}
        Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
    }
}

static class Ui
{
    public static Style ButtonStyle()
    {
        var template=new ControlTemplate(typeof(Button));
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
        border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        border.AppendChild(presenter);template.VisualTree=border;
        var style=new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.TemplateProperty,template));
        style.Setters.Add(new Setter(FrameworkElement.CursorProperty,System.Windows.Input.Cursors.Hand));
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};
        hover.Setters.Add(new Setter(UIElement.OpacityProperty,0.82));style.Triggers.Add(hover);
        return style;
    }
}
