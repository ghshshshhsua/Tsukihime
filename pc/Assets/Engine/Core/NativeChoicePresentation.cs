using System;
namespace Moonlit.Core
{
    // Original normal SELD presentation: 0x83b20 / 0x83e50 / 0x84e50.
    // Pulse and crossfade advance once per callback, while entry/exit use device frames.
    public sealed class NativeChoicePresentation
    {
        public int phase,selection=-1,previous=-1;
        public float alpha,pulse=1,pulseStep=-.011111166328191757f,highlight,exit,visible;
        public bool Ready=>phase==3;
        public bool Finished=>phase==5;
        public void Tick(int frames,bool textComplete)
        {
            highlight=Math.Min(1,highlight+.1f);pulse+=pulseStep;
            if(pulse>1){pulse=1;pulseStep=-.011111166328191757f;}
            else if(pulse<.33333f){pulse=.33333f;pulseStep=.011111166328191757f;}
            switch(phase)
            {
                case 0:phase=1;break;
                case 1:alpha+=frames*.04f;if(alpha>=1){alpha=1;phase=2;}break;
                case 2:if(textComplete)phase=3;break;
                case 4:alpha=Math.Max(0,alpha-frames*.028f);exit=Math.Max(0,exit-frames*.02f);if(exit<=0)phase=5;break;
            }
        }
        public static int NextSelectable(int current,int direction,int count,Func<int,bool> enabled,bool wrap=false)
        {
            if(count<=0||direction==0)return current;
            if(wrap)
            {
                int cycleStep=current<0?1:direction<0?-1:1;
                int next=current<0?0:(current+cycleStep+count)%count;
                for(int n=0;n<count;n++,next=(next+cycleStep+count)%count)if(enabled==null||enabled(next))return next;
                return -1;
            }
            if(current<0&&direction<0)return -1;
            int step=direction<0?-1:1;
            for(int next=current<0?0:current+step;next>=0&&next<count;next+=step)
                if(enabled==null||enabled(next))return next;
            return current>=0&&current<count&&(enabled==null||enabled(current))?current:-1;
        }
        public bool Select(int index,int count,Func<int,bool> enabled=null)
        {
            if(!Ready||index<0||index>=count||selection==index||enabled!=null&&!enabled(index))return false;
            previous=selection;selection=index;highlight=0;pulse=1;pulseStep=-.011111166328191757f;return true;
        }
        public bool Confirm(Func<int,bool> enabled=null){if(!Ready||selection<0||enabled!=null&&!enabled(selection))return false;phase=4;exit=1;return true;}
        public float HighlightAlpha(int row)=>alpha*.5f*(row==previous?1-highlight:row==selection?highlight:0);
        public float RingScale=>(1-(float)Math.Sin(exit*1.5707964f))*1.4f+.1f;
        public float RingDegrees=>(int)((1-(float)Math.Sin(exit*1.5707964f))*65535f)*360f/65536f;
    }
}
