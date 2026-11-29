using System;
using System.Runtime.CompilerServices;
namespace Moonlit.Core
{
    public readonly struct NativePageMarkerFrame
    {
        public readonly bool drawn;
        public readonly int type,frame,alphaByte;
        public readonly float opacity;
        public NativePageMarkerFrame(bool drawn,int type,int frame,float opacity,int alphaByte)
        {this.drawn=drawn;this.type=type;this.frame=frame;this.opacity=opacity;this.alphaByte=alphaByte;}
    }
    // Display state owned by the player, shared between ordinary line/page
    // marker types. It is not part of a script bookmark or dialogue page.
    public sealed class NativePageMarkerClock
    {
        public int ticks;
        public float entryFade;
        [MethodImpl(MethodImplOptions.NoInlining)]
        static float F32(float value)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value));
        public NativePageMarkerClock(int ticks=0,float entryFade=0){this.ticks=ticks;this.entryFade=entryFade;}
        // Original391a0 block39438..394c8: no callback or invisible body
        // preserves fade. Completion/bit10 failure resets fade, not phase.
        // A callback contributes one0.1 regardless of its b0190 elapsed ticks.
        public void TickVisibility(bool bodyCallback,float bodyVisibility,bool textReady,bool waitingBit)
        {
            if(!bodyCallback||bodyVisibility<=0)return;
            entryFade=textReady&&waitingBit?Math.Min(1f,F32(entryFade+.1f)):0f;
        }
        // Original38ec0 adds only a positive b0190 return, which caps device
        // frames at2. A zero-opacity draw still advances; an absent draw does
        // not. Do not call this from a pure UI refresh or once per native tick.
        public NativePageMarkerFrame Draw(int type,int deviceFrames,bool drawAllowed,float bodyVisibility=1f,float textEntryVisibility=1f)
        {
            if(type<0||type>2)throw new ArgumentOutOfRangeException(nameof(type));
            if(!drawAllowed||entryFade<=0||bodyVisibility<=0)return new NativePageMarkerFrame(false,type,0,0,0);
            int elapsed=deviceFrames>1?2:deviceFrames;
            if(elapsed>0)ticks=unchecked(ticks+elapsed);
            int count=type==2?59:105;ticks%=count*2;
            int frame=(ticks/2)%count;
            // The source page table has105 entries; entry104 repeats103.
            if(type==1&&frame==104)frame=103;
            float opacity=F32(F32(entryFade*bodyVisibility)*textEntryVisibility);
            int alpha=(int)F32(F32(type==1?F32(opacity*.5f):opacity)*255f);
            return new NativePageMarkerFrame(true,type,frame,opacity,alpha);
        }
    }
}
