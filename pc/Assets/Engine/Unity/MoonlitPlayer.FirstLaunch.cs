using System;
using System.Collections;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  bool nativeFirstLaunchBoot,nativeFirstLaunchTitle,nativeCautionsActive,cautionPressed,titleExitWhite;
  float firstPromptTime,firstPromptAlpha,firstPromptDirection=1;
  RawImage titleFirstBackground,titleWhiteAdd,handoffWhite;
  Graphic titlePressStart;
  Button firstLaunchHit;
  void BuildFirstLaunchArt()
  {
   titleFirstBackground=Art("First launch static moon",titleBackground,"title/11",new Vector2(960-2670*.94f/2,-508.235f+1266*.94f/2),new Vector2(2670*.94f,1266*.94f));
   // titleBackground is centered, while Art anchors to its upper left.
   titleFirstBackground.gameObject.SetActive(false);
   titlePressStart=ChinesePresentation?ChineseLabel("First launch press any button",titleRoot,new Vector2(724,-823),new Vector2(472,88),34,"按任意键开始",TextAnchor.MiddleCenter):Art("First launch press any button",titleRoot,"title/12",new Vector2(724,-823.17f),new Vector2(472,88*1.00737f),0);titlePressStart.gameObject.SetActive(false);
   firstLaunchHit=Hit("First launch input",titleRoot,Vector2.zero,new Vector2(1920,1080),PressFirstLaunch);firstLaunchHit.gameObject.SetActive(false);
   titleCover.transform.SetAsLastSibling();
   titleWhiteAdd=WhiteImage("Title additive white",titleRoot);titleWhiteAdd.gameObject.AddComponent<NativeTitleCursorBlend>().Initialize(titleWhiteAdd);SetTitleAlpha(titleWhiteAdd,0);
  }
  RawImage WhiteImage(string name,Transform parent){var im=Rect(name,parent,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080)).gameObject.AddComponent<RawImage>();im.texture=Texture2D.whiteTexture;im.color=Color.white;im.raycastTarget=false;return im;}
  void LoopTitleMovie(VideoPlayer player){if(titleRoot!=null&&titleRoot.gameObject.activeInHierarchy&&!nativeFirstLaunchTitle){player.time=NativeTitleVariant.StartSeconds;player.Play();}}
  void ShowFirstLaunchTitle()
  {
   StopTitleMovie();ResetMenuBackdrop();nativeFirstLaunchTitle=true;nativeCautionsActive=false;nativeTitleVariant=new NativeTitleVariant(0);nativeTitleInitialized=true;
   EnsureNativeGlobalWork(machine);nativeGlobalWork[2]=0;nativeGlobalWork[10]=1;
   titleFirstBackground.gameObject.SetActive(true);titleMovieImage.gameObject.SetActive(false);titlePressStart.gameObject.SetActive(true);firstLaunchHit.gameObject.SetActive(true);
   titleRoot.gameObject.SetActive(true);pauseRoot.gameObject.SetActive(false);auxiliaryRoot.gameObject.SetActive(false);menu.gameObject.SetActive(true);menuOpen=true;body.gameObject.SetActive(false);pageShade.gameObject.SetActive(false);auxiliaryPage="";
   titleButtonsGroup.gameObject.SetActive(false);extraButtonsGroup.gameObject.SetActive(false);titleParticles.Model.Reset();titleProgress=titleLogo=titleBlink=firstPromptTime=firstPromptAlpha=0;firstPromptDirection=1;titleBlinkSpeed=1f/120;titleExtra=0;titleExitCover=titleExitStep=0;titleExitWhite=false;titlePendingAction=null;SetTitleAlpha(titleWhiteAdd,0);
   StartCoroutine(PlayOriginalTitleMusic());TickTitlePresentation(0);
  }
  void TickFirstLaunchPrompt(int frames)
  {
   if(titleProgress>=1&&titlePendingAction==null){firstPromptTime+=frames;if(firstPromptTime>3){firstPromptAlpha+=frames*firstPromptDirection/60;if(firstPromptAlpha>=1){firstPromptAlpha=1;firstPromptDirection=-1;}if(firstPromptAlpha<=0){firstPromptAlpha=0;firstPromptDirection=1;}}}
   SetTitleAlpha(titlePressStart,firstPromptAlpha);
   if(titlePendingAction!=null&&titleExitCover>=1.2f){var action=titlePendingAction;titlePendingAction=null;titleExitStep=0;action();}
  }
  void PressFirstLaunch()
  {
   if(!nativeFirstLaunchTitle||firstPromptTime<=3||titlePendingAction!=null)return;
   titleExitCover=0;titleExitStep=.02f;titleExitWhite=false;titlePendingAction=()=>StartCoroutine(PlayFirstLaunchCautions());StartCoroutine(FadeTitleMusic(200));
  }
  bool HandleFirstLaunchInput(PcInput input)
  {
   if(nativeCautionsActive){if(input.left||input.enter||input.space||input.escape||input.right)cautionPressed=true;return true;}
   if(!nativeFirstLaunchTitle)return false;
   if(input.left||input.enter||input.space||input.escape||input.right)PressFirstLaunch();return true;
  }
  IEnumerator FadeTitleMusic(float frames)
  {
   var source=titleMusic;if(source==null)yield break;float volume=source.volume,start=Time.unscaledTime,duration=frames/60;
   while(source!=null&&source.isPlaying&&Time.unscaledTime-start<duration){source.volume=volume*(1-(Time.unscaledTime-start)/duration);yield return null;}if(source!=null)source.Stop();
  }
  void BeginTitleStoryAction(Action action)
  {
   if(titlePendingAction!=null||action==null)return;titleExitWhite=true;titleExitCover=0;titleExitStep=.01f;titlePendingAction=()=>StartCoroutine(TitleStoryHandoff(action));if(titleVideo!=null)titleVideo.Pause();StartCoroutine(FadeTitleMusic(100f/1.5f));
  }
  IEnumerator PlayFirstLaunchCautions()
  {
   nativeFirstLaunchTitle=false;firstLaunchHit.gameObject.SetActive(false);titleRoot.gameObject.SetActive(false);nativeCautionsActive=true;
   auxiliaryRoot.gameObject.SetActive(true);ClearChildren(auxiliaryRoot);auxiliaryPage="caution";var group=auxiliaryRoot.GetComponent<CanvasGroup>();if(group!=null){group.alpha=1;group.blocksRaycasts=true;}
   var black=WhiteImage("Caution black",auxiliaryRoot);black.color=Color.black;
   var hit=Hit("Caution input",auxiliaryRoot,Vector2.zero,new Vector2(1920,1080),()=>cautionPressed=true);
   for(int i=0;i<2;i++){
    Graphic pic=ChinesePresentation?ChineseLabel("Chinese caution "+i,auxiliaryRoot,new Vector2(245,-360),new Vector2(1430,360),42,
     i==0?"游玩提示\n\n本作品为虚构，人物及团体均与现实无关。\n部分场景包含暴力或可能引起不适的内容。":"分享须知\n\n录制、直播和分享游戏内容，请遵守发行方的相关规则。",TextAnchor.MiddleCenter):
     Art("Caution "+i,auxiliaryRoot,"title/"+(13+i),Vector2.zero,new Vector2(1920,1080),0);
    float alpha=0;SetTitleAlpha(pic,0);
    while(alpha<1){alpha=Mathf.Min(1,alpha+Time.unscaledDeltaTime*1.2f);SetTitleAlpha(pic,alpha);yield return null;}
    float start=Time.unscaledTime;cautionPressed=false;while(Time.unscaledTime-start<12){if(Time.unscaledTime-start>=4&&cautionPressed)break;cautionPressed=false;yield return null;}
    RawImage white=null,add=null;if(i==1){white=WhiteImage("Caution white",auxiliaryRoot);add=WhiteImage("Caution added white",auxiliaryRoot);add.gameObject.AddComponent<NativeTitleCursorBlend>().Initialize(add);}
    while(alpha>0){alpha=Mathf.Max(0,alpha-Time.unscaledDeltaTime*1.2f);SetTitleAlpha(pic,alpha);if(white!=null){SetTitleAlpha(white,1-alpha);SetTitleAlpha(add,(1-alpha)*.5f);}yield return null;}
    pic.gameObject.SetActive(false);Destroy(pic.gameObject);
   }
   yield return new WaitForSecondsRealtime(20f/60);nativeFirstLaunchBoot=nativeCautionsActive=false;nativeGlobalWork[10]=0;
   yield return TitleStoryHandoff(()=>NewGame(NativeStartupRoute.StoryStartScene));
  }
  IEnumerator TitleStoryHandoff(Action action)
  {
   if(handoffWhite==null)handoffWhite=WhiteImage("Title to first story picture",screen);
   handoffWhite.transform.SetAsLastSibling();handoffWhite.color=Color.white;handoffWhite.gameObject.SetActive(true);firstLaunchHit.gameObject.SetActive(false);nativeFirstLaunchTitle=false;action();
   float until=Time.realtimeSinceStartup+30;
   while(machine!=null&&!machine.State.stageCommitted&&Time.realtimeSinceStartup<until)yield return null;
   // Let the committed production composite reach the canvas before removing the cover.
   yield return new WaitForEndOfFrame();yield return null;handoffWhite.gameObject.SetActive(false);titleExitWhite=false;
  }
 }
}
