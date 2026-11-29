using System;
using System.Runtime.CompilerServices;
namespace Moonlit.Core
{
 [Serializable] public sealed class NativeCaptureState
 {
  // Proven native fields are separate from the effective pose used to draw.
  // Missing bits retain the compatibility path for imported/older snapshots.
  public int known;
  public float x,y,alpha,alphaResidual;
  public int rotationCenti,scaleMilliX,scaleMilliY;
  public float scaleResidualX,scaleResidualY;
  public bool scaleFromAnimation;
  public int rotationResidualCenti;
  public bool Has(int p)=>(known&(1<<p))!=0;
  public NativeCaptureState Copy()=>(NativeCaptureState)MemberwiseClone();
 }
 public sealed partial class StoryMachine
 {
  [MethodImpl(MethodImplOptions.NoInlining)]static float CaptureF32(float value)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value));
  static NativeCaptureState CaptureState(Layer l)=>l.nativeCapture??(l.nativeCapture=new NativeCaptureState());
  static int NativeIntegerTarget(Layer l,int p)
  {
   var r=l.nativeCapture;
   if(r!=null&&r.Has(p))return p==8?r.rotationCenti:p==9?r.scaleMilliX:r.scaleMilliY;
   return (int)(Target(l,p)*(p==8?100:1000));
  }
  void PrepareCaptureAnimationSample(Layer l,NativeAnimationData a,float time)
  {
   if(a.duration<=0||a.keys.Length==0||time<a.keys[0].values[0]||l.nativeCapture==null)return;
   var r=l.nativeCapture;r.scaleResidualX=r.scaleResidualY=0;r.scaleFromAnimation=true;
   if(r.Has(9))l.scaleX=r.scaleMilliX*.001f;
   if(r.Has(10))l.scaleY=r.scaleMilliY*.001f;
  }
  void InitializePendingCapture(Layer l,bool reset)
  {
   
   if(reset)l.nativeCapture=null;
   var raw=CaptureState(l);raw.x=(float)l.x*640f/1280f;raw.y=(float)l.y*480f/720f;raw.alpha=(float)l.alpha;raw.alphaResidual=0;raw.known|=(1<<3)|(1<<4)|(1<<5);
   if(reset){raw.rotationCenti=0;raw.scaleMilliX=raw.scaleMilliY=1000;raw.known|=(1<<8)|(1<<9)|(1<<10);}
  }
  void CaptureTweenTarget(Layer l,int p,float start,float target,int frames)
  {
   if(p!=3&&p!=4&&p!=5)return;
   var raw=CaptureState(l);raw.known|=1<<p;
   if(p==3)raw.x=target*640f/1280f;
   else if(p==4)raw.y=target*480f/720f;
   else{raw.alpha=target;raw.alphaResidual=frames==0?0:start-target;}
  }
  void CaptureIntegerTarget(Layer pending,int p,int target,float residual=0)
  {
   
   foreach(var l in new[]{pending,NativeLiveLayer(pending.slot)})
   {
    if(l==null)continue;var raw=CaptureState(l);raw.known|=1<<p;
    if(p==8){raw.rotationCenti=target;raw.rotationResidualCenti=(short)(int)residual;}else if(p==9){raw.scaleMilliX=(short)target;raw.scaleResidualX=residual;raw.scaleFromAnimation=false;}else{raw.scaleMilliY=(short)target;raw.scaleResidualY=residual;raw.scaleFromAnimation=false;}
   }
  }
  float CaptureAnimationBasis(Layer l,int p,float fallback)
  {
   if(l.nativeCapture==null||!l.nativeCapture.Has(p))return fallback;
   var r=l.nativeCapture;
   if(p==3)return r.x*1280f/640f;
   if(p==4)return r.y*720f/480f;
   if(p==5)return (r.alpha+(l.animationFrame==0?r.alphaResidual:0))*255f;
   if(p==8)return r.rotationCenti;
   if(p==9)return r.scaleMilliX;
   if(p==10)return r.scaleMilliY;
   return fallback;
  }
  void CaptureAnimationSample(Layer l,int p,float value)
  {
   if(p!=3&&p!=4&&p!=5&&p!=8&&p!=9&&p!=10)return;
   var r=CaptureState(l);r.known|=1<<p;
   if(p==3)r.x=value*640f/1280f;
   else if(p==4)r.y=value*480f/720f;
   else if(p==8)r.rotationCenti=(int)value;
   else if(p==9||p==10)
   {var sampled=NativeRawAnimationSample.FromScale(value);if(p==9){r.scaleMilliX=sampled.Milli;r.scaleResidualX=sampled.Residual;}else{r.scaleMilliY=sampled.Milli;r.scaleResidualY=sampled.Residual;}}
   else{r.alpha=Math.Max(0,Math.Min(255,value))/255f;if(l.animationFrame==0)r.alphaResidual=0;}
  }
  void ApplyCapturedRaw(Layer l,int[] values)
  {
   if(l.nativeCapture==null)return;
   var r=l.nativeCapture;
   if(r.Has(3))values[3]=(short)(int)CaptureF32(CaptureF32(r.x*1280f)/640f);
   if(r.Has(4))values[4]=(short)(int)CaptureF32(CaptureF32(r.y*720f)/480f);
   if(r.Has(5))values[5]=(short)(int)CaptureF32(CaptureF32(r.alpha+r.alphaResidual)*255f);
   if(r.Has(8))values[8]=r.rotationCenti;
   if(r.Has(9))values[9]=r.scaleMilliX;
   if(r.Has(10))values[10]=r.scaleMilliY;
  }
  void MirrorNativeOrdinaryAnimation(Layer pending,Layer live,Layer previous,bool initial)
  {
   var animation=ResolveAnimation(live.animation);if(animation==null)return;float time=NativeAnimation.Time(animation,live.animationFrame);
   if(animation.keys.Length==0||time<animation.keys[0].values[0])return;
   pending.animationFrame=live.animationFrame;
   if(string.IsNullOrEmpty(pending.asset))return;
   //97b80 writes saved destinations from sampled live values. No independent
   //saved tween/sample clock is allowed to overwrite those results.
   foreach(int p in new[]{3,4,5,6,7,8,9,10,19,20,21,24,25,27})
   {
    if(!ActiveTrack(animation,p))continue;Property(pending,p,Property(live,p));
    var raw=live.nativeCapture;if(raw==null||!raw.Has(p))continue;var saved=CaptureState(pending);saved.known|=1<<p;
    if(p==3)saved.x=raw.x;else if(p==4)saved.y=raw.y;else if(p==5){saved.alpha=raw.alpha;saved.alphaResidual=0;}
    else if(p==8)saved.rotationCenti=raw.rotationCenti;else if(p==9){saved.scaleMilliX=raw.scaleMilliX;saved.scaleResidualX=0;pending.scaleX=raw.scaleMilliX*.001f;}else if(p==10){saved.scaleMilliY=raw.scaleMilliY;saved.scaleResidualY=0;pending.scaleY=raw.scaleMilliY*.001f;}
   }
   if(ActiveTrack(animation,5))
   {
    var before=previous.nativeCapture;float basis=before!=null&&before.Has(5)?(before.alpha+(initial?before.alphaResidual:0))*255:(float)previous.alpha*255;
    pending.alpha=(short)(int)NativeAnimation.Sample(animation,time,basis,5)/255d;CaptureState(pending).alpha=(float)pending.alpha;
   }
   if(initial){live.asset=previous.asset;live.gridX=previous.gridX;live.gridY=previous.gridY;foreach(int p in new[]{6,7})if(!ActiveTrack(animation,p))Property(live,p,Property(previous,p));}
   else if(ActiveTrack(animation,22)||ActiveTrack(animation,23))SetGrid(pending,live.gridX,live.gridY,true);
  }
 }
}
