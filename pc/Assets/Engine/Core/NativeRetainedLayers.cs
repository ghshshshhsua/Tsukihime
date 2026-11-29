using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
 public sealed partial class StoryMachine
 {
  // Original3c550 owns40 permanent records; rendering/resource presence does
  // not gate97b80/9a270. Allocate a known-initialized unloaded record lazily.
  Layer NativeLiveLayer(int slot)
  {
   var visible=State.visibleLayers.Find(l=>l.slot==slot);if(visible!=null)return visible;
   if((uint)slot>=40||State.nativeRetainedLayerFormat!=1||State.nativeRetainedLayers==null)return null;
   var retained=State.nativeRetainedLayers.Find(l=>l.slot==slot);if(retained!=null)return retained;
   retained=new Layer{slot=slot,asset=null,x=0,y=0,alpha=1,scaleX=1,scaleY=1,priority=0};
   State.nativeRetainedLayers.Add(retained);
   if(NativeScriptScanning)nativeScanAlphaResidual[slot]=0;
   return retained;
  }
  IEnumerable<Layer> NativeLiveLayers()=>State.visibleLayers.Concat((State.nativeRetainedLayerFormat==1?(State.nativeRetainedLayers??Enumerable.Empty<Layer>()):Enumerable.Empty<Layer>()).Where(r=>!State.visibleLayers.Any(l=>l.slot==r.slot)));
  void ReplaceNativeLiveLayer(Layer previous,Layer next)
  {
   int index=State.visibleLayers.IndexOf(previous);if(index>=0)State.visibleLayers[index]=next;
   else if(State.nativeRetainedLayers!=null){index=State.nativeRetainedLayers.IndexOf(previous);if(index>=0)State.nativeRetainedLayers[index]=next;}
  }
  void ResetNativeRetainedImage(Command c,int slot)
  {
   if(c.args.Length<2||string.IsNullOrEmpty(c.args[1]))return;
   var raw=NativeLiveLayer(slot);if(raw?.nativeCapture!=null)raw.nativeCapture.alphaResidual=0;
   // Original32930 resets the permanent record for loaded and unloaded slots.
   // It clears position/alpha deltas, but retains rotation and scale counters.
   if(raw==null)return;
   if(c.op=="STCH"){raw.rotation=0;var rotationRaw=CaptureState(raw);rotationRaw.rotationCenti=rotationRaw.rotationResidualCenti=0;rotationRaw.known|=1<<8;}
   raw.animation=raw.animationFrame=raw.animationOption=0;raw.animationPaused=false;
   raw.tweens.RemoveAll(t=>t.property==3||t.property==4||t.property==5);raw.cropTween=null;
   if(raw.nativeCapture!=null){var r=raw.nativeCapture;if(r.Has(3))raw.x=r.x*2f;if(r.Has(4))raw.y=r.y*1.5f;if(r.Has(5))raw.alpha=r.alpha;}raw.shakePosition=raw.shakeOther=null;
   raw.brightness=raw.contrast=1;raw.filter=0;NativeStra.ResetLive(raw.nativeStra);
  }
  void RetainNativeUnloadedLayers(List<Layer> next)
  {
   if(State.nativeRetainedLayerFormat!=1||State.nativeRetainedLayers==null)return;
   foreach(var old in State.visibleLayers)
   {
    if(next.Any(l=>l.slot==old.slot))continue;
    var retained=old.Copy();retained.asset=null;
    State.nativeRetainedLayers.RemoveAll(l=>l.slot==old.slot);State.nativeRetainedLayers.Add(retained);
   }
   State.nativeRetainedLayers.RemoveAll(r=>next.Any(l=>l.slot==r.slot));
  }
 }
}

