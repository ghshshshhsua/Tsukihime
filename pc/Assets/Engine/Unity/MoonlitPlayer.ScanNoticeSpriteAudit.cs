using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class ScanSpriteGolden {public bool passed;public ScanSpriteSample[] notices,modes;}
  [Serializable] sealed class ScanSpriteSample {public int width,height,kind;public float progress,alphaAfter;public ScanSpriteDraw[] draw;}
  [Serializable] sealed class ScanSpriteDraw {public uint color;public float[] physicalRect,uv;}
  IEnumerator AuditNativeScanNoticeSprites(NativeScanNoticeGraphic graphic)
  {
   if(graphic==null)throw new InvalidOperationException("Production native scan notice graphic must be initialized before its audit");
   var golden=JsonUtility.FromJson<ScanSpriteGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-scan-notice-sprite-golden.json")));bool geometry=golden.passed,uvs=true,colors=true;
   var views=new[]{graphic.ModeImage,graphic.NoticeImage};var active=views.Select(v=>v.gameObject.activeSelf).ToArray();var textures=views.Select(v=>v.texture).ToArray();var rects=views.Select(v=>v.uvRect).ToArray();var positions=views.Select(v=>v.rectTransform.anchoredPosition).ToArray();var sizes=views.Select(v=>v.rectTransform.sizeDelta).ToArray();var priorColors=views.Select(v=>v.color).ToArray();
   try
   {
    foreach(bool mode in new[]{false,true})foreach(var sample in (mode?golden.modes:golden.notices).Where(s=>s.width==Screen.width&&s.height==Screen.height))
    {
     graphic.Present(!mode,sample.kind,sample.progress,mode?sample.kind:0,sample.alphaAfter);Canvas.ForceUpdateCanvases();var view=mode?graphic.ModeImage:graphic.NoticeImage;var source=sample.draw.Single();var corners=new Vector3[4];view.rectTransform.GetWorldCorners(corners);var lower=RectTransformUtility.WorldToScreenPoint(null,corners[0]);var upper=RectTransformUtility.WorldToScreenPoint(null,corners[2]);var expected=source.physicalRect;
     geometry&=view.gameObject.activeSelf&&Mathf.Abs(lower.x-expected[0])<.02f&&Mathf.Abs(Screen.height-upper.y-expected[1])<.02f&&Mathf.Abs(upper.x-lower.x-expected[2])<.02f&&Mathf.Abs(upper.y-lower.y-expected[3])<.02f;
     var r=view.uvRect;uvs&=view.texture==originalUi.Texture(mode?"display/05":"display/07")&&Mathf.Abs(r.x-source.uv[0])<.00001f&&Mathf.Abs(r.y-(1-source.uv[3]))<.00001f&&Mathf.Abs(r.width-(source.uv[2]-source.uv[0]))<.00001f&&Mathf.Abs(r.height-(source.uv[3]-source.uv[1]))<.00001f;
     colors&=((Color32)view.color).a==(byte)(source.color>>24)&&!view.raycastTarget;
    }
    AuditCheckResult("native scan notice and operation icon physical rectangles",geometry,"Production Canvas against108 original descriptors at3 sizes; active output subset; strict .02 physical pixel");
    AuditCheckResult("native scan notice and operation icon source UVs",uvs,"resource3b→display07/resource39→display05; original top-left UV converted once");
    AuditCheckResult("native scan icon keeps original packed alpha and no input hit",colors,"kind5 .6 before truncating8-bit alpha; all other kinds original alpha");
    graphic.Present(false,2,1,0,1);AuditCheckResult("native scan sprite zero-state and type-zero gates",!graphic.NoticeImage.gameObject.activeSelf&&!graphic.ModeImage.gameObject.activeSelf,"original no draw gates, no fabricated skip notice type0");
    graphic.Present(true,2,.5f,4,1);Canvas.ForceUpdateCanvases();AuditCheckResult("native notice uses source overshoot without screen translation",Mathf.Abs(graphic.NoticeImage.rectTransform.sizeDelta.x-468)<.001f&&Mathf.Abs(graphic.NoticeImage.rectTransform.anchoredPosition.x)<.001f,"nativead0f0(.5*9) xScale1.125; stays at original left edge");
    AuditCheckResult("native operation icon uses original centered anchor",Mathf.Abs(graphic.ModeImage.rectTransform.anchoredPosition.x-1836)<.001f&&Mathf.Abs(graphic.ModeImage.rectTransform.anchoredPosition.y+48)<.001f&&graphic.ModeImage.rectTransform.sizeDelta==new Vector2(88,88),"nativeflags14 custom .5 pivot converted to top-left, center1880,92; old uncentered path offset44 rejected");
    yield return CaptureFrame(Path.Combine(SmokeRoot,"native-scan-notice-sprites-"+Screen.width+"x"+Screen.height+".png"));
   }
   finally
   {
    for(int i=0;i<views.Length;i++){views[i].gameObject.SetActive(active[i]);views[i].texture=textures[i];views[i].uvRect=rects[i];views[i].rectTransform.anchoredPosition=positions[i];views[i].rectTransform.sizeDelta=sizes[i];views[i].color=priorColors[i];}
   }
  }
 }
}
