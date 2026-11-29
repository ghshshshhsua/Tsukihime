using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
 [Serializable] public sealed class NativeMessageShakeState {public float duration,clock,amplitudeX,amplitudeY,x,y;}
 [Serializable] public sealed class NativeNoiseState
 {
  public int mode,clock,frame;public float offsetX,offsetY;
  public NativeNoiseState Copy()=>(NativeNoiseState)MemberwiseClone();
 }
 [Serializable] public sealed class NativeFocusParticle {public int angle;public float x,y,alpha;}
 [Serializable] public sealed class NativeFocusLineState
 {
  public int mode,phase,clock,emissionClock;public float opacity,step=1;
  public List<NativeFocusParticle> particles=new List<NativeFocusParticle>();
 }
 public static class NativeFocusLines
 {
  // Original86470/86850/862e0: finite thirty-preset radial line emitter.
  public static void Configure(NativeFocusLineState s,int mode,int frames)
  {
   if(mode==0){if(frames>0){s.phase=3;s.step=1f/frames;}else{s.phase=0;s.opacity=0;s.step=1;}return;}
   if(mode<4||mode>33)throw new NotSupportedException("FCLN preset outside original line family: "+mode);
   if(s.phase==2&&s.mode==mode)return;
   s.mode=mode;s.phase=1;s.opacity=0;s.step=frames<1?1:1f/frames;s.clock=s.emissionClock=0;s.particles.Clear();
  }
  public static bool Tick(NativeFocusLineState s,int frames,Func<int> rand,Func<float> unit)
  {
   if(s==null||s.phase<1)return false;
   if(s.phase==3){s.opacity-=s.step*frames;if(s.opacity<0){s.opacity=0;s.phase=0;return true;}}
   else if(s.phase==1){s.opacity+=s.step*frames;if(s.opacity>1){s.opacity=1;s.phase=2;}}
   int k=s.mode-4;var table=NativeFocusLineTable.Presets[k];
   s.clock=(short)(s.clock+frames);if(s.clock<0)s.clock=180;s.emissionClock=(short)(s.emissionClock+frames);
   float time=s.clock*1000f/60;int row=0,next=table[9];
   if(time<table[0]||(((0x29303ffbu>>k)&1)==0&&table[9]<=time))
   {if(table[9]<=time&&(k!=2||time<table[18])){row=1;next=table[18];}else if(table[18]<=time){row=2;next=table[27];}}
   int p=row*9;float opacity=table[p+7];if(next>=0)opacity+=(time-table[p])*(table[p+16]-table[p+7])/(next-table[p]);
   if(table[p+8]>s.emissionClock*1000f/60)return true;
   s.emissionClock=0;int difference=Math.Abs(table[p+6]-table[p+5]);int random=rand();int count=(difference==0?0:random%difference)+table[p+5];count=Math.Min(400,count);if(s.mode<9)count/=2;
   s.particles.Clear();for(int i=0;i<count;i++)
   {
    int angle=(short)(int)(unit()*65535-32768);int low=Math.Min(table[p+3],table[p+4]),range=Math.Abs(table[p+4]-table[p+3]);random=rand();float radius=((range==0?0:random%range)+low)*.7f;
    float radians=angle*3.1415927f*3.0517578e-5f;
    s.particles.Add(new NativeFocusParticle{angle=angle,x=(radius*(float)Math.Cos(radians)+table[p+1])*640/1280,y=(radius*(float)Math.Sin(radians)+table[p+2])*448/720,alpha=opacity/255});
   }
   return true;
  }
  // Width scale chosen by original87150; the thickness uses448/outputHeight.
  public static float ScaleX(int mode,int angle,float outputWidth=1920)
  {
   ushort a=(ushort)angle;
   switch(mode){case 7:return 2f/3;case 8:if((ushort)(a+7999)<15999)return 1f/6;if((ushort)(a+27000)>54000)return .40000004f;break;
    case 9:case 10:return .5f;case 13:case 19:return .40000004f;case 15:case 16:case 17:return .6f;
    case 18:if((ushort)(a+21000)>42000)return .43333334f;break;case 20:if((ushort)(a+7999)<15999)return .40000004f;break;
    case 21:case 22:case 23:if(a>57536)return .40000004f;break;case 26:case 27:if((ushort)(a+7999)<15999)return .6f;break;
    case 28:case 29:case 30:case 31:return .53333336f;case 32:if((ushort)(a+27000)>54000)return .53333336f;break;}
   return 640/outputWidth;
  }
 }
 public sealed partial class StoryMachine
 {
  //97b80 property26 samples a signed byte. Only a mode change resets the
  //live clock and mirrors mode/clock to the saved record;35fc0 draw ticks
  //never advance the saved clock13dc.
  void SampleNativeNoiseAnimation(Layer layer,NativeAnimationData animation,float time,bool live)
  {
   if(!live||(animation.propertyMask&0x1000)==0||animation.keys.Length==0||time<animation.keys[0].values[0])return;
   var noise=layer.nativeNoise??(layer.nativeNoise=new NativeNoiseState());
   int mode=(int)NativeAnimation.Sample(animation,time,(sbyte)noise.mode,26);
   if((sbyte)noise.mode==mode)return;
   noise.mode=(sbyte)mode;noise.clock=mode>2?1:3;layer.nativeNoiseMode=noise.mode;
   var pending=State.layers.Find(l=>l.slot==layer.slot);
   if(pending!=null&&!string.IsNullOrEmpty(pending.asset)&&imageInfo.TryGetValue(pending.asset,out var image)&&image.nativeIndex>=0)
   {pending.nativeNoiseMode=noise.mode;pending.nativeNoiseClock=noise.clock;}
  }
  float NextNativeEffectUnit()=>(NextNativeShakeRandom()+1)*.5f;
  public bool TickNativeMessageShake(int frames)
  {
   var s=State.nativeMessageShake;if(s==null||s.duration<=0)return false;
   s.clock+=frames*1000f/60;if(s.clock>=s.duration){s.duration=0;s.x=s.y=0;}
   else{s.x=NextNativeEffectUnit()*(s.amplitudeX*2)-s.amplitudeX;s.y=NextNativeEffectUnit()*(s.amplitudeY*2)-s.amplitudeY;}return true;
  }
  public bool TickNativeStoryEffectsDisplay(int frames)
  {
   bool changed=NativeFocusLines.Tick(State.nativeFocusLines,frames,NextNativeStdRand,NextNativeEffectUnit);
   //35fc0 is called by the active draw path. Cropped ordinary layers and
   //the first member of a collected group never consume noise time/random.
   var layers=State.visibleLayers;
   if(!layers.Any(l=>l.nativeNoise!=null&&l.nativeNoise.mode!=0))return changed;
   if(!NativeCompositionPlan.TryBuildStableLayers(layers,key=>imageInfo.TryGetValue(key,out var image)?image:null,true,out var schedule))return changed;
   Layer basis=null;
   foreach(var step in schedule.steps)
   {
    var l=layers.Find(v=>v.slot==step.slot);if(l==null)continue;
    bool following=step.count!=0&&basis!=null;var currentBasis=basis;
    if(step.count==0)basis=null;else if(basis==null)basis=l;
    if(step.count==2)basis=null;
    if(!step.draw||l.alpha<=0||step.count!=0&&(!following||currentBasis.alpha<=0))continue;
    if(step.count==0)
    {
     var crop=l;var seen=new HashSet<int>();
     while(!crop.cropIndependent&&crop.cropReference>=0&&seen.Add(crop.slot)){var reference=layers.Find(v=>v.slot==crop.cropReference);if(reference==null)break;crop=reference;}
     NativeCropTween.Rect(crop,out _,out _,out float width,out float height);if(width>0&&height>0)continue;
    }
    var s=l.nativeNoise;if(s==null||s.mode==0)continue;
    int period=s.mode>2?1:3;s.clock=(sbyte)(s.clock+frames);if(s.clock>period){s.clock%=period;s.frame=(s.frame+2)%4;}
    s.offsetX=-NextNativeEffectUnit()*320*.25f;s.offsetY=-NextNativeEffectUnit()*180*.25f;changed=true;
   }
   return changed;
  }
 }
}
