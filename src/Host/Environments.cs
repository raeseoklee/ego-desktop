using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

partial class Home
{
    sealed record Machine(Guid Id,string Name);
    readonly Dictionary<Backend,GuestLink> guests=new();
    readonly Dictionary<Backend,long> contact=new();
    readonly HashSet<Guid> connected=new();
    Process bridge;
    Backend selected;
    int approvedChild;
    Window enlarged;
    Button guestControl;
    TextBlock guestCaption;
    long frameNumber;
    static string PowerShell=>Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");

    void InitTargets(){
        Target.ItemsSource=new[]{"Child Session","Windows Sandbox","Hyper-V"};
        try{selected=Routes.Load().Selected;}
        catch(Exception ex) when(ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException){
            // Require an explicit choice before enabling automation on invalid settings.
            selected=Backend.Sandbox;
        }
        Target.SelectedIndex=(int)selected;
        Target.SelectionChanged+=ChooseTarget;
        SetTarget();
    }
    void PublishRoutes(){
        new Routes(selected,guests.Values.ToArray(),Multi.IsChecked==true,approvedChild,Guid.NewGuid()).Save();
        File.Delete(AppConsent.Pending);
        File.Delete(AppConsent.Approval);
    }
    void Revoke(){
        if(Multi.IsChecked==true)Activity.Note(Decision.MatrixRevoked);
        Multi.IsChecked=false;
        approvedChild=0;
        PublishRoutes();
    }
    void ChooseTarget(object sender,SelectionChangedEventArgs e){
        if(Target.SelectedIndex<0)return;
        selected=(Backend)Target.SelectedIndex;
        SetTarget();
        Refresh();
    }
    void SetTarget(){
        Revoke();
        enlarged?.Close();
        StopFeed();
        frameNumber=0;
        beforeManual=null;
        waiting=false;
        lastSize=null;
        bool local=selected==Backend.Child;
        SizeRow.Visibility=SizeHelp.Visibility=local?Visibility.Visible:Visibility.Collapsed;
        NativeSize.Visibility=local?Visibility.Collapsed:Visibility.Visible;
        Comparison.Visibility=local?Visibility.Visible:Visibility.Collapsed;
        VmRow.Visibility=selected==Backend.HyperV?Visibility.Visible:Visibility.Collapsed;
        Say(Loc.Text(local?"Trust":"GuestWarning"));
        if(selected==Backend.HyperV && !guests.ContainsKey(selected))ListMachines(null,null);
    }
    int AvailableChild(){
        int host=Resolution.HostId();
        return host>0 && File.Exists("display-"+host) && WTSGetChildSessionId(out int id) && id>0 &&
            !File.Exists($"session-{id}.pause")?id:0;
    }
    void AllowMatrix(object sender,RoutedEventArgs e){
        Activity.Note(Multi.IsChecked==true?Decision.MatrixAllowed:Decision.MatrixRevoked);
        approvedChild=Multi.IsChecked==true?AvailableChild():0;
        PublishRoutes();
    }
    async void ListMachines(object sender,RoutedEventArgs e){
        if(guests.ContainsKey(Backend.HyperV) || !VmRow.IsEnabled)return;
        VmRow.IsEnabled=false;
        try{
            var (items,result)=await QueryMachines();
            Machines.ItemsSource=items;
            if(items.Length==1)Machines.SelectedIndex=0;
            if(selected==Backend.HyperV && items.Length==0)Say(Loc.Text(result));
        }finally{VmRow.IsEnabled=!guests.ContainsKey(Backend.HyperV);}
    }

