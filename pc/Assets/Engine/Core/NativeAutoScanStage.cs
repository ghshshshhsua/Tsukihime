using System;
using System.Linq;
using System.Collections.Generic;
namespace Moonlit.Core
{
 public sealed partial class StoryMachine
 {
  Layer nativeScanBeforeLive,nativeScanBeforePending;
  readonly Dictionary<int,float> nativeScanAlphaResidual=new Dictionary<int,float>();
  // Original timed setters store the destination in the saved record and raw
  // live base immediately. Their residual interpolators are not display-ticked
  // during802c0. Core's ordinary Tween instead keeps an effective start value.
  void SettleNativeScanTargets()
  {
   foreach(var layer in State.layers.Concat(NativeLiveLayers()))
   {foreach(var tween in layer.tweens){var r=layer.nativeCapture;int p=tween.property;float target=tween.target;if(r!=null&&r.Has(p))target=p==3?r.x*2:p==4?r.y*1.5f:p==5?r.alpha:p==8?r.rotationCenti/100f:p==9?r.scaleMilliX*.001f:r.scaleMilliY*.001f;Property(layer,p,target);}layer.tweens.Clear();}
  }
  public void BeginNativeAutoScanStage()
  {
   if(!CanRestoreNativeAutoScanPresentation(out string reason))throw new InvalidOperationException(reason);
   // This machine is the isolated scan clone. Qualification above is read-only;
   // normalize only proven empty host placeholders, never a real crop residual.
   foreach(var layer in State.layers.Concat(NativeLiveLayers()))if(IsEmptyNativeScanCropPlaceholder(layer.cropTween))layer.cropTween=null;
   nativeScanAlphaResidual.Clear();
   foreach(var live in NativeLiveLayers())
   {
    if(live.nativeCapture!=null&&live.nativeCapture.Has(5))nativeScanAlphaResidual[live.slot]=live.nativeCapture.alphaResidual;
    else{var tween=live.tweens.Find(t=>t.property==5);if(tween!=null)nativeScanAlphaResidual[live.slot]=tween.start-tween.target;}
   }
   SettleNativeScanTargets();
  }
  public void BeforeNativeAutoScanStage(Command c)
  {
   nativeScanBeforeLive=nativeScanBeforePending=null;
   if(c.op=="STMA")
   {
    int slot=(int)N(c,0);var live=NativeLiveLayer(slot);var a=ResolveAnimation((int)N(c,1));
    if(live==null&&a!=null&&a.keys.Length>0&&a.keys[0].values[0]<=0&&new[]{3,4,5,6,7,8,9,10,19,20,21,24,25,27}.Any(p=>ActiveTrack(a,p)&&
      new[]{-32767,-32766,-100001,-100000}.Contains(a.keys[0].values[p])))
     throw new InvalidOperationException("STMA requires an unavailable retained raw live baseline at slot "+slot);
    if(live!=null&&a!=null&&a.keys.Length>0&&a.keys[0].values[0]<=0&&ActiveTrack(a,5)&&nativeScanAlphaResidual.TryGetValue(slot,out float residual))
    {live.alpha+=residual;nativeScanAlphaResidual[slot]=0;}
    nativeScanBeforeLive=live?.Copy();nativeScanBeforePending=State.layers.Find(l=>l.slot==slot)?.Copy();
   }
  }
  public void AfterNativeAutoScanStage(Command c)
  {
   if((c.op=="STCH"||c.op=="SCH2")&&c.args.Length>1&&!string.IsNullOrEmpty(c.args[1]))
   {
    int slot=(int)N(c,0);nativeScanAlphaResidual[slot]=0;var old=NativeLiveLayer(slot);

   }
   if(c.op=="STGS")
   {int slot=(int)N(c,0);var alphaLive=NativeLiveLayer(slot);var t=alphaLive?.tweens.Find(x=>x.property==5);nativeScanAlphaResidual[slot]=t==null?0:t.start-t.target;}
   SettleNativeScanTargets();
   if(c.op!="STMA")return;
   var pending=State.layers.Find(l=>l.slot==(int)N(c,0));
   var live=NativeLiveLayer((int)N(c,0));
   if(pending==null)return;
   var animation=ResolveAnimation(pending.animation);if(animation==null)return;
   if(animation.keys.Length==0||animation.keys[0].values[0]>0)
   {
    int id=pending.animation,option=pending.animationOption;
    if(nativeScanBeforePending!=null){var restored=nativeScanBeforePending;restored.animation=id;restored.animationFrame=0;restored.animationOption=option;State.layers[State.layers.IndexOf(pending)]=restored;}
    if(live!=null&&nativeScanBeforeLive!=null){var restoredLive=nativeScanBeforeLive;restoredLive.animation=id;restoredLive.animationFrame=0;restoredLive.animationOption=option;ReplaceNativeLiveLayer(live,restoredLive);}return;
   }
   if(live==null||nativeScanBeforeLive==null)return;
   // 97b80 samples scalar tracks from the actual raw live record, then mirrors
   // the result into saved fields if that slot has a pending resource. Sampling
   // a different pending baseline independently gives the wrong held value.
   foreach(int p in new[]{3,4,5,8,9,10,19,20,21,24,25,27})
    if(ActiveTrack(animation,p)){Property(pending,p,Property(live,p));if(live.nativeCapture!=null&&live.nativeCapture.Has(p)){var target=CaptureState(pending);target.known|=1<<p;var raw=live.nativeCapture;if(p==3)target.x=raw.x;else if(p==4)target.y=raw.y;else if(p==5){target.alpha=raw.alpha;target.alphaResidual=0;}else if(p==8)target.rotationCenti=raw.rotationCenti;else if(p==9)target.scaleMilliX=raw.scaleMilliX;else if(p==10)target.scaleMilliY=raw.scaleMilliY;}}
   // The original saved alpha is a signed short of the unclamped sample;
   // the loaded live alpha is clamped. Active scripts contain literal256.
   if(ActiveTrack(animation,5))pending.alpha=(short)(int)NativeAnimation.Sample(animation,0,(float)nativeScanBeforeLive.alpha*255,5)/255d;
   // At frame/time0 grid selection belongs to pending only (98484). Ordinary
   // Core SetGrid updates a live layer too; retain its original loaded image.
   live.asset=nativeScanBeforeLive.asset;live.gridX=nativeScanBeforeLive.gridX;live.gridY=nativeScanBeforeLive.gridY;
   foreach(int p in new[]{6,7})
    if(!ActiveTrack(animation,p))Property(live,p,Property(nativeScanBeforeLive,p));
   NormalizeNativeAutoScanCropTracks(pending,live,animation);
  }
 }
}


