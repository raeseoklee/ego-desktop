#nullable enable
using System;
using System.Drawing;
using System.Threading;

static class DragGesture
{
    // Keep button lifetime scoped to the gesture, even when focus or control changes.
    internal static void Run(Point start,Point end,int ms,Action down,Action<Point> move,Action up,
        Action<int>? delay=null)
    {
        if(ms<0 || ms>5000)throw new ArgumentOutOfRangeException(nameof(ms));
        int duration=ms==0?350:ms;
        int count=Math.Clamp(duration/16,1,300);
        delay??=Thread.Sleep;
        down();
        try{
            for(int i=1;i<=count;i++){
                delay(duration*i/count-duration*(i-1)/count);
                move(new Point(start.X+(end.X-start.X)*i/count,start.Y+(end.Y-start.Y)*i/count));
            }
        }finally{up();}
    }
}
