using System;
namespace Moonlit.Core
{
 public sealed class NativeScanNoticeState {public int type,phase;public float progress;}
 public static class NativeScanNotice
 {
  public static bool Ready(NativeScanNoticeState s)=>s==null||s.phase==0;
  public static void Start(NativeScanNoticeState s,int type){if(type>0){s.type=Math.Min(type,3);s.phase=1;s.progress=0;}else{s.phase=0;s.progress=0;}}
  public static void Expedite(NativeScanNoticeState s){if(s!=null&&s.phase==1&&s.progress>=1)s.progress=3;}
  // Original3c970 notice branch. Native frame0 still advances one step; there
  // is no elapsed-time catch-up on the displayRate>=2 branch.
  public static void Tick(NativeScanNoticeState s,int nativeFrames,int displayRate=1)
  {
   if(s==null)return;float step=displayRate<2?(nativeFrames==0?1:nativeFrames)*.04f:.1f;
   if(s.phase==2){s.progress-=step;if(s.progress<0){s.phase=0;s.progress=0;}}
   else if(s.phase==1){s.progress+=step;if(s.progress>3){s.phase=2;s.progress=1;}}
   else s.progress=0;
  }
 }
 public sealed class NativeAutoScanCoverState {public bool active;public float alpha;}
 public readonly struct NativeAutoScanCoverFrame
 {
  public readonly bool draw;public readonly float alpha;
  public NativeAutoScanCoverFrame(bool draw,float alpha){this.draw=draw;this.alpha=alpha;}
 }
 public static class NativeAutoScanCover
 {
  public static void Request(NativeAutoScanCoverState s,float alpha){s.active=true;s.alpha=alpha;}
  // Original3ef20 draws the pre-decrement alpha, then advances once per actual
  // draw callback. Root must apply this returned frame rather than s.alpha.
  public static NativeAutoScanCoverFrame DrawAndAdvance(NativeAutoScanCoverState s)
  {
   if(s==null||!s.active)return default;float alpha=Math.Min(s.alpha,1);bool draw=alpha>0;s.alpha-=.04f;if(s.alpha<=0){s.alpha=0;s.active=false;}return new NativeAutoScanCoverFrame(draw,draw?alpha:0);
  }
 }
}
