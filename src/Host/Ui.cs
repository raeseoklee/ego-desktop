using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

static class Ui
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string type,string title);
    [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr window);

    // WPF breaks Korean text between any two syllables. Word joiners keep each word in one piece.
    public static string Words(string text)=>Regex.Replace(text,@"(?<=[\uAC00-\uD7A3])(?=[\uAC00-\uD7A3.,])","\u2060");

    // Windows 10 rejects these attributes and keeps its standard frame.
    public static bool Frame(IntPtr window,int attribute,int value)=>
        window!=IntPtr.Zero && DwmSetWindowAttribute(window,attribute,ref value,sizeof(int))==0;
    public static void Caption(Window window,SolidColorBrush back,SolidColorBrush text)
    {
        var handle=new WindowInteropHelper(window).Handle;
        Frame(handle,35,Bgr(back));
        Frame(handle,36,Bgr(text));
    }
    public static int Bgr(SolidColorBrush brush)=>brush.Color.B<<16|brush.Color.G<<8|brush.Color.R;
    public static System.Drawing.Color Gdi(SolidColorBrush brush)=>System.Drawing.Color.FromArgb(brush.Color.R,brush.Color.G,brush.Color.B);
    // Scale of the taskbar, where the tray menu appears.
    public static double TrayScale()
    {
        int dpi=GetDpiForWindow(FindWindow("Shell_TrayWnd",null));
        return dpi>0?dpi/96d:1;
    }
}
