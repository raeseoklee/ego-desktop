using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using System.Windows.Media;
using System.Windows.Threading;

partial class Host
{
    Resolution desktop=Resolution.Read("resolution.txt");
    Resolution? published;
    readonly Grid stage=new() { Background=Palette.Stage,ClipToBounds=true };
    readonly TextBlock explain=new(),metrics=new();
    readonly Button zoom=new(),settings=new();
    readonly Border bar=new();
    // Reserve the same space even when idle so activity never moves the RDP surface.
    readonly Border frame=new(){BorderThickness=new Thickness(FrameWidth),Background=Palette.Stage};
    bool working;
    ViewerGlow glow;
    void UpdateActivity()
    {
        var next=manual==null && Lease.IsWorking(child);
        if(next==working)return;
        working=next;
        ShowDriver(manual!=null);
        PaintBar(manual!=null);
    }
    void UpdateLight()
    {
        frame.BorderBrush=manual!=null?Palette.You:
            working && IsVisible && WindowState!=WindowState.Minimized?ActivityLight.Create(IsActive):Palette.Stage;
        PositionGlow();
    }
    void PositionGlow()
    {
        if(!working || manual!=null || !IsVisible || WindowState==WindowState.Minimized ||
            SystemParameters.HighContrast || view==null || !view.IsVisible || view.ActualWidth<1 || view.ActualHeight<1){
            glow?.Hide();
            return;
        }
        glow??=new ViewerGlow(this);
        glow.Align(view);
    }
    WindowsFormsHost view;
    readonly System.Windows.Forms.Panel surface = new()
    {
        BackColor=Ui.Gdi(Palette.Stage),
        AutoScroll=true
    };
    bool native;
    int resizeTicks;
    Lease resizing;
    Resolution requested;
    void LayoutDesktop()
    {
        if (view==null || stage.ActualWidth < 1 || stage.ActualHeight < 1) return;
        var dpi=VisualTreeHelper.GetDpi(stage);
        var w=Math.Round(stage.ActualWidth*dpi.DpiScaleX);
        var h=Math.Round(stage.ActualHeight*dpi.DpiScaleY);
        var fit=FitView(w,h,desktop);
        view.Width=(native ? Math.Min(w,desktop.Width) : fit.Width)/dpi.DpiScaleX;
        view.Height=(native ? Math.Min(h,desktop.Height) : fit.Height)/dpi.DpiScaleY;
        int percent=native ? 100 : (int)Math.Round(100d*fit.Width/desktop.Width);
        metrics.Text=$"{desktop.Width} × {desktop.Height}, {percent}%";
    }
    void BuildBar()
    {
        status.FontSize=16;status.FontWeight=FontWeights.Bold;
        explain.FontSize=14;explain.Margin=new Thickness(14,0,16,0);
        metrics.FontSize=13;metrics.Margin=new Thickness(0,0,10,0);
        Loc.Apply(this);
        settings.Click+=delegate {OpenHome();};

        // The horizontal panel leaves the explanation its natural width, so it can be hidden as soon as it would be cut.
        var room=new StackPanel{Orientation=Orientation.Horizontal,Children={explain}};
        var strip=new Grid{Height=BarHeight,Margin=new Thickness(20,0,14,0)};
        foreach(FrameworkElement part in new FrameworkElement[]{status,room,metrics,settings,zoom,back})
        {
            strip.ColumnDefinitions.Add(new ColumnDefinition{Width=part==room?new GridLength(1,GridUnitType.Star):GridLength.Auto});
            Grid.SetColumn(part,strip.Children.Count);
            strip.Children.Add(part);
        }
        foreach(var text in new[]{status,explain,metrics}) text.VerticalAlignment=VerticalAlignment.Center;
        strip.LayoutUpdated+=delegate {explain.Visibility=explain.DesiredSize.Width<=strip.ColumnDefinitions[1].ActualWidth?Visibility.Visible:Visibility.Hidden;};
        bar.Child=strip;
        IsVisibleChanged+=delegate {UpdateLight();};
        StateChanged+=delegate {UpdateLight();};
        Activated+=delegate {if(working)UpdateLight();};
        Deactivated+=delegate {if(working)UpdateLight();};
        PaintBar(false);
    }
    // The whole bar shows who is driving.
    void PaintBar(bool driving)
    {
        settings.Content=Loc.Text("Settings");settings.ToolTip=Loc.Text("SettingsHint");
        zoom.Content=native?Loc.Text("Fit"):Loc.Text("Native");zoom.ToolTip=Loc.Text("ZoomHint");
        status.Text=Loc.Text(driving?"TakeOver":working?"Working":"Idle");
        Title="Ego Desktop · "+status.Text;
        UpdateLight();
        explain.Text=driving?Loc.Text("Paused"):Loc.Text("ReadOnly");
        back.Content=driving?Loc.Text("Return"):Loc.Text("TakeOver");
        back.ToolTip=driving?Loc.Text("ReturnHint"):Loc.Text("TakeHint");
        var ground=driving?Palette.You:working?Palette.AgentDark:Palette.Ink;
        var front=driving?Palette.Ink:Palette.White;
        bar.Background=ground;
        status.Foreground=front;
        explain.Foreground=metrics.Foreground=driving?Palette.Ink:working?Palette.White:Palette.BarSub;
        settings.Style=zoom.Style=(Style)Resources[driving?"manualQuiet":"previewQuiet"];
        back.Style=(Style)Resources[driving?"manualSolid":"previewSolid"];
        Ui.Caption(this,ground,front);
    }
    void BuildViewer(DockPanel panel)
    {
        UseLayoutRounding=true;
        SnapsToDevicePixels=true;
        // The widest agent screens need a low window to fill it.
        MinWidth=690; MinHeight=180;
        Width=Math.Min(1280,SystemParameters.WorkArea.Width*0.91);
        Height=Math.Min(802,SystemParameters.WorkArea.Height*0.91);
        Background=Palette.Stage;
        FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI, Malgun Gothic");
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        Resources=(ResourceDictionary)Application.LoadComponent(new Uri("/EgoDesktop;component/Theme.xaml",UriKind.Relative));
        BuildBar();
        WatchSizing();
        DockPanel.SetDock(bar,Dock.Top);
        panel.Children.Add(bar);
        zoom.Click+=delegate {
            native=!native;
            surface.AutoScrollPosition=System.Drawing.Point.Empty;
            rdp.Dock=native?System.Windows.Forms.DockStyle.None:System.Windows.Forms.DockStyle.Fill;
            if(native) rdp.Size=new System.Drawing.Size(desktop.Width,desktop.Height);
            rdp.SetSmartSizing(!native);
            zoom.Content=native?Loc.Text("Fit"):Loc.Text("Native");
            FitWindow(true);
            LayoutDesktop();
        };
        rdp.Dock=System.Windows.Forms.DockStyle.Fill;
        surface.Controls.Add(rdp);
        view=new WindowsFormsHost {Child=surface,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        stage.Children.Add(view);
        LocationChanged+=delegate {PositionGlow();};
        view.SizeChanged+=delegate {PositionGlow();};
        view.IsVisibleChanged+=delegate {PositionGlow();};
        Closed+=delegate {glow=null;};
        frame.Child=stage;
        panel.Children.Add(frame);
        stage.SizeChanged+=delegate {LayoutDesktop();PositionGlow();};
        DpiChanged+=delegate {Dispatcher.InvokeAsync(LayoutDesktop,DispatcherPriority.Loaded);};
        rdp.DesktopResized+=(width,height)=>{
            if(width>0 && height>0) {
                desktop=new(width,height);
                if(native) rdp.Size=new System.Drawing.Size(desktop.Width,desktop.Height);
                Log("Display "+desktop);
                FitWindow();
                LayoutDesktop();
            }
        };
    }
    void PollDisplay()
    {
        if(child<=0 || !rdp.IsConnected) return;
        string state="display-"+Environment.ProcessId;
        if(published!=desktop || !File.Exists(state)){
            desktop.Save(state);
            published=desktop;
        }
        if (resizing!=null)
        {
            if(desktop==requested || --resizeTicks<=0)
            {
                if(desktop==requested) requested.Save("resolution.txt");
                else Log("Display mode rejected: "+requested);
                resizing.Dispose(); resizing=null;
                File.Delete("resize.pending");
            }
            return;
        }
        if (!File.Exists("resize.pending")) return;
        if(manual!=null || File.Exists(pause) || !Resolution.Try(File.ReadAllText("resize.pending"),out requested)) {
            File.Delete("resize.pending"); return;
        }
        try {
            resizing=new Lease(child);
            resizeTicks=50;
            if(requested==desktop) return;
            uint w=(uint)requested.Width,h=(uint)requested.Height;
            Log("Request display "+requested);
            rdp.ResizeDesktop(w,h);
        } catch(Exception ex) {
            Log("Resize failed "+ex.Message);
            resizing?.Dispose(); resizing=null;
            File.Delete("resize.pending");
        }
    }
}
