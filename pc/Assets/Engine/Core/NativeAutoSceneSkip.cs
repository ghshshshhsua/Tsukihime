using System;
using System.Runtime.CompilerServices;
namespace Moonlit.Core
{
 public enum NativeAutoSceneSkipDecision {None,RetryOverlay,Request}
 public readonly struct NativeAutoSceneSkipProbe
 {
  public readonly NativeAutoSceneSkipDecision decision;public readonly float overlayProgress;
  public NativeAutoSceneSkipProbe(NativeAutoSceneSkipDecision decision,float overlayProgress){this.decision=decision;this.overlayProgress=overlayProgress;}
 }
 public readonly struct NativeAutoSceneSkipChange
 {
  public readonly bool askConfirmation,execute,cancelled,closeMenu,hasCover;public readonly float coverAlpha;
  public NativeAutoSceneSkipChange(bool ask=false,bool execute=false,bool cancelled=false,bool close=false,bool coverValid=false,float coverAlpha=0){askConfirmation=ask;this.execute=execute;this.cancelled=cancelled;closeMenu=close;hasCover=coverValid;this.coverAlpha=coverAlpha;}
 }
 public static class NativeAutoSceneSkip
 {
  // Original77790 RDAS ->42490/922c0/3b480/3b580, then92580.
  // Global completed nodes are separate from entered/local read flags.
  public static NativeAutoSceneSkipProbe Probe(bool enabled,bool completed,int node,bool present,bool galleryReplayMode,bool scanActive,bool replayScript,int overlayState=0,float overlayProgress=0)
  {
   if(galleryReplayMode||!enabled||!present||(uint)node>=576||!completed)return new NativeAutoSceneSkipProbe(NativeAutoSceneSkipDecision.None,overlayProgress);
   if(overlayState!=0)return new NativeAutoSceneSkipProbe(NativeAutoSceneSkipDecision.RetryOverlay,overlayState==1&&overlayProgress>=1?3:overlayProgress);
   return new NativeAutoSceneSkipProbe(!scanActive&&!replayScript?NativeAutoSceneSkipDecision.Request:NativeAutoSceneSkipDecision.None,overlayProgress);
  }
 }
 // Display-controller request state, not saved story state. This starts the
 // existing scan adapter; it does not implement original full script scanning.
 public sealed class NativeAutoSceneSkipControl
 {
  public int phase,countdown;
  [MethodImpl(MethodImplOptions.NoInlining)]static float F32(float x)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(x));
  public void Begin(){phase=1;}
  public void Cancel(){phase=countdown=0;}
  // Original40ed0 decrements once per callback, never by elapsed native ticks.
  public NativeAutoSceneSkipChange Tick(bool confirmationEnabled,bool dialogBusy=false,bool dialogAccepted=false)
  {
   switch(phase)
   {
    case 1:
     if(confirmationEnabled){phase=2;return new NativeAutoSceneSkipChange(ask:true);}
     countdown=4;phase=3;return default;
    case 2:
     if(dialogBusy)return default;
     if(!dialogAccepted){phase=0;return new NativeAutoSceneSkipChange(cancelled:true);}
     countdown=20;phase=3;return new NativeAutoSceneSkipChange(close:true);
    case 3:
     countdown--;float cover=F32(F32(countdown/-30f)+1.5f);
     bool execute=countdown<1;if(execute)phase=0;
     return new NativeAutoSceneSkipChange(execute:execute,coverValid:true,coverAlpha:cover);
    default:return default;
   }
  }
 }
}
