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
  [Serializable] sealed class AlternateBodyGolden{public bool passed;public AlternateBodySample[] samples;}
  [Serializable] sealed class AlternateBodyGlyph{public string character;public bool ruby;public float[] position,layoutPosition,scale;public float cellWidth,quadLeft;}
  [Serializable] sealed class AlternateBodySample{public string id,input;public int scene,mode,width,height;public AlternateBodyGlyph[] records;}
  [Serializable] sealed class AlternateBodyResult{public string id,reason,details;public int mode,sourceGlyphs,actualGlyphs;public bool qualified,passed,sourceAtlas;public float maxPenCellError,maxScaleError,maxInkTopError,maxRubyXError,maxRubyMeshXError,maxRubyMeshYError;}
  [Serializable] sealed class AlternateBodyReport{public bool passed,isolatedSaveDataChecked;public int width,height;public List<AlternateBodyResult> samples=new List<AlternateBodyResult>();}
  IEnumerator AlternateBodyAudit()
  {
   var report=new AlternateBodyReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")&&SaveRoot!=LegacyFullStorySaveRoot};
   if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("Alternate body audit needs isolated saves");
   pcInputAuditRunning=uiAuditManual=nativeTransitionManual=nativeGlobalFadeManual=true;
   StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=smoke=nativeSkip=auto=false;
   PutSetting(20,0);SetTextHidden(false);body.font=originalUi.Font("story");var native=(NativeBodyText)body;
   var golden=JsonUtility.FromJson<AlternateBodyGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-alternate-body-reference.json")));
   foreach(var sample in golden.samples.Where(s=>s.width==Screen.width&&s.height==Screen.height))
   {
    machine=new StoryMachine(chapter,sample.scene>0?sample.scene:1018);machine.State.variables.Add(new Variable{name="F1105",value=sample.mode});machine.Restore(machine.State);ApplyBodyWindow();
    ruby.SetText(sample.input);CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    var plain=NativeBodyControls.Analyze(NativeInlineText.Normalize(sample.input,out _)).plain;
    var records=sample.records.Where(r=>!r.ruby).ToArray();var indices=Enumerable.Range(0,plain.Length).Where(i=>plain[i]!='\r'&&plain[i]!='\n'&&!native.IsSuppressed(i)).ToArray();
    float error=0,scaleError=0,inkError=0,rubyError=0,rubyMeshError=0,rubyMeshYError=0;string meshDetail="";bool matches=records.Length==indices.Length;
    if(matches)for(int j=0;j<indices.Length;j++)
    {
     int i=indices[j];var pen=NativeBodyText.Pen(body,i);var source=records[j];
     var xy=source.layoutPosition??source.position;var first=records[0].layoutPosition??records[0].position;
     error=Mathf.Max(error,Mathf.Abs(pen.x-xy[0]*1920/Screen.width),Mathf.Abs(pen.y+(xy[1]-first[1])*1080/Screen.height),Mathf.Abs(NativeBodyText.Advance(body,i)-source.cellWidth*1920/Screen.width));
     scaleError=Mathf.Max(scaleError,Mathf.Abs(native.HorizontalScale(i)-source.scale[0]/source.scale[1]));
     matches&=native.GlyphCharacter(i).ToString()==source.character||(NativePackedText.IsDash(plain[i])&&source.character=="Œ");
     if(source.layoutPosition!=null)
     {
      var mesh=body.canvasRenderer.GetMesh();int stride=bodyShadow.enabled?6:4,main=bodyShadow.enabled?mesh.vertexCount/2:0;
      int ordinal=Enumerable.Range(0,i).Count(k=>plain[k]!='\r'&&plain[k]!='\n');var quad=mesh.vertices.Skip(main+ordinal*stride).Take(stride).ToArray();
      if(quad.Length!=stride){matches=false;meshDetail+=" missingQuad index="+i+" ordinal="+ordinal+" verts="+mesh.vertexCount+" stride="+stride;}
      else inkError=Mathf.Max(inkError,Mathf.Abs(quad.Max(v=>v.y)+source.position[1]*1080/Screen.height));
     }
    }
    var rubyRecords=sample.records.Where(r=>r.ruby).ToArray();int reading=0;
    foreach(var label in body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.gameObject.activeInHierarchy&&t.name=="Ruby"))
    {
     matches&=label.SourceAtlas!=null;
     for(int i=0;i<label.text.Length;i++)
     {
      if(reading>=rubyRecords.Length){matches=false;break;}var record=rubyRecords[reading++];
      rubyError=Mathf.Max(rubyError,Mathf.Abs(label.rectTransform.anchoredPosition.x+label.Pen(i).x-record.position[0]*1920/Screen.width));
      scaleError=Mathf.Max(scaleError,Mathf.Abs(label.RequestedSize/40*NativeRubyPacked.Scale(label.text[i])-record.scale[0]*1920/Screen.width));
      var readingMesh=label.canvasRenderer.GetMesh();var quad=readingMesh.vertices.Skip(i*4).Take(4).ToArray();
      if(quad.Length!=4){matches=false;meshDetail+=" missingRubyQuad text="+label.text+" index="+i+" verts="+readingMesh.vertexCount;}
      else if(label.SourceAtlas!=null&&label.SourceAtlas.TryGlyph(NativeRubyPacked.Character(label.text[i]),label.SourceFamily,out var glyph)&&glyph.width>0)
      {
       rubyMeshError=Mathf.Max(rubyMeshError,Mathf.Abs(label.rectTransform.anchoredPosition.x+quad.Min(v=>v.x)*label.rectTransform.localScale.x-record.quadLeft*1920/Screen.width));
       // The source record is captured at the original glyph writer after
       // its cache baseline offset, so compare actual mesh ink tops directly.
       rubyMeshYError=Mathf.Max(rubyMeshYError,Mathf.Abs(label.rectTransform.anchoredPosition.y+quad.Max(v=>v.y)*label.rectTransform.localScale.y+record.position[1]*1080/Screen.height));
      }
     }
    }
    matches&=reading==rubyRecords.Length;
    report.samples.Add(new AlternateBodyResult{id=sample.id,mode=sample.mode,sourceGlyphs=records.Length,actualGlyphs=indices.Length,qualified=native.FlowQualified,reason=native.FlowUnsupportedReason,details="matches="+matches+" plain="+(body.text==plain)+" mode="+native.WindowMode+" ruby="+reading+"/"+rubyRecords.Length+meshDetail+" glyphs="+new string(indices.Select(i=>native.GlyphCharacter(i)).ToArray())+" expected="+string.Concat(records.Select(r=>r.character)),sourceAtlas=native.SourceAtlas!=null,maxPenCellError=error,maxScaleError=scaleError,maxInkTopError=inkError,maxRubyXError=rubyError,maxRubyMeshXError=rubyMeshError,maxRubyMeshYError=rubyMeshYError,passed=matches&&body.text==plain&&native.FlowQualified&&native.SourceAtlas!=null&&native.WindowMode==sample.mode&&error<.01f&&scaleError<.0001f&&inkError<.01f&&rubyError<.01f&&rubyMeshError<.01f&&rubyMeshYError<.01f});
    if(!matches||new[]{"scene1018-pc218","scene1018-pc262","scene1018-pc820","scene1018-pc1832","scene1018-pc1873"}.Contains(sample.id)){var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,sample.id+".png"),image.EncodeToPNG());Destroy(image);}
   }
   report.passed=golden.passed&&report.samples.Count>0&&report.samples.Count==golden.samples.Count(s=>s.width==Screen.width&&s.height==Screen.height)&&report.samples.All(s=>s.passed);
   File.WriteAllText(Path.Combine(SmokeRoot,"alternate-body-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
