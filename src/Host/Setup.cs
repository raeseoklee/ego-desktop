using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

static class Recovery
{
    internal static string Backup=>Resolution.FileAt("before-update.json");
    static string Pending=>Resolution.FileAt("upgrade.pending");
    internal static Preferences Snapshot()=>new(1,DesktopPolicy.Load(),Resolution.Read("resolution.txt").ToString(),Loc.IsKorean,Updates.Automatic);
    internal static void Prepare(Version version){
        Exchange.Write(Backup,Snapshot());
        Exchange.Write(Pending,version.ToString());
    }
    internal static bool Interrupted(){
        if(!File.Exists(Pending))return false;
        try{
            if(!Version.TryParse(Exchange.Read<string>(Pending,200),out var target) || Updates.IsNewer(target))return true;
            File.Delete(Pending);
            return false;
        }catch(Exception){return true;}
    }
    static void Apply(Preferences item){
        item.Validate();
        if(!Resolution.Try(item.Size,out var resolution))throw new InvalidDataException();
        resolution.Save("resolution.txt");
        Updates.Automatic=item.AutoCheck;
        if(Loc.IsKorean!=item.Korean && !Loc.Toggle())throw new IOException();
        item.Policy.Save();
    }
    internal static void Restore(Preferences next){
        next.Validate();
        if(Updates.Busy())throw new InvalidOperationException();
        var previous=Snapshot();
        Exchange.Write(Resolution.FileAt("before-restore.json"),previous);
        try{Apply(next);}
        catch{Apply(previous);throw;}
        Activity.Note(Decision.AccessChanged);
    }
}

partial class Home
{
    static string SetupDone=>Resolution.FileAt("setup.done");
    void QuickSetup(object sender,RoutedEventArgs args){
        var panel=new StackPanel{Margin=new Thickness(24)};
        var window=new Window{Owner=this,Title=Loc.Text("SetupCenter"),Width=660,Height=760,MinWidth=400,MinHeight=400,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Palette.Sheet,Foreground=Palette.Ink,
            Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        Ui.WatchWorkArea(window);
        var message=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0),Foreground=Palette.AgentDark};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(message,System.Windows.Automation.AutomationLiveSetting.Polite);
        void Header(string key,string hint){
            panel.Children.Add(new TextBlock{Text=Loc.Text(key),FontSize=18,FontWeight=FontWeights.Bold,TextWrapping=TextWrapping.Wrap,
                Margin=new Thickness(0,16,0,6)});
            panel.Children.Add(new TextBlock{Text=Loc.Text(hint),LineHeight=21,Foreground=Palette.Sub,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)});
        }
        Button ActionButton(string key,Action action,bool main=false){
            var button=new Button{Content=Loc.Text(key),Style=(Style)FindResource(main?"main":"soft"),Margin=new Thickness(0,0,8,6)};
            button.Click+=delegate{
                try{action();}
                catch(Exception){message.Text=Loc.Text(key=="Register"?"RegisterFail":"InvalidFile");}
            };
            return button;
        }
        Header("SetupIntro","SetupIntroHint");
        var first=new WrapPanel();
        first.Children.Add(ActionButton("Diagnostics",()=>Diagnose(window,null)));
        first.Children.Add(ActionButton("Access",()=>Access(window,null)));
        panel.Children.Add(first);
        Header("SetupClient","ClientHint");
        var row=new DockPanel();
        var clients=new ComboBox{ItemsSource=ClientSetup.Detect(),SelectedIndex=0,Margin=new Thickness(0,0,8,6),Padding=new Thickness(8,5,8,5)};
        System.Windows.Automation.AutomationProperties.SetName(clients,Loc.Text("SetupClient"));
        var register=ActionButton("Register",()=>{
            if(clients.SelectedItem is not ClientSetup client)return;
            if(MessageBox.Show(window,Loc.Text("RegisterConfirm")+"\n\n"+client.PathName+"\n\n"+mcp,client.Name,
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            client.Register(mcp);
            message.Text=Loc.Text("Registered");
        },true);
        register.IsEnabled=clients.Items.Count>0;
        DockPanel.SetDock(register,Dock.Right);
        row.Children.Add(register);row.Children.Add(clients);
        if(register.IsEnabled)panel.Children.Add(row);
        var copy=new WrapPanel();
        copy.Children.Add(ActionButton("CopyJson",()=>{Clipboard.SetText(McpJson(mcp));message.Text=Loc.Text("Copied");}));
        copy.Children.Add(ActionButton("CopyToml",()=>{Clipboard.SetText(McpToml(mcp));message.Text=Loc.Text("Copied");}));
        panel.Children.Add(copy);
        Header("SetupVerify","SetupVerifyHint");
        Header("SettingsBackup","BackupHint");
        var prefs=new WrapPanel();
        void Restore(string file){
            if(Updates.Busy()){message.Text=Loc.Text("UpdateBusy");return;}
            var next=Exchange.Read<Preferences>(file,1024*1024);
            next.Validate();
            if(MessageBox.Show(window,Loc.Text("RestoreConfirm")+"\n\n"+next.Policy.Mode+" · "+next.Policy.Images+" · "+next.Size,
                Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            Recovery.Restore(next);
            Revoke();ApplyLanguage();Refresh();Say(Loc.Text("PolicySaved"));
            window.Close();
        }
        prefs.Children.Add(ActionButton("Backup",()=>{
            var dialog=new Microsoft.Win32.SaveFileDialog{FileName="ego-settings.json",Filter="JSON (*.json)|*.json"};
            if(dialog.ShowDialog(window)==true){Exchange.Write(dialog.FileName,Recovery.Snapshot());message.Text=Loc.Text("Saved");}
        }));
        prefs.Children.Add(ActionButton("RestorePrefs",()=>{
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="JSON (*.json)|*.json"};
            if(dialog.ShowDialog(window)==true)Restore(dialog.FileName);
        }));
        if(File.Exists(Recovery.Backup))prefs.Children.Add(ActionButton("RestoreLast",()=>Restore(Recovery.Backup)));
        prefs.Children.Add(ActionButton("AuditLog",()=>{
            var text=File.Exists(Activity.Log)?string.Join(Environment.NewLine,File.ReadLines(Activity.Log).TakeLast(200).Reverse()):"—";
            new Window{Owner=window,Title=Loc.Text("AuditLog"),Width=630,Height=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Content=new TextBox{Text=text,Padding=new Thickness(14),IsReadOnly=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}.ShowDialog();
        }));
        panel.Children.Add(prefs);
        panel.Children.Add(message);
        var finish=ActionButton("FinishSetup",()=>{
            File.WriteAllText(SetupDone,"1");Intro.Visibility=Visibility.Collapsed;
            window.Close();
        },true);
        finish.HorizontalAlignment=HorizontalAlignment.Right;
        panel.Children.Add(finish);
        window.ShowDialog();
    }
}
