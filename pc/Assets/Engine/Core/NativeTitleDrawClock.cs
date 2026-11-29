using System;
namespace Moonlit.Core
{
    public static class NativeTitleDrawClock
    {
        public const double MovieStartSeconds=8;
        public static void Draw(ref float logo,ref float blink,ref float speed,bool ready,float cover,bool leaving)
        {
            // Original8d5d0 advances once for each draw, not b0190 times.
            if(ready&&cover<.5f)logo=Math.Max(0,Math.Min(1,logo+(leaving?-1f/60:1f/120)));
            if(logo<=0)return;
            blink+=speed;
            if(blink>1||blink<0){blink=Math.Max(0,Math.Min(1,blink));speed=-speed;}
        }
    }
}
