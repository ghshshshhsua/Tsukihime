using System;
namespace Moonlit.Core
{
    [Serializable] public sealed class NativeGlobalFadeState
    {
        public int request,parameter=127,preset,mode,clock,subClock,waveClock;
        public float alpha,tint,wave,offset,angle,presetScale,presetPeriod,latchedTint;
        public bool waveWrapped,angleIncreasing;
        public NativeGlobalFadeState Copy()=>(NativeGlobalFadeState)MemberwiseClone();
    }
    public struct NativeGlobalFadeDraw
    {
        public float redX,redY,greenX,greenY,blueX,blueY,alpha;
        public uint redColor,greenColor,blueColor;
    }
    // FADE40/41 global color separation: 0x5f420, 0x2e280/3e0/430,
    // clock0x2f910, final background display callback0x3c490 -> 0x2fc50.
    public static class NativeGlobalFade
    {
        public static bool Active(NativeGlobalFadeState s)=>s!=null&&(s.mode==4||s.mode==5)&&s.alpha>0;
        static float Preset(NativeGlobalFadeState s)
        {
            s.presetScale=3.0999999046325684f;s.presetPeriod=200;
            switch(s.preset){case 6:case 7:case 12:s.presetScale=2.5f;return 50;case 8:s.presetScale=3.5f;return 70;case 9:s.presetPeriod=105;return 62;case 10:s.presetPeriod=150;return 62;case 13:s.presetScale=1.5f;s.presetPeriod=105;return 30;default:return 62;}
        }
        static void ResetClock(NativeGlobalFadeState s,float initialOffset)
        {s.offset=initialOffset/100f;s.clock=s.subClock=s.waveClock=0;s.wave=0;s.waveWrapped=s.angleIncreasing=false;s.angle=30;}
        public static void Start(NativeGlobalFadeState s,int parameter=0,int preset=0)
        {
            bool fresh=s.request==0;s.request=4;s.parameter=(short)(parameter+127);s.preset=(short)preset;s.mode=4;s.tint=s.parameter-127;
            float initial=Preset(s);
            if(s.preset==16&&!fresh){s.tint+=(int)(((s.clock*90f)*.125f)/60f);if(s.tint>0)s.tint=0;}
            if(fresh)ResetClock(s,initial);if(s.parameter!=127)s.alpha=1;
        }
        public static void Stop(NativeGlobalFadeState s){s.request=0;s.mode=5;}
        // Only native bookmark loading (5baf0 -> 2e430), not a temporary
        // in-memory rollback: rebuild derived clocks and retain prior device alpha.
        public static void RestoreRequest(NativeGlobalFadeState s,float previousAlpha)
        {
            if(s==null)return;s.mode=s.request;s.alpha=previousAlpha;
            if(s.request!=4)return;s.tint=s.parameter-127;ResetClock(s,Preset(s));if(s.parameter!=127)s.alpha=1;
        }
        // Called once per native display update even while system/movie UI is open.
        public static bool Tick(NativeGlobalFadeState s)
        {
            if(s==null||(s.mode!=4&&s.mode!=5))return false;
            if(s.mode==4)s.alpha=Math.Min(1,s.alpha+.016666668f);
            else{s.alpha+=-.016666668f;if(s.alpha<=0){s.mode=0;s.alpha=0;}}
            s.tint=s.parameter-127;s.clock++;Preset(s);
            if(s.preset==16){s.tint+=(int)(((s.clock*90f)*.125f)/60f);if(s.tint>0)s.tint=0;}
            bool update=s.subClock>4;s.subClock++;if(!update)return true;
            s.subClock=0;int phase=s.waveClock+100;if(phase>3333){phase=s.waveClock-3233;s.waveWrapped=true;}s.waveClock=phase;
            int folded=phase<1667?phase:3333-phase;float rad=(folded*3.1415927f)/1666f;float cosine=(float)Math.Cos(rad);s.wave=.5f-cosine*.5f;
            if(!s.waveWrapped){float gain=s.presetPeriod/100f;float sine=(float)Math.Sin((phase*3.1415927f)/3333f);s.wave+=gain*sine;}
            s.offset=s.presetScale*((s.wave*80f+20f)/100f);
            if(!s.angleIncreasing){s.angle+=-3;if(s.angle>=-30)return true;s.angleIncreasing=true;s.angle=-30-(s.angle+30);}
            else{s.angle+=3;if(s.angle<=30)return true;s.angleIncreasing=false;s.angle=30-(s.angle-30);}
            return true;
        }
        public static NativeGlobalFadeDraw Draw(NativeGlobalFadeState s,float transition=0,int width=1920)
        {
            if(transition<=0)s.latchedTint=s.tint;
            float tint=s.latchedTint+(1-transition)*(s.tint-s.latchedTint),scale=width/960f,rad=(s.angle*6.2831855f)/360f;
            float radius=s.offset*scale,negative=-(s.offset*scale);float cosine=(float)Math.Cos(rad),sine=(float)Math.Sin(rad);rad+=3.1415927f;float oppositeCos=(float)Math.Cos(rad),oppositeSin=(float)Math.Sin(rad);
            int intensity=(int)tint+255;
            return new NativeGlobalFadeDraw{redX=cosine*radius,redY=sine*negative,greenX=radius*oppositeCos,greenY=oppositeSin*negative,blueX=(radius+radius)*oppositeCos,blueY=radius*-2f*oppositeSin,
                alpha=(int)(s.alpha*255f)/255f,redColor=unchecked((uint)(intensity*65536-16777216)),greenColor=unchecked((uint)(intensity*256-16777216)),blueColor=unchecked((uint)((int)tint-16776961))};
        }
    }
    public sealed partial class StoryMachine
    {
        RuntimeEvent ConfigureNativeGlobalFade(Command c)
        {
            int mode=(int)N(c,0);if(mode!=40&&mode!=41)return Diagnostic(c,"FADE global mode outside implemented original 40/41");
            if(State.globalFade==null)State.globalFade=new NativeGlobalFadeState();
            if(mode==40)NativeGlobalFade.Start(State.globalFade,(int)N(c,1),(int)N(c,2));else NativeGlobalFade.Stop(State.globalFade);
            return RuntimeEvent.Of(EventKind.Stage,c);
        }
    }
}
