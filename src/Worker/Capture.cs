using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Automation;
using System.Windows.Forms;

partial class Worker
{
    static IEnumerable<Rectangle> Secrets(IntPtr window,Rectangle bounds)
    {
        var root=AutomationElement.FromHandle(window);
        var filter=new PropertyCondition(AutomationElement.IsPasswordProperty,true);
        foreach(AutomationElement node in root.FindAll(TreeScope.Descendants,filter)){
            var info=node.Current;
            if(info.IsOffscreen)continue;
            var r=info.BoundingRectangle;
            if(r.IsEmpty || r.Width<=0 || r.Height<=0)
                throw new InvalidOperationException("Cannot determine password field bounds");
            var mask=Rectangle.FromLTRB((int)Math.Floor(r.Left)-4,(int)Math.Floor(r.Top)-4,
                (int)Math.Ceiling(r.Right)+4,(int)Math.Ceiling(r.Bottom)+4);
            mask.Offset(-bounds.Left,-bounds.Top);
            yield return mask;
        }
    }

    // Both stills and recording frames pass through the same checks before writing.
    static Bitmap Capture(bool windowOnly)
    {
        var handle=Window(true);
        var bounds=Screen.PrimaryScreen.Bounds;
        if(windowOnly){
            if(!GetWindowRect(handle,out var r))throw new InvalidOperationException("Cannot measure target");
            bounds=Rectangle.Intersect(bounds,Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom));
        }
        if(bounds.Width<=0 || bounds.Height<=0 || policy.Images==ImageScope.Off ||
            (!windowOnly && policy.Images!=ImageScope.Desktop))throw new InvalidOperationException("Capture unavailable");
        var masks=policy.MaskPasswords?new List<Rectangle>(Secrets(handle,bounds)):null;
        var image=new Bitmap(bounds.Width,bounds.Height);
        try{
            if(Window(true)!=handle)throw new InvalidOperationException("Window changed");
            using var g=Graphics.FromImage(image);
            g.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size);
            if(masks!=null){
                masks.AddRange(Secrets(handle,bounds));
                foreach(var mask in masks)g.FillRectangle(Brushes.Black,mask);
            }
            if(Window(true)!=handle)throw new InvalidOperationException("Window changed");
            return image;
        }catch{image.Dispose();throw;}
    }
}
