using System;
using System.Linq;
namespace Moonlit.Core
{
 public sealed partial class StoryMachine
 {
  // Unity JsonUtility may materialize a missing nullable serializable class as
  // an all-zero object. No real STRC path creates this record: frames0 is null,
  // active frames start at remaining1, and completion removes the record.
  static bool IsEmptyNativeScanCropPlaceholder(NativeCropTween tween)=>tween!=null&&
   tween.remaining==0&&tween.step==0&&tween.deltaX==0&&tween.deltaY==0&&tween.deltaWidth==0&&tween.deltaHeight==0&&tween.curve==0;
  public bool CanRestoreNativeAutoScanPresentation(out string reason)
  {
   reason=null;
   foreach(var l in State.layers.Concat(NativeLiveLayers()))
   {
    var t=l.cropTween;if(t!=null&&new[]{t.remaining,t.step,t.deltaX,t.deltaY,t.deltaWidth,t.deltaHeight}.Any(v=>float.IsNaN(v)||float.IsInfinity(v))){reason="Invalid nonfinite STRC state";return false;}
   }
   if(State.layers.Concat(NativeLiveLayers()).Any(l=>l.animation>0&&l.tweens.Any(t=>l.nativeCapture==null||!l.nativeCapture.Has(t.property)))){reason="Existing animation plus unresolved tween saved-target provenance is unavailable";return false;}
   return true;
  }
  // Native802c0 exit80a4c..81400: clear transient residuals, rebuild targets,
  // saved animation descriptors and STRA pending mode, submit5d3a0(0,-1).
  // Root displays this final state once. No timeline is ticked to simulate time.
  public void RestoreNativeAutoScanPresentation()
  {
   if(!CanRestoreNativeAutoScanPresentation(out string reason))throw new InvalidOperationException(reason);
   SettleNativeScanTargets();
   // Original exit reconstructs live destinations from saved integer fields.
   foreach(var l in State.layers.Concat(NativeLiveLayers()))if(l.nativeCapture!=null)
   {
    var r=l.nativeCapture;r.alphaResidual=0;r.rotationResidualCenti=0;r.scaleResidualX=r.scaleResidualY=0;r.scaleFromAnimation=false;
    if(r.Has(3))l.x=r.x*2f;if(r.Has(4))l.y=r.y*1.5f;if(r.Has(5))l.alpha=r.alpha;
    if(r.Has(8))l.rotation=r.rotationCenti/100f;if(r.Has(9))l.scaleX=r.scaleMilliX*.001f;if(r.Has(10))l.scaleY=r.scaleMilliY*.001f;
   }
   State.visibleLayers=CommitNativeStraLayers();State.stageCommitted=true;
   State.nativeTransitionMode=0;State.nativeTransitionMask=-1;State.nativeTransitionDurationMs=-1;
   State.nativeEffectWaitMask=0;if(State.nativeEffectWaitFlags!=null)Array.Clear(State.nativeEffectWaitFlags,0,State.nativeEffectWaitFlags.Length);
  }
 }
}

