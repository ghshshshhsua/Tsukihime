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
  [Serializable] sealed class BodyControlGolden{public bool passed;public BodyControlSample[] samples;}
  [Serializable] sealed class BodyControlSample{public string input;public int[] objectColours;}
  IEnumerator AuditNativeBodyControls()
  {
   var golden=JsonUtility.FromJson<BodyControlGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"original-controls.json")));
   bool priorMenu=menuOpen;menuOpen=true;int priorStyle=Setting(20),cases=0;bool colors=golden.passed,families=true,readings=true;string failures="";
   foreach(int style in new[]{0,2})
   {
    PutSetting(20,style==0?0:1);ApplyBodyWindow();
    foreach(var sample in golden.samples)
    {
     ruby.SetText(sample.input);CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
     var native=(NativeBodyText)body;var atlas=native.SourceAtlas;var mesh=body.canvasRenderer.GetMesh();var tint=mesh.colors32;var uv=mesh.uv;int stride=bodyShadow.enabled?6:4,main=bodyShadow.enabled?mesh.vertexCount/2:0,quad=0;
     bool local=native.FlowQualified&&atlas!=null&&atlas.FamilyGlyphCount(1)>=547;
     for(int i=0;i<body.text.Length;i++)
     {
      if(body.text[i]=='\r'||body.text[i]=='\n')continue;int at=main+quad++*stride;if(native.IsSuppressed(i))continue;
      if(at+stride>tint.Length||atlas==null||!atlas.TryGlyph(native.GlyphCharacter(i),native.SourceFamily(i),out var glyph)){local=false;continue;}
      if(glyph.width==0||glyph.height==0)continue;
      colors&=tint[at].r==sample.objectColours[0]&&tint[at].g==sample.objectColours[1]&&tint[at].b==sample.objectColours[2];
      var expected=atlas.Info(glyph);var corners=uv.Skip(at).Take(stride).ToArray();local&=Mathf.Abs(corners.Min(v=>v.x)-expected.uvTopLeft.x)<.00001f&&Mathf.Abs(corners.Max(v=>v.x)-expected.uvTopRight.x)<.00001f&&Mathf.Abs(corners.Min(v=>v.y)-expected.uvBottomLeft.y)<.00001f&&Mathf.Abs(corners.Max(v=>v.y)-expected.uvTopLeft.y)<.00001f;
     }
     if(sample.input=="日@g本@h語")local&=native.SourceFamily(0)==0&&native.SourceFamily(1)==1&&native.SourceFamily(2)==0;
     if(sample.input.StartsWith("@g"))local&=Enumerable.Range(0,body.text.Length).All(i=>body.text[i]=='\n'||native.SourceFamily(i)==1);
     foreach(var label in body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.name=="Ruby"))
     {
      var c=(Color32)label.color;readings&=c.r==sample.objectColours[0]&&c.g==sample.objectColours[1]&&c.b==sample.objectColours[2]&&label.SourceAtlas==atlas;
      if(sample.input.StartsWith("@g"))readings&=label.SourceFamily==1;
      var lu=label.canvasRenderer.GetMesh().uv;
      for(int i=0;i<label.text.Length;i++)
      {
       if(atlas==null||!atlas.TryGlyph(label.text[i],label.SourceFamily,out var glyph)||lu.Length<(i+1)*4){readings=false;continue;}var expected=atlas.Info(glyph);var actual=lu.Skip(i*4).Take(4).ToArray();readings&=Mathf.Abs(actual.Min(v=>v.x)-expected.uvTopLeft.x)<.00001f&&Mathf.Abs(actual.Max(v=>v.x)-expected.uvTopRight.x)<.00001f;
      }
     }
     families&=local;if(!local&&failures.Length<2000)failures+="style="+style+" input="+sample.input+" reason="+native.FlowUnsupportedReason+"; ";cases++;
    }
   }
   PutSetting(20,priorStyle);ApplyBodyWindow();menuOpen=priorMenu;
   AuditCheckResult("native message colour controls tint the actual body mesh",colors&&golden.samples.Length==16&&cases==golden.samples.Length*2,"original object18970 colours; "+golden.samples.Length+" original inputs x styles0/2; includes late control affecting earlier glyphs; "+failures);
   AuditCheckResult("native gothic controls select original source glyph UV",families&&golden.samples.Length==16&&cases==golden.samples.Length*2,"family0 Mincho / family1 Gothic, same atlas; actual mixed @g/@h source indices and original masks; "+failures);
   AuditCheckResult("native ruby inherits original message tint and gothic source glyphs",readings,"actual ruby label meshUV, original object tint and cache family, both source styles");
   yield return AuditNativeBodyReverse();yield return AuditNativeSquareRepeatInk();
  }
  IEnumerator AuditNativeSquareRepeatInk()
  {
   var golden=JsonUtility.FromJson<BodySquareGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"actual-getglyph-reference.json")));int prior=Setting(20);bool correct=golden.passed,negative=true;string detail="";
   foreach(int style in new[]{0,2})foreach(int family in new[]{0,1})
   {
    PutSetting(20,style==0?0:1);ApplyBodyWindow();ruby.SetText((family==1?"@g":"")+"日■■本");CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    var native=(NativeBodyText)body;var atlas=native.SourceAtlas;var mesh=body.canvasRenderer.GetMesh();int stride=bodyShadow.enabled?6:4,main=bodyShadow.enabled?mesh.vertexCount/2:0;
    bool local=native.FlowQualified&&native.GlyphCharacter(1)=='¼'&&native.IsSuppressed(2)&&atlas!=null&&atlas.TryGlyph('¼',family,out var alias)&&atlas.TryGlyph('■',family,out var square);
    if(local&&atlas.TryGlyph('¼',family,out var glyph)&&atlas.TryGlyph('■',family,out var source))
    {
     var expected=atlas.Info(glyph);var uv=mesh.uv.Skip(main+stride).Take(stride).ToArray();local&=uv.Length==stride&&Mathf.Abs(uv.Min(v=>v.x)-expected.uvTopLeft.x)<.00001f&&Mathf.Abs(uv.Max(v=>v.x)-expected.uvTopRight.x)<.00001f&&Mathf.Abs(uv.Min(v=>v.y)-expected.uvBottomLeft.y)<.00001f&&Mathf.Abs(uv.Max(v=>v.y)-expected.uvTopLeft.y)<.00001f;
     if(style==0)
     {
      var original=golden.samples.Single(s=>s.family==family).records.Single(r=>r.character=="¼");float scale=native.RequestedSize/40*native.HorizontalScale(1),expectedLeft=native.Pens[1].x+(native.Advances[1]-original.sourceAdvance*scale)*.5f+original.sourceBearingX*scale,actualLeft=mesh.vertices.Skip(main+stride).Take(stride).Min(v=>v.x);local&=Mathf.Abs(expectedLeft-actualLeft)<.01f;detail+=" left="+actualLeft+" originalCache="+expectedLeft;
     }
     negative&=glyph.bitmapSha256!=source.bitmapSha256;detail+=" style="+style+" family="+family+" alias="+glyph.width+"x"+glyph.height+" bearing="+glyph.bearing+" sourceSquareBearing="+source.bearing+" matches="+local;
    }
    correct&=local;
   }
   PutSetting(20,prior);ApplyBodyWindow();AuditCheckResult("square repeat uses the original quarter alias mask and rejects source-square substitution",correct&&negative,"original tag13(count,¼); original SDK alias/source masks differ in both families/styles; actual body quadUV;"+detail);
  }
  [Serializable] sealed class BodySquareGolden{public bool passed;public BodySquareSample[] samples;}
  [Serializable] sealed class BodySquareSample{public int family;public BodySquareRecord[] records;}
  [Serializable] sealed class BodySquareRecord{public string character;public float sourceAdvance,sourceBearingX;}
  [Serializable] sealed class BodyReverseGolden{public bool passed;public BodyReverseSample[] samples;}
  [Serializable] sealed class BodyReverseSample{public string input;public BodyReverseRecord[] records;public float[] postOffsetX;}
  [Serializable] sealed class BodyReverseRecord{public bool ruby;public float[] position;}
  IEnumerator AuditNativeBodyReverse()
  {
   var golden=JsonUtility.FromJson<BodyReverseGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-body-reverse-player-reference.json")));bool correct=golden.passed,priorMenu=menuOpen;menuOpen=true;int cases=0;float error=0;string failures="";
   foreach(var sample in golden.samples)
   {
    ruby.SetText(sample.input);CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();var native=(NativeBodyText)body;bool local=native.FlowQualified;int source=0,reading=0;
    var sourceIndices=Enumerable.Range(0,body.text.Length).Where(i=>body.text[i]!='\n'&&body.text[i]!='\r'&&!native.IsSuppressed(i)).ToArray();var labels=body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.name=="Ruby").ToArray();var rubyPens=labels.SelectMany(t=>Enumerable.Range(0,t.text.Length).Select(i=>t.rectTransform.anchoredPosition.x+t.Pen(i).x)).ToArray();
    for(int n=0;n<sample.records.Length;n++)
    {
     var record=sample.records[n];float expected=record.position[0]+sample.postOffsetX[n],actual=0;
     if(record.ruby){if(reading>=rubyPens.Length){local=false;break;}actual=rubyPens[reading++];}
     else{if(source>=sourceIndices.Length){local=false;break;}actual=native.Pens[sourceIndices[source++]].x;}
     float delta=Mathf.Abs(actual-expected);error=Mathf.Max(error,delta);local&=delta<.01f;
    }
    local&=source==sourceIndices.Length&&reading==rubyPens.Length;correct&=local;if(!local)failures+=sample.input+"; ";cases++;
   }
   menuOpen=priorMenu;AuditCheckResult("native reverse control moves emitted body and ruby records without reversing reveal",correct&&cases==6,"6 original c5 post-layout samples including actual source4533, hard break and ruby emission; maxXError="+error+"; "+failures);
  }
 }
}
