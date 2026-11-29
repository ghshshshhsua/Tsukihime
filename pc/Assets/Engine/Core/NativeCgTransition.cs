using System;
namespace Moonlit.Core
{
    public enum NativeCgTransitionKind { Enter, Change, Exit }
    // c498 / ca54 / cd58 / ce60; source sprite254bc ->9fe00 packs alpha first.
    public sealed class NativeCgTransition
    {
        public readonly NativeCgTransitionKind Kind;
        public readonly int Rule;
        public int SetupFrame { get; private set; }
        public float Elapsed { get; private set; }
        public bool CaptureNow { get; private set; }
        public bool ChangeNow { get; private set; }
        public bool Finished=>Elapsed>=.5f;
        public NativeCgTransition(NativeCgTransitionKind kind,int direction=0){Kind=kind;Rule=kind==NativeCgTransitionKind.Change?(direction>0?27:26):0;}
        public void Tick(float seconds)
        {
            CaptureNow=ChangeNow=false;
            if(Kind==NativeCgTransitionKind.Change&&SetupFrame<8)
            {CaptureNow=SetupFrame==4;ChangeNow=SetupFrame==5;SetupFrame++;return;}
            Elapsed=Math.Min(.5f,Elapsed+Math.Max(0,seconds));
        }
        public float Progress
        {
            get{float t=Elapsed/.5f;return Kind==NativeCgTransitionKind.Enter?t*t:Kind==NativeCgTransitionKind.Exit?1-(1-t)*(1-t):t;}
        }
        public int OldAlphaByte=>Kind==NativeCgTransitionKind.Exit?255-(int)(255f*Progress):(int)(255f*(1-Progress));
        public float ShaderProgress=>1-OldAlphaByte/255f;
        public static float Softness(int width)=>width*128f/1920;
        public static float MaskOpacity(float rule,float progress,float softness)
        {float center=(255+2*softness)*progress-softness;float t=Math.Max(0,Math.Min(1,(rule*255-center+softness/2)/softness));return t*t*(3-2*t);}
    }
}


