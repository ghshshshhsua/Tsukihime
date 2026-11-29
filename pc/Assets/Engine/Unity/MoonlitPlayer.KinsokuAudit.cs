using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class KinsokuGolden{public bool passed;public KinsokuSample[] samples;}
  [Serializable] sealed class KinsokuSample{public string id,input;public int width,height;public BodyFlowGlyph[] records;}
  static bool PackedDashInput(string input)=>input.Any(c=>"―─—Œœ".IndexOf(c)>=0);
  bool KinsokuPensMatch(KinsokuSample sample,out string details)
  {
   var native=(NativeBodyText)body;string plain=Plain(sample.input);var records=sample.records.Where(r=>!r.ruby).ToArray();var indices=Enumerable.Range(0,plain.Length).Where(i=>plain[i]!='\r'&&plain[i]!='\n').ToArray();
   bool ok=native.FlowQualified&&body.text==plain&&records.Length==indices.Length;float error=0;
   if(ok)for(int j=0;j<indices.Length;j++)
   {
    int i=indices[j];var pen=NativeBodyText.Pen(body,i);var source=records[j];
    error=Mathf.Max(error,Mathf.Abs(pen.x-source.position[0]*1920/Screen.width),Mathf.Abs(pen.y+(source.position[1]-records[0].position[1])*1080/Screen.height),Mathf.Abs(NativeBodyText.Advance(body,i)-source.cellWidth*1920/Screen.width));
    ok&=Mathf.Abs(native.HorizontalScale(i)-source.scale[0]/source.scale[1])<.00001f;
   }
   details=sample.id+" max pen/cell error="+error+" reason="+native.FlowUnsupportedReason;return ok&&error<.01f;
  }
  IEnumerator AuditNativeKinsoku()
  {
   var native=(NativeBodyText)body;var source=JsonUtility.FromJson<KinsokuGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-kinsoku-reference.json")));
   var pages=JsonUtility.FromJson<KinsokuGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-kinsoku-pages-reference.json")));
   foreach(bool page in new[]{false,true})
   {
    var golden=page?pages:source;var samples=golden.samples.Where(s=>s.width==Screen.width&&s.height==Screen.height&&(page||s.id.StartsWith("source-"))&&!PackedDashInput(s.input)).ToArray();bool ok=golden.passed&&samples.Length==(page?22:14);string failures="";
    foreach(var sample in samples)
    {
     ruby.SetText(sample.input);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
     if(!KinsokuPensMatch(sample,out string detail)){ok=false;failures+=detail+"; ";}
    }
    AuditCheckResult(page?"original kinsoku restores all22 formerly rejected pages":"original kinsoku restores all14 formerly rejected source lines",ok,"actual production pens/cells/scale; "+samples.Length+" samples; "+failures);
   }
   ruby.SetText(new string('日',28)+"。。本");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();
   bool bounded=native.FlowQualified&&NativeBodyText.Pen(body,26).y==0&&NativeBodyText.Pen(body,27).y<0;
   ruby.SetText(new string('日',26)+"。。。。本");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();
   bounded&=native.FlowQualified&&NativeBodyText.Pen(body,25).y==0&&NativeBodyText.Pen(body,26).y<0;
   AuditCheckResult("original consecutive prohibition retreats bounded one or two cells",bounded,"complete native c471c fixtures: cuts27 and26, not unbounded run movement");

   var ellipsis=source.samples.First(s=>s.width==Screen.width&&s.input==new string('日',28)+"…本");float originalScale=ellipsis.records.First(r=>r.character=="…").scale[0]/ellipsis.records.First(r=>r.character=="…").scale[1];
   ruby.SetText(ellipsis.input);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();bool noHang=native.FlowQualified&&NativeBodyText.Pen(body,28).y<0;
   ruby.SetText("…日");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   var raw=BodyFlowRawLabel(body,"…日");Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
   float QuadWidth(Text view)
   {
    var vertices=view.canvasRenderer.GetMesh().vertices;var shadow=view.GetComponent<Shadow>();int start=shadow!=null&&shadow.enabled?vertices.Length/2:0,count=shadow!=null&&shadow.enabled?6:4;
    return vertices.Skip(start).Take(count).Max(v=>v.x)-vertices.Skip(start).Take(count).Min(v=>v.x);
   }
   native.SourceAtlas.TryGlyph('…',out var ellipsisGlyph);float baseWidth=ellipsisGlyph.cellWidth*native.RequestedSize/40,actual=QuadWidth(body),expected=baseWidth*originalScale;
   AuditCheckResult("original ellipsis is nonhanging with source-proven wider ink",noHang&&Mathf.Abs(actual-expected)<.01f&&Mathf.Abs(actual-baseWidth)>.1f&&Mathf.Abs(NativeBodyText.Advance(body,0)-native.RequestedSize)<.001f,"actual mesh="+actual+" expected="+expected+" original scale="+originalScale+"; fixed cell retained");raw.gameObject.SetActive(false);Destroy(raw.gameObject);
   ruby.Reveal(.25f,1);bool indices=body.text=="…日"&&Mathf.Abs(ruby.CharacterAlpha(0)-.25f)<.001f&&ruby.CharacterAlpha(1)==0;CompleteTextReveal();
   ruby.SetText(new string('日',28)+"。\n本");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();
   AuditCheckResult("hanging punctuation before hard newline advances one row only",native.FlowQualified&&Mathf.Abs(NativeBodyText.Pen(body,30).y+native.LineAdvance)<.01f,"original pages1421/1422 also checked; no added soft plus hard break");
   bool qualified=true;foreach(var sample in source.samples.Where(s=>s.width==Screen.width&&s.id.StartsWith("source-")&&PackedDashInput(s.input)))
   {ruby.SetText(sample.input);CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();qualified&=native.FlowQualified&&body.text==Plain(sample.input);}
   AuditCheckResult("source reveal indices stay unchanged while original packed paragraphs qualify",indices&&qualified,"source text retained; packed output glyph compression is checked separately against original writer records");
  }
 }
}
