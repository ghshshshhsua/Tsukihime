using System.Collections;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        bool nativeSceneReturning;
        RawImage nativeSceneReturnCover;
        bool NativePrologueEntered { get { LoadGalleryProgress();return galleryProgress.entered.Contains(NativeStartupRoute.PrologueNode); } }
        void EnterNativeStartup()
        {
            nativeFirstLaunchBoot=chapter.nativeSceneIds&&!NativePrologueEntered;
            int scene=chapter.nativeSceneIds?NativeStartupRoute.AutomaticScene(NativePrologueEntered):-1;
            if(scene>=0)NewGame(scene);else ShowTitle();
        }
        void StartNativeNewGame()=>NewGame(chapter.nativeSceneIds?NativeStartupRoute.NewGameScene(NativePrologueEntered):242);
        IEnumerator ReturnFromNativeScene(int exitCode)
        {
            // Original48ac0 cases7/2 add .02 once per callback, not per b0190
            // elapsed frame. RTMN/RTM_ (code2) also pass through storage5.
            nativeSceneReturning=true;auto=nativeSkip=sceneJumping=false;ClearPcSelection();
            // Original48ac0 unloads active image resources (3eff0) as soon
            // as RTMN/RTM_ returns2, before entering the cover/storage path.
            // Keep the outgoing composite visible until the black cover is opaque.
            MeasureMovieEnd("scene.return.coverInitialization",()=>
            {
            if(nativeSceneReturnCover==null)
            {
                nativeSceneReturnCover=Rect("Original scene return cover",screen,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080)).gameObject.AddComponent<RawImage>();
                nativeSceneReturnCover.texture=Texture2D.whiteTexture;nativeSceneReturnCover.raycastTarget=true;
            }
            nativeSceneReturnCover.transform.SetAsLastSibling();nativeSceneReturnCover.gameObject.SetActive(true);
            nativeSceneReturnCover.color=new Color(0,0,0,0);
            });
            float opacity=0;
            while(opacity<1){yield return null;opacity+=.02f;nativeSceneReturnCover.color=new Color(0,0,0,Mathf.Min(1,opacity));}
            if(exitCode==2){LoadGalleryProgress();StoreGalleryProgress();yield return null;}
            ClearNativeStageSubmission();StopNativeMovie();StopTitleMovie();AdoptNativeTitleMusic();StopAudio();
            PreserveNativeGlobalProgress();ResetNativeTitleInitialization();machine=null;backlog=false;backlogRoot.gameObject.SetActive(false);choiceRoot.gameObject.SetActive(false);status.text="";status.gameObject.SetActive(false);ruby.SetText("");
            MeasureMovieEnd("scene.return.ShowTitle",ShowTitle);nativeSceneReturnCover.gameObject.SetActive(false);nativeSceneReturning=false;busy=false;execution=null;
        }
        void AdoptNativeTitleMusic()
        {
            // Original9c470(2,100,0) keeps the current device when BGM2 was
            // already started by movie4 at360s. Transfer ownership, never Play
            // or seek that source when the movie returns to the title.
            if(!playing.TryGetValue(-2,out var key)||key!="BGM:2"||!channels.TryGetValue(-2,out var current)||!current.isPlaying)return;
            if(titleMusic!=null&&titleMusic!=current){titleMusic.Stop();Destroy(titleMusic);}
            channels.Remove(-2);playing.Remove(-2);titleMusic=current;titleMusic.loop=true;
            LoadGalleryProgress();if(!galleryProgress.songs.Contains(2)){galleryProgress.songs.Add(2);StoreGalleryProgress();}
        }
    }
}
