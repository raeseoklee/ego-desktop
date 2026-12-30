using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// Keeps the window in the agent screen's shape so that the preview fills everything under the bar.
// All sizes here are physical pixels.
partial class Host
{
    const int BarHeight=60;
    const int FrameWidth=3;
    [StructLayout(LayoutKind.Sequential)] struct Box { public int Left,Top,Right,Bottom; public readonly int Width=>Right-Left; public readonly int Height=>Bottom-Top; }
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public Box Monitor,Work; public uint Flags; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Box box);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out Box box);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window,uint fallback);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);

    // What surrounds the agent screen, and how large the window may become.
    readonly record struct Limits(int ExtraWidth,int ExtraHeight,int MinWidth,int MaxWidth,int MaxHeight);
    enum Drive { Width,Height,Larger }

    Resolution fitted;
    bool moving,rescaled;

    // Window size whose area under the bar has the agent screen's shape.
    static (int Width,int Height) Shape(double width,double height,Drive drive,Resolution screen,Limits limits)
    {
        double ratio=(double)screen.Width/screen.Height;
        double w=width-limits.ExtraWidth,h=height-limits.ExtraHeight;
        double minW=limits.MinWidth-limits.ExtraWidth,maxW=limits.MaxWidth-limits.ExtraWidth,maxH=limits.MaxHeight-limits.ExtraHeight;
        if(drive==Drive.Height) w=h*ratio;
        else if(drive==Drive.Larger) w=Math.Max(w,h*ratio);
        w=Math.Round(Math.Min(w,Math.Min(maxW,maxH*ratio)));
        // A narrow screen may not reach the minimum width. It then uses the height it can get, centered.
        w=Math.Max(w,Math.Min(minW,maxW));
        h=Math.Min(w/ratio,maxH);
        return ((int)w+limits.ExtraWidth,(int)Math.Round(h)+limits.ExtraHeight);
    }
    // Resizes the rectangle of WM_SIZING; the edge opposite the pointer stays put.
    static Box Drag(Box box,int edge,Resolution screen,Limits limits)
    {
        bool left=edge is 1 or 4 or 7,top=edge is 3 or 4 or 5;
        var size=Shape(box.Width,box.Height,edge is 1 or 2?Drive.Width:edge is 3 or 6?Drive.Height:Drive.Larger,screen,limits);
        if(left) box.Left=box.Right-size.Width; else box.Right=box.Left+size.Width;
        if(top) box.Top=box.Bottom-size.Height; else box.Bottom=box.Top+size.Height;
        return box;
    }
    // A window in the right shape is off by less than a pixel, so fill it instead of leaving a hairline.
    static (int Width,int Height) FitView(double width,double height,Resolution screen)
    {
        if(Math.Abs(width*screen.Height/screen.Width-height)<=1 || Math.Abs(height*screen.Width/screen.Height-width)<=1) return ((int)width,(int)height);
        return Resolution.Fit(width,height,screen.Width,screen.Height);
    }
    static Limits LimitsFor(int frameWidth,int frameHeight,double scale,int maxWidth,int maxHeight)=>
        new(frameWidth+2*(int)Math.Round(FrameWidth*scale),
            frameHeight+2*(int)Math.Round(FrameWidth*scale)+(int)Math.Round(BarHeight*scale),
            (int)Math.Ceiling(690*scale),maxWidth,maxHeight);

    (Limits Limits,Box Window,Box Work) Measure(IntPtr handle,double share)
    {
        GetWindowRect(handle,out var window);
        GetClientRect(handle,out var client);
        var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
        GetMonitorInfo(MonitorFromWindow(handle,2),ref info);
        return (LimitsFor(window.Width-client.Width,window.Height-client.Height,VisualTreeHelper.GetDpi(this).DpiScaleX,
            (int)(info.Work.Width*share),(int)(info.Work.Height*share)),window,info.Work);
    }
    // Reshapes the window once per agent resolution, unless asked again.
    void FitWindow(bool again=false)
    {
        var handle=new WindowInteropHelper(this).Handle;
        if(native || handle==IntPtr.Zero || WindowState!=WindowState.Normal || WindowStyle==WindowStyle.None || (fitted==desktop && !again)) return;
        var (limits,window,work)=Measure(handle,.9);
        // Keep the area, so that switching between wide and tall screens and back does not shrink the window.
        double area=(double)(window.Width-limits.ExtraWidth)*(window.Height-limits.ExtraHeight);
        var size=Shape(Math.Sqrt(area*desktop.Width/desktop.Height)+limits.ExtraWidth,0,Drive.Width,desktop,limits);
        // Stay around the same center, inside the work area.
        int x=Math.Clamp(window.Left+(window.Width-size.Width)/2,work.Left,Math.Max(work.Left,work.Right-size.Width));
        int y=Math.Clamp(window.Top+(window.Height-size.Height)/2,work.Top,Math.Max(work.Top,work.Bottom-size.Height));
        fitted=desktop;
        SetWindowPos(handle,IntPtr.Zero,x,y,size.Width,size.Height,0x14); // no z-order change, no activation
    }
    void WatchSizing()
    {
        SourceInitialized+=delegate {HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(Sizing);};
        StateChanged+=delegate {Dispatcher.InvokeAsync(()=>FitWindow(),DispatcherPriority.Loaded);};
        DpiChanged+=delegate {
            if(moving) rescaled=true;
            else Dispatcher.InvokeAsync(()=>{if(!Snapped(new WindowInteropHelper(this).Handle)) FitWindow(true);},DispatcherPriority.Loaded);
        };
    }
    IntPtr Sizing(IntPtr handle,int message,IntPtr edge,IntPtr data,ref bool handled)
    {
        if(message==0x231) moving=true;                          // WM_ENTERSIZEMOVE
        else if(message==0x232) {                                // WM_EXITSIZEMOVE
            moving=false;
            if(rescaled) {rescaled=false;Dispatcher.InvokeAsync(()=>{if(!Snapped(handle)) FitWindow(true);},DispatcherPriority.Loaded);}
        } else if(message==0x214 && !native) {                   // WM_SIZING
            Marshal.StructureToPtr(Drag(Marshal.PtrToStructure<Box>(data),(int)edge,desktop,Measure(handle,1).Limits),data,false);
            handled=true;
            return 1;
        }
        return IntPtr.Zero;
    }
    bool Snapped(IntPtr handle)
    {
        var (_,window,work)=Measure(handle,1);
        return window.Height>=work.Height;
    }
}
