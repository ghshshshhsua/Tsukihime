using System.Collections;
using System;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        int moviePlaybackGeneration;bool movieHooksInstalled,moviePlaybackDone=true,moviePlaybackStarted,movieDecoderEnded,movieSkipPressed;string storyMovieKey;
        NativeMoviePresentation moviePresentation;UnityEngine.UI.Image movieFadeCover;AudioSource movieCueSource;int movieOriginalSibling=-1;
        // Original movie task 0x402a0 locks system navigation until 0x40a00
        // restores it. Movie frame/time is not a user-save checkpoint.
        bool NativeStoryMovieActive=>storyMovieKey!=null&&!moviePlaybackDone;
        float NativeMovieVolume()=>settings==null?1:Mathf.Clamp01((settings.values[100]!=0?0:Setting(48))/100f);
        void ApplyNativeMovieAudioSettings()
        {
            if(video==null||!video.isPrepared||video.audioOutputMode!=UnityEngine.Video.VideoAudioOutputMode.Direct)return;
            for(ushort track=0;track<video.audioTrackCount;track++)video.SetDirectAudioVolume(track,NativeMovieVolume());
        }
        void InstallNativeMovieHooks()
        {
            if(movieHooksInstalled)return;movieHooksInstalled=true;
            video.started+=v=>moviePlaybackStarted=true;
            video.loopPointReached+=v=>movieDecoderEnded=true;
            video.errorReceived+=OnNativeMovieError;
        }
        void OnNativeMovieError(UnityEngine.Video.VideoPlayer player,string message){StopNativeMovie();}
        void StopNativeMovie()
        {
            moviePlaybackGeneration++;moviePlaybackDone=true;moviePlaybackStarted=false;movieDecoderEnded=false;storyMovieKey=null;moviePresentation=null;movieSkipPressed=false;
            if(storyPrologueSubtitle!=null){storyPrologueSubtitle.gameObject.SetActive(false);Destroy(storyPrologueSubtitle.gameObject);storyPrologueSubtitle=null;}
            if(video!=null)MeasureMovieEnd("StopNativeMovie.VideoStop",video.Stop);if(movieImage!=null)movieImage.gameObject.SetActive(false);
            if(movieImage!=null&&movieOriginalSibling>=0)movieImage.transform.SetSiblingIndex(movieOriginalSibling);
            if(movieFadeCover!=null)movieFadeCover.gameObject.SetActive(false);if(movieCueSource!=null)movieCueSource.Stop();
        }
        void RequestNativeMovieSkip(){if(NativeStoryMovieActive)movieSkipPressed=true;}
        void BuildNativeMovieCover()
        {
            if(movieFadeCover==null){var r=Rect("Original movie fade cover",movieImage.transform.parent,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));movieFadeCover=r.gameObject.AddComponent<UnityEngine.UI.Image>();movieFadeCover.raycastTarget=true;movieFadeCover.canvasRenderer.cullTransparentMesh=false;}
            movieFadeCover.transform.SetSiblingIndex(movieImage.transform.GetSiblingIndex()+1);movieFadeCover.gameObject.SetActive(true);ApplyNativeMovieCover();
        }
        void ApplyNativeMovieCover(){if(movieFadeCover!=null&&moviePresentation!=null){float c=moviePresentation.whiteCover?1:0;movieFadeCover.color=new Color(c,c,c,1-moviePresentation.openness);}}
        IEnumerator PlayNativeMovieCue(int generation)
        {
            LoadNativeAudio();string key=nativeAudio.systemSounds[7];if(!resources.Has(key))yield break;AudioClip clip=null;yield return resources.Audio(key,c=>clip=c);
            if(clip==null||generation!=moviePlaybackGeneration)yield break;
            if(movieCueSource==null){movieCueSource=gameObject.AddComponent<AudioSource>();movieCueSource.playOnAwake=false;}
            movieCueSource.Stop();movieCueSource.clip=clip;movieCueSource.loop=false;movieCueSource.volume=NativeEffectVolume;movieCueSource.Play();
        }
        void TickNativeMoviePresentation()
        {
            if(!NativeStoryMovieActive||moviePresentation==null||!moviePlaybackStarted)return;
            // Original 40480 reads b0190, the same quantized display device as
            // the ordinary stage. It carries no fractional elapsed frame.
            int frames=NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0));
            TickNativeMoviePresentationFrames(frames);
        }
        void TickNativeMoviePresentationFrames(int frames)
        {
            if(!NativeStoryMovieActive||moviePresentation==null)return;
            bool active=!movieDecoderEnded&&video.isPlaying;
            UpdatePrologueSubtitle(storyPrologueSubtitle,active?video.time:-1);
            moviePresentation.Tick(frames,active?(float)video.time:0,video.isPrepared,active,movieSkipPressed);movieSkipPressed=false;
            if(moviePresentation.initialCue)StartCoroutine(PlayNativeMovieCue(moviePlaybackGeneration));
            if(moviePresentation.startTitleMusic&&machine!=null)StartCoroutine(SyncAudio(machine.StartNativeMovieTitleMusic()));
            if(moviePresentation.stopDevice){MeasureMovieEnd("presentation.stopDevice.VideoStop",video.Stop);movieDecoderEnded=true;}
            ApplyNativeMovieCover();
            if(moviePresentation.completed)
            {
                int id=moviePresentation.movie;
                if(NativeMoviePresentation.RequiresCompletion(id)){LoadGalleryProgress();if(!galleryProgress.movies.Contains(id)){galleryProgress.movies.Add(id);MeasureMovieEnd("movie.completion.StoreGalleryProgress",StoreGalleryProgress);}}
                StopNativeMovie();
            }
        }
        IEnumerator PlayNativeMovie(string key)
        {
            StopNativeMovie();
            // 0x6ef30: opening movie 7 is omitted during script skip; other movies
            // cancel script skip before entering the movie task. TOMW has no skip gate.
            if(key=="MOVIE:7"&&Fast)yield break;
            nativeSkip=false;
            if(!resources.Has(key)){Record("動画リソースがありません: "+key);yield break;}
            InstallNativeMovieHooks();ClearPcSelection();int generation=moviePlaybackGeneration;storyMovieKey=key;moviePlaybackDone=false;
            int id=int.Parse(key.Substring("MOVIE:".Length));LoadGalleryProgress();moviePresentation=new NativeMoviePresentation(id,galleryProgress.movies.Contains(id));if(movieOriginalSibling<0)movieOriginalSibling=movieImage.transform.GetSiblingIndex();movieImage.transform.SetAsLastSibling();BuildNativeMovieCover();
            // Native movie/window callback priority60 precedes scan cover82.
            if(nativeAutoScanOverlay!=null)nativeAutoScanOverlay.SetAsLastSibling();
            yield return PrepareNativeMovieAudio(id,generation);
            if(generation!=moviePlaybackGeneration||moviePlaybackDone)yield break;
            if(movieTexture==null)movieTexture=new RenderTexture(1920,1080,0);
            video.targetTexture=movieTexture;movieImage.texture=movieTexture;string moviePath=ChineseMovieFile(key);
            bool hasChineseMovie=moviePath!=null;
            if(moviePath==null)yield return GameFiles.ResolveFileAsync(resources.VirtualPathFor(key),path=>moviePath=path);
            if(generation!=moviePlaybackGeneration||moviePlaybackDone)yield break;
            video.url=moviePath;video.isLooping=false;video.Prepare();
            float timeout=0;
            while(!video.isPrepared&&!moviePlaybackDone&&timeout<15)
            {
                if(generation!=moviePlaybackGeneration)yield break;
                timeout+=Time.unscaledDeltaTime;yield return null;
            }
            if(generation!=moviePlaybackGeneration)yield break;
            if(!video.isPrepared||moviePlaybackDone){Record("動画の準備に失敗しました: "+key);StopNativeMovie();yield break;}
            storyPrologueSubtitle=BuildPrologueSubtitle(movieImage.transform,key,hasChineseMovie);
            ApplyNativeMovieAudioSettings();movieImage.gameObject.SetActive(true);video.Play();
        }
        IEnumerator WaitNativeMovie()
        {
            int generation=moviePlaybackGeneration;float startTimeout=0;
            while(generation==moviePlaybackGeneration&&!moviePlaybackDone)
            {
                // isPlaying can remain false during the first decoded frame. The
                // started/loopPointReached events define the actual task lifetime.
                if(!moviePlaybackStarted)
                {
                    startTimeout+=Time.unscaledDeltaTime;
                    if(startTimeout>=15){Record("動画の開始がタイムアウトしました: "+storyMovieKey);break;}
                }
                yield return null;
            }
            if(generation==moviePlaybackGeneration)StopNativeMovie();
        }
    }
}
