using System;
namespace Moonlit.Core
{
    [Serializable] public sealed class NativeStraState
    {
        public int mode,clock,startFrames,stopFrames,remaining;
        public NativeStraState Copy()=>(NativeStraState)MemberwiseClone();
    }
    // Source:645f0 command,3d6ec clock,91520's557 presets and362a0 upload.
    public static class NativeStra
    {
        // The pending stage stores only mode (1364). These five fields belong
        // to the actual display record and must survive a mode-only FADS copy.
        public static NativeStraState Commit(int pendingMode,NativeStraState previousLive)
        {var live=previousLive?.Copy()??new NativeStraState();live.mode=(short)pendingMode;return live;}
        public static NativeStraState RestoreBookmark(int pendingMode,NativeStraState previousLive,bool resetClock)
        {var live=Commit(pendingMode,previousLive);if(resetClock)live.clock=0;return live;}
        public static void ResetLive(NativeStraState live)
        {if(live!=null)live.mode=live.clock=0;}
        // 60840 preserves mode even for an empty resource. A legal arg18 copies
        // only the source's pending mode; 32930 separately clears target live.
        public static int ImagePendingMode(int currentMode,int? sourceMode=null)
        {return (short)(sourceMode??currentMode);}
        public static void ConfigureLive(NativeStraState live,int mode,int milliseconds,bool loaded)
        {
            if(live==null||!loaded)return;
            mode=(short)mode;milliseconds=(short)milliseconds;
            int duration=(short)(milliseconds*60/1000);
            if(milliseconds==0)
            {
                live.mode=mode;live.clock=0;
                if(mode==0)live.stopFrames=live.remaining=duration;else live.startFrames=duration;
            }
            else if(mode==0)live.stopFrames=live.remaining=duration;
            else live.startFrames=duration;
        }
        public static bool Tick(NativeStraState state,int frames=1)
        {
            if(state==null)return false;
            if(frames<0)throw new ArgumentOutOfRangeException(nameof(frames));
            if(state.mode<1){bool changed=state.clock!=0;state.clock=0;return changed;}
            state.clock=((short)state.clock+frames)%31416;
            if(state.startFrames>0&&state.startFrames<=state.clock)state.startFrames=0;
            if(state.stopFrames>0)
            {
                state.remaining=(short)((short)state.remaining-(short)frames);
                if(state.remaining<1)state.mode=state.stopFrames=state.remaining=0;
            }
            return true;
        }
        // e21c0 uses truncation, not floor (negative phases stay negative).
        static float Fract(float value)=>value-(int)value;
        static int NativeFloatToInt(float value)=>float.IsNaN(value)?0:value>=int.MaxValue?int.MaxValue:value<=int.MinValue?int.MinValue:(int)value;
        public static bool Parameters(NativeStraState state,int width,int height,out float[] values,int displayWidth=1920,int displayHeight=1080)
        {
            values=null;if(state==null||state.mode==0)return false;
            if(state.mode<1||state.mode>557)return false;
            if(width<=0||height<=0||displayWidth<=0||displayHeight<=0)throw new ArgumentOutOfRangeException("STRA source/display dimensions");
            var p=NativeStraTable.Presets[state.mode-1];
            //362a0's startup ramp uses the preset duration, not startFrames.
            //Zero-duration presets produce0/0; original FCVTZS maps NaN to0.
            int amount=state.startFrames!=0?NativeFloatToInt(Math.Min(state.clock*1000/60,(int)p[9])*1000f/p[9]):state.stopFrames<1?1000:NativeFloatToInt(state.remaining*1000f/state.stopFrames);
            float amplitude=((displayWidth*.0009765625f)*.001f)*amount;
            values=new float[20];values[0]=values[1]=values[2]=values[8]=values[9]=values[10]=1;
            values[12]=width;values[13]=amplitude*p[6]*p[2];values[14]=((p[0]+p[7]*.1f)*(height/(float)displayHeight))*.5f;values[15]=Fract((p[8]*.33333334f)*(state.clock/60f+p[1]));
            values[16]=height;values[17]=amplitude*p[6]*p[5];values[18]=((p[3]+p[7]*.1f)*(width/(float)displayWidth))*.5f;values[19]=Fract((p[8]*.33333334f)*(state.clock/60f+p[4]));
            return true;
        }
    }
}
