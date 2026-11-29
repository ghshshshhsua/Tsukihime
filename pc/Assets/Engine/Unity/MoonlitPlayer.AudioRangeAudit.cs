using System;
using System.Collections;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditNativeAudioRange(Action<string,bool,string> check)
        {
            StopAudio();AudioClip clip=null;yield return resources.Audio("BGM:8",c=>clip=c);
            check("Audio range: original stream decoded length",clip!=null&&clip.samples==4952520&&clip.frequency==48000,"Original Opus header plus WAV frame count");
            if(clip==null)yield break;
            foreach(int offset in new[]{-1,int.MinValue,clip.samples,clip.samples+1,int.MaxValue})
            {
                StopAudio();machine.State.audio.Clear();machine.State.audio.Add(new AudioChannel{channel=-2,asset="BGM:8",sample=offset,loop=true});
                yield return SyncNativeAudio(null);
                check("Audio range: invalid069 stays silent "+offset,machine.State.audio.Single().finished&&!channels[-2].isPlaying&&!playing.ContainsKey(-2),"original1206b8 rejects, rather than clamps");
            }
            StopAudio();machine.State.audio.Clear();machine.State.audio.Add(new AudioChannel{channel=-2,asset="BGM:8",sample=clip.samples-4800,loop=true});
            yield return SyncNativeAudio(null);float until=Time.realtimeSinceStartup+2;
            while(Time.realtimeSinceStartup<until&&channels[-2].timeSamples>=clip.samples-4800)yield return null;
            TickNativeAudioDeviceState();
            check("Audio range: actual device loops to beginning",channels[-2].isPlaying&&channels[-2].timeSamples<48000&&machine.State.audio.Single().sample<48000&&!machine.State.audio.Single().finished,"actual AudioSource wrap; not a simulated cursor");
            StopAudio();machine.State.audio.Clear();
            string voice="A00_01_00_0000_0";
            // Use a known voice/effect fixture selected by the real chapter catalog.
            AudioClip oneShot=null;yield return resources.Audio(voice,c=>oneShot=c);
            if(oneShot!=null)
            {
                machine.State.audio.Add(new AudioChannel{channel=-1,asset=voice,sample=Math.Max(0,oneShot.samples-oneShot.frequency/10)});
                yield return SyncNativeAudio(null);until=Time.realtimeSinceStartup+2;
                while(channels[-1].isPlaying&&Time.realtimeSinceStartup<until)yield return null;
                TickNativeAudioDeviceState();check("Audio device: voice completion enters portable state",machine.State.audio.Single().finished&&!channels[-1].isPlaying,"read actual decoder completion");
            }
            else check("Audio device: voice fixture available",false,voice);
            StopAudio();machine.State.audio.Clear();
            AudioClip effect=null;yield return resources.Audio("MOON_SE03001",c=>effect=c);
            if(effect!=null)
            {
                machine.State.audio.Add(new AudioChannel{channel=0,asset="MOON_SE03001",sample=Math.Max(0,effect.samples-effect.frequency/10)});
                yield return SyncNativeAudio(null);until=Time.realtimeSinceStartup+2;
                while(channels[0].isPlaying&&Time.realtimeSinceStartup<until)yield return null;
                TickNativeAudioDeviceState();check("Audio device: SE completion enters portable state",machine.State.audio.Single().finished&&!channels[0].isPlaying,"read actual decoder completion");
            }
            else check("Audio device: SE fixture available",false,"MOON_SE03001");
            StopAudio();machine.State.audio.Clear();
        }
    }
}
