using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  RectTransform menuBackdrop;RawImage menuBackdropSky;readonly RawImage[] menuBands=new RawImage[8];
  float menuBackdropLevel,menuBackdropTime,menuBackdropRate;
  NativeMenuSparkles menuSparkles;
  RawImage menuBlurImage;RenderTexture menuBlurTexture;Material menuBlurMaterial;int menuBlurFrames;
  readonly float[] bandX={960,960,960,960,960,849.75f,960,829.5f};
  readonly float[] bandY={198,160.5f,127.5f,82.5f,155.25f,117.75f,84.75f,39.75f};
  readonly float[] bandA={64,96,160,224,64,96,128,160};
  void BuildMenuBackdrop()
  {
   menuBackdrop=Rect("Shared menu background",menu,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
   menuBackdrop.SetSiblingIndex(titleRoot.GetSiblingIndex()+1);
   menuBlurImage=WhiteImage("Frozen story menu blur",menuBackdrop);menuBlurImage.gameObject.SetActive(false);
   menuBackdropSky=Art("Menu sky",menuBackdrop,"display/30",Vector2.zero,new Vector2(1920,1080),0);
   for(int i=0;i<8;i++){var texture=originalUi.Texture("display/"+(31+i));menuBands[i]=Art("Menu band "+i,menuBackdrop,"display/"+(31+i),Vector2.zero,new Vector2(texture.width,texture.height),0);}
   var particles=Rect("Persistent menu sparkles",menuBackdrop,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
   menuSparkles=particles.gameObject.AddComponent<NativeMenuSparkles>();menuSparkles.Initialize(originalUi.Texture("display/29"));ResetMenuBackdrop();
  }
  void RaiseMenuBackdrop(float rate){if(menuBackdrop==null)return;if(!menu.gameObject.activeSelf){ResetMenuBackdrop();CaptureMenuBlur();}menuBackdropRate=rate;menuBackdrop.gameObject.SetActive(true);}
  void LowerMenuBackdrop(float rate){menuBackdropRate=-rate;}
  void ResetMenuBackdrop(){menuBackdropLevel=menuBackdropTime=menuBackdropRate=0;menuBlurFrames=0;if(menuBlurImage!=null)menuBlurImage.gameObject.SetActive(false);if(menuBackdrop!=null)menuBackdrop.gameObject.SetActive(false);}
  void CaptureMenuBlur()
  {
   var source=stageRoot.Find("Native stage composite")?.GetComponent<RawImage>();if(source==null||source.texture==null)return;
   if(menuBlurMaterial==null)menuBlurMaterial=new Material(Resources.Load<Shader>("NativeMenuBlur"));
   if(menuBlurTexture==null){menuBlurTexture=new RenderTexture(1920,1080,0,RenderTextureFormat.ARGB32){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};menuBlurTexture.Create();}
   var temporary=RenderTexture.GetTemporary(1920,1080,0,RenderTextureFormat.ARGB32);temporary.filterMode=FilterMode.Bilinear;temporary.wrapMode=TextureWrapMode.Clamp;var previous=RenderTexture.active;
   try{for(int i=0;i<2;i++){menuBlurMaterial.SetVector("_Axis",new Vector4(1.75f/1920,0,0,0));Graphics.Blit(i==0?source.texture:menuBlurTexture,temporary,menuBlurMaterial);menuBlurMaterial.SetVector("_Axis",new Vector4(0,1.75f/1080,0,0));Graphics.Blit(temporary,menuBlurTexture,menuBlurMaterial);}}
   finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(temporary);}
   menuBlurImage.texture=menuBlurTexture;menuBlurImage.color=Color.clear;menuBlurImage.gameObject.SetActive(true);menuBlurFrames=1;
  }
  void TickMenuBackdrop(int frames)
  {
   if(menuBackdrop==null||!menuBackdrop.gameObject.activeInHierarchy)return;
   menuBackdropLevel=Mathf.Clamp01(menuBackdropLevel+frames*menuBackdropRate);
   if(menuBlurImage.gameObject.activeSelf){menuBlurFrames+=frames;float opacity=menuBlurFrames<2?0:Mathf.Min(1,menuBlurFrames/12f);SetTitleAlpha(menuBlurImage,systemClosing?Mathf.Min(opacity,menuBackdropLevel):opacity);}
   menuBackdropTime=Mathf.Clamp01(menuBackdropTime+frames*(menuBackdropRate>0?1f/60:menuBackdropRate));
   SetTitleAlpha(menuBackdropSky,menuBackdropLevel);float eased=1-(1-menuBackdropTime)*(1-menuBackdropTime),position=menuBackdropRate<0?1:eased;
   for(int i=0;i<8;i++){var r=menuBands[i].rectTransform;float y=i<4?1080-bandY[i]*position:bandY[i]*position;r.anchoredPosition=new Vector2(bandX[i]-r.sizeDelta.x/2,-y+r.sizeDelta.y/2);SetTitleAlpha(menuBands[i],eased*bandA[i]/255);}
   menuSparkles.Tick(frames,menuBackdropLevel);
   if(menuBackdropRate<0&&menuBackdropLevel<=0&&menuBackdropTime<=0)menuBackdrop.gameObject.SetActive(false);
  }
  void ResumeTitleFromPage()
  {
   auxiliaryRoot.gameObject.SetActive(false);pauseRoot.gameObject.SetActive(false);titleRoot.gameObject.SetActive(true);auxiliaryPage="";menuOpen=true;menu.gameObject.SetActive(true);
   titleExitCover=titleExitStep=0;titlePendingAction=null;titleExitWhite=false;SetTitleAlpha(titleWhiteAdd,0);
   if(menuBackdropRate>=0)LowerMenuBackdrop(.024f);
   if(titleVideo!=null&&titleVideo.isPrepared)titleVideo.Play();else if(!titleMoviePreparing&&!titleMovieFailed)StartCoroutine(StartTitleMovie());
   if(!NativeTitleMusicPlaying)StartCoroutine(PlayOriginalTitleMusic());
  }
  void ResumeSystemFromPage()
  {
   auxiliaryRoot.gameObject.SetActive(false);titleRoot.gameObject.SetActive(false);pauseRoot.gameObject.SetActive(true);auxiliaryPage="";systemClosing=false;systemAlpha=1;systemOpacity.alpha=1;systemOpacity.blocksRaycasts=true;menuBackdropRate=0;
  }
 }
}
