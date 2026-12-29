using System;
using System.Drawing;

static class DisplayLayout
{
    // Physical pixels, including the negative origins of monitors above or left of the primary.
    public static Rectangle FitWorkArea(Rectangle window,Rectangle work)
    {
        if(work.Width<=0 || work.Height<=0)return window;
        int w=Math.Min(window.Width,work.Width),h=Math.Min(window.Height,work.Height);
        return new Rectangle(Math.Clamp(window.Left,work.Left,work.Right-w),
            Math.Clamp(window.Top,work.Top,work.Bottom-h),w,h);
    }
}
