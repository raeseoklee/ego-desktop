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
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc,int mode);
    [DllImport("gdi32.dll")] static extern bool SetBrushOrgEx(IntPtr dc,int x,int y,IntPtr previous);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dest,int x,int y,int w,int h,
        IntPtr src,int sx,int sy,int sw,int sh,uint operation);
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
        int sw=GetSystemMetrics(0),sh=GetSystemMetrics(1);
        if(sw<=0 || sh<=0 || (long)sw*sh>8847360)return;
        double scale=Math.Min(1,Math.Min(960d/sw,600d/sh));
        int w=(int)Math.Round(sw*scale),h=(int)Math.Round(sh*scale);
        if(w<1 || h<1)return;
        byte[] pixels=new byte[w*h*4],previous=new byte[pixels.Length];
        bool sent=false;
        using var frame=new Bitmap(w,h,PixelFormat.Format32bppRgb);
        using var g=Graphics.FromImage(frame);
        while(pipe.ReadByte()==1){
            if(sw!=GetSystemMetrics(0) || sh!=GetSystemMetrics(1))return;
            // Scale directly into the thumbnail without allocating a full desktop bitmap.
            var dc=g.GetHdc();
            var screen=GetDC(IntPtr.Zero);
            try{
                const int halftone=4;
                const uint srcCopy=0x00CC0020;
                if(screen==IntPtr.Zero || SetStretchBltMode(dc,halftone)==0 ||
                    !SetBrushOrgEx(dc,0,0,IntPtr.Zero) ||
                    !StretchBlt(dc,0,0,w,h,screen,0,0,sw,sh,srcCopy))return;
                var cursor=new CursorInfo{size=Marshal.SizeOf<CursorInfo>()};
                if(GetCursorInfo(ref cursor) && cursor.flags==1){
                    int side=Math.Max(12,(int)(GetSystemMetrics(13)*scale));
                    DrawIconEx(dc,(int)(cursor.point.X*scale),(int)(cursor.point.Y*scale),cursor.cursor,side,side,0,IntPtr.Zero,3);
                }
            }finally{
                if(screen!=IntPtr.Zero)ReleaseDC(IntPtr.Zero,screen);
                g.ReleaseHdc(dc);
            }
            var data=frame.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,frame.PixelFormat);
            try{Marshal.Copy(data.Scan0,pixels,0,w*h*4);}
            finally{frame.UnlockBits(data);}
            if(sent && pixels.AsSpan().SequenceEqual(previous)){
                output.Write(0L); // Two zero dimensions mean the displayed frame is current.
                continue;
            }
            output.Write(w);
            output.Write(h);
            output.Write(pixels,0,w*h*4);
            (previous,pixels)=(pixels,previous);
            sent=true;
        }
    }
}
