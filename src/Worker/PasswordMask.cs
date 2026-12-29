using System;
using System.Drawing;

static class PasswordMask
{
    // UIA returns screen coordinates, which can be fractional or partially clipped.
    public static Rectangle Region(Rectangle crop,double left,double top,double right,double bottom)
    {
        if(!double.IsFinite(left) || !double.IsFinite(top) || !double.IsFinite(right) ||
            !double.IsFinite(bottom) || left>=right || top>=bottom)
            throw new InvalidOperationException("Cannot determine password field bounds");
        return Rectangle.FromLTRB(
            (int)Math.Clamp(Math.Floor(left)-4-crop.Left,0,crop.Width),
            (int)Math.Clamp(Math.Floor(top)-4-crop.Top,0,crop.Height),
            (int)Math.Clamp(Math.Ceiling(right)+4-crop.Left,0,crop.Width),
            (int)Math.Clamp(Math.Ceiling(bottom)+4-crop.Top,0,crop.Height));
    }
    public static void Apply(Graphics graphics,System.Collections.Generic.IEnumerable<Rectangle> regions)
    {
        foreach(var region in regions)
            if(region.Width>0 && region.Height>0)graphics.FillRectangle(Brushes.Black,region);
    }
}
