using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        bool pageReturnsToTitle;NativeTitleParticleGraphic titleParticles;
        Image titleMonth,titlePrincess,titleSubtitle;RawImage titleCopyright,titleCursor,titleCover;RectTransform titleBackground;CanvasGroup titleButtonsGroup,extraButtonsGroup;float titleProgress,titleLogo,titleExtra,titleBlink,titleBlinkSpeed=1f/120;bool titleExtraClosing;Action titlePendingAction;bool pageReturnsToExtra;float titleExitCover,titleExitStep;
        void BuildMenuArt()
        {
            ClearChildren(titleRoot);ClearChildren(pauseRoot);StopTitleMovie();
            titleBackground=Rect("Original title background layers",titleRoot,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            Art("Original moon background",titleBackground,"title/02",Vector2.zero,new Vector2(1920,1080));
            titleMovieImage=Art("Original title movie",titleBackground,"title/02",Vector2.zero,new Vector2(1920,1080));titleMovieImage.gameObject.SetActive(false);
            titleMonth=SpriteArt("Original title month",titleRoot,"title/00",new Rect(0,0,560,285),new Vector2(680,-72),new Vector2(560,285));
            titlePrincess=SpriteArt("Original title princess",titleRoot,"title/00",new Rect(0,285,560,285),new Vector2(680,-357),new Vector2(560,285));
            titleSubtitle=SpriteArt("Original title subtitle",titleRoot,"title/00",new Rect(0,570,560,78),new Vector2(680,-642),new Vector2(560,78));
            // Original8d5d0 draws resource318; table65c050 maps it to index7,
            // titlemenu_lumi. Resource315/index6 is the separate menu cursor.
            titleCursor=Art("Original title logo light",titleRoot,"title/07",new Vector2(720,-552),new Vector2(488,256));
            titleCursor.gameObject.AddComponent<NativeTitleCursorBlend>().Initialize(titleCursor);
            titleCopyright=Art("Original copyright",titleRoot,"title/01",new Vector2(868,-1000),new Vector2(184,64));
            var particles=Rect("Original title particles",titleRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));particles.SetSiblingIndex(titleMonth.transform.GetSiblingIndex());titleParticles=particles.gameObject.AddComponent<NativeTitleParticleGraphic>();titleParticles.Initialize(originalUi.Texture("title/08"),nativeUi.Data.titleFloatRects,nativeUi.Data.titleSparkleRects);
            BuildNativeTitleButtons();
            titleCover=Rect("Original title cover",titleRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080)).gameObject.AddComponent<RawImage>();titleCover.texture=Texture2D.whiteTexture;titleCover.color=Color.black;titleCover.raycastTarget=false;
            BuildNativeSystemArt();BuildMenuBackdrop();BuildFirstLaunchArt();
            errorText=Label("Error",pauseRoot,new Vector2(420,-950),new Vector2(1380,90),26,"",new Color(1,.62f,.55f));errorText.gameObject.SetActive(false);
        }
        void BuildNativeTitleButtons()
        {
            var old=titleRoot.Find("Original title buttons");if(old!=null){old.gameObject.SetActive(false);Destroy(old.gameObject);}
            var root=Rect("Original title buttons",titleRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));titleButtonsGroup=root.gameObject.AddComponent<CanvasGroup>();
            bool saved=NativeTitleHasSave;int[] items=saved?new[]{0,1,2,3,5}:new[]{1,2,3,5};
            Action[] actions={ContinueNativeTitle,StartNativeNewGame,()=>OpenSlots(true),OpenConfig,null,OpenExtra};
            for(int i=0;i<items.Length;i++){int item=items[i];NativeButton(232+item,root,0,0,()=>{if(item==5)BeginTitleGallery();else if(item==3)OpenConfig();else if(item==2)OpenSlots(true);else BeginTitleStoryAction(actions[item]);});}
            var oldExtra=titleRoot.Find("Original extra buttons");if(oldExtra!=null){oldExtra.gameObject.SetActive(false);Destroy(oldExtra.gameObject);}
            var extra=Rect("Original extra buttons",titleRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));extraButtonsGroup=extra.gameObject.AddComponent<CanvasGroup>();
            Action[] extraActions={()=>OpenGallery(0),OpenMusicPlayer,OpenChapters,null,CloseExtra};
            foreach(int item in new[]{0,1,2,4}){int id=item;NativeButton(241+id,extra,0,0,()=>{if(id==4)CloseExtra();else BeginTitleAction(extraActions[id]);});}
            if(titleCover!=null)titleCover.transform.SetAsLastSibling();if(titleWhiteAdd!=null)titleWhiteAdd.transform.SetAsLastSibling();
        }
        void SetTitleAlpha(Graphic g,float alpha){var c=g.color;c.a=Mathf.Clamp01(alpha);g.color=c;}
        void BeginTitleGallery(){if(titlePendingAction==null&&string.IsNullOrEmpty(auxiliaryPage))OpenGallery(0);}
        void BeginTitleAction(Action action){if(titlePendingAction!=null||action==null)return;titleExitStep=0;titlePendingAction=action;if(titleVideo!=null)titleVideo.Pause();}
        void OpenExtra(){titleExtraClosing=false;titlePendingAction=null;auxiliaryPage="extra";if(titleVideo!=null)titleVideo.Pause();}
        void CloseExtra(){titleExtraClosing=true;if(titleVideo!=null)titleVideo.Play();}
        void TickTitlePresentation(int frames)
        {
            if(titleRoot==null||!titleRoot.gameObject.activeInHierarchy)return;
            bool videoReady=nativeFirstLaunchTitle||TitlePresentationReady;
            if(videoReady)titleProgress=Mathf.Min(1,titleProgress+frames*.012f);
            if(titleExitStep>0&&titlePendingAction!=null)titleExitCover+=frames*titleExitStep;float cover=titleExitStep>0?Mathf.Clamp01(titleExitCover):1-titleProgress;
            if(auxiliaryPage=="extra")titleExtra=Mathf.Clamp01(titleExtra+frames*(titleExtraClosing?-.02f:.02f));
            bool leaving=titlePendingAction!=null||menuBackdropLevel>0||!string.IsNullOrEmpty(auxiliaryPage)&&auxiliaryPage!="extra"||(auxiliaryPage=="extra"&&(!titleExtraClosing||titleExtra>0));
            bool logoEntering=videoReady&&cover<.5f&&!leaving;
            for(int f=0;f<frames;f++)NativeTitleDrawClock.Draw(ref titleLogo,ref titleBlink,ref titleBlinkSpeed,videoReady,cover,leaving);
            // Original 0x8d5d0 bVar3: high cover/unavailable movie hold the
            // accumulator, but use linear opacity rather than entry powers.
            SetTitleAlpha(titleMonth,titleLogo);SetTitleAlpha(titlePrincess,logoEntering?titleLogo*titleLogo:titleLogo);float subtitle=logoEntering?titleLogo*titleLogo*titleLogo:titleLogo;SetTitleAlpha(titleSubtitle,subtitle);if(titleParticles!=null)titleParticles.Tick(frames,videoReady?subtitle:0);
            SetTitleAlpha(titleCursor,nativeFirstLaunchTitle?0:subtitle*titleBlink);SetTitleAlpha(titleCopyright,1);titleCover.color=titleExitWhite?new Color(1,1,1,cover):new Color(0,0,0,cover);SetTitleAlpha(titleWhiteAdd,titleExitWhite?cover*.5f:0);
            // The title video contains its opening camera motion. Play it once from zero.
            titleBackground.localScale=Vector3.one;
            if(nativeFirstLaunchTitle){TickFirstLaunchPrompt(frames);return;}
            bool saved=NativeTitleHasSave;int[] items=saved?new[]{0,1,2,3,5}:new[]{1,2,3,5};int offset=items.Length==5?10:6;
            for(int i=0;i<items.Length;i++)
            {
                var pos=nativeUi.Data.titlePositions[offset+i];float y=pos.y,alpha;
                float x=pos.x;if(titleExtra>0&&2*(1-titleExtra)-i/7f<=0){x=-1500;y=0;}
                if(titleExtraClosing)alpha=Mathf.Clamp01(2*(1-1.2f*titleExtra)-(i+1f)/items.Length);
                else if(auxiliaryPage=="extra"&&titleExtra<1){y+=titleExtra*30*1080/448;alpha=Mathf.Clamp01(2*(1-2*titleExtra)-(i+1f)/items.Length);}
                else alpha=Mathf.Clamp01(2*titleProgress-(i+1f)/items.Length);
                PositionNativeButton(232+items[i],x,y,subtitle*alpha,!leaving&&auxiliaryPage!="extra");
            }
            extraButtonsGroup.gameObject.SetActive(auxiliaryPage=="extra"&&titleExtra>0);int[] extras={0,1,2,4};for(int i=0;i<4;i++)
            {
                var pos=nativeUi.Data.titlePositions[6+i];float y=pos.y;
                float alpha=titleExtraClosing?Mathf.Clamp01(2*(1-2*(1-titleExtra))-i/(float)items.Length):Mathf.Clamp01(2*(1-1.2f*(1-titleExtra))-i/(float)items.Length);
                if(titleExtraClosing)y+=(1-titleExtra)*30*1080/448;
                PositionNativeButton(241+extras[i],pos.x,y,titleExtra>0?alpha:0,titlePendingAction==null&&titleExtra>=1&&!titleExtraClosing);
            }
            if(titleExtraClosing&&titleExtra<=0){titleExtraClosing=false;auxiliaryPage="";}
            if(titlePendingAction!=null&&(titleExitStep>0?titleExitCover>1.2f:titleLogo<=0)){titleExitStep=0;var action=titlePendingAction;titlePendingAction=null;action();}
        }
        void ShowTitle()
        {
            if(titleRoot==null)return;if(nativeFirstLaunchBoot){ShowFirstLaunchTitle();return;}nativeFirstLaunchTitle=false;firstLaunchHit.gameObject.SetActive(false);titleFirstBackground.gameObject.SetActive(false);titlePressStart.gameObject.SetActive(false);titleButtonsGroup.gameObject.SetActive(true);titleExitWhite=false;SetTitleAlpha(titleWhiteAdd,0);ResetMenuBackdrop();EnsureNativeTitleVariant();RefreshNativeTitleContinue();CancelTitleMoviePreparation();if(titleParticles!=null)titleParticles.Model.Reset();StopGalleryMovie();BuildNativeTitleButtons();body.gameObject.SetActive(false);pageShade.gameObject.SetActive(false);menuOpen=true;menu.gameObject.SetActive(true);titleRoot.gameObject.SetActive(true);pauseRoot.gameObject.SetActive(false);auxiliaryRoot.gameObject.SetActive(false);auxiliaryPage="";titleExtra=0;titleExtraClosing=false;titlePendingAction=null;titleExitCover=titleExitStep=0;titleLogo=0;titleBlink=0;titleBlinkSpeed=1f/120;
            if(titleVideo!=null&&titleVideo.isPrepared){titleProgress=1;WatchTitleMovieErrors(titleMovieGeneration);titleMovieImage.gameObject.SetActive(true);titleVideo.Play();if(!NativeTitleMusicPlaying)StartCoroutine(PlayOriginalTitleMusic());}else{titleProgress=0;StartCoroutine(StartTitleMovie());}TickTitlePresentation(0);
        }
        IEnumerator StartTitleMovie()
        {
            int generation=++titleMovieGeneration;titleMoviePreparing=true;titleMovieFailed=false;
            if(titleVideo==null){titleVideo=gameObject.AddComponent<VideoPlayer>();titleVideo.playOnAwake=false;titleVideo.isLooping=false;titleVideo.loopPointReached+=LoopTitleMovie;titleVideo.renderMode=VideoRenderMode.RenderTexture;titleVideo.audioOutputMode=VideoAudioOutputMode.None;}WatchTitleMovieErrors(generation);
            // Original8d2e0 initializes delay3; 8e200 case0 starts music only
            // after those callbacks, then case1 starts and seeks the movie.
            for(int callback=0;callback<3;callback++){yield return null;if(!TitleMoviePreparationCurrent(generation))yield break;}
            if(!NativeTitleMusicPlaying)yield return PlayOriginalTitleMusic();
            if(!TitleMoviePreparationCurrent(generation))yield break;
            if(!GameFiles.Exists(NativeTitleMoviePath)){TitleMovieUnavailable("Movie file is missing");yield break;}
            if(titleTexture==null)titleTexture=new RenderTexture(1920,1080,0);titleVideo.targetTexture=titleTexture;titleMovieImage.texture=titleTexture;string titlePath=null;yield return GameFiles.ResolveFileAsync(NativeTitleMoviePath,path=>titlePath=path);if(!TitleMoviePreparationCurrent(generation))yield break;titleVideo.url=titlePath;
            titleVideo.Prepare();float until=Time.realtimeSinceStartup+15;
            while(TitleMoviePreparationCurrent(generation)&&!titleMovieFailed&&!titleVideo.isPrepared&&Time.realtimeSinceStartup<until)yield return null;
            if(!TitleMoviePreparationCurrent(generation)){if(generation==titleMovieGeneration)titleMoviePreparing=false;yield break;}
            if(titleVideo.isPrepared&&!titleMovieFailed)
            {
                titleVideo.time=0;titleVideo.Play();until=Time.realtimeSinceStartup+15;
                while(TitleMoviePreparationCurrent(generation)&&!titleMovieFailed&&titleVideo.frame<0&&Time.realtimeSinceStartup<until)yield return null;
                if(!TitleMoviePreparationCurrent(generation))yield break;
                if(titleMovieFailed||titleVideo.frame<0){TitleMovieUnavailable("Movie first frame timed out");yield break;}
                titleMoviePreparing=false;titleMovieImage.gameObject.SetActive(true);
            }
            else if(!titleMovieFailed)TitleMovieUnavailable("Movie preparation timed out");
        }
        void ShowPause()
        {
            if(menu==null)return;RaiseMenuBackdrop(1f/18);backlog=false;backlogRoot.gameObject.SetActive(false);body.gameObject.SetActive(false);pageShade.gameObject.SetActive(false);StopTitleMovie();systemClosing=false;systemAlpha=0;menuOpen=true;menu.gameObject.SetActive(true);titleRoot.gameObject.SetActive(false);pauseRoot.gameObject.SetActive(true);auxiliaryRoot.gameObject.SetActive(false);auxiliaryPage="";
        }
        void ResumeGame(){if(machine==null){ShowTitle();return;}if(pauseRoot.gameObject.activeSelf&&auxiliaryPage==""){systemClosing=true;LowerMenuBackdrop(1f/30);return;}CompleteResumeGame();}
        void CompleteResumeGame()
        {
            if(machine==null){ShowTitle();return;}ResetMenuBackdrop();CloseAuxiliary();StopTitleMovie();menuOpen=false;menu.gameObject.SetActive(false);SetTextHidden(false);
            if(!busy&&playing.Count==0&&machine.State.audio.Count>0)StartCoroutine(Rebuild());
        }
        void CloseAuxiliary(){SetTextHidden(false);ClearPcSelection();StopGalleryMovie();body.gameObject.SetActive(true);pageShade.gameObject.SetActive(true);auxiliaryPage="";if(auxiliaryRoot!=null)auxiliaryRoot.gameObject.SetActive(false);backlog=false;if(backlogRoot!=null)backlogRoot.gameObject.SetActive(false);}
        void OpenPage(string page,string title)
        {
            if(!menuOpen)pageReturnsToTitle=false;else if(titleRoot.gameObject.activeInHierarchy||pauseRoot.gameObject.activeInHierarchy)pageReturnsToTitle=titleRoot.gameObject.activeInHierarchy;
            pageReturnsToExtra=titleRoot.gameObject.activeInHierarchy&&titleExtra>0;if(pageReturnsToTitle){if(titleVideo!=null)titleVideo.Pause();}else StopTitleMovie();RaiseMenuBackdrop(.024f);body.gameObject.SetActive(false);pageShade.gameObject.SetActive(false);menuOpen=true;menu.gameObject.SetActive(true);titleRoot.gameObject.SetActive(pageReturnsToTitle);pauseRoot.gameObject.SetActive(false);auxiliaryRoot.gameObject.SetActive(true);auxiliaryPage=page;ClearChildren(auxiliaryRoot);var opacity=auxiliaryRoot.GetComponent<CanvasGroup>();if(opacity!=null){opacity.alpha=1;opacity.blocksRaycasts=true;}
            Art("Original inner panel",auxiliaryRoot,"conf/03",new Vector2(360,0),new Vector2(1560,1080));
            Label("Page title",auxiliaryRoot,new Vector2(92,-92),new Vector2(1380,70),42,title,Color.white);Art("Original divider",auxiliaryRoot,"menu/07",new Vector2(0,-175),new Vector2(1920,16));
            Button("戻る",auxiliaryRoot,new Vector2(1530,-962),new Vector2(270,70),ReturnFromPage);
        }
        string SlotPath(int slot)=>Path.Combine(saveSlotAuditRoot??SaveRoot,"chapter01-slot-"+slot.ToString("00")+".json");
        void ReturnFromPage(){if(pageReturnsToExtra){ShowTitle();titleLogo=0;titleExtra=1;auxiliaryPage="extra";if(titleVideo!=null)titleVideo.Pause();TickTitlePresentation(0);}else if(pageReturnsToTitle||machine==null)ResumeTitleFromPage();else ResumeSystemFromPage();}
        void OpenSlots(bool reading)=>OpenNativeSaveBrowser(reading);
        void OpenChapters(){if(titleRoot.gameObject.activeSelf||machine==null)OpenNativeGallery(2);else OpenNativeStoryFlow();}
        void OpenGallery(int page){OpenNativeGallery(0);}
        void OpenGalleryImage(string key,int page)
        {
            OpenPage("gallery-image","GALLERY");var texture=resources.Image(key);var frame=Rect("Gallery viewport",auxiliaryRoot,new Vector2(0,1),new Vector2(400,-195),new Vector2(1420,730));var im=Rect(key,frame,new Vector2(.5f,.5f),Vector2.zero,frame.sizeDelta).gameObject.AddComponent<RawImage>();im.texture=texture;im.raycastTarget=false;var ratio=im.gameObject.AddComponent<AspectRatioFitter>();ratio.aspectMode=AspectRatioFitter.AspectMode.FitInParent;ratio.aspectRatio=(float)texture.width/texture.height;Button("一覧",auxiliaryRoot,new Vector2(430,-962),new Vector2(250,70),()=>OpenGallery(page));
        }
    }
}
