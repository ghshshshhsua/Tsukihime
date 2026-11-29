using System.Collections;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditGalleryMovieLifecycle()
        {
            OpenNativeGallery(3);TickGalleryPresentation(31);
            StartCoroutine(PlayNativeGalleryMovie(5));
            UiCheck("Gallery movie white entry and menu input lock",GalleryMovieOpen&&galleryMoviePresentation.WhiteCover&&galleryMoviePresentation.phase==0);
            HandlePcInput(new PcInput{escape=true});
            UiCheck("Gallery movie preparation cannot close catalogue",GalleryMovieOpen&&auxiliaryPage=="native-gallery");
            StopGalleryMovie();yield return null;
            UiCheck("Gallery movie cancelled preparation leaves no overlay",!GalleryMovieOpen&&(galleryVideo==null||!galleryVideo.isPlaying));
            StartCoroutine(PlayNativeGalleryMovie(4));float begin=Time.realtimeSinceStartup;
            UiCheck("Gallery movie starts before decoder under black cover",GalleryMovieOpen&&!galleryMoviePresentation.WhiteCover&&galleryMoviePresentation.phase==0&&!galleryMovieImage.gameObject.activeSelf);
            float deadline=Time.realtimeSinceStartup+20;
            while(GalleryMovieOpen&&galleryMoviePresentation.phase!=2&&Time.realtimeSinceStartup<deadline)yield return null;
            bool playing=GalleryMovieOpen&&galleryMoviePresentation.phase==2&&galleryVideo.isPlaying;
            UiCheck("Gallery movie actual decode starts after half second entry",playing&&Time.realtimeSinceStartup-begin>=.49f);
            if(playing)
            {
                deadline=Time.realtimeSinceStartup+4;
                while(galleryVideo.time<1.05&&Time.realtimeSinceStartup<deadline)yield return null;
                UiCheck("Gallery movie first second removes cover",galleryMovieCover.color.a==0);
                // Inject the source clock boundary, not a six-minute blocking test.
                galleryMoviePresentation.elapsed=360;yield return null;
                deadline=Time.realtimeSinceStartup+10;
                while((galleryMovieCue==null||!galleryMovieCue.isPlaying)&&Time.realtimeSinceStartup<deadline)yield return null;
                UiCheck("Gallery opening clock triggers actual title BGM",galleryMovieCue!=null&&galleryMovieCue.isPlaying&&galleryMovieCue.clip.name=="BGM:2");
                HandlePcInput(new PcInput{escape=true});
                UiCheck("Gallery movie Escape requests exit without navigating",GalleryMovieOpen&&galleryMoviePresentation.stopRequested&&auxiliaryPage=="native-gallery");
                deadline=Time.realtimeSinceStartup+3;
                while(GalleryMovieOpen&&galleryMoviePresentation.phase!=3&&Time.realtimeSinceStartup<deadline)yield return null;
                UiCheck("Gallery movie has returning cover phase",GalleryMovieOpen&&galleryMoviePresentation.phase==3&&galleryMovieCover.color.a>0);
                while(GalleryMovieOpen&&Time.realtimeSinceStartup<deadline)yield return null;
                UiCheck("Gallery movie return retains catalogue and stops cue",!GalleryMovieOpen&&auxiliaryPage=="native-gallery"&&galleryTab==3&&!galleryVideo.isPlaying&&!galleryMovieCue.isPlaying);
            }
            StopGalleryMovie();
            yield return AuditGalleryMovieMusicReturn();
        }
    }
}


