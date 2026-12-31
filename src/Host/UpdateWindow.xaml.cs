using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;

partial class UpdateWindow : Window
{
    readonly CancellationTokenSource lifetime=new();
    Release offer;
    bool downloading;
    public UpdateWindow()
    {
        InitializeComponent();
        Loc.Apply(this);
        Ui.WatchWorkArea(this);
        SourceInitialized+=delegate{Ui.Caption(this,Palette.Ground,Palette.Ink);};
        Installed.Text="Ego Desktop   /   "+Updates.DisplayVersion;
        Automatic.IsChecked=Updates.Automatic;
        Status("Updates","CheckHint");
        ContentRendered+=FirstCheck;
        Closing+=(_,e)=>{
            lifetime.Cancel();
            if(downloading){e.Cancel=true;Dismiss.IsEnabled=false;}
        };
    }
    void FirstCheck(object sender,EventArgs e){
        ContentRendered-=FirstCheck;
        Refresh(sender,null);
    }
    void Status(string title,string detail){
        Headline.Text=string.Format(Loc.Text(title),offer?.Version);
        Details.Text=Loc.Text(detail);
    }
    void Busy(bool active){
        Check.IsEnabled=Automatic.IsEnabled=Install.IsEnabled=!active;
        Meter.Visibility=active?Visibility.Visible:Visibility.Collapsed;
        Meter.IsIndeterminate=active;
    }
    void Preference(object sender,RoutedEventArgs e){
        try{Updates.Automatic=Automatic.IsChecked==true;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
            Automatic.IsChecked=Updates.Automatic;
            Details.Text=Loc.Text("UpdatePreferenceError");
        }
    }
    void Cancel(object sender,RoutedEventArgs e)=>Close();
    void Notes(object sender,RoutedEventArgs e){
        try{Process.Start(new ProcessStartInfo(offer?.Page??"https://github.com/raeseoklee/ego-desktop/releases/latest"){UseShellExecute=true});}
        catch(System.ComponentModel.Win32Exception){Details.Text=Loc.Text("UpdateError");}
    }
    async void Refresh(object sender,RoutedEventArgs e){
        Busy(true);
        offer=null;
        Install.Visibility=Visibility.Collapsed;
        Status("UpdateChecking","CheckHint");
        try{
            var latest=await Updates.Check(true,lifetime.Token);
            if(lifetime.IsCancellationRequested)return;
            offer=Updates.IsNewer(latest.Version)?latest:null;
            ((Home)Owner).ShowUpdate(offer);
            if(offer==null)Status("UpToDate","CheckHint");
            else{
                Status("NewVersion",Updates.Busy()?"UpdateBusy":"UpdateHint");
                Install.Visibility=Visibility.Visible;
            }
        }catch(InvalidDataException){Status("CheckFailed","UpdateInvalid");}
        catch(Exception ex) when(ex is not OutOfMemoryException){Status("CheckFailed","UpdateError");}
        finally{Busy(false);}
    }
    async void Upgrade(object sender,RoutedEventArgs e){
        if(offer==null || downloading)return;
        string file=null;
        bool launched=false;
        try{
            if(Updates.Busy()){Status("NewVersion","UpdateBusy");return;}
            Busy(true);
            downloading=true;
            Status("Downloading","UpdateHint");
            Meter.Value=0;
            var progress=new Progress<double>(value=>{
                if(!downloading)return;
                Meter.IsIndeterminate=false;
                Meter.Value=value;
                Headline.Text=Loc.Text("Downloading")+"  "+value+"%";
            });
            file=await Updates.Download(offer,progress,lifetime.Token);
            using var handle=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,81920,true);
            var digest=await SHA256.HashDataAsync(handle,lifetime.Token);
            if(!Convert.ToHexString(digest).Equals(offer.Hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            lifetime.Token.ThrowIfCancellationRequested();
            if(Updates.Busy()){Status("NewVersion","UpdateBusy");return;}
            Recovery.Prepare(offer.Version);
            using var setup=Process.Start(new ProcessStartInfo(file){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(file)});
            launched=setup!=null;
            if(!launched)throw new IOException();
        }catch(InvalidDataException){Status("CheckFailed","UpdateInvalid");}
        catch(Exception ex) when(ex is not OutOfMemoryException){Status("CheckFailed","UpdateError");}
        finally{
            if(!launched && file!=null)Updates.Discard(file);
            downloading=false;
            Busy(false);
            if(launched || lifetime.IsCancellationRequested){DialogResult=launched;}
        }
    }
}
