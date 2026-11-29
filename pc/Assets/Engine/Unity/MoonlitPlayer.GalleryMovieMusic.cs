using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        AudioSource galleryMoviePrevious;int galleryMoviePreviousId=-1;bool galleryMoviePreviousWasStory;
        StoryMachine galleryMoviePreviousMachine;
        int GalleryMovieSourceId(AudioSource source)
        {
            string name=source?.clip?.name;
            return name!=null&&name.StartsWith("BGM:")&&int.TryParse(name.Substring(4),out int id)?id:-1;
        }
        void CaptureGalleryMovieMusic()
        {
            galleryMoviePrevious=null;galleryMoviePreviousId=-1;galleryMoviePreviousWasStory=false;galleryMoviePreviousMachine=machine;
            if(titleMusic!=null&&titleMusic.isPlaying)galleryMoviePrevious=titleMusic;
            else if(galleryMusic!=null&&galleryMusic.isPlaying)galleryMoviePrevious=galleryMusic;
            else if(channels.TryGetValue(-2,out var current)&&current!=null&&current.isPlaying){galleryMoviePrevious=current;galleryMoviePreviousWasStory=true;}
            galleryMoviePreviousId=GalleryMovieSourceId(galleryMoviePrevious);
            // Outgoing device is not the single logical ID saved by 9c460.
            RememberGalleryMovieMusic(titleMusic);RememberGalleryMovieMusic(galleryMusic);
            foreach(var channel in channels)if(channel.Key<=-2)RememberGalleryMovieMusic(channel.Value);
        }
        void RestoreGalleryMovieMusic(bool returning)
        {
            var prior=galleryMoviePrevious;int cue=galleryMovieCue!=null&&galleryMovieCue.isPlaying?GalleryMovieSourceId(galleryMovieCue):-1;
            var plan=new NativeGalleryMusicReturn(returning?galleryMoviePreviousId:-1,cue);
            foreach(var source in galleryMoviePriorMusic)if(source!=null)source.Stop();
            AudioSource restored=prior;
            if(plan.keepCurrent)
            {
                // Keep the physical source and sample cursor; moving the reference
                // avoids a Stop/Play discontinuity when OP BGM2 is already current.
                restored=galleryMovieCue;galleryMovieCue=prior;
                if(prior==titleMusic)titleMusic=restored;
                if(prior==galleryMusic)galleryMusic=restored;
                if(galleryMoviePreviousWasStory){channels[-2]=restored;playing[-2]=restored.clip.name;}
            }
            else if(galleryMovieCue!=null)galleryMovieCue.Stop();
            if(plan.restartPrevious&&restored!=null){restored.loop=true;restored.volume=NativeAudioVolume(-2);restored.timeSamples=0;restored.Play();}
            if(plan.keepCurrent&&restored!=null)restored.loop=true;
            if(returning&&galleryMoviePreviousWasStory&&machine==galleryMoviePreviousMachine)
            {
                machine.State.audio.RemoveAll(a=>a.channel==StoryMachine.NativeOutgoingMusicChannel);
                if(channels.TryGetValue(StoryMachine.NativeOutgoingMusicChannel,out var outgoing)&&outgoing!=null)outgoing.Stop();
                playing.Remove(StoryMachine.NativeOutgoingMusicChannel);
                var state=machine.State.audio.FirstOrDefault(a=>a.channel==-2);
                if(state!=null&&restored!=null&&(plan.keepCurrent||plan.restartPrevious))
                {
                    state.nativeFade=true;state.nativeVolume=state.nativeTarget=100;state.nativeStep=100;state.volume=1;
                    state.fadeFrame=state.fadeFrames=0;state.stopAfterFade=false;state.finished=false;state.loop=true;
                    state.sample=plan.keepCurrent?restored.timeSamples:0;
                    // 9c470 is a device call; the separate script volume cache survives.
                    playing[-2]=state.asset;
                }
            }
            galleryMoviePrevious=null;galleryMoviePreviousId=-1;galleryMoviePreviousWasStory=false;galleryMoviePreviousMachine=null;
            galleryMoviePriorMusic.Clear();galleryMoviePriorVolumes.Clear();
        }
    }
}
