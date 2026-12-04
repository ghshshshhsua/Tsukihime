using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  bool nativeBootActive,bootSkipped,bootNaturalEnd;
  VideoPlayer bootVideo;
  string bootError;
  double bootLastTime,bootLength;
  int bootDecodedFrames;
  bool bootNoticeHolding,bootNoticeSkipped;
  int bootNoticeHoldFrames,bootNoticeFadeIn,bootNoticeFadeOut;
  bool portNoticeActive,portNoticeSkipped;float portNoticeStarted;
  // Original b5ce8 starts movie-table entry 38 (TM_CI). b593c permits
  // input only after row0's 120 / 60 seconds. The source movie owns fades.
  void RequestOriginalBootSkip()
  {
   if(portNoticeActive&&Time.realtimeSinceStartup-portNoticeStarted>=1)portNoticeSkipped=true;
   if(nativeBootActive&&bootNoticeHolding)bootNoticeSkipped=true;
   if(nativeBootActive&&bootVideo!=null&&bootVideo.isPlaying&&bootVideo.time>=2)bootSkipped=true;
  }
  IEnumerator PlayPortStartupNotice()
  {
   nativeBootActive=portNoticeActive=true;portNoticeSkipped=false;ClearPcSelection();
   var root=Rect("Personal PC port startup notice",screen,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
   var white=root.gameObject.AddComponent<Image>();white.color=Color.white;white.raycastTarget=true;root.SetAsLastSibling();
   var picture=Rect("User supplied port notice",root,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080)).gameObject.AddComponent<RawImage>();picture.raycastTarget=false;
   var source=new Texture2D(2,2,TextureFormat.RGBA32,false);
   try
   {
    // Start() can load the chapter in this same frame. Frame-cached unscaledTime
    // would count that earlier blocking load as time the notice was visible.
    source.LoadImage(GameFiles.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"PortUI","StartupNotice.png")));picture.texture=source;portNoticeStarted=Time.realtimeSinceStartup;
    while(!portNoticeSkipped&&Time.realtimeSinceStartup-portNoticeStarted<5)yield return null;
   }
   finally{picture.texture=null;Destroy(source);root.gameObject.SetActive(false);Destroy(root.gameObject);portNoticeActive=nativeBootActive=false;}
  }
  IEnumerator PlayOriginalBootNotice()
  {
   // Original parts archive27 entry1, draw1101. Native b5718/b593c:
   // .025 per display callback, then table row1 hold480; input ends hold.
   nativeBootActive=true;bootNoticeHolding=bootNoticeSkipped=false;bootNoticeHoldFrames=bootNoticeFadeIn=bootNoticeFadeOut=0;
   var root=Rect("Original startup notice",screen,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
   var black=root.gameObject.AddComponent<Image>();black.color=Color.black;black.raycastTarget=true;root.SetAsLastSibling();
   Graphic picture;
   Texture2D source=null;
   if(ChinesePresentation)
   {
    picture=ChineseLabel("Chinese startup notice",root,new Vector2(230,-285),new Vector2(1460,510),42,
     "游玩提示\n\n本作品为虚构，人物及团体均与现实无关。\n部分场景包含暴力或可能引起不适的内容。\n\n录制、直播与分享游戏内容时，请遵守发行方的相关规则。",TextAnchor.MiddleCenter);
   }
   else
   {
    var original=Rect("Original parts entry1",root,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080)).gameObject.AddComponent<RawImage>();original.raycastTarget=false;
    source=new Texture2D(2,2,TextureFormat.RGBA32,false);source.LoadImage(GameFiles.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"OriginalUI","StartupNotice.png")));original.texture=source;picture=original;
   }
   SetTitleAlpha(picture,0);
   try
   {
    float alpha=0;
    while(alpha<=1){yield return null;alpha+=.025f;bootNoticeFadeIn++;picture.color=new Color(1,1,1,Mathf.Min(1,alpha));}
    bootNoticeHolding=true;
    while(bootNoticeHoldFrames<480&&!bootNoticeSkipped){yield return null;bootNoticeHoldFrames+=Moonlit.Core.NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0));}
    bootNoticeHolding=false;alpha=1;
    while(alpha>=0){yield return null;alpha-=.025f;bootNoticeFadeOut++;picture.color=new Color(1,1,1,Mathf.Max(0,alpha));}
   }
   finally{if(picture is RawImage rawNotice)rawNotice.texture=null;Destroy(source);root.gameObject.SetActive(false);Destroy(root.gameObject);bootNoticeHolding=nativeBootActive=false;}
  }
  IEnumerator PlayOriginalBoot()
  {
   nativeBootActive=true;bootSkipped=bootNaturalEnd=false;bootError=null;bootLastTime=bootLength=0;bootDecodedFrames=0;ClearPcSelection();
   var root=Rect("Original TYPE-MOON startup",screen,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
   var cover=root.gameObject.AddComponent<Image>();cover.color=Color.black;cover.raycastTarget=true;root.SetAsLastSibling();
   var picture=Rect("Original TM_CI movie",root,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080)).gameObject.AddComponent<RawImage>();picture.raycastTarget=false;picture.enabled=false;
   var target=new RenderTexture(1920,1080,0,RenderTextureFormat.ARGB32);target.Create();
   bootVideo=root.gameObject.AddComponent<VideoPlayer>();bootVideo.playOnAwake=false;bootVideo.isLooping=false;bootVideo.renderMode=VideoRenderMode.RenderTexture;
   bootVideo.targetTexture=target;bootVideo.aspectRatio=VideoAspectRatio.FitInside;bootVideo.audioOutputMode=VideoAudioOutputMode.Direct;bootVideo.waitForFirstFrame=true;
   bootVideo.sendFrameReadyEvents=true;
   bootVideo.frameReady+=(v,frame)=>{bootDecodedFrames++;picture.enabled=true;};
   bootVideo.loopPointReached+=v=>bootNaturalEnd=true;
   bootVideo.errorReceived+=(v,message)=>bootError=message;
   picture.texture=target;
   try
   {
    string bootPath=null;yield return GameFiles.ResolveFileAsync(Path.Combine(Application.streamingAssetsPath,"OriginalUI","TM_CI.mp4"),path=>bootPath=path);bootVideo.url=bootPath;
    if(!File.Exists(bootVideo.url))bootError="Original TM_CI.mp4 is missing";
    else bootVideo.Prepare();
    float deadline=Time.realtimeSinceStartup+30;
    while(bootError==null&&!bootVideo.isPrepared&&Time.realtimeSinceStartup<deadline)yield return null;
    if(bootError==null&&!bootVideo.isPrepared)bootError="TYPE-MOON movie preparation timed out";
    if(bootError==null)
    {
     bootLength=bootVideo.length;
     for(ushort track=0;track<bootVideo.audioTrackCount;track++)bootVideo.SetDirectAudioVolume(track,NativeMovieVolume());
     bootVideo.Play();deadline=Time.realtimeSinceStartup+(float)bootLength+30;
     while(!bootNaturalEnd&&!bootSkipped&&bootError==null&&Time.realtimeSinceStartup<deadline){bootLastTime=Math.Max(bootLastTime,bootVideo.time);yield return null;}
     if(!bootNaturalEnd&&!bootSkipped&&bootError==null)bootError="TYPE-MOON movie playback timed out";
    }
   }
   finally
   {
    bootVideo.Stop();bootVideo.targetTexture=null;bootVideo=null;picture.texture=null;target.Release();Destroy(target);root.gameObject.SetActive(false);Destroy(root.gameObject);nativeBootActive=false;
   }
   if(bootError!=null)Debug.LogWarning("Original startup branding: "+bootError);
  }
 }
}
