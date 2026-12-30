using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

partial class Worker
{
    const int Down=2,Up=4,RightDown=8,RightUp=16,Wheel=0x800;
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")]
    static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
    static bool CaptionAt(IntPtr target,Point p)
    {
        const int HTCAPTION=2;
        const uint WM_NCHITTEST=0x84,SMTO_ABORTIFHUNG=2;
        return Screen.PrimaryScreen.Bounds.Contains(p) && WindowFromPoint(p)==target &&
            SendMessageTimeout(target,WM_NCHITTEST,IntPtr.Zero,(IntPtr)((p.Y<<16)|(p.X&0xffff)),
                SMTO_ABORTIFHUNG,150,out var area)!=IntPtr.Zero && area==(IntPtr)HTCAPTION;
    }
    // Only an explicit focus action may click a verified, exposed title bar.
    static void ActivateCaption(IntPtr target)
    {
        if(!GetWindowRect(target,out var r) || IsIconic(target))return;
        int y=r.Top+(int)(20*GetDpiForWindow(target)/96);
        var point=new Point(r.Left+(r.Right-r.Left)/2,y);
        if(!CaptionAt(target,point) || Window(false)!=target || Hit(point)!=target)return;
        Move(point,target);
        if(GetForegroundWindow()==target)return;
        if(Window(false)!=target || !CaptionAt(target,point) || Cursor.Position!=point || Hit(point)!=target)return;
        Send(new Input{mouseFlags=Down},new Input{mouseFlags=Up});
        Log("Requested focus via caption");
    }
    static IntPtr Hit(Point point)
    {
        CheckControl();
        if(!Screen.PrimaryScreen.Bounds.Contains(point))throw new Exception("Outside the child display");
        var hit=WindowFromPoint(point);
        var root=GetAncestor(hit,2);
        if(root==IntPtr.Zero || GetWindowThreadProcessId(hit,out var pid)==0 || pid!=app.Id ||
            GetWindowThreadProcessId(root,out var owner)==0 || owner!=app.Id)
            throw new Exception("Pointer blocked outside the target process");
        return root;
    }
    static void Move(Point p,IntPtr root)
    {
        if(Hit(p)!=root || !SetCursorPos(p.X,p.Y) || Cursor.Position!=p || Hit(p)!=root)
            throw new Exception("Pointer target changed");
    }
    static void PointerAction(Step s,Point p)
    {
        Window(false);
        var root=Hit(p);
        var end=s.op=="drag"?new Point(s.toX.Value,s.toY.Value):p;
        if(s.op=="drag" && Hit(end)!=root)throw new Exception("Drag must stay in one window");
        Move(p,root);
        switch(s.op){
            case "move":return;
            case "scroll":
                if(Window(true)!=root)throw new Exception("Scroll requires foreground");
                Send(new Input{mouseFlags=Wheel,mouseData=120*s.delta});
                return;
            case "drag":
                if(Window(true)!=root)throw new Exception("Drag requires foreground");
                DragGesture.Run(p,end,s.ms,
                    ()=>Send(new Input{mouseFlags=Down}),
                    point=>{
                        if(Window(true)!=root)throw new Exception("Drag target changed");
                        Move(point,root);
                    },
                    ()=>{
                        // Do not re-check the lease before releasing an already held button.
                        if(SendInput(1,[new Input{mouseFlags=Up}],Marshal.SizeOf<Input>())!=1)
                            throw new Exception("Could not release the mouse button");
                    });
                return;
            case "right_click":
                Send(new Input{mouseFlags=RightDown},new Input{mouseFlags=RightUp});return;
            case "double_click":
                Send(new Input{mouseFlags=Down},new Input{mouseFlags=Up});
                Thread.Sleep(45);
                if(Cursor.Position!=p || Hit(p)!=root)throw new Exception("Double click target changed");
                break;
        }
        Send(new Input{mouseFlags=Down},new Input{mouseFlags=Up});
    }
}
