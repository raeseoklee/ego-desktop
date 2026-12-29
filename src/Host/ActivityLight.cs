using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

static class ActivityLight
{
    public static bool OnBattery=>System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus==
        System.Windows.Forms.PowerLineStatus.Offline;

    // Animate the brush, leaving the layout and the RDP surface untouched.
    public static Brush Create(bool animate)
    {
        if(SystemParameters.HighContrast)return SystemColors.HighlightBrush;
        var brush=new LinearGradientBrush {
            StartPoint=new Point(0,0), EndPoint=new Point(1,0),
            SpreadMethod=GradientSpreadMethod.Repeat,
            GradientStops={
                new(Color.FromRgb(55,100,255),0),
                new(Color.FromRgb(106,109,255),.2),
                new(Color.FromRgb(104,224,255),.44),
                new(Color.FromRgb(221,253,255),.53),
                new(Color.FromRgb(84,198,255),.64),
                new(Color.FromRgb(55,100,255),1)
            }
        };
        if(animate && SystemParameters.ClientAreaAnimation){
            var shift=new TranslateTransform();
            brush.RelativeTransform=shift;
            var sweep=new DoubleAnimation(0,1,TimeSpan.FromSeconds(2.6)){RepeatBehavior=RepeatBehavior.Forever};
            Timeline.SetDesiredFrameRate(sweep,OnBattery?10:20);
            shift.BeginAnimation(TranslateTransform.XProperty,sweep);
        }
        return brush;
    }
}
