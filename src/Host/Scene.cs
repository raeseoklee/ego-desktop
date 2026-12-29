using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;

partial class Home
{
    CancellationTokenSource feed;
    (int Host,int Child,Resolution Size) source;
    Task pendingFeeds=Task.CompletedTask;
    (bool Active,bool Manual,bool Animate)? appearance;
    long nextAttempt;
    bool unavailable;

    void OpenPreview(object sender,RoutedEventArgs e)
    {
        if(!online || hostId<=0 || Resolution.HostId()!=hostId)return;
        try {File.WriteAllText("preview-"+hostId,"");}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Say(Loc.Text("Unavailable"));}
    }

    void Draw(string typed)
    {
        Comparison.Visibility=online?Visibility.Collapsed:Visibility.Visible;
        Screens.Visibility=online?Visibility.Visible:Visibility.Collapsed;
        if(!online){
            var size=Resolution.Try(typed,out var draft)?draft:actual;
            var bounds=System.Windows.Forms.Screen.PrimaryScreen?.Bounds;
            if(bounds is {Width:>0,Height:>0} screen)
                Comparison.Show(new(screen.Width,screen.Height),size,size!=actual,waiting);
            return;
        }
        bool animate=IsVisible && WindowState!=WindowState.Minimized && SystemParameters.ClientAreaAnimation;
        var next=(working,manual,animate);
        if(appearance!=next){
            appearance=next;
            Screens.BorderBrush=manual?Palette.You:working?ActivityLight.Create(animate):Palette.Line;
            MiniGlow.Visibility=working && !manual && !SystemParameters.HighContrast?Visibility.Visible:Visibility.Collapsed;
            FrameDot.Fill=manual?Palette.You:Palette.Agent;
            Screens.Cursor=Cursors.Hand;
        }
        FrameSize.Text=$"{actual.Width} × {actual.Height}";
        ExpandText.Text=Loc.Text(manual?"ShowControl":"Expand");
        FrameStatus.Text=Loc.Text(unavailable?"Unavailable":"Loading");
        AutomationProperties.SetName(Screens,$"{Loc.Text("Remote")} {FrameSize.Text}. "+ExpandText.Text);
        Screens.ToolTip=ExpandText.Text;
    }

    void StopFeed()
    {
        feed?.Cancel();
        feed=null;
        source=default;
        Miniature.Source=null;
        EmptyFrame.Visibility=Visibility.Visible;
        unavailable=false;
        nextAttempt=0;
    }

    void SyncFeed()
    {
        if(!online || !IsVisible || WindowState==WindowState.Minimized || child<=0){
            if(source!=default)StopFeed();
            return;
        }
        if(source!=(hostId,child,actual)){
            StopFeed();
            source=(hostId,child,actual);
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
                Miniature.Source=frame;
                EmptyFrame.Visibility=Visibility.Collapsed;
                unavailable=false;
            },System.Windows.Threading.DispatcherPriority.Background,token).Task,token),token);
        } catch(OperationCanceledException) {}
          catch(Exception ex){System.Diagnostics.Trace.WriteLine("Preview unavailable: "+ex.GetType().Name);}
        finally {
            owner.Dispose();
            if(feed==owner){
                feed=null;
                Miniature.Source=null;
                EmptyFrame.Visibility=Visibility.Visible;
                unavailable=true;
                FrameStatus.Text=Loc.Text("Unavailable");
                nextAttempt=Environment.TickCount64+10000;
            }
        }
    }
}
