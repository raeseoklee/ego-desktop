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
    readonly Grid stage=new() { Background=Palette.Stage,ClipToBounds=true };
    readonly TextBlock explain=new(),metrics=new();
    readonly Button zoom=new(),settings=new();
    readonly Border bar=new();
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
        settings.Content="설정";settings.ToolTip="해상도와 연결 설정을 엽니다.";
        settings.Click+=delegate {OpenHome();};
        zoom.Content="원본 100%";zoom.ToolTip="미리보기 배율만 바꿉니다. 실제 해상도는 그대로입니다.";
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
        PaintBar(false);
    }
    // The whole bar shows who is driving.
    void PaintBar(bool driving)
    {
        status.Text=driving?"직접 제어":"미리보기";
        explain.Text=driving?"에이전트가 멈춰 있습니다":"보기만 가능합니다";
        back.Content=driving?"에이전트에 반환":"직접 제어";
        back.ToolTip=driving?"이 창을 숨기고 에이전트가 다시 사용할 수 있게 합니다.":"에이전트를 멈추고 이 화면을 직접 조작합니다.";
        var ground=driving?Palette.You:Palette.Ink;
        var front=driving?Palette.Ink:Palette.White;
        bar.Background=ground;
        status.Foreground=front;
        explain.Foreground=metrics.Foreground=driving?Palette.Ink:Palette.BarSub;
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
            rdp.AdvancedSettings2.SmartSizing=!native;
            zoom.Content=native?"창에 맞춤":"원본 100%";
            FitWindow(true);
            LayoutDesktop();
        };
        rdp.Dock=System.Windows.Forms.DockStyle.Fill;
        surface.Controls.Add(rdp);
        view=new WindowsFormsHost {Child=surface,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        stage.Children.Add(view);
        panel.Children.Add(stage);
        stage.SizeChanged+=delegate {LayoutDesktop();};
        DpiChanged+=delegate {Dispatcher.InvokeAsync(LayoutDesktop,DispatcherPriority.Loaded);};
        rdp.OnRemoteDesktopSizeChange+=(s,e)=>{
            if(e.width>0 && e.height>0) {
                desktop=new(e.width,e.height);
                if(native) rdp.Size=new System.Drawing.Size(desktop.Width,desktop.Height);
                Log("Display "+desktop);
                FitWindow();
                LayoutDesktop();
            }
        };
    }
    void PollDisplay()
    {
        if(child<=0 || rdp.Connected!=1) return;
        string state="display-"+Environment.ProcessId;
        if(!File.Exists(state) || File.ReadAllText(state)!=desktop.ToString()) desktop.Save(state);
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
            rdp.UpdateSessionDisplaySettings(w,h,w*254/960,h*254/960,0,100,100);
        } catch(Exception ex) {
            Log("Resize failed "+ex.Message);
            resizing?.Dispose(); resizing=null;
            File.Delete("resize.pending");
        }
    }
}
