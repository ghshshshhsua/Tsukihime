using System;
using System.Collections.Generic;
namespace Moonlit.Unity
{
    // Original 0x3b2d0 / 0x3b330, 0x3abb4, and 0x2d570, without Unity dependencies.
    public static class NativeTextTiming
    {
        public static float GlyphsPerFrame(int speed)=>speed>0?16.666668f/speed:768;
        public static float Tail(int speed)=>speed>0?Math.Min(speed*.1f/35,.5f)*GlyphsPerFrame(speed)*60:0;
        public static float HistoryAlpha(int age,int speed,int target=100)
        {
            if(age<0)return target/255f;
            if(age==0)return 1;
            float duration=speed*1.2f;
            return duration>0?1-(255-target)*age/duration/255:target/255f;
        }
    }
    public sealed class NativeTextPreviewCycle
    {
        public float Visible,Stable;public int Hold;
        public void Tick(int speed,int waitMs)
        {
            float rate=NativeTextTiming.GlyphsPerFrame(speed);
            if(rate>=768)Visible=Stable=768;
            else {if(Visible<768)Visible+=rate;Stable=Math.Max(Stable,Visible-NativeTextTiming.Tail(speed));}
            if(Stable<10)return;
            if(++Hold>waitMs/1000f*60){Visible=Stable=0;Hold=0;}
        }
    }
    public sealed class NativeTextHistory
    {
        sealed class Line {public int Id,Start,Length,Speed,Age=-1;}
        readonly List<Line> lines=new List<Line>();float remainder;
        public bool Instant {get;private set;}
        public void Reset(){lines.Clear();remainder=0;Instant=false;}
        public void SetPage(int[] ids,int[] lengths,int speed,bool instant,bool continuation=false)
        {
            // MSAD extends the current message without starting a dimming transition.
            bool extend=ids.Length>0&&ids.Length==lines.Count&&(continuation||lengths[ids.Length-1]>lines[ids.Length-1].Length);
            for(int i=0;i<Math.Min(ids.Length,lines.Count);i++)if(ids[i]!=lines[i].Id||i<ids.Length-1&&lengths[i]!=lines[i].Length){extend=false;break;}
            if(extend){lines[lines.Count-1].Length=lengths[lengths.Length-1];return;}
            bool same=ids.Length==lines.Count,append=ids.Length>lines.Count&&lines.Count>0;
            for(int i=0;i<Math.Min(ids.Length,lines.Count);i++)if(ids[i]!=lines[i].Id||lengths[i]!=lines[i].Length){same=append=false;break;}
            if(!same&&!append){Reset();Instant=instant;}
            if(ids.Length==1)Instant=instant; // Original selects page speed-display mode on its first message.
            int priorCount=lines.Count;
            if(append)lines[priorCount-1].Age=0;
            int start=0;
            for(int i=0;i<ids.Length;i++)
            {
                if(i>=lines.Count)lines.Add(new Line{Id=ids[i],Start=start,Length=lengths[i],Speed=speed});
                start+=lengths[i]+1;
            }
            // The newest old message uses the current read/unread speed; older ones keep their snapshot.
            if(lines.Count>1)lines[lines.Count-2].Speed=speed;
        }
        public void Complete(){foreach(var line in lines)line.Age=-1;}
        public void Tick(float seconds,bool visible,bool disableFade)
        {
            if(disableFade){Complete();return;}if(!visible)return;
            remainder+=Math.Max(0,seconds)*60;int frames=(int)remainder;remainder-=frames;
            for(int i=0;i<lines.Count-1;i++){var line=lines[i];if(line.Age<0)continue;line.Age+=frames;if(line.Age>line.Speed*1.2f)line.Age=-1;}
        }
        public float Alpha(int character)
        {
            if(Instant)return 1;
            for(int i=0;i<lines.Count-1;i++){var line=lines[i];if(character>=line.Start&&character<line.Start+line.Length)return Math.Max(0,Math.Min(1,NativeTextTiming.HistoryAlpha(line.Age,line.Speed)));}
            return 1;
        }
    }
}