    static void StartSandbox(GuestLink link){
        if(!File.Exists(Path.Combine(Environment.SystemDirectory,"WindowsSandbox.exe")))
            throw new InvalidOperationException(Loc.Text("NeedSandbox"));
        if(ExistingSandbox())throw new InvalidOperationException(Loc.Text("AlreadyOpen"));
        File.Copy(Resolution.FileAt("GuestWorker.exe"),link.Input("GuestWorker.exe"));
        XElement Map(string name,string destination,bool readOnly)=>new("MappedFolder",
            new XElement("HostFolder",Path.Combine(link.Folder,name)),new XElement("SandboxFolder",destination),
            new XElement("ReadOnly",readOnly));
        var xml=new XElement("Configuration",new XElement("Networking","Disable"),new XElement("ClipboardRedirection","Disable"),
            new XElement("MappedFolders",Map("in",@"C:\EgoInput",true),Map("out",@"C:\EgoOutput",false)),
            new XElement("LogonCommand",new XElement("Command",@"C:\EgoInput\GuestWorker.exe --sandbox "+link.Id)));
        string file=Path.Combine(link.Folder,"desktop.wsb");
        xml.Save(file);
        using var proc=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"WindowsSandbox.exe")){
            UseShellExecute=false,ArgumentList={file}
        });
    }
    void ConnectGuest(){
        if(guests.TryGetValue(selected,out var current)){
            if(current.Status() is {Paused:true,Working:false}){
                Activity.Note(Decision.Resume,selected);
                File.Delete(current.Pause);
                Pulse(current,false);
            }
            return;
        }
        if(!Installed("GuestWorker.exe")){Say(Loc.Text("MissingFiles"));return;}
        var vm=selected==Backend.HyperV?Machines.SelectedItem as Machine:null;
        if(selected==Backend.HyperV && vm==null){Say(Loc.Text("VMError"));return;}
        var link=new GuestLink(selected,Guid.NewGuid(),vm?.Id??Guid.Empty,vm?.Name??"Windows Sandbox");
        Directory.CreateDirectory(link.Input(""));
        Directory.CreateDirectory(link.Output(""));
        guests.Add(selected,link);
        Activity.Note(Decision.Connection,selected);
        contact[selected]=Environment.TickCount64;
        try{
            Revoke();
            Pulse(link,false);
            if(selected==Backend.Sandbox)StartSandbox(link);
            else{
                VmRow.IsEnabled=false;
                bridge=Process.Start(new ProcessStartInfo(PowerShell){
                    UseShellExecute=false,CreateNoWindow=true,
                    ArgumentList={"-NoProfile","-STA","-File",Resolution.FileAt("GuestBridge.ps1"),link.Id.ToString(),link.Machine.ToString()}
                });
            }
            Say(Loc.Text("GuestWarning"));
            Refresh();
        }catch{DropGuest(selected);throw;}
    }
    void Pulse(GuestLink link,bool stop){
        bool preview=!stop && selected==link.Kind && IsVisible && WindowState!=WindowState.Minimized;
        Exchange.Write(link.Input("control.json"),new GuestControl(link.Id,DateTime.UtcNow.Ticks,link.Paused,stop,preview,preview && (ActivityLight.OnBattery || !IsActive && enlarged?.IsActive!=true)));
    }
    void PauseGuest(){
        if(!guests.TryGetValue(selected,out var link))return;
        Activity.Note(Decision.Pause,selected);
        File.WriteAllText(link.Pause,"user");
        Revoke();
        Refresh();
    }
    void DropGuest(Backend kind){
        if(!guests.Remove(kind,out var link))return;
        Activity.Note(Decision.Disconnection,kind);
        Revoke();
        if(kind==selected){enlarged?.Close();StopFeed();frameNumber=0;}
        connected.Remove(link.Id);
        contact.Remove(kind);
        if(kind==Backend.HyperV){
            VmRow.IsEnabled=true;
            var owned=bridge;
            bridge=null;
            if(owned!=null)_=EndBridge(owned);
        }
        try{Pulse(link,true);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Say(Loc.Text("ConnectionIO"));}
        // Remove only staged files owned by this connection. Never traverse a guest output tree.
        try{
            File.Delete(link.Input("GuestWorker.exe"));
            File.Delete(link.Request);
            File.Delete(link.Output("frame.jpg"));
            File.Delete(link.Output("status.json"));
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
    }
    static async System.Threading.Tasks.Task EndBridge(Process owned){
        using(owned){
            try{
                await owned.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15)).ConfigureAwait(false);
            }catch(TimeoutException){
                try{if(!owned.HasExited)owned.Kill();}
                catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception){}
            }
        }
    }
    void CloseGuests(){
        foreach(var kind in guests.Keys.ToArray())DropGuest(kind);
        if(Multi.IsChecked==true)Revoke();
        File.Delete(AppConsent.Pending);
        File.Delete(AppConsent.Approval);
    }
    void PumpGuests(){
        int childId=AvailableChild();
        var ready=new List<string>();
        if(childId>0)ready.Add("Child"+(Lease.IsWorking(childId)?" · "+Loc.Text("WorkingTitle"):""));
        foreach(var link in guests.Values.ToArray()){
            var failure=Path.Combine(link.Folder,"failed");
            var state=link.Status();
            if(File.Exists(failure) || link.Kind==Backend.HyperV && bridge?.HasExited==true ||
                state==null && Environment.TickCount64-contact[link.Kind]>(connected.Contains(link.Id)?1800:120000)){
                string problem=connected.Contains(link.Id)?"GuestLost":link.Kind==Backend.HyperV?"VMBridge":"GuestError";
                if(File.Exists(failure))problem=File.ReadAllText(failure) switch{
                    "VMLogin"=>"VMLogin","VMAccess"=>"VMAccess","VMDesktop"=>"VMDesktop",_=>problem};
                DropGuest(link.Kind);
                Say(Loc.Text(problem));
                continue;
            }
            Pulse(link,false);
            if(state!=null){
                connected.Add(link.Id);
                contact[link.Kind]=Environment.TickCount64;
                if(!state.Paused && !link.Paused)ready.Add(link.Label+(state.Working?" · "+Loc.Text("WorkingTitle"):""));
            }
        }
        TargetsList.Text=ready.Count==0?Loc.Text("NoTargets"):Loc.Text("ConnectedList")+" · "+string.Join(" / ",ready);
        Multi.IsEnabled=!Activity.Blocked && ready.Count>=2 && ready.Count==guests.Count+(childId>0?1:0);
        if(Multi.IsChecked==true && (!Multi.IsEnabled || childId!=approvedChild))Revoke();
    }
    void GuestRefresh(){
        var link=guests.GetValueOrDefault(selected);
        var state=link?.Status();
        enabled=true;
        hostId=child=0;
        online=state!=null;
        waiting=link!=null && !online;
        manual=online && (link.Paused || state.Paused);
        working=online && state.Working;
        if(online)actual=new Resolution(state.Width,state.Height);
        if(!online || state.Frame==0){Miniature.Source=null;frameNumber=0;}
        else if(frameNumber!=state.Frame){
            try{
                using var bytes=new MemoryStream(Exchange.Bytes(link.Output("frame.jpg"),2048*1024));
                var image=new BitmapImage();
                image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=Math.Min(1024,state.Width);
                image.StreamSource=bytes;image.EndInit();image.Freeze();
                Miniature.Source=image;frameNumber=state.Frame;
            }catch(Exception){Miniature.Source=null;}
        }
        Present();
        Comparison.Visibility=Visibility.Collapsed;
        NativeSize.Text=(online?actual+" · ":"")+Loc.Text("NativeSize");
        Stop.Visibility=link==null?Visibility.Collapsed:Visibility.Visible;
        if(!online){
            Hint.Text=Loc.Text(selected==Backend.Sandbox?"SandboxHelp":"VmHelp");
            System.Windows.Automation.AutomationProperties.SetName(Hint,Hint.Text);
        }
        if(waiting)FrameSize.Text="—";
        if(selected==Backend.HyperV && link==null)Primary.IsEnabled=Machines.SelectedItem!=null;
        if(manual){
            bool paused=state.Paused && !working && link.Paused;
            Headline.Text=Loc.Text(paused?"ManualTitle":"Pausing");
            Hint.Text=Loc.Text(paused?"GuestPaused":"GuestWarning");
            System.Windows.Automation.AutomationProperties.SetName(Hint,Hint.Text);
            Primary.Content=Loc.Text("Return");
            Primary.IsEnabled=paused;
            ExpandText.Text=Loc.Text("Expand");
        }
        if(enlarged!=null){
            enlarged.Title=link.Label+" · "+Headline.Text+" · "+actual;
            guestCaption.Text=enlarged.Title;
            guestCaption.Foreground=manual?Palette.You:working?Palette.Agent:Palette.White;
            guestControl.Content=Loc.Text(manual?"Return":"TakeOver");
            guestControl.IsEnabled=online && (!manual || Primary.IsEnabled);
        }
    }
    void ExpandGuest(){
        if(!online)return;
        if(enlarged!=null){enlarged.Activate();return;}
        var image=new Image{Stretch=System.Windows.Media.Stretch.Uniform};
        image.SetBinding(Image.SourceProperty,new System.Windows.Data.Binding("Source"){Source=Miniature});
        guestControl=new Button{Style=(Style)FindResource("main"),Padding=new Thickness(16,0,16,0)};
        guestControl.Click+=(_,_)=>{
            if(manual)Connect(null,null);
            else PauseGuest();
        };
        guestCaption=new TextBlock{FontSize=15,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        var bar=new DockPanel{Margin=new Thickness(18,10,18,10)};
        DockPanel.SetDock(guestControl,Dock.Right);
        bar.Children.Add(guestControl);
        bar.Children.Add(guestCaption);
        var panel=new DockPanel();
        DockPanel.SetDock(bar,Dock.Top);
        panel.Children.Add(bar);
        panel.Children.Add(image);
        enlarged=new Window{Owner=this,Width=1050,Height=660,MinWidth=460,MinHeight=270,Content=panel,Background=Palette.Stage,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Title=Headline.Text};
        enlarged.Closed+=delegate{enlarged=null;};
        GuestRefresh();
        enlarged.Show();
    }
}
