using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

partial class Worker
{
    const int Down=2,Up=4,RightDown=8,RightUp=16,Wheel=0x800;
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
                int duration=s.ms==0?350:s.ms;
                int count=Math.Clamp(duration/16,1,300);
                Send(new Input{mouseFlags=Down});
                try{
                    for(int i=1;i<=count;i++){
                        Thread.Sleep(duration*i/count-duration*(i-1)/count);
                        if(Window(true)!=root)throw new Exception("Drag target changed");
                        Move(new Point(p.X+(end.X-p.X)*i/count,p.Y+(end.Y-p.Y)*i/count),root);
                    }
                }finally{
                    // A takeover must still release a button we already pressed.
                    if(SendInput(1,[new Input{mouseFlags=Up}],Marshal.SizeOf<Input>())!=1)
                        throw new Exception("Could not release the mouse button");
                }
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
