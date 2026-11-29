using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        public bool NativeScriptScanning {get;set;}
        readonly List<NativeDelayedAudioAction> nativeDelayedAudioActions=new List<NativeDelayedAudioAction>();
        bool HasNativeAudioAsset(string key)=>chapter.media.Any(m=>m.kind=="audio"&&string.Equals(m.key,key,StringComparison.OrdinalIgnoreCase));
        public bool IsNativeUnmappedAudio(string key)=>chapter.nativeUnmappedAudio!=null&&chapter.nativeUnmappedAudio.Any(name=>string.Equals(name,key,StringComparison.OrdinalIgnoreCase));
        public NativeDelayedAudioAction[] TakeNativeDelayedAudioActions()
        {
            var result=nativeDelayedAudioActions.ToArray();nativeDelayedAudioActions.Clear();return result;
        }
        // Original9b7f0 invokes the delayed task queue before device gain updates.
        // Unity calls this separately from the visually paused story timeline.
        public void TickNativeAudioDisplay(int frames,int originalGate=0)
        {
            if(NativeScriptScanning)return;
            NativeAudioRequestAdapter.TickBeforeAudioGains(State,State.nativeScanAudioMetadata,State.nativeDelayedAudio,frames,originalGate,nativeDelayedAudioActions);
            TickAudioFades(frames);
        }
    }
}
