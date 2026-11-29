using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
 public static class NativeSdkRand
 {
  // Original SDK rand 0x557850; independent of TinyMT and saved with its caller.
  public static int Next(ref ulong state){unchecked{state=state*0x5851f42d4c957f2dUL+1;}return (int)(state>>33);}
 }
 public static partial class NativeShake
 {
  public static bool Tick(IList<Layer> layers,Layer layer,Func<float> random,Func<uint> integer=null,Func<int> libc=null)
  {
   var other=layer.shakeOther;
   if(other!=null&&other.mode==3&&libc==null)throw new InvalidOperationException("Original SDK rand stream required for variable shake");
   if(other!=null&&other.mode==2&&other.burst>1&&integer==null)throw new InvalidOperationException("Native integer random stream required for shake attenuation");
   bool changed=TickPosition(layers,layer,random);return TickOther(layer,integer,libc)|changed;
  }
  static bool TickOther(Layer layer,Func<uint> integer,Func<int> libc)
  {
   var s=layer.shakeOther;if(s==null||s.mode==0)return false;
   if(s.delay>0){s.delay--;return true;}if(s.duration==0)return false;
   s.elapsed=Math.Min(30000,s.elapsed+1);if(s.duration>0&&s.elapsed>s.duration){layer.shakeOther=new NativeShakeState();return true;}
   if(s.mode==2)
   {
    int period=s.interval==0?60:s.interval,span=Math.Abs(period),next=s.phase+1;do{s.phase=Short(next);next-=span;}while(span<=s.phase);
    float wave=(float)Math.Sin(s.phase*6.2831855/period);
    if(s.fadeIn>0&&s.elapsed<s.fadeIn)wave*=s.elapsed/(float)s.fadeIn;
    if(s.decay!=0&&s.duration>0)wave*=(s.duration-Math.Min(s.elapsed,s.duration))/(float)s.duration;
    if(s.burst>1){wave/=s.burst;if(integer()%5!=0)wave=0;}
    s.x=wave*s.ampX;s.y=wave*s.ampY;
   }
   else if(s.mode==3)
   {
    float Unit()=>libc()*4.656613e-10f;
    int Range(int min,int max)=>Short((int)(Unit()*(max-min)+min));
    s.phase=Short(s.phase+1);
    if(s.phase>s.periodX){s.phase=0;s.chosenAmpX=Range(s.ampX,s.ampY);s.periodX=Range(s.periodMin,s.periodMax);if(s.signX==0)s.signX=Unit()<.5f?1:-1;}
    s.phaseY=Short(s.phaseY+1);
    if(s.phaseY>s.periodY){s.phaseY=0;s.chosenAmpY=Range(s.ampX,s.ampY);s.periodY=Range(s.periodMin,s.periodMax);if(s.signY==0)s.signY=Unit()<.5f?1:-1;}
    s.x=s.signX*s.chosenAmpX*s.multiplier*(float)Math.Sin(s.phase*6.2831855/s.periodX);
    s.y=s.signY*s.chosenAmpY*s.multiplier*(float)Math.Sin(s.phaseY*6.2831855/s.periodY);
   }
   return true;
  }
 }
 public sealed partial class StoryMachine
 {
  uint NextNativeShakeInteger()
  {
   if(State.nativeShakeTinyMt==null||!State.nativeShakeTinyMt.initialized){
    if(State.nativeShakeRandomState!=0){uint n=State.nativeShakeRandomState;n^=n<<13;n^=n>>17;n^=n<<5;return State.nativeShakeRandomState=n;}
    State.nativeShakeTinyMt=NativeTinyMtRandom.Create(0x6d2b79f5);
   }
   return NativeTinyMtRandom.NextUInt(State.nativeShakeTinyMt);
  }
  int NextNativeStdRand()=>NativeSdkRand.Next(ref State.nativeSdkRandState);
  void ConfigureNativeOtherShake(Command c,int mode)
  {
   int slot=(int)N(c,0);if(slot>=40||mode==3&&slot<0)return;
   int duration=(int)N(c,mode==2?4:6,-1),delay=(int)N(c,mode==2?5:7);if(duration>=0&&NativeShakeSkipping)return;
   var s=new NativeShakeState{mode=mode,duration=duration<0?-1:(short)(duration*3/50),delay=(short)(delay*3/50)};
   if(mode==2){s.ampX=(short)(int)N(c,1);s.ampY=(short)(int)N(c,2,15);s.interval=A(c,3)==""?18:(short)((int)N(c,3)*3/50);s.decay=(short)(int)N(c,6);s.fadeIn=(short)((int)N(c,7)*3/50);s.burst=(short)(int)N(c,8,1);}
   else {s.ampX=(short)(int)N(c,1,7);s.ampY=(short)(int)N(c,2,15);s.periodMin=A(c,3)==""?60:(short)((int)N(c,3)*3/50);s.periodMax=A(c,4)==""?120:(short)((int)N(c,4)*3/50);s.multiplier=(short)(int)N(c,5,1);}
   foreach(var layers in new[]{State.layers,State.visibleLayers})foreach(var l in layers.Where(l=>slot<0?!string.IsNullOrEmpty(l.asset):l.slot==slot))l.shakeOther=s.Copy();
  }
 }
}
