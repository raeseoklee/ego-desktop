using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

// Leave the centre completely clear. Each edge fades to transparent blue.
sealed class ActivityGlow : FrameworkElement
{
    static LinearGradientBrush Fade(double x,double y)
    {
        var brush=new LinearGradientBrush {
            StartPoint=new Point(x<0?1:0,y<0?1:0),
            EndPoint=new Point(x>0?1:0,y>0?1:0),
            GradientStops={
                new(Color.FromArgb(192,61,149,255),0),
                new(Color.FromArgb(132,75,161,255),.18),
                new(Color.FromArgb(55,91,171,255),.5),
                new(Color.FromArgb(0,109,184,255),1)
            }
        };
        brush.Freeze();
        return brush;
    }
    static readonly Brush left=Fade(1,0),right=Fade(-1,0),top=Fade(0,1),bottom=Fade(0,-1);

    bool pulsing;
    public ActivityGlow()
    {
        IsHitTestVisible=false;
        IsVisibleChanged+=delegate {if(!IsVisible)SetMotion(false);};
    }
    public void SetMotion(bool enabled)
    {
        // A full layered RDP window is expensive to composite on every pulse.
        enabled=enabled && IsVisible && SystemParameters.ClientAreaAnimation && !ActivityLight.OnBattery;
        if(enabled==pulsing)return;
        pulsing=enabled;
        if(!enabled){
            BeginAnimation(OpacityProperty,null);
            return;
        }
        var pulse=new DoubleAnimation(.68,1,TimeSpan.FromSeconds(1.65)){
            AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
        };
        Timeline.SetDesiredFrameRate(pulse,12);
        BeginAnimation(OpacityProperty,pulse);
    }
    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,h=ActualHeight,d=Math.Min(120,Math.Min(w,h)*.15);
        dc.DrawRectangle(left,null,new Rect(0,0,d,h));
        dc.DrawRectangle(right,null,new Rect(w-d,0,d,h));
        dc.DrawRectangle(top,null,new Rect(0,0,w,d));
        dc.DrawRectangle(bottom,null,new Rect(0,h-d,w,d));
    }
}

// The RDP control owns a native HWND above the WPF visual tree. Keep its glow
// in an owned, click-through layer scoped to the viewer, never global topmost.
sealed class ViewerGlow : Window
{
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr hwnd,int index,int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    readonly IntPtr handle;
    readonly ActivityGlow light=new();
    public void RefreshMotion()=>light.SetMotion(Owner?.IsActive==true);
    public ViewerGlow(Window owner)
    {
        WindowStyle=WindowStyle.None;
        AllowsTransparency=true;
        Background=Brushes.Transparent;
        ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;
        ShowActivated=false;
        Focusable=false;
        IsHitTestVisible=false;
        Owner=owner;
        Content=light;
        handle=new WindowInteropHelper(this).EnsureHandle();
        const int exStyle=-20,transparent=0x20,toolWindow=0x80,noActivate=0x08000000;
        SetWindowLongW(handle,exStyle,GetWindowLongW(handle,exStyle)|transparent|toolWindow|noActivate);
    }
    public void Align(FrameworkElement target)
    {
        var a=target.PointToScreen(new Point());
        var b=target.PointToScreen(new Point(target.ActualWidth,target.ActualHeight));
        SetWindowPos(handle,IntPtr.Zero,(int)Math.Round(a.X),(int)Math.Round(a.Y),
            (int)Math.Round(b.X-a.X),(int)Math.Round(b.Y-a.Y),0x14);
        if(!IsVisible)Show();
        RefreshMotion();
    }
}
