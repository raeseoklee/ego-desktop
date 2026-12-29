using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Documents;
using System.Windows.Media;

// Compare pixel dimensions at one scale without capturing either desktop.
sealed class ScreenComparison : FrameworkElement
{
    const double Above=26,Below=29,MaxWide=720,MaxTall=400;
    static readonly Geometry arrow=Geometry.Parse("M5,2 L5,19 9.6,15 12.6,21.6 15.6,20.2 12.7,13.8 18.8,13.4 Z");
    (Resolution Host,Resolution Agent,bool Draft,bool Connecting,bool Korean)? shown;

    public void Show(Resolution host,Resolution size,bool draft,bool connecting)
    {
        var next=(host,size,draft,connecting,Loc.IsKorean);
        if(shown==next)return;
        shown=next;
        AutomationProperties.SetName(this,string.Format(Loc.Text("SceneDescription"),Pixels(host),Pixels(size),draft?Loc.Text("Draft"):""));
        InvalidateVisual();
    }
    static string Pixels(Resolution r)=>$"{r.Width} × {r.Height}";

    protected override void OnRender(DrawingContext dc)
    {
        if(shown is not var (host,size,draft,connecting,_)) return;
        double wide=Math.Min(ActualWidth,MaxWide),tall=Math.Min(ActualHeight-Above-Below,MaxTall);
        if(wide<40 || tall<30) return;
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double Snap(double v)=>Math.Round(v*dpi)/dpi;

        double dx=host.Width-.35*Math.Min(host.Width,size.Width),dy=host.Height-.55*Math.Min(host.Height,size.Height);
        double s=Math.Min(wide/Math.Max(host.Width,dx+size.Width),tall/Math.Max(host.Height,dy+size.Height));
        double top=Snap((ActualHeight-Above-Below-(dy+size.Height)*s)/2)+Above;
        double left=Snap((ActualWidth-Math.Max(host.Width,dx+size.Width)*s)/2);
        var pc=new Rect(left,top,Snap(host.Width*s),Snap(host.Height*s));
        var far=new Rect(left+Snap(dx*s),top+Snap(dy*s),Snap(size.Width*s),Snap(size.Height*s));
        double shortest=Math.Min(Math.Min(pc.Width,pc.Height),Math.Min(far.Width,far.Height));
        double radius=Math.Clamp(shortest*.12,4,8),line=Snap(3);

        Box(dc,Palette.Host,new Pen(Palette.Ink,line),pc,radius);
        var gap=far; gap.Inflate(Snap(5),Snap(5));
        dc.DrawRoundedRectangle(Palette.Ground,null,gap,radius+5,radius+5);
        var pen=new Pen(Palette.Agent,line);
        if(!connecting) {
            // Fit a whole number of dashes so that the outline closes without a seam.
            double length=2*(far.Width+far.Height-2*line)-(8-2*Math.PI)*(radius-line/2);
            double step=length/Math.Max(1,Math.Round(length/(line*3.2)))/line;
            pen.DashStyle=new DashStyle([step*.62,step*.38],0);pen.DashCap=PenLineCap.Flat;
        }
        Box(dc,null,pen,far,radius);

        var name=Label(Loc.Text("Local"),Pixels(host),dpi);
        dc.DrawText(name,new Point(left,Snap(top-Above+(18-name.Height)/2)));
        var other=Label(Loc.Text("Remote"),Pixels(size)+(draft?Loc.Text("Draft"):""),dpi);
        dc.DrawText(other,new Point(Snap(Math.Clamp(far.Right-other.Width,0,Math.Max(0,ActualWidth-other.Width))),Snap(far.Bottom+9+(18-other.Height)/2)));

        double cursor=Math.Clamp(shortest*.42,16,34);
        var home=new Point(pc.X+pc.Width*.3,pc.Y+pc.Height*.34);
        Pointer(dc,home,cursor,Palette.You,Palette.Ink);
    }
    // The stroke stays inside the rectangle, on whole pixels.
    static void Box(DrawingContext dc,Brush fill,Pen pen,Rect rect,double radius)
    {
        double half=pen.Thickness/2;
        rect.Inflate(-half,-half);
        dc.DrawRoundedRectangle(fill,pen,rect,radius-half,radius-half);
    }
    static void Pointer(DrawingContext dc,Point at,double size,Brush fill,Brush edge)
    {
        dc.PushTransform(new MatrixTransform(size/24,0,0,size/24,at.X,at.Y));
        dc.DrawGeometry(fill,new Pen(edge,1.6){LineJoin=PenLineJoin.Round},arrow);
        dc.Pop();
    }
    FormattedText Label(string name,string pixels,double dpi)
    {
        var text=new FormattedText(name+"  "+pixels,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
            new Typeface(TextElement.GetFontFamily(this),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),13,Palette.Ink,null,TextFormattingMode.Display,dpi);
        text.SetFontWeight(FontWeights.Bold,0,name.Length);
        return text;
    }
    protected override AutomationPeer OnCreateAutomationPeer()=>new Peer(this);
    sealed class Peer(ScreenComparison owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore()=>AutomationControlType.Image;
        protected override string GetClassNameCore()=>nameof(ScreenComparison);
    }
}
