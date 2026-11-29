using System;
namespace Moonlit.Core
{
 public sealed partial class StoryMachine
 {
  //97b80's crop pairs are mask-driven, including hold-only keys. It selects
  // saved/pending coordinates when that resource exists and the raw live rect
  // differs. Ordinary ActiveTrack filtering loses this synchronization.
  void NormalizeNativeAutoScanCropTracks(Layer pending,Layer live,NativeAnimationData animation)
  {
   if(animation.keys.Length==0||animation.keys[0].values[0]>0)return;
   bool saved=nativeScanBeforePending!=null&&!string.IsNullOrEmpty(nativeScanBeforePending.asset)&&imageInfo.TryGetValue(nativeScanBeforePending.asset,out var image)&&image.nativeIndex>=0;
   var basis=saved?nativeScanBeforePending:nativeScanBeforeLive;if(basis==null)return;
   foreach(int p in new[]{11,12,13,14})
   {
    long mask=p==11||p==13?0x10000080:0x4000400;
    if((animation.propertyMask&mask)==0)continue;
    float value=NativeAnimation.Sample(animation,0,(short)(int)Property(basis,p),p);
    Property(live,p,value);if(saved)Property(pending,p,value);
   }
  }
  // Original9a270 captures raw alpha+bc, and leaves both fields intact. The
  // scan adapter already exposes raw destination values for other scalar fields.
  RuntimeEvent CaptureNativeAutoScanAnimation(Command c)
  {
   if(!NativeScriptScanning)throw new InvalidOperationException("Native scan capture requires the dedicated scan context");
   int slot=(int)N(c,0),id=(int)N(c,1),row=(int)N(c,2);
   if((uint)slot>=40||id<=0)return RuntimeEvent.Of(EventKind.Continue,c);
   var live=NativeLiveLayer(slot);
   if(live==null)return Diagnostic(c,"Native scan capture requires the retained raw live record");
   // The ordinary host model stores effective interpolation floats, not the
   // original short raw scale plus fractional residual. Do not infer those raw
   // integers from an already-advancing animation at an arbitrary saved clock.
   if(live.animation>0&&live.animationFrame!=0&&ResolveAnimation(live.animation)!=null&&(live.nativeCapture==null||!live.nativeCapture.Has(8)||!live.nativeCapture.Has(9)||!live.nativeCapture.Has(10)))
    return Diagnostic(c,"Native scan capture cannot recover an advancing retained raw animation record");
   // Frame0/current-package native centers use integer centidegrees and signed
   // short scale millis. Recover their unique float encoding; a truncating
   // degrees→centidegrees roundtrip loses one unit for actual STMA89 (6584).
   if(!TryNativeScanRawInteger(live,8,live.rotation,100,-200000,200000,out int rotation)||
      !TryNativeScanRawInteger(live,9,live.scaleX,1000,short.MinValue,short.MaxValue,out int scaleX)||
      !TryNativeScanRawInteger(live,10,live.scaleY,1000,short.MinValue,short.MaxValue,out int scaleY))
    return Diagnostic(c,"Native scan capture raw integer provenance is outside the proved current-package range");
   if(!nativeScanAlphaResidual.TryGetValue(slot,out float residual))
    return Diagnostic(c,"Native scan capture requires a proved retained alpha residual origin");
   double previousAlpha=live.alpha;
   try
   {
    live.alpha=(float)live.alpha+residual;
    if(!CaptureAnimationKey(slot,id,row))return Diagnostic(c,"Original animation capture key is absent");
    var values=State.animationOverrides.Find(a=>a.id==id).keys[row].values;values[8]=rotation;values[9]=scaleX;values[10]=scaleY;
   }
   finally{live.alpha=previousAlpha;}
   return RuntimeEvent.Of(EventKind.Continue,c);
  }
  static bool TryNativeScanRawInteger(Layer layer,int p,double value,int units,int minimum,int maximum,out int raw)
  {
   if(layer.nativeCapture!=null&&layer.nativeCapture.Has(p)){raw=p==8?layer.nativeCapture.rotationCenti:p==9?layer.nativeCapture.scaleMilliX:layer.nativeCapture.scaleMilliY;return true;}
   raw=0;double scaled=(double)(float)value*units;
   if(double.IsNaN(scaled)||double.IsInfinity(scaled))return false;
   double nearest=Math.Round(scaled,MidpointRounding.AwayFromZero);
   if(nearest<minimum||nearest>maximum)return false;
   raw=(int)nearest;
   // Accept only the exact Single encoding of that native integer/unit value,
   // rather than an arbitrary near-integer effective tween value.
   return BitConverter.SingleToInt32Bits((float)raw/units)==BitConverter.SingleToInt32Bits((float)value);
  }
 }
}
