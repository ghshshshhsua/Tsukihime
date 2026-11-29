using System;
using System.Linq;
namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        void FadeAudio(AudioChannel audio,double target,double milliseconds,bool stop=false)
        {
            var current=audio.CurrentVolume;audio.nativeFade=false;audio.fadeStart=current;audio.volume=target;audio.fadeFrame=0;
            audio.fadeFrames=Math.Max(0,(int)(milliseconds*60/1000));audio.stopAfterFade=stop;
            if(stop&&audio.fadeFrames==0)State.audio.Remove(audio);
        }
        void TickAudioFades(int frames)
        {
            foreach(var audio in State.audio.ToArray())
            {
                if(TickNativeAudioGain(audio,frames))continue;
                if(audio.fadeFrames<=0)continue;
                audio.fadeFrame=Math.Min(audio.fadeFrames,audio.fadeFrame+Math.Max(0,frames));
                if(audio.fadeFrame<audio.fadeFrames)continue;
                audio.fadeFrames=audio.fadeFrame=0;
                if(audio.stopAfterFade)State.audio.Remove(audio);
            }
        }
    }
}
