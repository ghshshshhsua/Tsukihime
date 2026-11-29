using System.Collections;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditGalleryMovieMusicReturn()
        {
            var priorMachine=machine;channels.TryGetValue(-2,out var priorCurrent);channels.TryGetValue(-3,out var priorOutgoing);
            playing.TryGetValue(-2,out var priorCurrentKey);playing.TryGetValue(-3,out var priorOutgoingKey);
            bool titleWasPlaying=titleMusic!=null&&titleMusic.isPlaying;if(titleWasPlaying)titleMusic.Pause();
            bool galleryWasPlaying=galleryMusic!=null&&galleryMusic.isPlaying;if(galleryWasPlaying)galleryMusic.Pause();
            var priorCue=galleryMovieCue;var made=new System.Collections.Generic.List<AudioSource>();var clips=new System.Collections.Generic.List<AudioClip>();
            AudioSource Source(string key,float gain)
            {
                var source=gameObject.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=false;source.volume=gain;
                source.clip=AudioClip.Create(key,480000,1,48000,false);clips.Add(source.clip);made.Add(source);source.Play();return source;
            }
            try
            {
                machine=new StoryMachine(chapter);machine.State.audio.Clear();
                var state=new AudioChannel{channel=-2,asset="BGM:99",volume=.27,nativeScriptVolume=27};
                machine.State.audio.Add(state);machine.State.audio.Add(new AudioChannel{channel=-3,asset="BGM:98",volume=.15,stopAfterFade=true});
                var current=Source("BGM:99",.27f);var outgoing=Source("BGM:98",.15f);channels[-2]=current;channels[-3]=outgoing;playing[-2]="BGM:99";playing[-3]="BGM:98";
                yield return null;CaptureGalleryMovieMusic();
                UiCheck("Gallery return captures only current logical music ID",galleryMoviePreviousId==99&&galleryMoviePrevious==current&&galleryMoviePreviousWasStory);
                galleryMovieCue=Source("BGM:2",NativeAudioVolume(-2));yield return null;RestoreGalleryMovieMusic(true);
                UiCheck("Gallery return restores master gain and loop instead of old script gain",current.isPlaying&&Mathf.Approximately(current.volume,NativeAudioVolume(-2))&&current.loop&&state.CurrentVolume==1&&state.loop&&state.nativeScriptVolume==27);
                UiCheck("Gallery return removes outgoing music state and source",!outgoing.isPlaying&&!machine.State.audio.Any(a=>a.channel==-3)&&!playing.ContainsKey(-3)&&!galleryMovieCue.isPlaying);
                state.asset="BGM:2";state.nativeScriptVolume=41;current.Stop();current.clip=AudioClip.Create("BGM:2",480000,1,48000,false);clips.Add(current.clip);current.Play();yield return null;
                CaptureGalleryMovieMusic();galleryMovieCue=Source("BGM:2",NativeAudioVolume(-2));var continuing=galleryMovieCue;continuing.timeSamples=48000;yield return null;int sample=continuing.timeSamples;
                RestoreGalleryMovieMusic(true);
                UiCheck("Gallery same BGM2 keeps physical source and sample cursor",channels[-2]==continuing&&continuing.isPlaying&&continuing.timeSamples>=sample&&continuing.timeSamples>24000&&!current.isPlaying);
                UiCheck("Gallery same BGM2 keeps script cache and updates device state",state.nativeScriptVolume==41&&state.CurrentVolume==1&&state.loop&&state.sample>=sample&&playing[-2]=="BGM:2");
                channels[-2].Stop();CaptureGalleryMovieMusic();galleryMovieCue=Source("BGM:2",1);yield return null;RestoreGalleryMovieMusic(true);
                UiCheck("Gallery absent prior BGM stops opening cue",!galleryMovieCue.isPlaying&&galleryMoviePreviousId==-1);
            }
            finally
            {
                foreach(var source in made){source.Stop();Destroy(source);}foreach(var clip in clips)Destroy(clip);
                galleryMovieCue=priorCue;machine=priorMachine;
                if(priorCurrent!=null)channels[-2]=priorCurrent;else channels.Remove(-2);
                if(priorOutgoing!=null)channels[-3]=priorOutgoing;else channels.Remove(-3);
                if(priorCurrentKey!=null)playing[-2]=priorCurrentKey;else playing.Remove(-2);
                if(priorOutgoingKey!=null)playing[-3]=priorOutgoingKey;else playing.Remove(-3);
                if(titleWasPlaying)titleMusic.UnPause();if(galleryWasPlaying)galleryMusic.UnPause();
                galleryMoviePriorMusic.Clear();galleryMoviePriorVolumes.Clear();galleryMoviePrevious=null;galleryMoviePreviousMachine=null;galleryMoviePreviousId=-1;galleryMoviePreviousWasStory=false;
            }
        }
    }
}
