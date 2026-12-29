using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

// One frame per dashboard request. The child process has no input or recording commands.
static class Thumbnail
{
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out int pid);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [StructLayout(LayoutKind.Sequential)]
    struct CursorInfo { public int size,flags; public IntPtr cursor; public Point point; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CursorInfo info);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr icon,int w,int h,int frame,IntPtr brush,int flags);

    public static void Run(int parent,Guid channel)
    {
        using var pipe=new NamedPipeClientStream(".","EgoPreview-"+channel,PipeDirection.InOut,
            PipeOptions.CurrentUserOnly,TokenImpersonationLevel.Identification);
        pipe.Connect(5000);
        if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out int pid))return;
        using var dashboard=Process.GetProcessById(pid);
        if(dashboard.SessionId!=parent || !string.Equals(dashboard.MainModule?.FileName,
            Path.Combine(AppContext.BaseDirectory,"EgoDesktop.exe"),StringComparison.OrdinalIgnoreCase))return;

        using var output=new BinaryWriter(pipe);
        byte[] pixels=new byte[960*600*4];
        int sw=GetSystemMetrics(0),sh=GetSystemMetrics(1);
        if(sw<=0 || sh<=0 || (long)sw*sh>8847360)return;
        using var screen=new Bitmap(sw,sh,PixelFormat.Format32bppRgb);
        using var capture=Graphics.FromImage(screen);
        while(pipe.ReadByte()==1){
            if(sw!=GetSystemMetrics(0) || sh!=GetSystemMetrics(1))return;
            capture.CopyFromScreen(0,0,0,0,screen.Size);
            double scale=Math.Min(1,Math.Min(960d/sw,600d/sh));
            int w=(int)Math.Round(sw*scale),h=(int)Math.Round(sh*scale);
            using var frame=new Bitmap(w,h,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(frame)){
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.DrawImage(screen,new Rectangle(0,0,w,h));
                var dc=g.GetHdc();
                try{
                    var cursor=new CursorInfo{size=Marshal.SizeOf<CursorInfo>()};
                    if(GetCursorInfo(ref cursor) && cursor.flags==1){
                        int side=Math.Max(12,(int)(GetSystemMetrics(13)*scale));
                        DrawIconEx(dc,(int)(cursor.point.X*scale),(int)(cursor.point.Y*scale),cursor.cursor,side,side,0,IntPtr.Zero,3);
                    }
                }finally{
                    g.ReleaseHdc(dc);
                }
            }
            var data=frame.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,frame.PixelFormat);
            try{Marshal.Copy(data.Scan0,pixels,0,w*h*4);}
            finally{frame.UnlockBits(data);}
            output.Write(w);
            output.Write(h);
            output.Write(pixels,0,w*h*4);
        }
    }
}
