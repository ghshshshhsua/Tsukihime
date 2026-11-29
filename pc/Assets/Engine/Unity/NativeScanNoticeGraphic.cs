using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 // Root calls Present from the original display callback, using the independently
 // owned request/clock state. No Update or wall-clock approximation lives here.
 public sealed class NativeScanNoticeGraphic:MonoBehaviour
 {
  OriginalUiAssets assets;RawImage mode,notice;
  public RawImage ModeImage=>mode;public RawImage NoticeImage=>notice;
  public void Initialize(OriginalUiAssets assets)
  {
   this.assets=assets;mode=Create("Original operation mode");notice=Create("Original operation notice");
   mode.gameObject.SetActive(false);notice.gameObject.SetActive(false);
  }
  RawImage Create(string name)
  {
   var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(transform,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);var image=rect.gameObject.AddComponent<RawImage>();image.raycastTarget=false;return image;
  }
  void Apply(RawImage image,NativeScanNoticePresentation.Frame frame)
  {
   image.gameObject.SetActive(frame.visible);if(!frame.visible)return;
   image.texture=assets.Texture(frame.texture);image.rectTransform.anchoredPosition=new Vector2(frame.x,-frame.y);image.rectTransform.sizeDelta=new Vector2(frame.width,frame.height);image.uvRect=new Rect((float)frame.left/frame.atlasWidth,1f-(float)(frame.top+frame.cropHeight)/frame.atlasHeight,(float)frame.cropWidth/frame.atlasWidth,(float)frame.cropHeight/frame.atlasHeight);image.color=new Color32(255,255,255,frame.alpha);
  }
  public void Present(bool noticeActive,int noticeKind,float noticeProgress,int modeKind,float modeAlpha)
  {Apply(mode,NativeScanNoticePresentation.Mode(modeKind,modeAlpha));Apply(notice,NativeScanNoticePresentation.Notice(noticeActive,noticeKind,noticeProgress));}
 }
}
