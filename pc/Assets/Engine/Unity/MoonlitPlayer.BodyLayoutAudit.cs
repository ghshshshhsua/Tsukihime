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
  [Serializable] sealed class BodyLayoutGolden {public bool passed;public BodyStyleSample[] samples;public BodyWindowSample[] origins,adjustments;}
  [Serializable] sealed class BodyStyleSample {public int width,height;public float[] fontSize,extraSpacing;public float rubyLayoutScale;}
  [Serializable] sealed class BodyWindowSample {public int mode,xadjust,yadjust;public float[] logicalOrigin;public float logicalWidth;}
  [Serializable] sealed class BodyShadowGolden {public bool passed;public int defaultSetting20;public BodyShadowSample[] samples;}
  [Serializable] sealed class BodyShadowSample {public int width,height,edgeSetting;public float alpha;public bool shadowEnabled;public float[] offset;public int[] styleColors;}
  IEnumerator BodyLayoutAudit()
  {
   pcInputAuditRunning=uiAuditManual=true;StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=false;
   audit=new AuditReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
   if(!audit.isolatedSaveDataChecked)throw new InvalidOperationException("Isolated saves required");
   var golden=JsonUtility.FromJson<BodyLayoutGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-layout-reference.json")));
   var native=body as NativeBodyText;AuditCheckResult("production body uses shared native layout",native!=null,"type="+body.GetType().Name);if(native==null)throw new InvalidOperationException("NativeBodyText required");
   native.ApplySourceMetrics();AuditCheckResult("original text style golden passed",golden.passed,"original AArch64 style and window branches");
   var sample=golden.samples.FirstOrDefault(s=>s.width==Screen.width);
   AuditCheckResult("physical float body font matches original width shift",sample!=null&&Mathf.Abs(native.RequestedSize*Screen.width/1920-sample.fontSize[0])<.001f,"reference="+native.RequestedSize+" physical="+native.RequestedSize*Screen.width/1920);
   AuditCheckResult("explicit source glyph and line extra spacing",sample!=null&&Mathf.Abs(native.GlyphSpacing*Screen.width/1920-sample.extraSpacing[0])<.001f&&Mathf.Abs(native.ExtraLineSpacing*Screen.height/1080-sample.extraSpacing[1])<.001f,"glyph="+native.GlyphSpacing+" lineExtra="+native.ExtraLineSpacing);
   bool windows=true,adjustments=true;
   foreach(var test in golden.origins.Concat(golden.adjustments))
   {
    native.SetWindow(test.mode,test.xadjust,test.yadjust);var expected=new Vector2(test.logicalOrigin[0]*3,-test.logicalOrigin[1]*1080/448);
    float width=(int)(Screen.width*test.logicalWidth/640)*1920f/Screen.width;
    bool matches=Vector2.Distance(body.rectTransform.anchoredPosition,expected)<.002f&&Mathf.Abs(body.rectTransform.rect.width-width)<.002f;
    if(test.xadjust!=0||test.yadjust!=0)adjustments&=matches;else windows&=matches;
   }
   AuditCheckResult("all original body window modes match executed geometry",windows,"33 original modes");
   AuditCheckResult("body window adjustment indices match original branches",adjustments,"27 horizontal + 37 vertical fixtures");native.SetWindow(0,0,0);
   AuditCheckResult("ordinary NVL origin and wrapping width follow source",Vector2.Distance(body.rectTransform.anchoredPosition,NativeBodyText.OrdinaryOrigin)<.001f&&Mathf.Abs(body.rectTransform.rect.width-1392)<.001f,body.rectTransform.anchoredPosition+" / "+body.rectTransform.rect.size);
   machine=new StoryMachine(chapter,chapter.nativeSceneIds?270:242);machine.State.awaitingLine=true;machine.State.pageEnds=true;busy=backlog=textHidden=false;body.gameObject.SetActive(true);
   ruby.SetText(new string('日',29));CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   float firstAdvance=NativeBodyText.Advance(body,0);var p0=NativeBodyText.Pen(body,0);var p1=NativeBodyText.Pen(body,1);var p28=NativeBodyText.Pen(body,28);
   AuditCheckResult("production glyph pen includes explicit source spacing",Mathf.Abs(p1.x-p0.x-firstAdvance-4)<.001f,"first="+p0+" next="+p1+" advance="+firstAdvance);
   AuditCheckResult("production wrapping uses source width",Mathf.Abs(p28.x)<.001f&&p28.y<p0.y,"29th fullwidth glyph="+p28+" first="+p0);
   var writerSample=ReadNativeBodyWriterGolden();
   AuditCheckResult("production line advance matches original configured writer",Mathf.Abs((p0.y-p28.y)*Screen.height/1080-writerSample.physicalBaselineDelta)<.01f,"original physical="+writerSample.physicalBaselineDelta+" actual physical="+((p0.y-p28.y)*Screen.height/1080));
   var mesh=body.canvasRenderer.GetMesh();var vertices=mesh.vertices;bool hasShadow=bodyShadow!=null&&bodyShadow.enabled;int stride=hasShadow?6:4,main=hasShadow?vertices.Length/2:0;
   AuditCheckResult("actual visible mesh follows shared glyph pens",vertices.Length>=main+29*stride&&Mathf.Abs((vertices[main+stride].x-vertices[main].x)-(p1.x-p0.x))<.01f&&Mathf.Abs((vertices[main+28*stride].y-vertices[main].y)-(p28.y-p0.y))<.01f,"vertices="+vertices.Length+" sharedPenDelta="+(p1-p0));
   AuditCheckResult("old zero-spacing layout is rejected by production measurement",Mathf.Abs(p1.x-p0.x-firstAdvance)>3.99f,"observed extra="+(p1.x-p0.x-firstAdvance));
   yield return AuditNativeBodyLineHeight();
   ruby.SetText(new string('日',28)+"<日本|にほん>");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   var reading=body.GetComponentsInChildren<NativeRubyLabel>().FirstOrDefault(t=>t.gameObject.name=="Ruby");var rubyPen=NativeBodyText.Pen(body,28);
   float baseWidth=NativeBodyText.Advance(body,28)+4+NativeBodyText.Advance(body,29);
   float naturalRubyWidth=reading==null?0:Enumerable.Range(0,reading.text.Length).Sum(i=>reading.Advance(i))+2*4*.52f;
   float rubyDifference=baseWidth-naturalRubyWidth,firstInset=rubyDifference/2;
   AuditCheckResult("ruby follows wrapped body pen and original first inset",reading!=null&&Mathf.Abs(reading.rectTransform.anchoredPosition.x-rubyPen.x-firstInset)<.01f&&rubyPen.y<NativeBodyText.Pen(body,0).y,"bodyPen="+rubyPen+" firstInset="+firstInset+" ruby="+(reading==null?"missing":reading.rectTransform.anchoredPosition.ToString()));
   AuditCheckResult("ruby float size follows original Japanese .52 language scale",sample!=null&&reading!=null&&Mathf.Abs(reading.fontSize*reading.rectTransform.localScale.x-native.RequestedSize*sample.rubyLayoutScale)<.001f,"effective ruby="+(reading==null?0:reading.fontSize*reading.rectTransform.localScale.x));
   char fallbackProbe='\u0100';var systemFont=originalUi.Font("system");var captionFont=originalUi.Font("caption");
   string runtimeCoverage="runtime U+0100 story="+body.font.HasCharacter(fallbackProbe)+" system="+systemFont.HasCharacter(fallbackProbe)+" caption="+captionFont.HasCharacter(fallbackProbe);
   bool sourceCoverage=!originalUi.SourceHasCharacter("story",fallbackProbe)&&!originalUi.SourceHasCharacter("system",fallbackProbe)&&originalUi.SourceHasCharacter("caption",fallbackProbe);
   ruby.SetText(new string('日',28)+fallbackProbe);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   var fallback=body.GetComponentsInChildren<Text>().FirstOrDefault(t=>t.gameObject.name=="Original fallback U+0100");
   var desired=NativeBodyText.Pen(body,28);var actual=fallback==null||fallback.cachedTextGenerator.characters.Count==0?Vector2.one*10000:fallback.rectTransform.anchoredPosition+fallback.cachedTextGenerator.characters[0].cursorPos/fallback.pixelsPerUnit*fallback.rectTransform.localScale.x;
   float fb;int fr;CharacterInfo fi;bool fallbackMetric=fallback!=null&&NativeTextGlyphMetrics.TryBaseline(fallback,0,out fb,out fr,out fi);
   if(fallbackMetric){NativeTextGlyphMetrics.TryBaseline(fallback,0,out fb,out fr,out fi);desired.x+=(NativeBodyText.Advance(body,28)-fi.advance/fallback.pixelsPerUnit*fallback.rectTransform.localScale.x)*.5f;}
   AuditCheckResult("source-cmap caption fallback follows wrapped source-cell center",sourceCoverage&&body.text.EndsWith("\u3000")&&fallbackMetric&&fallback.font==captionFont&&Vector2.Distance(desired,actual)<.01f,"glyph=U+0100 source story=false/system=false/caption=true; "+runtimeCoverage+"; selected="+(fallback==null?"missing":fallback.font.name)+" expected="+desired+" actual="+actual);
   for(int frame=0;frame<10;frame++)TickNativePageMarkerDisplay(1);
   UpdateNativeUi();int last=body.text.Length-1;var marker=pageIndicator.rectTransform.anchoredPosition-body.rectTransform.anchoredPosition;var cp=NativeBodyText.Pen(body,last);
   float endX=(body.rectTransform.anchoredPosition.x+cp.x+NativeBodyText.Advance(body,last))*Screen.width/1920f,endY=-(body.rectTransform.anchoredPosition.y+cp.y)*Screen.height/1080f;
   var expectedMarker=NativePageMarker.FromPhysicalEndPen(endX,endY,Screen.width,Screen.height,(short)(int)machine.Get("F822"),machine.State.pageEnds);
   var markerExpected=new Vector2(expectedMarker.x*1920/Screen.width,-expectedMarker.y*1080/Screen.height)-body.rectTransform.anchoredPosition;
   AuditCheckResult("advance marker uses wrapped shared pen",pageIndicator.gameObject.activeSelf&&Vector2.Distance(marker,markerExpected)<.01f,"expected="+markerExpected+" actual="+marker);
   AuditNativePageMarker();
   AuditNativePageMarkerClock();
   yield return AuditNativeRubyPosition();
   yield return AuditNativeBodyFlow();
   yield return AuditNativeKinsoku();
   yield return AuditNativePackedFont();
   string observedPath=Path.Combine(SmokeRoot,"observed-story-pages.json");
   if(File.Exists(observedPath))
   {
    var observed=JsonUtility.FromJson<ObservedPages>(File.ReadAllText(observedPath));var lines=chapter.lines.ToDictionary(l=>l.id);int overflow=0;float maximum=0;string worst="";
    foreach(var page in observed.pages){ruby.SetText(string.Join("\n",page.lines.Select(id=>lines[id].ja)));float height=native.MeasureSourceLayout();if(height>maximum){maximum=height;worst=string.Join(",",page.lines);}if(height>body.rectTransform.rect.height+.01f)overflow++;}
    AuditCheckResult("observed chapter pages fit original ordinary NVL region",overflow==0,"pages="+observed.pages.Length+" maxHeight="+maximum+" available="+body.rectTransform.rect.height+" overflow="+overflow+" worst="+worst);
   }
   var shadowGolden=JsonUtility.FromJson<BodyShadowGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-shadow-reference.json")));
   int priorShadowSetting=Setting(20);bool priorMenu=menuOpen;menuOpen=true;bool shadowGate=shadowGolden.passed&&nativeUi.Data.defaults[20]==shadowGolden.defaultSetting20,shadowGeometry=true,oldShadowRejected=false;string shadowDetails="";
   var originalShadowColor=bodyShadow.effectColor;var originalShadowDistance=bodyShadow.effectDistance;
   try
   {
    foreach(var test in shadowGolden.samples.Where(s=>s.width==Screen.width))
    {
     PutSetting(20,test.edgeSetting);ApplyBodyWindow();ruby.SetText("日日");ruby.Reveal(test.alpha<1?.5f:float.PositiveInfinity,1);yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
     var shadowMesh=body.canvasRenderer.GetMesh();shadowGate&=bodyShadow.enabled==test.shadowEnabled&&shadowMesh.vertexCount==(test.shadowEnabled?24:8);
     if(test.shadowEnabled)
     {
      var shadowVertices=shadowMesh.vertices;var shadowColors=shadowMesh.colors32;int beginMain=shadowMesh.vertexCount/2;var actualOffset=shadowVertices[0]-shadowVertices[beginMain];var expectedOffset=new Vector3(test.offset[0]*1920/Screen.width,test.offset[1]*1080/Screen.height,0);int expectedAlpha=(int)(test.styleColors[3]*test.alpha);
      shadowGeometry&=Vector3.Distance(actualOffset,expectedOffset)<.01f&&Mathf.Abs(shadowColors[0].a-expectedAlpha)<=1&&shadowColors[0].r==0&&shadowColors[0].g==0&&shadowColors[0].b==0&&bodyShadow.useGraphicAlpha;
      shadowDetails+="alpha="+test.alpha+" offset="+actualOffset+" expected="+expectedOffset+" shadowAlpha="+shadowColors[0].a+" expectedAlpha="+expectedAlpha+"; ";
     }
    }
    PutSetting(20,0);ApplyBodyWindow();ruby.SetText("日日");ruby.Reveal(float.PositiveInfinity,0);bodyShadow.effectDistance=new Vector2(1,-1);bodyShadow.effectColor=new Color(0,0,0,.65f);body.SetVerticesDirty();yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    var oldMesh=body.canvasRenderer.GetMesh();var oldOffset=oldMesh.vertices[0]-oldMesh.vertices[oldMesh.vertexCount/2];var oldColor=oldMesh.colors32[0];oldShadowRejected=Vector3.Distance(oldOffset,new Vector3(4.5f,-4.5f,0))>1&&Mathf.Abs(oldColor.a-192)>10;
   }
   finally{bodyShadow.effectColor=originalShadowColor;bodyShadow.effectDistance=originalShadowDistance;PutSetting(20,priorShadowSetting);menuOpen=priorMenu;ApplyBodyWindow();body.SetVerticesDirty();}
   AuditCheckResult("body shadow gate follows original setting20 including default",shadowGate,"source default="+shadowGolden.defaultSetting20+" restored="+Setting(20));
   AuditCheckResult("actual body shadow mesh matches original offset and opacity",shadowGeometry,shadowDetails+"Alpha tolerance1 for original truncation versus vertex byte rounding");
   AuditCheckResult("previous body shadow offset and color fail original reference",oldShadowRejected,"control used offset(1,-1), alpha.65 on production mesh; restored source configuration");
   ruby.SetText("<遠野志貴|とおのしき>　日本語の本文。\n字間と改行位置の検証。");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"body-layout-"+Screen.width+"x"+Screen.height+".png"));
   audit.passed=audit.checks.All(c=>c.passed);Directory.CreateDirectory(SmokeRoot);File.WriteAllText(Path.Combine(SmokeRoot,"body-layout-audit-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(audit,true));Application.Quit(audit.passed?0:1);
  }
 }
}
