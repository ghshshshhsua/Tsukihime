using System;
using System.Linq;
namespace Moonlit.Core
{
 public sealed partial class StoryMachine
 {
  // Only reached after068 and same-loop no-op interceptors. The original6a340
  // uses9cbf0 for duration>=2, otherwise9caa0+9cd40. Both reset old gain state.
  RuntimeEvent PlayNativeEffect(Command command)
  {
   var audio=Channel((short)(int)N(command,0)%20);
   int duration=(short)(int)Option(command,"001",0);
   if(command.args.Any(a=>a.StartsWith("`001:",StringComparison.Ordinal))&&audio.stopAfterFade)duration+=1000;
   int target=Math.Max(0,Math.Min(100,(int)(short)(int)Option(command,"017",100)));
   bool actorTagged=command.args.Any(a=>a.StartsWith("`070:",StringComparison.Ordinal));
   audio.nativeActorClassification=actorTagged?unchecked((sbyte)(int)Option(command,"070",0)):0;
   if(actorTagged&&!NativeActorAudio.Enabled(State,audio.nativeActorClassification))target=0;
   audio.asset=A(command,2).ToUpperInvariant();audio.loop=N(command,1)!=0;audio.sample=0;audio.finished=false;audio.stopAfterFade=false;
   float rate=duration<2?100f:((target*1000f)/60f)/duration;
   SetNativeAudioGain(audio,duration<2?target:0,target,rate);
   audio.nativeScriptVolume=target;
   // Original00900 returns1291 for these source names,6a340 converts to-1.
   // Immediate playback stops the previous handle then submits invalid ID0.
   // Keep request metadata (including loop guard) but expose no playable asset.
   if(IsNativeUnmappedAudio(audio.asset)){audio.asset=null;audio.finished=true;}
   return RuntimeEvent.Of(EventKind.Audio,command);
  }
 }
}
