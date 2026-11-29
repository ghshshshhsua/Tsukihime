using System;
namespace Moonlit.Core
{
    [Serializable] public sealed class NativeGlobalShakeState
    {
        public int mode=-1,remaining,delay,queuedX,queuedY,queuedPeriod,queuedCycles;
        public bool active;
        public float period,cycles,ampX,ampY,phase,envelope,x,y;
        public NativeGlobalShakeState Copy()=>(NativeGlobalShakeState)MemberwiseClone();
    }
    // Original SHOK: 0x5f8f0 -> 0x2ee70; clock 0x2ef30. This state is
    // independent of per-layer SQK2/SHK2/SSW2 and uses no random input.
    public static class NativeGlobalShake
    {
        static void Configure(NativeGlobalShakeState s,int x,int y,int milliseconds,int cycles)
        {
            s.mode=1;s.active=true;s.phase=0;s.envelope=1;
            s.remaining=unchecked(milliseconds*cycles*3)/50;
            float period=milliseconds*3f/50f;s.period=period==0?1:period;
            s.cycles=Math.Max(1,cycles);s.ampX=x;s.ampY=y;
        }
        public static void Start(NativeGlobalShakeState s,int x,int y,int milliseconds,int cycles,int delay)
        {
            s.delay=delay;
            if(delay>0){s.queuedX=x;s.queuedY=y;s.queuedPeriod=milliseconds;s.queuedCycles=cycles;return;}
            Configure(s,x,y,milliseconds,cycles);
        }
        public static void Stop(NativeGlobalShakeState s,int milliseconds)
        {
            s.remaining=unchecked(milliseconds*60)/1000;
            if(s.remaining>0){s.phase=-(s.ampX/s.remaining);s.envelope=-(s.ampY/s.remaining);return;}
            // The original timed-stop retains mode, amplitude and delayed start.
            s.active=false;
        }
        public static void Clear(NativeGlobalShakeState s)
        {
            // SHAF() calls 0x2e560(0,0,0,0). It does not cancel queued delay.
            s.mode=-1;s.active=false;s.remaining=0;
        }
        public static bool Tick(NativeGlobalShakeState s,int frames=1)
        {
            if(s==null||frames<=0)return false;
            bool changed=s.delay>0||s.remaining!=0||s.x!=0||s.y!=0;
            if(s.delay>0)
            {
                int left=s.delay-unchecked(frames*1000)/60;s.delay=Math.Max(0,left);
                if(left<=0)Configure(s,s.queuedX,s.queuedY,s.queuedPeriod,s.queuedCycles);
            }
            if(s.remaining==0){s.x=s.y=0;return changed;}
            if(s.mode==1)
            {
                if(s.remaining>0)
                {
                    s.remaining=Math.Max(0,s.remaining-frames);
                    if(s.remaining==0){s.mode=0;s.active=false;s.phase=s.envelope=s.period=s.ampX=s.ampY=0;s.x=s.y=0;return true;}
                }
                s.envelope=Math.Max(0,s.envelope-(frames/s.period)/s.cycles);
                s.phase+=(frames*6.2831855f)/s.period;
                float wave=(float)Math.Sin(s.phase);
                s.x=(wave*s.ampX*s.envelope*640f)/1280f;
                s.y=(wave*s.ampY*s.envelope*480f)/720f;
            }
            else if(s.mode<1)
            {
                // A timed SHAF before a delayed SHOK starts still creates a
                // countdown in the zero-amplitude native idle record.
                if(s.remaining>0)s.remaining=Math.Max(0,s.remaining-frames);
                s.x=s.y=0;
            }
            return changed;
        }
        // Source 0x34440 adds twice the global viewport offsets. Descriptor
        // byte +0x41 bit 1 excludes fixed UI-like resources from image shake.
        public static void ImageOffset(NativeGlobalShakeState s,Media image,out float x,out float y)
        {
            x=y=0;if(s==null||image==null||(image.nativeFlags&2)!=0)return;
            x=s.x*2;y=s.y*2;
        }
        // Source 0x32050: global crop offsets are included only for a nonzero
        // crop rectangle, and use a separate native crop coordinate scale.
        public static void CropOffset(NativeGlobalShakeState s,Media image,bool cropEnabled,out float x,out float y)
        {
            ImageOffset(s,image,out x,out y);if(!cropEnabled){x=y=0;return;}
            x*=3;y*=2.4107144f;
        }
    }
    public sealed partial class StoryMachine
    {
        RuntimeEvent ConfigureNativeGlobalShake(Command c)
        {
            if(!NativeShakeSkipping)
            {
                if(State.globalShake==null)State.globalShake=new NativeGlobalShakeState();
                NativeGlobalShake.Start(State.globalShake,(short)(int)N(c,0),(short)(int)N(c,1),(short)(int)N(c,2,300),(short)(int)N(c,3,3),(short)(int)N(c,4));
            }
            return RuntimeEvent.Of(EventKind.Stage,c);
        }
        RuntimeEvent StopNativeGlobalShake(Command c)
        {
            if(State.globalShake==null)State.globalShake=new NativeGlobalShakeState();
            if(A(c,0)=="")NativeGlobalShake.Clear(State.globalShake);else NativeGlobalShake.Stop(State.globalShake,(short)(int)N(c,0));
            return RuntimeEvent.Of(EventKind.Stage,c);
        }
    }
}
