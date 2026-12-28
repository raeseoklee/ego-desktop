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
    readonly Grid stage=new() { Background=Brush("#0B1020"),ClipToBounds=true };
    readonly TextBlock metrics=new(){ Foreground=Brush("#C4CDE2"),FontSize=13,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,16,0) };
    readonly Button zoom=new();
    WindowsFormsHost view;
    readonly System.Windows.Forms.Panel surface = new()
    {
        BackColor=System.Drawing.Color.FromArgb(11,16,32),
        AutoScroll=true
    };
    bool native;
    int resizeTicks;
    Lease resizing;
    Resolution requested;
    static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    void LayoutDesktop()
    {
        if (view==null || stage.ActualWidth < 1 || stage.ActualHeight < 1) return;
        var dpi=VisualTreeHelper.GetDpi(stage);
        var w=Math.Floor(stage.ActualWidth*dpi.DpiScaleX);
        var h=Math.Floor(stage.ActualHeight*dpi.DpiScaleY);
        var fit=Resolution.Fit(w,h,desktop.Width,desktop.Height);
        view.Width=(native ? Math.Min(w,desktop.Width) : fit.Width)/dpi.DpiScaleX;
        view.Height=(native ? Math.Min(h,desktop.Height) : fit.Height)/dpi.DpiScaleY;
        int percent=native ? 100 : (int)Math.Round(100d*fit.Width/desktop.Width);
        metrics.Text=$"{desktop.Width} × {desktop.Height}    ·    {percent}%";
    }
    void BuildViewer(DockPanel panel)
    {
        UseLayoutRounding=true;
        SnapsToDevicePixels=true;
        MinWidth=690; MinHeight=440;
        Width=Math.Min(1280,SystemParameters.WorkArea.Width*0.91);
        Height=Math.Min(802,SystemParameters.WorkArea.Height*0.91);
        Background=Brush("#141B30");
        FontFamily=new FontFamily("Segoe UI Variable Text, Malgun Gothic");
        var strip=new DockPanel {Height=62,Margin=new Thickness(16,0,16,0)};
        DockPanel.SetDock(strip,Dock.Top);
        panel.Children.Add(strip);
        zoom.Content="원본 100%";
        zoom.ToolTip="미리보기 배율만 변경합니다. 실제 해상도는 유지됩니다.";
        zoom.Click+=delegate {
            native=!native;
            surface.AutoScrollPosition=System.Drawing.Point.Empty;
            rdp.Dock=native?System.Windows.Forms.DockStyle.None:System.Windows.Forms.DockStyle.Fill;
            if(native) rdp.Size=new System.Drawing.Size(desktop.Width,desktop.Height);
            rdp.AdvancedSettings2.SmartSizing=!native;
            zoom.Content=native?"창에 맞춤":"원본 100%";
            LayoutDesktop();
        };
        var settings=new Button {Content="설정"};
        settings.Click+=delegate {OpenHome();};
        foreach (var button in new[]{back,settings,zoom})
        {
            button.Foreground=Brushes.White;
            button.Background=button==back?Brush("#5355D8"):Brush("#28314C");
            button.BorderThickness=new Thickness(0);
            button.Style=Ui.ButtonStyle();
            button.Margin=new Thickness(6,0,0,0);
            button.Height=34;button.Padding=new Thickness(14,0,14,0);
            DockPanel.SetDock(button,Dock.Right);strip.Children.Add(button);
        }
        status.VerticalAlignment=VerticalAlignment.Center;
        status.FontSize=14; status.FontWeight=FontWeights.SemiBold;
        DockPanel.SetDock(status,Dock.Left);
        strip.Children.Add(status);
        strip.Children.Add(metrics);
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
