using System;
using System.Collections;
using System.Collections.Generic;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        VideoPlayer galleryVideo;RenderTexture galleryMovieTexture;RectTransform galleryMovieOverlay;int galleryMovieGeneration;
        NativeGalleryMovie galleryMoviePresentation;Image galleryMovieCover;RawImage galleryMovieImage;
        AudioSource galleryMovieCue;bool galleryMovieEnded,galleryMovieFailed;
        readonly List<AudioSource> galleryMoviePriorMusic=new List<AudioSource>();
        readonly List<float> galleryMoviePriorVolumes=new List<float>();
        bool GalleryMovieOpen=>galleryMovieOverlay!=null;
        void BuildNativeMoviePage()
        {
            GallerySprite(0x34bce8,galleryPage);int visible=0;
            foreach(var entry in nativeUi.Data.movieEntries)
            {
                if(entry.index>0&&!galleryProgress.movies.Contains(entry.movie))continue;
                var e=entry;var button=NativeButton(391+e.index,galleryPage,384+240*(visible%6),104+160*(visible/6),()=>StartCoroutine(PlayNativeGalleryMovie(e.movie)));
                button.Interactable=resources.Has("MOVIE:"+e.movie);button.Refresh();visible++;
            }
        }
        void RememberGalleryMovieMusic(AudioSource source)
        {
            if(source==null||!source.isPlaying||galleryMoviePriorMusic.Contains(source))return;
            galleryMoviePriorMusic.Add(source);galleryMoviePriorVolumes.Add(source.volume);
        }
        void ApplyGalleryMovieCover()
        {
            if(galleryMovieCover==null||galleryMoviePresentation==null)return;
            float c=galleryMoviePresentation.WhiteCover?1:0;galleryMovieCover.color=new Color(c,c,c,galleryMoviePresentation.cover);
        }
        void RequestGalleryMovieStop(){galleryMoviePresentation?.RequestStop();}
        IEnumerator PlayGalleryMovieTitleCue(int generation)
        {
            AudioClip clip=null;yield return resources.Audio("BGM:2",c=>clip=c);
            if(generation!=galleryMovieGeneration||galleryMoviePresentation?.phase!=2||clip==null)yield break;
            if(galleryMovieCue==null){galleryMovieCue=gameObject.AddComponent<AudioSource>();galleryMovieCue.playOnAwake=false;}
            galleryMovieCue.clip=clip;galleryMovieCue.loop=true;galleryMovieCue.volume=NativeAudioVolume(-2);galleryMovieCue.Play();
        }
        IEnumerator PrepareGalleryMovieTitleAudio(int generation)
        {
            if(!resources.Has("BGM:2"))yield break;
            var loading=resources.Audio("BGM:2",clip=>{});
            while(generation==galleryMovieGeneration)
            {
                bool pending;object step;
                try{pending=loading.MoveNext();step=pending?loading.Current:null;}
                catch(Exception error){Record("Gallery title music preparation: "+error.Message);yield break;}
                if(!pending)yield break;yield return step;
            }
            (loading as IDisposable)?.Dispose();
        }
        IEnumerator PlayNativeGalleryMovie(int id)
        {
            StopGalleryMovie();if(!resources.Has("MOVIE:"+id))yield break;
            int generation=galleryMovieGeneration;ClearPcSelection();
            galleryMoviePresentation=new NativeGalleryMovie(id);galleryMovieEnded=galleryMovieFailed=false;
            CaptureGalleryMovieMusic();
            galleryMovieOverlay=Rect("Original gallery movie player",auxiliaryRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
            var blocker=galleryMovieOverlay.gameObject.AddComponent<Image>();blocker.color=Color.clear;blocker.canvasRenderer.cullTransparentMesh=false;
            var hit=Hit("Original gallery movie return",galleryMovieOverlay,Vector2.zero,new Vector2(1920,1080),RequestGalleryMovieStop);
            galleryMovieImage=Rect("Original gallery movie image",hit.transform,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080)).gameObject.AddComponent<RawImage>();galleryMovieImage.raycastTarget=false;galleryMovieImage.gameObject.SetActive(false);
            galleryMovieCover=Rect("Original gallery movie cover",hit.transform,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080)).gameObject.AddComponent<Image>();galleryMovieCover.raycastTarget=false;
            while(galleryMoviePresentation.phase==0)
            {
                galleryMoviePresentation.Tick(Time.unscaledDeltaTime,0,false);ApplyGalleryMovieCover();
                // 18d60 -> 9c9b0(3.333333): 100 percent in 30 native frames.
                float drop=NativeAudioVolume(-2)*2*galleryMoviePresentation.elapsed;
                if(galleryMoviePresentation.phase==1)drop=float.PositiveInfinity;
                for(int i=0;i<galleryMoviePriorMusic.Count;i++)galleryMoviePriorMusic[i].volume=Mathf.Max(0,galleryMoviePriorVolumes[i]-drop);
                yield return null;if(generation!=galleryMovieGeneration)yield break;
            }
            foreach(var source in galleryMoviePriorMusic)source.Stop();
            if(id==4){yield return PrepareGalleryMovieTitleAudio(generation);if(generation!=galleryMovieGeneration)yield break;}
            if(galleryVideo==null)
            {
                galleryVideo=gameObject.AddComponent<VideoPlayer>();galleryVideo.playOnAwake=false;galleryVideo.isLooping=false;galleryVideo.renderMode=VideoRenderMode.RenderTexture;galleryVideo.audioOutputMode=VideoAudioOutputMode.Direct;
                galleryVideo.loopPointReached+=v=>galleryMovieEnded=true;
                galleryVideo.errorReceived+=(v,error)=>{galleryMovieFailed=true;Record("Gallery movie: "+error);};
            }
            if(galleryMovieTexture==null){galleryMovieTexture=new RenderTexture(1920,1080,0);galleryMovieTexture.Create();}
            galleryMovieImage.texture=galleryMovieTexture;galleryVideo.targetTexture=galleryMovieTexture;
            string key="MOVIE:"+id;string moviePath=ChineseMovieFile(key);
            bool hasChineseMovie=moviePath!=null;
            if(moviePath==null)yield return GameFiles.ResolveFileAsync(resources.VirtualPathFor(key),path=>moviePath=path);
            if(generation!=galleryMovieGeneration)yield break;
            var prologueSubtitle=BuildPrologueSubtitle(galleryMovieImage.transform,key,hasChineseMovie);
            galleryVideo.url=moviePath;galleryVideo.Prepare();
            float deadline=Time.realtimeSinceStartup+15;
            while(!galleryVideo.isPrepared&&!galleryMovieFailed&&Time.realtimeSinceStartup<deadline){yield return null;if(generation!=galleryMovieGeneration)yield break;}
            if(galleryVideo.isPrepared&&!galleryMovieFailed)
            {
                galleryVideo.SetDirectAudioVolume(0,NativeMovieVolume());galleryVideo.Play();
                // Don't mistake asynchronous first-frame startup for natural end.
                deadline=Time.realtimeSinceStartup+15;
                while(!galleryVideo.isPlaying&&!galleryMovieEnded&&!galleryMovieFailed&&Time.realtimeSinceStartup<deadline){yield return null;if(generation!=galleryMovieGeneration)yield break;}
                if(galleryVideo.isPlaying){galleryMovieImage.gameObject.SetActive(true);galleryMoviePresentation.Started();}
                else galleryMoviePresentation.BeginReturn();
            }
            else {Record("Original gallery movie prepare failed: "+id);galleryMoviePresentation.BeginReturn();}
            while(galleryMoviePresentation.phase==2)
            {
                UpdatePrologueSubtitle(prologueSubtitle,galleryVideo.isPlaying?galleryVideo.time:-1);
                galleryMoviePresentation.Tick(Time.unscaledDeltaTime,(float)galleryVideo.time,galleryMovieEnded||galleryMovieFailed||!galleryVideo.isPlaying);
                if(galleryMoviePresentation.startTitleMusic)StartCoroutine(PlayGalleryMovieTitleCue(generation));
                ApplyGalleryMovieCover();yield return null;if(generation!=galleryMovieGeneration)yield break;
            }
            galleryVideo.Stop();galleryMovieImage.gameObject.SetActive(false);ApplyGalleryMovieCover();
            while(galleryMoviePresentation.phase==3)
            {
                galleryMoviePresentation.Tick(Time.unscaledDeltaTime,0,false);ApplyGalleryMovieCover();yield return null;if(generation!=galleryMovieGeneration)yield break;
            }
            StopGalleryMovie();
        }
        void StopGalleryMovie()
        {
            galleryMovieGeneration++;if(galleryVideo!=null)galleryVideo.Stop();
            if(galleryMovieOverlay!=null){galleryMovieOverlay.gameObject.SetActive(false);Destroy(galleryMovieOverlay.gameObject);galleryMovieOverlay=null;}
            galleryMoviePresentation=null;galleryMovieCover=null;galleryMovieImage=null;
            RestoreGalleryMovieMusic(auxiliaryPage=="native-gallery"&&galleryTab==3);
        }
    }
}




