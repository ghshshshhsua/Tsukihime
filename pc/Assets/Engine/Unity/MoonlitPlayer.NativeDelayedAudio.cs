using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  bool nativeAudioAuditManual;
  void TickNativeAudioHostDisplay(bool frozen)
  {
   if(frozen||nativeAudioAuditManual||machine==null||NativeTitleSurface)return;
   int frames=NativeStraDisplayClock.FromNanoseconds((long)(UnityEngine.Time.unscaledDeltaTime*1000000000.0));
   SyncNativeActorAudioSettings();machine.TickNativeAudioDisplay(frames,0);
   var actions=machine.TakeNativeDelayedAudioActions();
   if(actions.Length>0)StartCoroutine(SyncNativeDelayedAudioActions(actions));
   else TickRuntimeAudio();
  }
  // Root calls after each ordinary Step/tick batch. Never call inside synchronous
  // native script scan: its eligibility already requires no outstanding task kind.
  IEnumerator SyncNativeDelayedAudioActions(IReadOnlyList<NativeDelayedAudioAction> actions)
  {
   if(machine==null||actions==null||actions.Count==0)yield break;
   bool synchronize=false;
   foreach(var action in actions)
   {
    if(action.kind!="play"&&action.kind!="stop")continue;
    if(channels.TryGetValue(action.channel,out var source))source.Stop();
    playing.Remove(action.channel);synchronize=true;
   }
   TickRuntimeAudio();
   // Existing generation guard cancels superseded loads; clearing playing keys
   // forces same-resource play actions to restart at the Core's sample0.
   if(synchronize)yield return SyncNativeAudio(null);
  }
 }
}
