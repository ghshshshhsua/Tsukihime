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
  [Serializable] sealed class RubyPositionGolden {public bool passed;public RubyPositionSample[] samples;}
  [Serializable] sealed class RubyPositionSample {public int width,height;public string @base,reading;public float bodyRequested,gap,measuredBaseWidth,measuredRubyWidth,relativeBaselineY,relativeX;public RubyPositionWriter rubyWriter;}
  [Serializable] sealed class RubyPositionWriter {public float glyphSpacing;}
  IEnumerator AuditNativeRubyPosition()
  {
   var golden=JsonUtility.FromJson<RubyPositionGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-ruby-glyph-reference.json")));
   bool source=golden.passed;foreach(var sample in golden.samples){var layout=NativeRubyLayout.FromMeasurements(sample.bodyRequested,sample.measuredBaseWidth,sample.measuredRubyWidth,sample.reading.Length,4*sample.width/1920f,sample.gap);source&=Mathf.Abs(layout.x-sample.relativeX)<.0001f&&Mathf.Abs(layout.baselineUp+sample.relativeBaselineY)<.0001f&&Mathf.Abs(layout.glyphSpacing-sample.rubyWriter.glyphSpacing)<.0001f;}
   AuditCheckResult("generic ruby writer baseline and distribution match executed original",source,"6 samples / 3 resolutions / spread and overflow center");
   var native=(NativeBodyText)body;float size=native.RequestedSize;bool baseline=true,spread=true,center=true,oldRejected=true,uvExact=true;string details="";
   foreach(string value in new[]{"<日本|にほん>","<日|にほん>"})
   {
    ruby.SetText(value);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    var reading=body.GetComponentsInChildren<NativeRubyLabel>().FirstOrDefault();float bb=0,rb=0;int bs=0,rs=0;CharacterInfo bi,ri;
    bool bodyInfo=NativeTextGlyphMetrics.TryBaseline(body,0,out bb,out bs,out bi),rubyInfo=reading!=null&&NativeTextGlyphMetrics.TryBaseline(reading,0,out rb,out rs,out ri);uvExact&=bodyInfo&&rubyInfo;
    if(!bodyInfo||!rubyInfo){baseline=spread=center=oldRejected=false;continue;}
    float delta=reading.rectTransform.anchoredPosition.y+rb*reading.rectTransform.localScale.y-bb,expected=-golden.samples.First(s=>s.width==Screen.width).relativeBaselineY*1080/Screen.height;
    baseline&=Mathf.Abs(delta-expected)<.001f;
    int count=value.Contains("日本")?2:1;float baseWidth=Enumerable.Range(0,count).Sum(i=>NativeBodyText.Advance(body,i))+(count-1)*4;
    float naturalWidth=Enumerable.Range(0,reading.text.Length).Sum(i=>reading.Advance(i))+(reading.text.Length-1)*4*.52f;float difference=baseWidth-naturalWidth;
    float observedX=reading.rectTransform.anchoredPosition.x-NativeBodyText.Pen(body,0).x;
    if(difference>0){spread&=native.FlowQualified&&Mathf.Abs(observedX-difference*.5f)<.001f;for(int n=1;n<reading.text.Length;n++)spread&=Mathf.Abs(reading.Pen(n).x-reading.Pen(n-1).x-reading.Advance(n-1)-4*.52f)<.001f;}
    else center&=Mathf.Abs(observedX-difference*.5f)<.001f;
    float oldDelta=NativeBodyText.Pen(body,0).y+size*.74f+rb*reading.rectTransform.localScale.y-bb;oldRejected&=Mathf.Abs(oldDelta-expected)>1;
    details+="text="+value+" bodyRaster="+bs+" rubyRaster="+rs+" baselineUp="+delta+" expected="+expected+" old="+oldDelta+" baseWidth="+baseWidth+" naturalRubyWidth="+naturalWidth+" diff="+difference+" observedX="+observedX+" spacing="+reading.GlyphSpacing+" pens="+string.Join(",",Enumerable.Range(0,reading.text.Length).Select(i=>reading.Pen(i).x+":"+reading.Advance(i)))+"; ";
   }
   AuditCheckResult("ruby baseline uses actual UV-matched glyphs",uvExact,details);
   AuditCheckResult("production ruby baseline matches original writer delta",baseline,details);
   AuditCheckResult("ordinary short ruby centers with original constant gaps",spread,details);
   AuditCheckResult("production wide ruby retains original centered overflow",center,details);
   AuditCheckResult("old .74 ruby rect offset fails original baseline",oldRejected,details);
   ruby.SetText(new string('日',28)+"<日本|にほん>");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   var wrapped=body.GetComponentsInChildren<NativeRubyLabel>().FirstOrDefault();float wrappedBody=0,wrappedRuby=0;int unusedSize;CharacterInfo unusedInfo;bool wrap=wrapped!=null&&NativeTextGlyphMetrics.TryBaseline(body,28,out wrappedBody,out unusedSize,out unusedInfo)&&NativeTextGlyphMetrics.TryBaseline(wrapped,0,out wrappedRuby,out unusedSize,out unusedInfo);
   float expectedWrap=-golden.samples.First(s=>s.width==Screen.width).relativeBaselineY*1080/Screen.height;
   wrap&=wrapped!=null&&Mathf.Abs(wrapped.rectTransform.anchoredPosition.y+wrappedRuby*wrapped.rectTransform.localScale.y-wrappedBody-expectedWrap)<.001f&&NativeBodyText.Pen(body,28).y<NativeBodyText.Pen(body,0).y;
   AuditCheckResult("ruby baseline follows wrapped production body pen",wrap,"source reading on the next line");
   ruby.SetText("<日|Ā>");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   var fallbackLabel=body.GetComponentsInChildren<NativeRubyLabel>().FirstOrDefault();var fallbackView=fallbackLabel==null?null:fallbackLabel.GetComponentsInChildren<Text>().FirstOrDefault(t=>t.name=="Original fallback U+0100");float fb=0;int fr;CharacterInfo fi;
   bool fallbackOk=fallbackLabel!=null&&fallbackLabel.text=="\u3000"&&fallbackView!=null&&fallbackView.font==originalUi.Font("caption")&&!originalUi.SourceHasCharacter("story",'Ā')&&originalUi.SourceHasCharacter("caption",'Ā')&&NativeTextGlyphMetrics.TryBaseline(fallbackView,0,out fb,out fr,out fi);
   fallbackOk&=fallbackView!=null&&fallbackLabel!=null&&Mathf.Abs(fallbackView.rectTransform.anchoredPosition.y+fb*fallbackView.rectTransform.localScale.y-fallbackLabel.SourceBaseline)<.001f;
   AuditCheckResult("ruby source-cmap fallback aligns actual caption baseline",fallbackOk,"U+0100 / reserved primary slot / original caption source");
   ruby.Reveal(.25f,1);float expectedAlpha=ruby.CharacterAlpha(0);bool revealOk=Mathf.Abs(expectedAlpha-.25f)<.001f&&fallbackLabel!=null&&Mathf.Abs(fallbackLabel.color.a-expectedAlpha)<.001f&&fallbackLabel.GetComponentsInChildren<Text>().All(t=>Mathf.Abs(t.color.a-expectedAlpha)<.001f);
   AuditCheckResult("ruby and source fallback preserve original reveal alpha",revealOk,"reading alpha="+(fallbackLabel==null?-1:fallbackLabel.color.a)+" body="+expectedAlpha);CompleteTextReveal();
   // Change the real Player viewport while keeping the same page. Reference
   // size can stay45.6 at both widths even though hinted glyph baselines change.
   ruby.SetText("<日本|にほん>");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();
   int initialWidth=Screen.width,initialHeight=Screen.height;
   foreach(int width in new[]{initialWidth==1600?1280:1600,initialWidth})
   {
    var previous=body.GetComponentsInChildren<NativeRubyLabel>().FirstOrDefault();int previousId=previous==null?0:previous.GetInstanceID();
    int height=width==initialWidth?initialHeight:width*9/16;Screen.SetResolution(width,height,false);
    float deadline=Time.realtimeSinceStartup+5;while((Screen.width!=width||Screen.height!=height)&&Time.realtimeSinceStartup<deadline)yield return null;
    yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    var label=body.GetComponentsInChildren<NativeRubyLabel>().FirstOrDefault();float bb=0,rb=0;int br,rr;CharacterInfo info;
    bool measured=label!=null&&NativeTextGlyphMetrics.TryBaseline(body,0,out bb,out br,out info)&&NativeTextGlyphMetrics.TryBaseline(label,0,out rb,out rr,out info);
    float expected=-golden.samples.First(s=>s.width==width).relativeBaselineY*1920/width;
    float delta=label==null?0:label.rectTransform.anchoredPosition.y+rb*label.rectTransform.localScale.y-bb;
    AuditCheckResult("same-page ruby recomputes after viewport "+width+"x"+height,Screen.width==width&&Screen.height==height&&measured&&label.GetInstanceID()!=previousId&&Mathf.Abs(delta-expected)<.001f,"baselineUp="+delta+" expected="+expected+" newLabel="+(label==null?0:label.GetInstanceID())+" oldLabel="+previousId);
   }
  }
 }
}
