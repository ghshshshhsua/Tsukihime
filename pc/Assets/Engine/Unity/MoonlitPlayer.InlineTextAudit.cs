using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;

namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class InlineGolden{public bool passed;public InlineSample[] samples;}
  [Serializable] sealed class InlineSample{public int line,width,height,setting;public string input;public InlineFields fields;public InlineGlyph[] records;public InlineState[] states;}
  [Serializable] sealed class InlineFields{public float[] marker,metrics;}
  [Serializable] sealed class InlineGlyph{public string character;public bool ruby;public float[] position,scale;}
  [Serializable] sealed class InlineState{public float visible;public int count;public InlineDraw[] draws;}
  [Serializable] sealed class InlineDraw{public string kind,record;public int index;public float[] rect,color,values;}
  IEnumerator InlineTextRegressionAudit()
  {
   audit=new AuditReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")&&SaveRoot!=LegacyFullStorySaveRoot};
   if(!audit.isolatedSaveDataChecked)throw new InvalidOperationException("Inline audit requires isolated saves");
   Directory.CreateDirectory(SmokeRoot);pcInputAuditRunning=uiAuditManual=true;
   StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;SetTextHidden(false);
   yield return AuditNativeInlineText();
   audit.passed=audit.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"inline-regression.json"),JsonUtility.ToJson(audit,true));Application.Quit(audit.passed?0:1);
  }
  IEnumerator AuditNativeInlineText()
  {
   string path=Path.Combine(SmokeRoot,"text-order-20261023","inline","body-reference.json");
   if(!File.Exists(path)){AuditCheckResult("original inline text fixture supplied",false,path);yield break;}
   var golden=JsonUtility.FromJson<InlineGolden>(File.ReadAllText(path));
   var native=(NativeBodyText)body;var overlay=body.GetComponent<NativeInlineOverlay>();bool priorMenu=menuOpen;int priorSetting=Setting(20);menuOpen=true;
   bool source=golden.passed&&overlay!=null,pens=true,meshes=true,counts=true;int lines=0,states=0;float penError=0,rectError=0;string details="";
   foreach(var sample in golden.samples.Where(s=>s.width==Screen.width&&s.height==Screen.height))
   {
    PutSetting(20,sample.setting);ApplyBodyWindow();
    ruby.SetText(sample.input);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    NativeInlineText.Normalize(sample.input,out var spans);string plain=Plain(sample.input);source&=body.text==plain&&!body.text.Contains(NativeInlineText.Token)&&!body.text.Contains(NativeInlineText.ZapToken)&&spans.Length==1&&overlay.Views.Count==1&&native.FlowQualified;
    if(sample.line==3571){var capture=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"zap-line-3571-style"+sample.setting+".png"),capture.EncodeToPNG());Destroy(capture);}
    var original=sample.records.Where(r=>!r.ruby).ToArray();int at=0;
    for(int i=0;i<plain.Length;)
    {
     if(plain[i]=='\r'||plain[i]=='\n'){i++;continue;}
     if(at>=original.Length||i>=native.Pens.Count){pens=false;break;}
     var actual=native.Pens[i];var expected=original[at++];float error=Mathf.Max(Mathf.Abs(actual.x-expected.position[0]*1920/Screen.width),Mathf.Abs(actual.y+(expected.position[1]-original[0].position[1])*1080/Screen.height));penError=Mathf.Max(penError,error);pens&=error<.004f;
     i+=NativePackedText.IsPacked(plain[i])?NativePackedText.RunLength(plain,i):1;
    }
    pens&=at==original.Length;
    foreach(var state in sample.states)
    {
     ruby.Reveal(state.visible,1);yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
     var view=overlay.Views[0];counts&=view.shown==Mathf.Max(0,state.count);bool active=state.count>0;meshes&=view.image.gameObject.activeSelf==active;
     if(active)
     {
      var sourceDraw=state.draws.Last(d=>d.kind=="geometry");var size=view.image.rectTransform.sizeDelta;
      rectError=Mathf.Max(rectError,Mathf.Abs(size.x-sourceDraw.rect[0]*1920/Screen.width),Mathf.Abs(size.y-sourceDraw.rect[1]*1080/Screen.height));
      var mesh=view.image.canvasRenderer.GetMesh();var uv=mesh.uv;var rect=view.image.uvRect;var bytes=new byte[sourceDraw.record.Length/2];for(int i=0;i<bytes.Length;i++)bytes[i]=Convert.ToByte(sourceDraw.record.Substring(i*2,2),16);
      float originalU=BitConverter.ToSingle(bytes,80),originalV=BitConverter.ToSingle(bytes,84),originalWidth=BitConverter.ToSingle(bytes,88),originalHeight=BitConverter.ToSingle(bytes,92);
      meshes&=mesh.vertexCount==4&&uv.Length==4&&Mathf.Abs(uv.Min(u=>u.x)-originalU)<.00001f&&Mathf.Abs(uv.Max(u=>u.x)-originalU-originalWidth)<.00001f&&Mathf.Abs(uv.Max(u=>u.y)-(1-originalV))<.00001f&&Mathf.Abs(uv.Min(u=>u.y)-(1-originalV-originalHeight))<.00001f;
      float expectedMarker=sample.fields.marker[0]*1920/Screen.width;
      rectError=Mathf.Max(rectError,Mathf.Abs(view.image.rectTransform.anchoredPosition.x-expectedMarker));
      float expectedTop=-(sample.fields.marker[1]-sourceDraw.rect[1])*1080/Screen.height;
      rectError=Mathf.Max(rectError,Mathf.Abs(view.image.rectTransform.anchoredPosition.y-expectedTop));
      int texture=state.draws.First(d=>d.kind=="texture").index;meshes&=view.image.texture.name.Contains(texture==143?"display/27":"display/28");
      meshes&=view.shadow.gameObject.activeSelf==(sample.setting==0);
      if(sample.setting==0)
      {
       var shadow=view.shadow.rectTransform.anchoredPosition-view.image.rectTransform.anchoredPosition;var originalShadow=state.draws.First(d=>d.kind=="geometry");
       rectError=Mathf.Max(rectError,Mathf.Abs(shadow.x-4.5f),Mathf.Abs(shadow.y+4.5f));meshes&=Mathf.Abs(view.shadow.color.a-originalShadow.color[3])<.00001f;
      }
     }
     states++;
    }
    lines++;
   }
   details="lines="+lines+" states="+states+" original pen error="+penError+" rectangle error="+rectError;
   int expectedLines=golden.samples.Count(s=>s.width==Screen.width&&s.height==Screen.height);
   AuditCheckResult("all supplied original inline sources reserve one cell per token",source&&lines==expectedLines&&lines>0,details);
   AuditCheckResult("inline placeholders and following packed text retain original pens",pens&&penError<.004f,details);
   AuditCheckResult("inline block count follows original completed-glyph reveal",counts&&states==golden.samples.Where(s=>s.width==Screen.width&&s.height==Screen.height).Sum(s=>s.states.Length),details);
   AuditCheckResult("inline image reaches actual mesh without literal source token",meshes&&rectError<.004f,details);PutSetting(20,priorSetting);ApplyBodyWindow();menuOpen=priorMenu;
  }
 }
}
