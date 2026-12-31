using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;

partial class AccessWindow : Window
{
    bool ready,reviewRequired;
    readonly System.Collections.Generic.Dictionary<string,string> pins=new(StringComparer.OrdinalIgnoreCase);
    public AccessWindow()
    {
        InitializeComponent();
        Ui.WatchWorkArea(this);
        Loc.Apply(this);
        SourceInitialized+=delegate {Ui.Caption(this,Palette.Ground,Palette.Ink);};
        DesktopPolicy policy;
        try{policy=DesktopPolicy.Load();}
        catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){
            reviewRequired=true;
            policy=DesktopPolicy.Locked;
            // Only offer an old installation's unconfirmed settings for inspection.
            // For a changed or missing approved file start with all permissions off.
            try{
                if(DashboardApproval.Read(DesktopPolicy.FileName)==null)
                    policy=DesktopPolicy.ReadForReview();
            }catch(Exception invalid) when(invalid is IOException or InvalidDataException or UnauthorizedAccessException or JsonException){}
            Feedback.Text=Loc.Text("PolicyInvalid");
        }
        Full.IsChecked=policy.Mode==AccessMode.Full;
        Restricted.IsChecked=policy.Mode==AccessMode.Restricted;
        Observe.IsChecked=policy.Mode==AccessMode.Observe;
        foreach(string path in policy.Apps)Apps.Items.Add(path);
        foreach(var pin in policy.Fingerprints)pins[pin.Key]=pin.Value;
        GuestPaths.Text=string.Join(Environment.NewLine,policy.SandboxApps??policy.GuestApps);
        VmPaths.Text=string.Join(Environment.NewLine,policy.HyperVApps??policy.GuestApps);
        Zones.Text=string.Join(Environment.NewLine,policy.Masks.Select(m=>m.ToString()));
        NoImages.IsChecked=policy.Images==ImageScope.Off;
        WindowOnly.IsChecked=policy.Images==ImageScope.Window;
        Entire.IsChecked=policy.Images==ImageScope.Desktop;
        Record.IsChecked=policy.Recording;
        Mask.IsChecked=policy.MaskPasswords;
        Days.Text=policy.KeepDays.ToString();
        ready=true;
        UpdateFields();
    }
    void Changed(object sender,RoutedEventArgs e)
    {
        if(!ready)return;
        if(sender==Restricted || sender==Observe){
            NoImages.IsChecked=true;
            Mask.IsChecked=true;
        }
        UpdateFields();
    }
    void UpdateFields()
    {
        bool full=Full.IsChecked==true;
        Explanation.Text=Loc.Text(full?"FullHint":Observe.IsChecked==true?"ObserveHint":"RestrictedHint");
        Approval.Visibility=full?Visibility.Collapsed:Visibility.Visible;
        Entire.IsEnabled=full && Mask.IsChecked!=true;
        if(!Entire.IsEnabled && Entire.IsChecked==true)WindowOnly.IsChecked=true;
        Record.IsEnabled=NoImages.IsChecked!=true;
        if(!Record.IsEnabled)Record.IsChecked=false;
    }
    void Add(object sender,RoutedEventArgs e)
    {
        var picker=new OpenFileDialog {Filter="Windows (*.exe)|*.exe",CheckFileExists=true,Multiselect=true};
        if(picker.ShowDialog(this)!=true)return;
        try{
            foreach(string file in picker.FileNames){
                string path=DesktopPolicy.ApprovedPath(file);
                if(!Apps.Items.Cast<string>().Contains(path,StringComparer.OrdinalIgnoreCase)){
                    pins[path]=DesktopPolicy.Fingerprint(path);
                    Apps.Items.Add(path);
                }
            }
            Feedback.Text="";
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){
            Feedback.Text=Loc.Text("AppRejected");
        }
    }
    void Remove(object sender,RoutedEventArgs e)
    {
        if(Apps.SelectedIndex>=0)Apps.Items.RemoveAt(Apps.SelectedIndex);
    }
    void Clear(object sender,RoutedEventArgs e)
    {
        if(MessageBox.Show(this,Loc.Text("ConfirmClear"),Title,MessageBoxButton.YesNo,
            MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        try{Feedback.Text=string.Format(Loc.Text("Cleared"),ReportStore.Purge(AppContext.BaseDirectory,0));}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Feedback.Text=Loc.Text("CleanupFailed");}
    }
    void Save(object sender,RoutedEventArgs e)
    {
        if(!int.TryParse(Days.Text,out int days) || days is <0 or >3650){
            Feedback.Text=Loc.Text("DaysInvalid");return;
        }
        MaskZone[] masks;
        try{masks=Zones.Text.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(MaskZone.Parse).ToArray();}
        catch(InvalidDataException){Feedback.Text=Loc.Text("MaskZones");return;}
        var policy=new DesktopPolicy{
            Mode=Full.IsChecked==true?AccessMode.Full:Observe.IsChecked==true?AccessMode.Observe:AccessMode.Restricted,
            Images=NoImages.IsChecked==true?ImageScope.Off:WindowOnly.IsChecked==true?ImageScope.Window:ImageScope.Desktop,
            Recording=Record.IsChecked==true,MaskPasswords=Mask.IsChecked==true,
            Masks=masks,Fingerprints=Apps.Items.Cast<string>().Where(pins.ContainsKey).ToDictionary(p=>p,p=>pins[p]),
            HyperVApps=VmPaths.Text.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries),
            SandboxApps=GuestPaths.Text.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries),
            KeepDays=days,Apps=Apps.Items.Cast<string>().ToArray()
        };
        try{
            if(reviewRequired && MessageBox.Show(this,Loc.Text("PolicyReview")+"\n\n"+
                Loc.Text(policy.Mode.ToString())+" · "+Loc.Text(NoImages.IsChecked==true?"NoImages":WindowOnly.IsChecked==true?"WindowOnly":"Entire"),
                Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            policy.Save();
            DialogResult=true;
        }catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){
            Feedback.Text=Loc.Text("SaveFailed");
        }
    }
}
