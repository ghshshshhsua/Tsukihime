using System;
using System.Collections.Generic;
namespace Moonlit.Core
{
 // Sole normal-command entry for both request metadata and native delayed jobs.
 public static class NativeAudioRequestAdapter
 {
  public static bool BeforeNormalCommand(RuntimeState state,Command command,Func<string,double> get,Func<string,bool> hasAsset,ref NativeScanAudioMetadata requests,ref NativeDelayedAudioState delayed,List<NativeDelayedAudioAction> output)
  {
   if(requests==null)requests=NativeScanAudioMetadata.Import(state);
   // A missing new save field is unknown, not evidence that no job existed.
   if(delayed==null){delayed=new NativeDelayedAudioState();requests.format=0;}
   if(NativeDelayedAudio.TryExecute(state,requests,delayed,command,get,hasAsset,output))return true;
   // Original6a340 writes requested resource, then returns before options/device
   // changes only for raw signed-short loop==1, same last-loop resource,
   // stored loop==1 and positive stored script volume. Delayed068 has already
   // been intercepted above and must not enter this branch.
   if(command.op=="SEPL"&&requests.format==1)
   {
    int channel=(short)(int)Expression.Evaluate(command.args[0],get)%20;
    int loop=command.args.Length>1&&!string.IsNullOrEmpty(command.args[1])?(short)(int)Expression.Evaluate(command.args[1],get):0;
    string key=command.args.Length>2?command.args[2].ToUpperInvariant():"";string asset=hasAsset(key)?key:null;
    var previous=requests.se[channel];
    if(loop==1&&previous.loop==1&&previous.volume>0&&string.Equals(previous.lastLoopAsset,asset,StringComparison.Ordinal))
    {
     // Actor-tag/volume/fade options occur after the original early return;
     // do not run the ordinary observer, which deliberately rejects unsupported
     // actor-tag branches, for this already-proved no-device path.
     requests=requests.Copy();requests.se[channel].requestedAsset=asset;return true;
    }
   }
   bool sceneEnd=command.op=="END_"||command.op=="RTM_"||command.op=="RTMN";
   // Capture the original146e64d bit before ObserveNormal consumes it. Carry
   // preserves both live BGM devices even if MFAD has cleared requested music.
   bool preserveMusic=command.op=="RTMN"||requests.preserveMusicOnEnd;
   if(NativeScanAudioSession.IsTrackedCommand(command.op))requests=NativeScanAudioSession.ObserveNormal(state,command,get,hasAsset,requests);
   if(sceneEnd)
   {
    NativeDelayedAudio.Clear(requests,delayed);
    var removed=new HashSet<int>();
    foreach(var audio in state.audio)if(!preserveMusic||audio.channel>=-1)removed.Add(audio.channel);
    state.audio.RemoveAll(audio=>removed.Contains(audio.channel));
    foreach(int channel in removed)output?.Add(new NativeDelayedAudioAction(channel,"stop"));
   }
   return false;
  }
  public static void TickBeforeAudioGains(RuntimeState state,NativeScanAudioMetadata requests,NativeDelayedAudioState delayed,int frames,int originalGate,List<NativeDelayedAudioAction> output)
  {
   if(requests==null||delayed==null)return;
   NativeDelayedAudio.Tick(state,requests,delayed,frames,originalGate,output);
  }
 }
}
