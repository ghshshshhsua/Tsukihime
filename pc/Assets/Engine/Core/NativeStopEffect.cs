using System.Linq;
namespace Moonlit.Core
{
 public sealed partial class StoryMachine
 {
  // Original77790 SESP resets requested/loop resources and the deferred task,
  // retaining stored SE volume/loop metadata. Negative remainder means all20.
  RuntimeEvent StopNativeEffect(Command command)
  {
   int channel=(short)(int)N(command,0)%20;
   for(int i=0;i<20;i++)if(channel<0||i==channel)
   {
    State.nativeDelayedAudio.tasks[i]=new NativeDelayedAudioTask{pan=-1};
    if(!NativeScriptScanning){State.audio.RemoveAll(a=>a.channel==i);nativeDelayedAudioActions.Add(new NativeDelayedAudioAction(i,"stop"));}
   }
   State.nativeScanAudioMetadata.unresolvedDelayedAudio=State.nativeDelayedAudio.tasks.Any(t=>t.kind!=0);
   return RuntimeEvent.Of(EventKind.Audio,command);
  }
 }
}
