using System.Windows.Media;

// Every color of the app. To change the palette, edit the tokens here.
static class Palette
{
    internal static readonly bool Dark=AppContextDark();
    static bool AppContextDark(){
        if(System.Windows.SystemParameters.HighContrast)return false;
        if(System.AppContext.TryGetSwitch("EgoDesktop.DarkMode",out bool dark))return dark;
        return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0;
    }
    internal static void ApplyTheme(System.Windows.Application app){
        if(Dark)app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary{
            Source=new System.Uri("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.Dark.xaml")
        });
    }
    static SolidColorBrush Tone(string light,string dark)=>Of(Dark?dark:light);
    public static readonly SolidColorBrush
        Ground=Tone("#EDEFF3","#16181F"),Sheet=Tone("#FFFFFF","#22252F"),Ink=Tone("#1A1D24","#F4F6FD"),Sub=Tone("#555C6B","#BCC3D4"),
        Agent=Of("#2457E6"),AgentDark=Tone("#173FB3","#93B6FF"),
        You=Of("#FFB224"),          // only ever means "the person is in control"
        Line=Tone("#DDE1E8","#424858"),Soft=Tone("#F0F2F6","#313746"),Edge=Tone("#8B93A3","#A5ADBE"),Host=Tone("#FAFBFC","#2C3140"),
        BarSub=Of("#B9BFCC"),BarEdge=Of("#596070"),YouEdge=Tone("#80560A","#F7C15C"),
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
