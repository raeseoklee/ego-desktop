using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Host the Windows-installed MsRdpClient10NotSafeForScripting control.
// Only the local child desktop is supported. Never accept a server name from clients.
sealed class ChildRdp : AxHost
{
    public ChildRdp() : base("A0C63C30-F08D-4AB4-907C-34905D770C7D") {}
    dynamic Client => GetOcx();

    // IMsRdpExtendedSettings derives from IUnknown, outside the automation interface.
    [ComImport, Guid("302D8188-0052-4807-806A-362B628F9AC5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IExtendedSettings
    {
        void Put([MarshalAs(UnmanagedType.BStr)] string name, [In, MarshalAs(UnmanagedType.Struct)] ref object value);
        [return: MarshalAs(UnmanagedType.Struct)]
        object Get([MarshalAs(UnmanagedType.BStr)] string name);
    }

    public void Configure(int width,int height)
    {
        var ext=(IExtendedSettings)GetOcx();
        object enabled=true;
        ext.Put("ConnectToChildSession",ref enabled);
        if(!true.Equals(ext.Get("ConnectToChildSession"))) throw new InvalidOperationException("Child mode unavailable");
        Client.Server="localhost";
        Client.AdvancedSettings7.EnableCredSspSupport=true;
        Client.ColorDepth=32;
        Client.DesktopWidth=width;
        Client.DesktopHeight=height;
        Client.AdvancedSettings2.PerformanceFlags=0x180;
        SetSmartSizing(true);
        Client.AdvancedSettings6.RedirectClipboard=false;
        Client.AdvancedSettings6.RedirectDrives=false;
    }
    public void SetSmartSizing(bool value)=>Client.AdvancedSettings2.SmartSizing=value;
    public bool IsConnected=>GetOcx()!=null && Client.Connected==1;
    public int DisconnectReason=>(int)Client.ExtendedDisconnectReason;
    public void Connect()=>Client.Connect();
    public void Disconnect()=>Client.Disconnect();
    public void ResizeDesktop(uint w,uint h)=>Client.UpdateSessionDisplaySettings(w,h,w*254/960,h*254/960,0u,100u,100u);

    public event Action Connected,LoginComplete;
    public event Action<int> Disconnected,FatalError;
    public event Action<int,int> DesktopResized;

    // IMsTscAxEvents dispatch IDs from the Windows Remote Desktop API.
    static readonly Guid events=new("336D5562-EFA8-482E-8CB3-C5C0FC7A7DB6");
    void RaiseConnected()=>Connected?.Invoke();
    void RaiseLogin()=>LoginComplete?.Invoke();
    void RaiseDisconnect(int reason)=>Disconnected?.Invoke(reason);
    void RaiseFatal(int error)=>FatalError?.Invoke(error);
    void RaiseResize(int width,int height)=>DesktopResized?.Invoke(width,height);
    protected override void CreateSink()=>Subscribe(true);
    protected override void DetachSink()=>Subscribe(false);
    void Subscribe(bool add)
    {
        var control=GetOcx();
        void Hook(int id,Delegate callback){
            if(add) ComEventsHelper.Combine(control,events,id,callback);
            else ComEventsHelper.Remove(control,events,id,callback);
        }
        Hook(2,(Action)RaiseConnected);
        Hook(3,(Action)RaiseLogin);
        Hook(4,(Action<int>)RaiseDisconnect);
        Hook(10,(Action<int>)RaiseFatal);
        Hook(12,(Action<int,int>)RaiseResize);
    }
}
