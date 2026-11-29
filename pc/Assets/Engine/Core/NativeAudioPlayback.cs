using System;
using System.Linq;
namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        // The original has two alternating BGM device slots. -3 is the outgoing slot
        // in the portable state; script-addressable current BGM remains -2.
        public const int NativeOutgoingMusicChannel=-3;
        public bool NativeAudioSkipping {get;set;}
        static void SetNativeAudioGain(AudioChannel audio,float current,float target,float step)
        {
            audio.nativeFade=true;audio.nativeVolume=current;audio.nativeTarget=target;audio.nativeStep=step;
            audio.volume=target*.01;audio.fadeFrames=audio.fadeFrame=0;
        }
        bool TickNativeAudioGain(AudioChannel audio,int frames)
        {
            if(!audio.nativeFade)return false;
            if(frames>0&&audio.nativeVolume!=audio.nativeTarget)
            {
                // 0x9b7f0 applies rate * elapsedFrames in one float operation.
                float step=(audio.nativeStep>0?audio.nativeStep:.2f)*frames;
                float distance=audio.nativeTarget-audio.nativeVolume;
                if(step<=Math.Abs(distance))audio.nativeVolume+=distance>=0?step:-step;
                else audio.nativeVolume=audio.nativeTarget;
            }
            if(audio.stopAfterFade&&audio.nativeVolume<=0)State.audio.Remove(audio);
            return true;
        }
        RuntimeEvent PlayNativeMusic(Command c)
        {
            int id=(short)(int)N(c,0);var current=State.audio.Find(a=>a.channel==-2);
            if(id<0){foreach(var a in State.audio.Where(a=>a.channel<=-2).ToArray())State.audio.Remove(a);return RuntimeEvent.Of(EventKind.Audio,c);}
            string key="BGM:"+id;float volume=(short)(int)Option(c,"017",100);
            // 0x649e0 tests 0x9c460 before loop/volume/fade/device changes.
            if(current!=null&&current.asset==key&&!current.stopAfterFade){current.nativeScriptVolume=(int)volume;return RuntimeEvent.Of(EventKind.Audio,c);}
            int milliseconds=(short)(int)Option(c,"001",0),outMilliseconds=(short)(int)Option(c,"011",0);
            foreach(var a in State.audio.Where(a=>a.channel==NativeOutgoingMusicChannel).ToArray())State.audio.Remove(a);
            if(current!=null)
            {
                if(NativeAudioSkipping)State.audio.Remove(current);
                else
                {
                    float rate=milliseconds==0?BitConverter.Int32BitsToSingle(0x43d05555):1666.6666f/(outMilliseconds!=0?outMilliseconds:milliseconds);
                    current.channel=NativeOutgoingMusicChannel;current.stopAfterFade=true;
                    SetNativeAudioGain(current,(float)(current.CurrentVolume*100),0,rate);
                }
            }
            var music=Channel(-2);music.asset=key;music.loop=(short)(int)Option(c,"049",1)!=0;music.sample=(int)Option(c,"069",0); // Original649e0 full-int54aa0 → stream sample offset (ee200/11deb8/1206b8).
            music.finished=false;music.stopAfterFade=false;
            music.nativeScriptVolume=(int)volume;
            if(milliseconds==0||NativeAudioSkipping)SetNativeAudioGain(music,volume,volume,0);
            else SetNativeAudioGain(music,0,volume,1666.6666f/milliseconds);
            return RuntimeEvent.Of(EventKind.Audio,c);
        }
        RuntimeEvent FadeNativeMusic(Command c)
        {
            int milliseconds=(short)(int)Option(c,"001",0);var music=State.audio.Find(a=>a.channel==-2);
            if(music!=null)
            {
                if(milliseconds<1||NativeAudioSkipping)State.audio.Remove(music);
                else
                {
                    music.stopAfterFade=true;
                    // 0x64fa0 uses last script volume, not the instantaneous gain.
                    float scriptVolume=music.nativeFade?music.nativeScriptVolume:(float)(music.volume*100);
                    float rate=(scriptVolume*1000f/60f)/milliseconds;
                    SetNativeAudioGain(music,(float)(music.CurrentVolume*100),0,rate);
                }
            }
            // 0x64fa0 waits by signed short milliseconds / 16; `011:0 disables it.
            int frames=(short)(milliseconds/16);
            double wait=Option(c,"011",1)==0?0:Math.Max(0,frames)/60.0;
            return RuntimeEvent.Of(EventKind.Audio,c,seconds:wait);
        }
        RuntimeEvent VolumeNativeMusic(Command c)
        {
            int milliseconds=(short)(int)Option(c,"001",0),target=(short)(int)Option(c,"017",0);
            var music=State.audio.Find(a=>a.channel==-2);
            if(music!=null)
            {
                int previous=music.nativeFade?music.nativeScriptVolume:(int)(music.volume*100);
                float step=((float)Math.Abs(target-previous)*1000f/60f)/Math.Max(1,milliseconds);
                music.nativeScriptVolume=target;
                float audible=(float)(music.CurrentVolume*100);
                SetNativeAudioGain(music,NativeAudioSkipping?target:audible,target,step);
            }
            return RuntimeEvent.Of(EventKind.Audio,c);
        }
        public void SettleNativeAudioFades()
        {
            foreach(var audio in State.audio.ToArray())
            {
                if(audio.stopAfterFade){State.audio.Remove(audio);continue;}
                if(audio.nativeFade)audio.nativeVolume=audio.nativeTarget;
                audio.fadeFrames=audio.fadeFrame=0;
            }
        }
        public RuntimeEvent StartNativeMovieTitleMusic()=>PlayNativeMusic(new Command{op="MPLY",args=new[]{"2","`017:100","`049:1"},source="Original movie 4 phase 4 / 0x408d8"});
    }
}
