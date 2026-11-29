using System;
namespace Moonlit.Core
{
 public sealed partial class StoryMachine
 {
  // Original97b80 always samples each mask-enabled pair, including hold keys.
  // A pending resource supplies the current baseline and receives the result;
  // without that resource only the retained live record is touched.
  void SampleOrdinaryNativeCrop(Layer live,NativeAnimationData animation,float time)
  {
   if(animation.keys.Length==0||time<animation.keys[0].values[0])return;
   var pending=State.layers.Find(l=>l.slot==live.slot);
   bool saved=pending!=null&&!string.IsNullOrEmpty(pending.asset)&&imageInfo.TryGetValue(pending.asset,out var image)&&image.nativeIndex>=0;
   foreach(int p in new[]{11,12,13,14})
   {
    if((animation.propertyMask&AnimationMask(p))==0)continue;
    float baseline=Property(saved?pending:live,p);
    float value=NativeAnimation.Sample(animation,time,(short)(int)baseline,p);
    Property(live,p,value);if(saved)Property(pending,p,value);
   }
  }
 }
}
