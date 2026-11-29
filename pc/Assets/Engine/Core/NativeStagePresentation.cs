using System;
namespace Moonlit.Core
{
 // Original 3bba0 presentation residual evaluation, after 3c970/97b80.
 // This is a display submission phase: it consumes no timeline ticks.
 public static class NativeStagePresentation
 {
  static float Weight(NativeTween t)
  {
   if(t==null||t.frames<=0)return 0;
   float remaining=Math.Max(0,4096+(-4096/t.frames)*t.frame)/4096f;
   if(remaining<=0)return 0;
   if(t.curve==16){float x=(1-remaining)*2;return 1-(float)(x<1?.5*Math.Pow(x,5):.5*(Math.Pow(x-2,5)+2));}
   return 1-NativeAnimation.Ease(1-remaining,0,1,1,t.curve);
  }
  public static void Apply(RuntimeState state)
  {
   if(state?.visibleLayers==null)return;
   foreach(var l in state.visibleLayers)
   {
    var r=l.nativeCapture;if(r==null)continue;
    NativeTween T(int p)=>l.tweens.Find(t=>t.property==p);
    if(r.Has(3)){var t=T(3);l.x=r.x*2f+(t==null?0:(t.start-t.target)*(t.curve==16?Math.Max(0,4096+(-4096/t.frames)*t.frame)/4096f:Weight(t)));}
    if(r.Has(4)){var t=T(4);l.y=r.y*1.5f+(t==null?0:(t.start-t.target)*Weight(t));}
    if(r.Has(5)){var t=T(5);r.alphaResidual=t==null?0:(t.start-t.target)*Weight(t);l.alpha=Math.Max(0,Math.Min(1,r.alpha+r.alphaResidual));}
    if(r.Has(8))l.rotation=(r.rotationCenti+(short)(int)(r.rotationResidualCenti*Weight(T(8))))/100f;
    if(r.Has(9))l.scaleX=(r.scaleMilliX+(r.scaleResidualX/.001f)*(r.scaleFromAnimation?1:Weight(T(9))))*.001f;
    if(r.Has(10))l.scaleY=(r.scaleMilliY+(r.scaleResidualY/.001f)*(r.scaleFromAnimation?1:Weight(T(10))))*.001f;
   }
  }
 }
}



