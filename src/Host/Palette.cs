using System.Windows.Media;

// Every color of the app. To change the palette, edit the tokens here.
static class Palette
{
    public static readonly SolidColorBrush
        Ground=Of("#EDEFF3"),Sheet=Of("#FFFFFF"),Ink=Of("#1A1D24"),Sub=Of("#555C6B"),
        Agent=Of("#2457E6"),AgentDark=Of("#173FB3"),
        You=Of("#FFB224"),          // only ever means "the person is in control"
        Line=Of("#DDE1E8"),Soft=Of("#F0F2F6"),Edge=Of("#8B93A3"),Host=Of("#FAFBFC"),
        BarSub=Of("#B9BFCC"),BarEdge=Of("#596070"),YouEdge=Of("#80560A"),
        Stage=Of("#0D0F13"),Muted=Of("#8A90A0"),White=Of("#FFFFFF");

    // Interaction states are mixed from the tokens.
    public static readonly SolidColorBrush
        MainHover=Mix(Agent,White,.13),MainOff=Mix(Ground,Ink,.13),
        SoftHover=Mix(Soft,Ink,.07),SoftPress=Mix(Soft,Ink,.16),SoftOff=Mix(Soft,Sheet,.4),
        LinePress=Mix(Ground,Ink,.13),EdgeOff=Mix(Ground,Edge,.4),
        TextHover=Fade(Ink,.08),TextPress=Fade(Ink,.17),
        BarHover=Mix(Ink,White,.14),BarEdgeHover=Mix(BarEdge,White,.4),
        LightHover=Mix(White,Ink,.12),LightPress=Mix(White,Ink,.26),
        YouHover=Mix(You,White,.35),YouPress=Mix(You,YouEdge,.22),
        Thumb=Mix(Sheet,Edge,.65);

    static SolidColorBrush Of(string hex)=>Frozen((Color)ColorConverter.ConvertFromString(hex));
    static SolidColorBrush Mix(SolidColorBrush a,SolidColorBrush b,double part)
    {
        byte At(byte x,byte y)=>(byte)(x+(y-x)*part+.5);
        return Frozen(Color.FromRgb(At(a.Color.R,b.Color.R),At(a.Color.G,b.Color.G),At(a.Color.B,b.Color.B)));
    }
    static SolidColorBrush Fade(SolidColorBrush a,double part)=>Frozen(Color.FromArgb((byte)(255*part),a.Color.R,a.Color.G,a.Color.B));
    static SolidColorBrush Frozen(Color color) {var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
}
