using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

partial class Home
{
    static bool Installed(params string[] files)=>files.All(name=>File.Exists(Resolution.FileAt(name)));
    static bool ExistingSandbox(){
        using var self=Process.GetCurrentProcess();
        var running=Process.GetProcessesByName("WindowsSandbox");
        try{return running.Any(p=>p.SessionId==self.SessionId);}
        finally{foreach(var process in running)process.Dispose();}
    }

    // No names obtained from the host are interpolated into a PowerShell command.
    static async Task<(Machine[] Items,string Result)> QueryMachines(){
        if(!File.Exists(PowerShell) || !Installed("GuestBridge.ps1"))return ([],"VMModule");
        try{
            var start=new ProcessStartInfo(PowerShell){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8
            };
            foreach(string arg in new[]{"-NoProfile","-NonInteractive","-Command",
                @"$ErrorActionPreference='Stop'; [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); if(!(Get-Module -ListAvailable Hyper-V)){exit 3}; ConvertTo-Json -Compress -InputObject @(Hyper-V\Get-VM | Where-Object State -eq Running | Select-Object Id,Name)"})
                start.ArgumentList.Add(arg);
            using var proc=Process.Start(start);
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(12));
            try{
                var output=proc.StandardOutput.ReadToEndAsync(timeout.Token);
                await proc.WaitForExitAsync(timeout.Token);
                if(proc.ExitCode!=0)return ([],proc.ExitCode==3?"VMModule":"VMAccess");
                var items=JsonSerializer.Deserialize<Machine[]>(await output)??[];
                return (items,items.Length>0?"ReadyCheck":"VMEmpty");
            }catch(OperationCanceledException){
                if(!proc.HasExited)proc.Kill();
                return ([],"VMTimeout");
            }
        }catch(Exception){return ([],"VMAccess");}
    }

    async Task<string> DiagnosticsText(){
        var report=new StringBuilder("Ego Desktop "+Updates.DisplayVersion+" · Windows "+Environment.OSVersion.Version);
        void Check(string name,string key)=>report.AppendLine().AppendLine().AppendLine(name).Append(Loc.Text(key));
        Check("Ego Desktop MCP",Installed("Worker.exe","EgoDesktop.Mcp.exe","GuestWorker.exe")?"ReadyCheck":"MissingFiles");
        try{Check(Loc.Text("PolicyCheck"),DesktopPolicy.Load().Mode.ToString());}
        catch(Exception){Check(Loc.Text("PolicyCheck"),"PolicyInvalid");}
        bool available=false;
        try{
            available=WTSIsChildSessionsEnabled(out bool active) && active &&
                File.Exists(Path.Combine(Environment.SystemDirectory,"mstscax.dll")) &&
                Type.GetTypeFromProgID("Schedule.Service")!=null;
        }catch(EntryPointNotFoundException){}
        Check("Child Session",available?"ReadyCheck":"CheckChild");
        Check("Windows Sandbox",!File.Exists(Path.Combine(Environment.SystemDirectory,"WindowsSandbox.exe"))?
            "NeedSandbox":ExistingSandbox()?"AlreadyOpen":"ReadyCheck");
        Check("Hyper-V",(await QueryMachines()).Result);
        return report.ToString();
    }
    void Diagnose(object sender,RoutedEventArgs e){
        var report=new TextBox{IsReadOnly=true,BorderThickness=new Thickness(0),Padding=new Thickness(18),
            FontSize=15,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        System.Windows.Automation.AutomationProperties.SetName(report,Loc.Text("Diagnostics"));
        var panel=new DockPanel{Margin=new Thickness(20)};
        var window=new Window{Owner=sender as Window??this,Title=Loc.Text("Diagnostics"),Width=600,Height=650,MinWidth=420,MinHeight=380,
            Content=panel,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Palette.Ground};
        Ui.WatchWorkArea(window);
        var bar=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};
        var refresh=new Button{Content=Loc.Text("DiagRefresh"),Style=(Style)FindResource("soft"),Margin=new Thickness(0,0,10,0)};
        var save=new Button{Content=Loc.Text("DiagSave"),Style=(Style)FindResource("main")};
        bar.Children.Add(refresh);bar.Children.Add(save);
        DockPanel.SetDock(bar,Dock.Bottom);panel.Children.Add(bar);
        var info=new TextBlock{Text=Loc.Text("DiagPrivacy"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,14),Foreground=Palette.Sub};
        DockPanel.SetDock(info,Dock.Top);panel.Children.Add(info);panel.Children.Add(report);
        async void Run(object s,RoutedEventArgs args){
            refresh.IsEnabled=save.IsEnabled=false;
            report.Text=Loc.Text("DiagBusy");
            try{report.Text=await DiagnosticsText();save.IsEnabled=true;}
            catch(Exception){report.Text=Loc.Text("ConnectionIO");}
            finally{refresh.IsEnabled=true;}
        }
        window.Loaded+=Run;
        refresh.Click+=Run;
        save.Click+=delegate{
            var dialog=new Microsoft.Win32.SaveFileDialog{FileName="ego-diagnostics.txt",Filter="Text (*.txt)|*.txt"};
            if(dialog.ShowDialog(window)!=true)return;
            try{File.WriteAllText(dialog.FileName,report.Text);}
            catch(Exception){MessageBox.Show(window,Loc.Text("SaveFailed"));}
        };
        window.ShowDialog();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    const int StopKey=0x41ab;
    bool hotkey;
    long nextClients;
    void EmergencyClick(object sender,RoutedEventArgs e){
        if(!Activity.Blocked){PauseAll("Emergency");return;}
        if(MessageBox.Show(this,Loc.Text("UnblockConfirm"),Title,MessageBoxButton.YesNo,
            MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        try{
            File.Delete(Activity.Block);
            Activity.Note(Decision.Unblock);
            Say(Loc.Text("ReturnFirst"));
            Refresh();
        }catch(Exception){Say(Loc.Text("ConnectionIO"));}
    }
    void ReviewApp(object sender,RoutedEventArgs e){
        var request=AppConsent.Read(AppConsent.Pending);
        if(request==null || !request.Matches(Routes.Load()))return;
        var panel=new StackPanel{Margin=new Thickness(22)};
        var popup=new Window{Owner=this,Title=Loc.Text("ReviewApp"),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=570,MaxHeight=600,SizeToContent=SizeToContent.Height,Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        foreach(string value in new[]{Loc.Text("SheetReview"),request.Kind+" · "+request.Executable,Loc.Text("GrantHint")}){
            panel.Children.Add(new TextBlock{Text=value,TextWrapping=TextWrapping.Wrap,FontSize=15,Margin=new Thickness(0,0,0,16)});
        }
        var bar=new WrapPanel();
        panel.Children.Add(bar);
        foreach(var key in new[]{"GrantDeny","GrantOnce","GrantSession","GrantAlways"}){
            var action=new Button{Content=Loc.Text(key),Style=(Style)FindResource("soft"),Margin=new Thickness(0,4,6,0)};
            action.Click+=delegate{
                try{
                    if(request!=AppConsent.Read(AppConsent.Pending) || !request.Matches(Routes.Load()))throw new InvalidOperationException();
                    File.Delete(AppConsent.Pending);
                    if(key=="GrantDeny")Activity.Note(Decision.Rejected,selected);
                    else{
                        var grant=request.Grant(key=="GrantOnce");
                        var policy=grant.Apply(DesktopPolicy.Load());
                        policy.Validate();
                        if(key=="GrantAlways"){
                            policy.Save();
                            Revoke();
                            Activity.Note(Decision.AccessChanged,selected);
                        }else{
                            Exchange.Write(AppConsent.Approval,grant);
                            Activity.Note(grant.Once?Decision.Once:Decision.Session,selected);
                        }
                        Say(Loc.Text("PolicySaved"));
                    }
                }catch(Exception){Say(Loc.Text("AppRejected"));}
                nextClients=0;
                popup.Close();
            };
            bar.Children.Add(action);
        }
        popup.ShowDialog();
    }
    void ShowClients(){
        if(Environment.TickCount64>=nextClients){
            var request=AppConsent.Read(AppConsent.Pending);
            ReviewButton.Visibility=request!=null && request.Matches(Routes.Load())?Visibility.Visible:Visibility.Collapsed;
            ClientCount.Text=string.Format(Loc.Text("Clients"),Activity.Clients());
            nextClients=Environment.TickCount64+3000;
        }
        EmergencyButton.Content=Loc.Text(Activity.Blocked?"Unblock":"Halt");
        EmergencyButton.ToolTip=Loc.Text(hotkey?"Shortcut":"NoShortcut");
    }
    void ListenForPower(){
        var source=(HwndSource)PresentationSource.FromVisual(this);
        var handle=source.Handle;
        hotkey=RegisterHotKey(handle,StopKey,0x4003,0x13);
        Closed+=delegate{if(hotkey)UnregisterHotKey(handle,StopKey);};
        source.AddHook((IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled)=>{
            if(msg==0x0312 && wParam.ToInt32()==StopKey){handled=true;PauseAll("Emergency");}
            if(msg==0x0218 && wParam.ToInt32() is 4 or 7 or 18)PauseAll("SleepPaused");
            return IntPtr.Zero;
        });
    }
    void PauseAll(string reason){
        try{
            if(reason=="Emergency"){
                File.WriteAllText(Activity.Block,"user");
                Activity.Note(Decision.Emergency);
            }
            Revoke();
            int id=AvailableChild();
            if(id>0)File.WriteAllText(Resolution.FileAt($"session-{id}.pause"),"user");
            foreach(var link in guests.Values){
                File.WriteAllText(link.Pause,"user");
                Pulse(link,false);
            }
            Say(Loc.Text(reason));
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Say(Loc.Text("ConnectionIO"));}
    }
}
