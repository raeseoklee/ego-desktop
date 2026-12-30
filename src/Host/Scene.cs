using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Home
{
    CancellationTokenSource feed;
    (int Host,int Child,Resolution Size) source;
    Task pendingFeeds=Task.CompletedTask;
    (bool Active,bool Manual,bool Animate)? appearance;
    long nextAttempt,loadingSince;
    int failures;
    volatile bool busy;
    volatile int frameInterval=250;

    void ShowLoading()
    {
        bool empty=Miniature.Source==null;
        bool delayed=failures>0 && Environment.TickCount64-loadingSince>=20000;
        FrameStatus.Text=Loc.Text(waiting?"Connecting":delayed?"Retrying":"Loading");
        EmptyFrame.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
        LoadingBar.Visibility=empty && !delayed?Visibility.Visible:Visibility.Collapsed;
        LoadingBar.IsIndeterminate=empty && !delayed && IsVisible && WindowState!=WindowState.Minimized
            && SystemParameters.ClientAreaAnimation;
    }

    void OpenPreview(object sender,RoutedEventArgs e)
    {
        if(selected!=Backend.Child){ExpandGuest();return;}
        if(!online || hostId<=0 || Resolution.HostId()!=hostId)return;
        try {File.WriteAllText("preview-"+hostId,"");}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Say(Loc.Text("Unavailable"));}
    }

    void Draw(string typed)
    {
        GuestIdle.Visibility=selected!=Backend.Child && !online && !waiting?Visibility.Visible:Visibility.Collapsed;
        Comparison.Visibility=selected!=Backend.Child || online || waiting?Visibility.Collapsed:Visibility.Visible;
        Screens.Visibility=online || waiting?Visibility.Visible:Visibility.Collapsed;
        Screens.IsEnabled=online;
        ExpandLabel.Visibility=online?Visibility.Visible:Visibility.Collapsed;
        if(!online && !waiting){
            if(appearance!=null){
                appearance=null;
                Screens.BorderBrush=Palette.Line;
                MiniGlow.Visibility=Visibility.Collapsed;
            }
            LoadingBar.IsIndeterminate=false;
            var size=Resolution.Try(typed,out var draft)?draft:actual;
            var bounds=Ui.Monitor(this)?.Bounds;
            if(bounds is {Width:>0,Height:>0} screen)
                Comparison.Show(new(screen.Width,screen.Height),size,size!=actual,waiting);
            return;
        }
        bool animate=IsActive && IsVisible && WindowState!=WindowState.Minimized && SystemParameters.ClientAreaAnimation;
        var next=(working,manual,animate);
        if(appearance!=next){
            appearance=next;
            Screens.BorderBrush=manual?Palette.You:working?ActivityLight.Create(animate):Palette.Line;
            MiniGlow.Visibility=working && !manual && !SystemParameters.HighContrast?Visibility.Visible:Visibility.Collapsed;
            FrameDot.Fill=manual?Palette.You:Palette.Agent;
        }
        Screens.Cursor=waiting?Cursors.Wait:Cursors.Hand;
        if(working)MiniGlow.SetMotion(animate);
        FrameSize.Text=$"{actual.Width} × {actual.Height}";
        ExpandText.Text=Loc.Text(manual?"ShowControl":"Expand");
        ShowLoading();
        AutomationProperties.SetName(Screens,$"{Loc.Text("Remote")} {FrameSize.Text}. "+(waiting?FrameStatus.Text:ExpandText.Text));
        Screens.ToolTip=online?ExpandText.Text:null;
    }

    void StopFeed()
    {
        feed?.Cancel();
        feed=null;
        source=default;
        Miniature.Source=null;
        EmptyFrame.Visibility=Visibility.Visible;
        LoadingBar.IsIndeterminate=false;
        failures=0;
        nextAttempt=0;
    }

    void SyncFeed()
    {
        if(selected!=Backend.Child)return;
        busy=working || manual;
        frameInterval=!IsActive?1000:ActivityLight.OnBattery?500:250;
        if(!online || !IsVisible || WindowState==WindowState.Minimized || child<=0){
            if(source!=default)StopFeed();
            return;
        }
        if(source!=(hostId,child,actual)){
            StopFeed();
            source=(hostId,child,actual);
            loadingSince=Environment.TickCount64;
        }
        if(feed!=null || Environment.TickCount64<nextAttempt)return;
        feed=new CancellationTokenSource();
        var current=ReceiveFrames(child,feed);
        pendingFeeds=pendingFeeds.IsCompleted?current:Task.WhenAll(pendingFeeds,current);
    }

    async Task ReceiveFrames(int id,CancellationTokenSource owner)
    {
        var token=owner.Token;
        try {
            await Task.Run(()=>PreviewFeed.Read(id,frame=>Dispatcher.InvokeAsync(()=>{
                if(feed!=owner || !IsVisible || WindowState==WindowState.Minimized)return;
                int w=frame.PixelWidth,h=frame.PixelHeight;
                if(Miniature.Source is not WriteableBitmap bitmap || bitmap.PixelWidth!=w || bitmap.PixelHeight!=h){
                    bitmap=new WriteableBitmap(w,h,96,96,PixelFormats.Bgr32,null);
                    Miniature.Source=bitmap;
                    failures=0;
                    ShowLoading();
                }
                bitmap.WritePixels(new Int32Rect(0,0,w,h),frame.Pixels,w*4,0);
            },System.Windows.Threading.DispatcherPriority.Background,token).Task,token,
                ()=>busy,()=>frameInterval),token);
        } catch(OperationCanceledException) {}
          catch(Exception ex){System.Diagnostics.Trace.WriteLine("Preview unavailable: "+ex.GetType().Name);}
        finally {
            owner.Dispose();
            if(feed==owner){
                feed=null;
                if(Miniature.Source!=null)loadingSince=Environment.TickCount64;
                Miniature.Source=null;
                failures=Math.Min(5,failures+1);
                nextAttempt=Environment.TickCount64+Math.Min(10000,750<<(failures-1));
                ShowLoading();
            }
        }
    }
}
