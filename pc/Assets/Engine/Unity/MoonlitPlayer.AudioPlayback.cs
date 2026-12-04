using System;
using System.Collections;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        int audioPlaybackGeneration;
        bool StoryVoiceIsPlaying(bool audibleOnly=false)
        {
            return channels.TryGetValue(-1,out var voice)&&voice.isPlaying&&(!audibleOnly||voice.volume>0);
        }

        void MoveOutgoingMusicSource()
        {
            var outgoing=machine.State.audio.FirstOrDefault(a=>a.channel==StoryMachine.NativeOutgoingMusicChannel);
            if(outgoing==null||!playing.TryGetValue(-2,out var key)||key!=outgoing.asset||!channels.TryGetValue(-2,out var current))return;
            if(channels.TryGetValue(StoryMachine.NativeOutgoingMusicChannel,out var previous)&&previous!=current)previous.Stop();
            channels.Remove(-2);playing.Remove(-2);channels[StoryMachine.NativeOutgoingMusicChannel]=current;playing[StoryMachine.NativeOutgoingMusicChannel]=key;
            if(previous!=null&&previous!=current)channels[-2]=previous;
        }
        IEnumerator SyncNativeAudio(RuntimeEvent ev)
        {
            if(machine==null||resources==null)yield break;
            int generation=++audioPlaybackGeneration;var owner=machine;var savedState=owner.State;
            MoveOutgoingMusicSource();
            foreach(var id in channels.Keys.ToArray())if(!savedState.audio.Any(a=>a.channel==id)){channels[id].Stop();playing.Remove(id);}
            foreach(var state in savedState.audio.ToArray())
            {
                string asset=state.asset;
                if(string.IsNullOrEmpty(asset)){if(channels.TryGetValue(state.channel,out var empty))empty.Stop();playing.Remove(state.channel);continue;}
                if(state.channel==-1)ObserveVoice(asset);
                if(state.finished){if(channels.TryGetValue(state.channel,out var ended))ended.Stop();playing.Remove(state.channel);continue;}
                bool retrigger=ev?.command!=null&&(ev.command.op=="VPLY"||ev.command.op=="VPL2")&&state.channel==-1;
                retrigger|=ev?.command?.op=="SEPL"&&state.channel==(int)Expression.Evaluate(ev.command.args[0],owner.Get);
                if(channels.TryGetValue(state.channel,out var source))
                {
                    source.volume=(float)state.CurrentVolume*NativeAudioVolume(state.channel);source.loop=state.loop;
                    if(playing.TryGetValue(state.channel,out var key)&&key==asset&&!retrigger)continue;
                }
                if(!resources.Has(asset)){Record("音声リソースがありません: "+asset);continue;}
                AudioClip clip=null;var routine=resources.Audio(asset,c=>clip=c);bool failed=false;
                try
                {
                    while(true)
                    {
                        object current=null;bool more=false;
                        try{more=routine.MoveNext();if(more)current=routine.Current;}catch(Exception ex){Record(ex.Message);failed=true;}
                        if(!more||failed)break;
                        yield return current;
                        if(generation!=audioPlaybackGeneration||machine!=owner||owner.State!=savedState)yield break;
                    }
                }
                finally{(routine as IDisposable)?.Dispose();}
                // A load may have been superseded while UnityWebRequest was pending.
                if(generation!=audioPlaybackGeneration||machine!=owner||owner.State!=savedState)yield break;
                if(clip==null||!savedState.audio.Contains(state)||state.asset!=asset||state.finished)continue;
                if(!channels.TryGetValue(state.channel,out source)){source=gameObject.AddComponent<AudioSource>();source.playOnAwake=false;channels.Add(state.channel,source);}
                source.Stop();source.clip=clip;source.loop=state.loop;source.volume=(float)state.CurrentVolume*NativeAudioVolume(state.channel);
                // Set the restored sample before Play, so no sample from the beginning leaks.
                if(!NativeAudioSamplePosition.CanStart(state.sample,clip.samples))
                {
                    // Original stream rejects invalid starts, including negative
                    // signed069. Do not turn a failed request into audible audio.
                    state.finished=true;playing.Remove(state.channel);continue;
                }
                source.timeSamples=state.sample;source.Play();playing[state.channel]=asset;
            }
            resources.TrimAudio(new System.Collections.Generic.HashSet<string>(GetComponents<AudioSource>().Where(s=>s.isPlaying&&s.clip!=null).Select(s=>s.clip.name)));
        }
        IEnumerator WaitNativeAudioEvent(RuntimeEvent ev)
        {
            // MFAD's blocking flag is explicit; other audio commands remain asynchronous.
            if(ev.command?.op!="MFAD"||ev.seconds<=0)yield break;
            double left=ev.seconds;
            while(left>0)
            {
                if(Fast){machine.SettleNativeAudioFades();TickRuntimeAudio();yield break;}
                if(!menuOpen&&!backlog)left-=Time.unscaledDeltaTime;
                yield return null;
            }
        }
        void StopNativeAudioPlayback()
        {
            audioPlaybackGeneration++;StopConfigTest();foreach(var source in channels.Values)source.Stop();playing.Clear();StopNativeMovie();
        }
    }
}
