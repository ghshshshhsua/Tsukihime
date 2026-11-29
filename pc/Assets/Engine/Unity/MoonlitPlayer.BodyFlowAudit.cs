using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class BodyMarkerGolden {public bool passed;public BodyMarkerSample[] samples;}
  [Serializable] sealed class BodyMarkerSample {public int width;public float resetX;public BodyMarkerInput ordinary,marked;}
  [Serializable] sealed class BodyMarkerInput {public string input;}
  [Serializable] sealed class BodyFlowGolden {public bool passed;public BodyFlowSample[] samples;public BodyFlowSetting[] settingMapping;}
  [Serializable] sealed class BodyFlowSetting {public int setting20,descriptorFamily,descriptorLineAllowance,objectFamily,objectLineAllowance;}
  [Serializable] sealed class BodyFlowSample {public int width,height;public string input,prepared;public BodyFlowGlyph[] records;public BodyFlowContract[] contracts;}
  [Serializable] sealed class BodyFlowContract {public int spread;public int[] counts;public BodyFlowMeasure[] measures;}
  [Serializable] sealed class BodyFlowMeasure {public float result,spacing;}
  [Serializable] sealed class BodyFlowGlyph {public string character;public bool ruby;public float[] position,scale;public float cellWidth,quadLeft;public int sourceAdvance,sourceBearingX;}
  static string[] NativePreparedReadings(string text)
  {
   var result=new List<string>();for(int i=0;i<text.Length;i++)if(text[i]==3){int end=text.IndexOf((char)4,i+1);if(end<0)throw new InvalidDataException("Native reading terminator missing");string value=text.Substring(i+1,end-i-1);if(value.Length>0)result.Add(value);i=end;}return result.ToArray();
  }
  Text BodyFlowRawLabel(Text reference,string value)
  {
   var rect=Rect("Body flow source glyph calibration",reference.transform.parent,new Vector2(0,1),reference.rectTransform.anchoredPosition,reference.rectTransform.rect.size);var label=rect.gameObject.AddComponent<Text>();label.font=reference.font;label.fontSize=reference.fontSize;label.fontStyle=reference.fontStyle;label.alignment=reference.alignment;label.lineSpacing=1;label.horizontalOverflow=HorizontalWrapMode.Overflow;label.verticalOverflow=VerticalWrapMode.Overflow;label.supportRichText=false;label.raycastTarget=false;label.color=Color.clear;label.canvasRenderer.cullTransparentMesh=false;label.text=value;return label;
  }
  bool BodyFallbackSourceCell(out string detail)
  {
   var native=(NativeBodyText)body;var view=body.GetComponentsInChildren<Text>().FirstOrDefault(t=>t.name=="Original fallback U+0100");detail="missing caption view";if(view==null||!native.FlowQualified||view.cachedTextGenerator.characters.Count==0)return false;
   float baseline;int raster;CharacterInfo info;if(!NativeTextGlyphMetrics.TryBaseline(view,0,out baseline,out raster,out info)){detail="no actual caption UV metric";return false;}
   var cursor=view.cachedTextGenerator.characters[0].cursorPos/view.pixelsPerUnit;var scale=view.rectTransform.localScale;float natural=info.advance/view.pixelsPerUnit*scale.x;var pen=NativeBodyText.Pen(body,1);var actual=view.rectTransform.anchoredPosition+new Vector2(cursor.x*scale.x,cursor.y*scale.y);var expected=pen+new Vector2((native.Advances[1]-natural)*.5f,0);
   // Glyph baseline is measured from this embedded font's real UV entry;
   // preserve its existing cursor/baseline relationship while centering X.
   float actualBaseline=view.rectTransform.anchoredPosition.y+baseline*scale.y,expectedBaseline=pen.y+(baseline-cursor.y)*scale.y;
   detail="sourceCell="+native.Advances[1]+" captionRaster="+raster+" natural="+natural+" expected="+expected+" actual="+actual+" baseline="+actualBaseline+" expectedBaseline="+expectedBaseline;
   return view.font==originalUi.Font("caption")&&Vector2.Distance(actual,expected)<.01f&&Mathf.Abs(actualBaseline-expectedBaseline)<.01f;
  }
  IEnumerator AuditNativeBodyFlow()
  {
   var golden=JsonUtility.FromJson<BodyFlowGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-body-width-reference-v2.json")));var native=(NativeBodyText)body;
   bool cells=golden.passed&&golden.samples.Length==60&&golden.settingMapping.Length==2&&golden.settingMapping.All(s=>s.objectFamily==s.setting20&&s.descriptorFamily==s.setting20&&s.objectLineAllowance==1&&s.descriptorLineAllowance==1),segments=true;string failures="";
   foreach(var source in golden.samples.Where(s=>s.width==Screen.width&&s.height==Screen.height))
   {
    ruby.SetText(source.input);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();string plain=Plain(source.input);var original=source.records.Where(r=>!r.ruby).ToArray();var indices=Enumerable.Range(0,plain.Length).Where(i=>plain[i]!='\r'&&plain[i]!='\n').ToArray();bool ok=native.FlowQualified&&body.text==plain&&indices.Length==original.Length;float firstY=original[0].position[1];
    if(ok)for(int g=0;g<indices.Length;g++){int i=indices[g];var pen=NativeBodyText.Pen(body,i);ok&=Mathf.Abs(pen.x-original[g].position[0]*1920/Screen.width)<.01f&&Mathf.Abs(pen.y+(original[g].position[1]-firstY)*1080/Screen.height)<.01f&&Mathf.Abs(NativeBodyText.Advance(body,i)-original[g].cellWidth*1920/Screen.width)<.01f;}
    cells&=ok;var labels=body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.name=="Ruby").ToArray();var expected=NativePreparedReadings(source.prepared);bool matching=labels.Select(t=>t.text).SequenceEqual(expected);int rubyIndex=0;var sourceRuby=source.records.Where(r=>r.ruby).ToArray();
    var contracts=source.contracts.Where(t=>t.counts[3]>0).ToArray();matching&=contracts.Length==labels.Length;
    for(int r=0;matching&&r<labels.Length;r++)
    {
     var contract=contracts[r];float natural=Enumerable.Range(0,labels[r].text.Length).Sum(i=>labels[r].Advance(i))+(labels[r].text.Length-1)*4*.52f;
     // Native positions are writer pens, while Unity has hinted advances. Use
     // the independently executed centered native contract and measured width
     // difference; preserve strict position and spacing tolerances.
     float expectedX=sourceRuby[rubyIndex].position[0]*1920/Screen.width-(natural-contract.measures[1].result*1920/Screen.width)*.5f;
     matching&=contract.spread==0&&Mathf.Abs(labels[r].rectTransform.anchoredPosition.x-expectedX)<.02f&&Mathf.Abs(labels[r].GlyphSpacing-contract.measures[1].spacing*1920/Screen.width)<.001f;rubyIndex+=expected[r].Length;
    }segments&=matching;if(!ok||!matching)failures+="input="+source.input+" qualified="+native.FlowQualified+" reason="+native.FlowUnsupportedReason+" cells="+ok+" ruby="+matching+"; ";
    if(source.input==chapter.lines.First(l=>l.id==156).ja)yield return CaptureFrame(Path.Combine(SmokeRoot,"body-flow-prologue156-"+Screen.width+"x"+Screen.height+".png"));
   }
   AuditCheckResult("production fixed cells and soft breaks match complete original formatter",cells,"20 native composite cases at actual output; original indices retained; "+failures);
   AuditCheckResult("production ruby segments and horizontal positions follow original preformat",segments,"empty/short/long reading and actual prologue115/118/124/156/212; "+failures);

   ruby.SetText("日本Ai.、。");CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();var raw=BodyFlowRawLabel(body,body.text);Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
   var actualMesh=body.canvasRenderer.GetMesh();var actualVertices=actualMesh.vertices;var rawVertices=raw.canvasRenderer.GetMesh().vertices;bool shadow=bodyShadow!=null&&bodyShadow.enabled;int stride=shadow?6:4,main=shadow?actualVertices.Length/2:0;float unit=body.pixelsPerUnit,renderScale=native.RequestedSize/body.fontSize;bool mesh=actualVertices.Length>=main+7*stride&&rawVertices.Length>=28,oldMeshRejected=false;string asciiDetail="";
   for(int i=0;mesh&&i<7;i++)
   {
    float from=raw.cachedTextGenerator.characters[i].cursorPos.x/unit,xScale=i>=2&&i<=4?.725f:1,cell=i>=2&&i<=4?native.RequestedSize*.5f:native.RequestedSize,pen=NativeBodyText.Pen(body,i).x;var atlas=native.SourceAtlas;if(atlas==null||!atlas.TryGlyph(body.text[i],out var glyph)){mesh=false;break;}float sourceScale=native.RequestedSize/40,center=(cell-glyph.advance*sourceScale*xScale)*.5f;
    float rawMin=Enumerable.Range(i*4,4).Min(n=>rawVertices[n].x),rawMax=Enumerable.Range(i*4,4).Max(n=>rawVertices[n].x),min=Enumerable.Range(main+i*stride,stride).Min(n=>actualVertices[n].x),max=Enumerable.Range(main+i*stride,stride).Max(n=>actualVertices[n].x);
    float expectedMin=glyph.bearing*sourceScale*xScale+pen+center,expectedMax=expectedMin+glyph.cellWidth*sourceScale*xScale;mesh&=Mathf.Abs(min-expectedMin)<.02f&&Mathf.Abs(max-expectedMax)<.02f;if(i==2)oldMeshRejected=Mathf.Abs(min-((rawMin-from)*renderScale+pen))>1||Mathf.Abs((max-min)-(rawMax-rawMin)*renderScale)>1;asciiDetail+="char="+body.text[i]+" actual="+min+","+max+" expected="+expectedMin+","+expectedMax+" old="+((rawMin-from)*renderScale+pen)+","+((rawMax-from)*renderScale+pen)+"; ";
   }
   raw.gameObject.SetActive(false);Destroy(raw.gameObject);AuditCheckResult("production glyph mesh applies original ASCII scale and fixed-cell centering",mesh&&oldMeshRejected,"original SDK40px cache supplies real ink descriptor; original formula scales ASCII .725 and centers in half cell; mesh="+mesh+" oldRejected="+oldMeshRejected+"; "+asciiDetail);

   ruby.SetText(new string('日',28)+"。本");CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();float naturalOld=body.cachedTextGenerator.characters[0].charWidth/body.pixelsPerUnit*native.RequestedSize/body.fontSize;bool hanging=NativeBodyText.Pen(body,28).y==NativeBodyText.Pen(body,0).y&&NativeBodyText.Pen(body,29).y<NativeBodyText.Pen(body,0).y;
   AuditCheckResult("previous natural advances and start-minus-one prohibition fail original flow",hanging&&Mathf.Abs(NativeBodyText.Advance(body,0)-native.RequestedSize)<.001f&&Mathf.Abs(naturalOld-native.RequestedSize)>.1f,"28 full cells then hanging period; old algorithm moved preceding glyph; old hinted advance="+naturalOld+" source="+native.RequestedSize);
   ruby.SetText("<日本|にほん>A");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();var beforeAscii=body.GetComponentsInChildren<NativeRubyLabel>().First(t=>t.name=="Ruby");float naturalRuby=Enumerable.Range(0,beforeAscii.text.Length).Sum(i=>beforeAscii.Advance(i))+(beforeAscii.text.Length-1)*4*.52f;float nativeBase=NativeBodyText.Pen(body,2).x-native.GapBefore(2),originalInset=golden.samples.First(s=>s.width==Screen.width&&s.input=="<日本|にほん>A").records.First(r=>r.ruby).position[0]*1920/Screen.width;var asciiContract=golden.samples.First(s=>s.width==Screen.width&&s.input=="<日本|にほん>A").contracts.Single();originalInset-=(naturalRuby-asciiContract.measures[1].result*1920/Screen.width)*.5f;float oldInset=(NativeBodyText.Pen(body,2).x-4-naturalRuby)*.5f;
   AuditCheckResult("ruby before ASCII subtracts original successor gap2",native.GapBefore(2)==2&&Mathf.Abs(nativeBase-(native.RequestedSize*2+4))<.001f&&Mathf.Abs(beforeAscii.rectTransform.anchoredPosition.x-originalInset)<.01f&&Mathf.Abs(oldInset-originalInset)>.4f,"originalInset="+originalInset+" actual="+beforeAscii.rectTransform.anchoredPosition.x+" oldGap4Inset="+oldInset);

   string split=new string('日',27)+"<日本|にほん>";ruby.SetText(split);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();ruby.Reveal(28.25f,1);var splitLabels=body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.name=="Ruby").ToArray();bool alpha=body.text==new string('日',27)+"日本"&&splitLabels.Length==2&&splitLabels[0].text=="に"&&splitLabels[1].text=="ほん"&&Mathf.Abs(splitLabels[0].GlyphAlpha(0)-1)<.001f&&Mathf.Abs(splitLabels[1].GlyphAlpha(0)-.5f)<.001f&&splitLabels[1].GlyphAlpha(1)==0;
   ruby.SetText(split+"\n本");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();var historyCheck=new NativeTextHistory();historyCheck.SetPage(new[]{10},new[]{29},35,false);historyCheck.SetPage(new[]{10,11},new[]{29,1},35,false);historyCheck.Tick(1,true,false);ruby.SetHistory(historyCheck);ruby.Reveal(float.PositiveInfinity,0);splitLabels=body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.name=="Ruby").ToArray();alpha&=body.text.Length==31&&splitLabels.Length==2&&splitLabels.All(t=>Mathf.Abs(t.color.a-100/255f)<.001f)&&Mathf.Abs(ruby.CharacterAlpha(30)-1)<.001f;ruby.SetHistory(null);
   AuditCheckResult("split ruby preserves reveal and old-message history indices",alpha,"original c0684 reading mapping: leftに1/rightほん(.5,0) at body28.25; old message dims100/255 while new index30 remains1");

   ruby.SetText("日Ā");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();string fallbackDetail;AuditCheckResult("body source fallback centers in original cell with measured font baseline",BodyFallbackSourceCell(out fallbackDetail),fallbackDetail);
   int initialWidth=Screen.width,initialHeight=Screen.height;
   foreach(int width in new[]{initialWidth==1600?1280:1600,initialWidth})
   {
    var previous=body.GetComponentsInChildren<Text>().First(t=>t.name=="Original fallback U+0100");int previousId=previous.GetInstanceID(),previousRevision=native.LayoutRevision;int height=width==initialWidth?initialHeight:width*9/16;Screen.SetResolution(width,height,false);float deadline=Time.realtimeSinceStartup+5;while((Screen.width!=width||Screen.height!=height)&&Time.realtimeSinceStartup<deadline)yield return null;yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();var current=body.GetComponentsInChildren<Text>().FirstOrDefault(t=>t.name=="Original fallback U+0100");bool valid=BodyFallbackSourceCell(out fallbackDetail);
    AuditCheckResult("same-page body fallback rebuilds at "+width+"x"+height,Screen.width==width&&Screen.height==height&&current!=null&&current.GetInstanceID()!=previousId&&native.LayoutRevision!=previousRevision&&valid,"revision="+previousRevision+"->"+native.LayoutRevision+"; "+fallbackDetail);
   }
   bool endMarker=true;
   foreach(int id in new[]{1247,1265,1857})
   {
    string markerRaw=chapter.lines.First(l=>l.id==id).ja;ruby.SetText(markerRaw);CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();var expectedPens=native.Pens.ToArray();
    ruby.SetText(markerRaw+"@k");CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();endMarker&=native.FlowQualified&&body.text==Plain(markerRaw)&&native.Pens.SequenceEqual(expectedPens);
   }
   AuditCheckResult("original end marker preserves qualified paragraph and glyph pens",endMarker,"original bd7ec/bdc2c and writer: 3 actual lines x3 physical sizes, prepared bytes and glyph records identical with @k");
   var xMarkerGolden=JsonUtility.FromJson<BodyMarkerGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-x-marker-reference.json")));bool xMarker=xMarkerGolden.passed;int xMarkerCount=0;
   foreach(var sample in xMarkerGolden.samples.Where(v=>v.width==Screen.width))
   {
    ruby.SetText(sample.ordinary.input);CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();var expectedPens=native.Pens.ToArray();
    ruby.SetText(sample.marked.input);CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();xMarker&=sample.resetX==0&&native.FlowQualified&&body.text==Plain(sample.ordinary.input)&&native.Pens.SequenceEqual(expectedPens);xMarkerCount++;
   }
   AuditCheckResult("ordinary resetX0 marker keeps all actual chapter paragraphs qualified",xMarker&&xMarkerCount==27,"original tag12 / dd334 and c0684; actual paragraphs="+xMarkerCount);
   ruby.SetText("<日本|にほん>");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();int qualifiedRevision=native.LayoutRevision;ruby.SetText("@z<日本|にほん>");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();bool qualification=!native.FlowQualified&&native.FlowUnsupportedReason.Contains("formatting")&&native.LayoutRevision!=qualifiedRevision;int legacyRevision=native.LayoutRevision;ruby.SetText("<日本|にほん>");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();qualification&=native.FlowQualified&&native.LayoutRevision!=legacyRevision;ruby.SetText(new string('日',27)+"AB日本");CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();qualification&=!native.FlowQualified&&native.FlowUnsupportedReason.Contains("ASCII");
   AuditCheckResult("unsupported original branches retain explicit legacy path and revise layout",qualification,"same plain text qualified->@z legacy->qualified changes revision; ASCII at the wrap boundary remains explicit legacy");
  }
 }
}
