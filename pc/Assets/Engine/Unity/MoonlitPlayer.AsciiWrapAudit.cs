using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class AsciiWrapResult {public string id,reason;public bool qualified,passed,sourceAtlas,glyphsMatch,aliasUvMatches=true;public float maxPenCellError,maxScaleError;}
  [Serializable] sealed class AsciiWrapReport {public bool passed,isolatedSaveDataChecked;public int width,height;public List<AsciiWrapResult> samples=new List<AsciiWrapResult>();}
  IEnumerator AsciiWrapAudit()
  {
   var report=new AsciiWrapReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath,width=Screen.width,height=Screen.height};
   if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("ASCII audit requires isolated saves");
   pcInputAuditRunning=uiAuditManual=nativeTransitionManual=nativeGlobalFadeManual=true;
   StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=smoke=nativeSkip=auto=false;
   machine=new StoryMachine(chapter,733);PutSetting(20,1);SetTextHidden(false);body.font=originalUi.Font("story");
   var native=(NativeBodyText)body;native.SourceStyle=0;native.SetWindow(0,0,0);
   var golden=JsonUtility.FromJson<KinsokuGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-ascii-wrap-reference.json")));
   foreach(var sample in golden.samples.Where(s=>s.width==Screen.width&&s.height==Screen.height))
   {
    ruby.SetText(sample.input);CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    string plain=Plain(sample.input);var records=sample.records.Where(r=>!r.ruby).ToArray();var indices=Enumerable.Range(0,plain.Length).Where(i=>plain[i]!='\r'&&plain[i]!='\n'&&!native.IsSuppressed(i)).ToArray();
    float error=0,scaleError=0;bool glyphsMatch=records.Length==indices.Length,aliasUvMatches=true;if(!glyphsMatch)error=float.MaxValue;
    else for(int j=0;j<indices.Length;j++)
    {
     int i=indices[j];var pen=NativeBodyText.Pen(body,i);var source=records[j];
     error=Mathf.Max(error,Mathf.Abs(pen.x-source.position[0]*1920/Screen.width),Mathf.Abs(pen.y+(source.position[1]-records[0].position[1])*1080/Screen.height),Mathf.Abs(NativeBodyText.Advance(body,i)-source.cellWidth*1920/Screen.width));
     scaleError=Mathf.Max(scaleError,Mathf.Abs(native.HorizontalScale(i)-source.scale[0]/source.scale[1]));
     glyphsMatch&=native.GlyphCharacter(i).ToString()==source.character||(NativePackedText.IsDash(plain[i])&&source.character=="Œ");
     if(source.character=="¼")
     {
      var atlas=native.SourceAtlas;aliasUvMatches&=atlas!=null&&atlas.TryGlyph('¼',native.SourceFamily(i),out _);
      if(aliasUvMatches&&atlas.TryGlyph('¼',native.SourceFamily(i),out var glyph))
      {
       var mesh=body.canvasRenderer.GetMesh();int stride=bodyShadow.enabled?6:4,main=bodyShadow.enabled?mesh.vertexCount/2:0;
       var uv=mesh.uv.Skip(main+i*stride).Take(stride).ToArray();var expected=atlas.Info(glyph);
       aliasUvMatches&=uv.Length==stride&&Mathf.Abs(uv.Min(v=>v.x)-expected.uvTopLeft.x)<.00001f&&Mathf.Abs(uv.Max(v=>v.x)-expected.uvTopRight.x)<.00001f&&Mathf.Abs(uv.Min(v=>v.y)-expected.uvBottomLeft.y)<.00001f&&Mathf.Abs(uv.Max(v=>v.y)-expected.uvTopLeft.y)<.00001f;
      }
     }
    }
    report.samples.Add(new AsciiWrapResult{id=sample.id,qualified=native.FlowQualified,reason=native.FlowUnsupportedReason,sourceAtlas=native.SourceAtlas!=null,glyphsMatch=glyphsMatch,aliasUvMatches=aliasUvMatches,maxPenCellError=error,maxScaleError=scaleError,passed=native.FlowQualified&&body.text==plain&&glyphsMatch&&aliasUvMatches&&error<.01f&&scaleError<.0001f});
    if(sample.id.StartsWith("actual-")){var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,sample.id+".png"),image.EncodeToPNG());Destroy(image);}
   }
   report.passed=golden.passed&&report.samples.Count>0&&report.samples.All(s=>s.passed);
   File.WriteAllText(Path.Combine(SmokeRoot,"ascii-wrap-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
