using System.Linq;
using Moonlit.Core;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        void TickNativeAudioDeviceState()
        {
            if(machine==null)return;
            foreach(var pair in channels)
            {
                var source=pair.Value;
                if(source==null||source.clip==null||!playing.TryGetValue(pair.Key,out var asset))continue;
                var state=machine.State.audio.FirstOrDefault(a=>a.channel==pair.Key&&a.asset==asset);
                if(state==null||state.finished)continue;
                // Read the actual decoder/device cursor. Simulation time, menu
                // time and script fast-forward never synthesize audio samples.
                machine.UpdateAudioPosition(pair.Key,source.timeSamples,!source.isPlaying&&!source.loop);
            }
        }
    }
}
