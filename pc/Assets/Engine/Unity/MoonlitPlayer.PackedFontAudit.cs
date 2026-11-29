using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class FontMaskGolden{public bool passed;public FontMaskSample[] samples;}
  [Serializable] sealed class FontMaskSample{public float mask,rgb,alpha;}
  [Serializable] sealed class RubyRevealGolden{public bool passed;public RubyRevealSample[] samples;}
  [Serializable] sealed class RubyRevealSample{public string input;public float logicalVisible;public float[] rubyAlpha;}
  IEnumerator AuditNativeRubyReveal()
  {
   var golden=JsonUtility.FromJson<RubyRevealGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-ruby-reveal-reference.json")));bool correct=golden.passed;float error=0,uniformError=0;int cases=0;string failures="";
   foreach(var group in golden.samples.GroupBy(s=>s.input))
   {
    ruby.SetText(group.Key);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();
    foreach(var sample in group)
    {
     // Read the explicit sample in this display phase, before TickTextReveal
     // legitimately replaces it on the next Update with the runtime clock.
     ruby.Reveal(sample.logicalVisible,1);Canvas.ForceUpdateCanvases();var labels=body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.name=="Ruby").ToArray();int index=0;bool local=true;
     foreach(var label in labels)
     {
      var colors=label.canvasRenderer.GetMesh().colors32;
      for(int i=0;i<label.text.Length;i++)
      {
       if(index>=sample.rubyAlpha.Length||i*4>=colors.Length){local=false;break;}float expected=sample.rubyAlpha[index++];error=Mathf.Max(error,Mathf.Abs(colors[i*4].a/255f-expected));local&=Mathf.Abs(label.GlyphAlpha(i)-expected)<.00001f;
       uniformError=Mathf.Max(uniformError,Mathf.Abs(label.color.a-expected));
      }
     }
     local&=index==sample.rubyAlpha.Length;correct&=local;if(!local)failures+=group.Key+"@"+sample.logicalVisible+"; ";cases++;
    }
   }
   AuditCheckResult("actual ruby glyph mesh follows all original c0684 partial assignments",correct&&cases==54&&error<=1.5f/255,"cases="+cases+" alpha byte maxError="+error+"; "+failures);
   AuditCheckResult("old whole-reading opacity fails original ruby reveal",uniformError>.5f,"maximum original per-glyph vs whole-label alpha difference="+uniformError);
   yield return AuditNativeTextOrder();
  }
  [Serializable] sealed class TextOrderGolden{public bool passed;public TextOrderSample[] samples;}
  [Serializable] sealed class TextOrderSample{public string input,plain;public float logicalVisible;public int[] sourceIndices;public float[] bodyAlpha,rubyAlpha;}
  IEnumerator AuditNativeTextOrder()
  {
   var golden=JsonUtility.FromJson<TextOrderGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-order-reference.json")));
   bool bodyOrder=golden.passed,readingOrder=golden.passed,stable=true,firstFrameOrder=true,priorMenu=menuOpen;menuOpen=true;int cases=0;float bodyError=0,rubyError=0;string failure="";
   float InkAlpha(int source,float logical)
   {
    var native=(NativeBodyText)body;var atlas=native.SourceAtlas;
    // Original whitespace has an advance/reveal slot but no mask ink. The
    // atlas adapter deliberately hides that empty quad, regardless of its
    // logical c0684 assignment. Test the logical and rendered alpha separately.
    return atlas!=null&&atlas.TryGlyph(native.GlyphCharacter(source),out var glyph)&&(glyph.width==0||glyph.height==0)?0:logical;
   }
   foreach(var group in golden.samples.GroupBy(s=>s.input))
   {
    // Match RenderText's same-call-stack SetText -> BeginTextReveal order.
    // Freeze only the live clock so the requested partial state is still
    // observable on the very first rendered frame, before any extra settle.
    var first=group.FirstOrDefault(s=>s.rubyAlpha.Any(a=>a>0&&a<1))??group.First();ruby.SetText(group.Key);ruby.Reveal(first.logicalVisible,1);yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    var firstMesh=body.canvasRenderer.GetMesh();int firstStride=bodyShadow.enabled?6:4,firstMain=bodyShadow.enabled?firstMesh.vertexCount/2:0;var firstColors=firstMesh.colors32;
    for(int i=0;i<first.sourceIndices.Length;i++)
    {
     float expected=InkAlpha(first.sourceIndices[i],first.bodyAlpha[i]);bool okay=firstMain+i*firstStride<firstColors.Length&&Mathf.Abs(firstColors[firstMain+i*firstStride].a/255f-expected)<=1.5f/255;firstFrameOrder&=okay;
     if(!okay&&failure.Length<4000)failure+="first-frame input="+group.Key+" source="+first.sourceIndices[i]+" expected="+expected+" actual="+(firstMain+i*firstStride<firstColors.Length?firstColors[firstMain+i*firstStride].a/255f:-1)+"; ";
    }
    int firstAt=0;foreach(var label in body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.name=="Ruby"))
    {
     var colors=label.canvasRenderer.GetMesh().colors32;
     for(int i=0;i<label.text.Length;i++){firstFrameOrder&=firstAt<first.rubyAlpha.Length&&i*4<colors.Length&&Mathf.Abs(colors[i*4].a/255f-first.rubyAlpha[firstAt])<=1.5f/255;firstAt++;}
    }
    firstFrameOrder&=firstAt==first.rubyAlpha.Length;
    var native=(NativeBodyText)body;var firstPens=native.Pens.ToArray();
    string FirstReadingPens()=>string.Join(";",body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.name=="Ruby").Select(t=>t.text+":"+t.rectTransform.anchoredPosition+":"+string.Join(",",Enumerable.Range(0,t.text.Length).Select(i=>t.Pen(i)))));
    string firstReadingPens=FirstReadingPens();yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();stable&=firstPens.SequenceEqual(native.Pens)&&firstReadingPens==FirstReadingPens()&&native.FlowQualified;
    foreach(var sample in group)
    {
     ruby.Reveal(sample.logicalVisible,1);Canvas.ForceUpdateCanvases();var mesh=body.canvasRenderer.GetMesh();var colors=mesh.colors32;int stride=bodyShadow.enabled?6:4,main=bodyShadow.enabled?colors.Length/2:0;bool local=body.text==sample.plain;
     for(int i=0;i<sample.sourceIndices.Length;i++)
     {
      if(main+i*stride>=colors.Length){local=false;break;}
      float actual=colors[main+i*stride].a/255f,expected=InkAlpha(sample.sourceIndices[i],sample.bodyAlpha[i]);bodyError=Mathf.Max(bodyError,Mathf.Abs(actual-expected));local&=Mathf.Abs(ruby.CharacterAlpha(sample.sourceIndices[i])-sample.bodyAlpha[i])<.00001f;
      if(Mathf.Abs(actual-expected)>1.5f/255&&failure.Length<4000)failure+="mesh input="+group.Key+" progress="+sample.logicalVisible+" source="+sample.sourceIndices[i]+" quad="+i+" verts="+mesh.vertexCount+" generated="+body.cachedTextGenerator.verts.Count+" expected="+expected+" actual="+actual+"; ";
     }
     bodyOrder&=local;if(!local)failure+=group.Key+"@"+sample.logicalVisible+" body; ";
     var labels=body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.name=="Ruby").ToArray();int at=0;bool readings=true;
     foreach(var label in labels)
     {
      var rc=label.canvasRenderer.GetMesh().colors32;
      for(int i=0;i<label.text.Length;i++)
      {
       if(at>=sample.rubyAlpha.Length||i*4>=rc.Length){readings=false;break;}float expected=sample.rubyAlpha[at++];rubyError=Mathf.Max(rubyError,Mathf.Abs(rc[i*4].a/255f-expected));readings&=Mathf.Abs(label.GlyphAlpha(i)-expected)<.00001f;
      }
     }
     readingOrder&=readings&&at==sample.rubyAlpha.Length;cases++;
    }
   }
   AuditCheckResult("hard and blank rows retain original drawable reveal order",bodyOrder&&cases==150&&bodyError<=1.5f/255,"original c0684 cases="+cases+" alpha byte maxError="+bodyError+"; "+failure);
   AuditCheckResult("next-row ruby and adjacent prologue readings reveal with their own base",readingOrder&&rubyError<=1.5f/255,"original c0684 partial reading alpha byte maxError="+rubyError+"; 9 inputs including actual scene240:136 page108/109/110");
   AuditCheckResult("body and ruby reveal together on the first page-replacement frame",stable&&firstFrameOrder,"SetText -> partial Reveal in one call stack; first-frame mesh matches original opacity; first/second-frame pens unchanged; original formatter for all9 inputs; stable="+stable+" firstFrame="+firstFrameOrder+"; "+failure);menuOpen=priorMenu;
   yield return AuditNativeBodyControls();
   yield return AuditNativeInlineText();
  }
  bool PackedFontPens(KinsokuSample sample,out string detail)
  {
   var native=(NativeBodyText)body;string plain=Plain(sample.input);var records=sample.records.Where(r=>!r.ruby).ToArray();int output=0,quad=0;float error=0;bool ok=native.FlowQualified&&body.text==plain;var vertices=body.canvasRenderer.GetMesh().vertices;int stride=bodyShadow.enabled?6:4,main=bodyShadow.enabled?vertices.Length/2:0;
   for(int i=0;ok&&i<plain.Length;)
   {
    if(plain[i]=='\r'||plain[i]=='\n'){i++;continue;}
    if(output>=records.Length){ok=false;break;}var source=records[output++];var pen=NativeBodyText.Pen(body,i);
    error=Mathf.Max(error,Mathf.Abs(pen.x-source.position[0]*1920/Screen.width),Mathf.Abs(pen.y+(source.position[1]-records[0].position[1])*1080/Screen.height),Mathf.Abs(native.HorizontalScale(i)-source.scale[0]/source.scale[1]));
    if(main+quad*stride+stride>vertices.Length){ok=false;break;}float actualLeft=vertices.Skip(main+quad*stride).Take(stride).Min(v=>v.x),expectedLeft=source.quadLeft*1920/Screen.width;
    bool dash=NativePackedText.IsDash(plain[i]);char alias=dash?'Œ':plain[i];
    // The old probe supplied the literal OE font descriptor after formatting;
    // its dash ink/bearing is not an oracle for the displayed horizontal bar.
    if(dash&&native.SourceAtlas.TryGlyph('―',out var bar))expectedLeft+=(bar.bearing-source.sourceBearingX)*source.scale[0]*1920/Screen.width;
    error=Mathf.Max(error,Mathf.Abs(actualLeft-expectedLeft));ok&=source.character==alias.ToString()&&native.GlyphCharacter(i)==(dash?'―':alias);
    int count=NativePackedText.IsDash(plain[i])?NativePackedText.RunLength(plain,i):1;for(int j=1;j<count;j++)ok&=native.IsSuppressed(i+j);i+=count;quad+=count;
   }
   detail=sample.id+" error="+error+" outputs="+output+" reason="+native.FlowUnsupportedReason;return ok&&output==records.Length&&error<.01f;
  }
  Color NativeFontGpu(Material material,float mask,Color vertex,RenderTexture target,Texture2D input,Texture2D capture,Mesh mesh,Color? clear=null)
  {
   input.SetPixel(0,0,new Color(1,1,1,mask));input.Apply();material.SetTexture("_MainTex",input);mesh.colors=new[]{vertex,vertex,vertex,vertex};RenderTexture.active=target;GL.Clear(true,true,clear??new Color(.2f,.3f,.4f,1));
   GL.PushMatrix();try{GL.LoadOrtho();GL.modelview=Matrix4x4.identity;if(!material.SetPass(0))throw new InvalidOperationException("Native font shader pass unavailable");Graphics.DrawMeshNow(mesh,Matrix4x4.identity);}finally{GL.PopMatrix();}
   capture.ReadPixels(new Rect(0,0,4,4),0,0);capture.Apply();return capture.GetPixel(2,2);
  }
  void AuditNativeFontGpu()
  {
   var golden=JsonUtility.FromJson<FontMaskGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-font-shader-reference.json")));
   var material=NativeFontAtlas.For(body.font,2).material;var plainMaterial=NativeFontAtlas.For(body.font,0).material;var prior=RenderTexture.active;bool srgb=GL.sRGBWrite;var texture=material.GetTexture("_MainTex");var plainTexture=plainMaterial.GetTexture("_MainTex");
   var target=RenderTexture.GetTemporary(4,4,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);var input=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point};var capture=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
   var mesh=new Mesh{vertices=new[]{new Vector3(0,0),new Vector3(1,0),new Vector3(0,1),new Vector3(1,1)},uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one},triangles=new[]{0,1,2,1,3,2}};float error=0,wrong=0;int count=0;float alphaError=0,oldAlphaError=0;string worst="";
   try
   {
    GL.sRGBWrite=false;foreach(var color in new[]{Color.white,new Color(.25f,.75f,.5f,.5f)})foreach(var sample in golden.samples)
    {
     var actual=NativeFontGpu(material,sample.mask,color,target,input,capture,mesh);float alpha=Mathf.Clamp01(sample.alpha*color.a);var background=new Color(.2f,.3f,.4f,1);
     for(int ch=0;ch<3;ch++){float expectedChannel=sample.rgb*color[ch]*alpha+background[ch]*(1-alpha),difference=Mathf.Abs(actual[ch]-expectedChannel);if(difference>error){error=difference;worst="mask="+sample.mask+" color="+color+" channel="+ch+" actual="+actual[ch]+" expected="+expectedChannel;}}count++;
    }
    foreach(var sample in golden.samples.Where(v=>Mathf.Abs(v.mask-.25f)<.0001f||Mathf.Abs(v.mask-.5f)<.0001f||Mathf.Abs(v.mask-.75f)<.0001f))foreach(float backgroundAlpha in new[]{0f,.3f})
    {
     float sourceAlpha=sample.alpha*.6f;var actual=NativeFontGpu(material,sample.mask,new Color(1,1,1,.6f),target,input,capture,mesh,new Color(.2f,.3f,.4f,backgroundAlpha));
     float expectedAlpha=Mathf.Clamp01(sourceAlpha+backgroundAlpha);alphaError=Mathf.Max(alphaError,Mathf.Abs(actual.a-expectedAlpha));oldAlphaError=Mathf.Max(oldAlphaError,Mathf.Abs(sourceAlpha*sourceAlpha+backgroundAlpha*(1-sourceAlpha)-expectedAlpha));
    }
    var negative=golden.samples.First(s=>Mathf.Abs(s.mask-.25f)<.01f);var control=NativeFontGpu(NativeFontAtlas.For(body.font,0).material,negative.mask,Color.white,target,input,capture,mesh);float expected=.2f*(1-negative.alpha);wrong=Mathf.Abs(control.r-expected);
   }
   finally{material.SetTexture("_MainTex",texture);plainMaterial.SetTexture("_MainTex",plainTexture);RenderTexture.active=prior;GL.sRGBWrite=srgb;RenderTexture.ReleaseTemporary(target);Destroy(input);Destroy(capture);Destroy(mesh);}
   AuditCheckResult("production font outline GPU matches original embedded Maxwell mask stage",golden.passed&&count==524&&error<=3f/255,"samples="+count+" maxRGBError="+error+" includes full/half alpha and colored glyphs; source threshold.54; "+worst);
   AuditCheckResult("single-alpha font shader is rejected by actual GPU pixels",wrong>.1f,"encoded outline control RGB error="+wrong);
   AuditCheckResult("font transparent RT alpha follows original fixed0 additive alpha",alphaError<=2f/255&&oldAlphaError>.1f,"source c6b20/d42d8 index0, original d3914 raw[1,6,7,0,1,1,0,15]; alpha error="+alphaError+" wrong shared-RGB-alpha="+oldAlphaError);
  }
  IEnumerator AuditNativePackedFont()
  {
   var native=(NativeBodyText)body;var source=JsonUtility.FromJson<KinsokuGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-kinsoku-packed-dash-reference.json")));var pages=JsonUtility.FromJson<KinsokuGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-kinsoku-pages-reference.json")));
   bool pens=source.passed&&pages.passed;int cases=0;string failures="";int packedPriorSetting=Setting(20);PutSetting(20,0);ApplyBodyWindow();
   foreach(var sample in source.samples.Concat(pages.samples.Where(s=>PackedDashInput(s.input))).Where(s=>s.width==Screen.width&&s.height==Screen.height))
   {
    ruby.SetText(sample.input);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();cases++;
    if(!PackedFontPens(sample,out string detail)){pens=false;failures+=detail+"; ";}
    if(sample.id=="source-384"||sample.id=="source-973"||sample.id=="source-1699")yield return CaptureFrame(Path.Combine(SmokeRoot,"packed-"+sample.id+"-"+Screen.width+".png"));
   }
   PutSetting(20,packedPriorSetting);ApplyBodyWindow();AuditCheckResult("packed pages retain native formatter pens and use source bar glyph bearings",pens&&cases==44,"cases="+cases+" native pen/scale, source dash bearing; literal OE probe ink rejected; "+failures);
   yield return AuditTrainPackedDash();
   ruby.SetText("日―――本");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();ruby.Reveal(1.25f,1);Canvas.ForceUpdateCanvases();
   var m=body.canvasRenderer.GetMesh();var c=m.colors32;int stride=bodyShadow.enabled?6:4,main=bodyShadow.enabled?c.Length/2:0;
   bool reveal=body.text=="日―――本"&&Mathf.Abs(ruby.CharacterAlpha(1)-.25f)<.001f&&ruby.CharacterAlpha(4)==0&&c[main+stride].a>=63&&c[main+stride].a<=64&&c[main+2*stride].a==0&&c[main+3*stride].a==0;
   AuditCheckResult("packed alias reveals as one real glyph while source spans stay reserved",reveal,"original c0684 visible1.25 -> first1 alias.25 next0; actual suppressed quad alpha0");
   var history=new NativeTextHistory();history.SetPage(new[]{10},new[]{5},35,false);history.SetPage(new[]{10,11},new[]{5,1},35,false);history.Tick(1,true,false);ruby.SetText("日―――本\n日");CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();ruby.SetHistory(history);ruby.PreservePrefix(6);ruby.Reveal(3.25f,1);Canvas.ForceUpdateCanvases();
   AuditCheckResult("packed history source ranges and next-message partial reveal remain aligned",Mathf.Abs(ruby.CharacterAlpha(1)-100/255f)<.001f&&Mathf.Abs(ruby.CharacterAlpha(6)-.25f)<.001f,"raw prefix6 maps to output rank3; hard row is not a reveal record; old alias dims100/255");ruby.SetHistory(null);ruby.PreservePrefix(0);
   bool atlas=true,uv=true;string atlasDetail="";int priorSetting=Setting(20);int[] styles={0,2};
   foreach(int style in styles)
   {
    PutSetting(20,style==0?0:1);ApplyBodyWindow();ruby.SetText(chapter.lines.First(l=>l.id==1741).ja);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();
    var active=native.SourceAtlas;atlas&=active!=null&&active.Style==style&&active.GlyphCount==2779&&body.mainTexture==active.texture&&body.materialForRendering.shader.name=="Moonlit/NativeFont";
    foreach(var reading in body.GetComponentsInChildren<NativeRubyLabel>().Where(t=>t.name=="Ruby"))atlas&=reading.SourceStyle==style&&reading.mainTexture==active.texture;
    int firstInk=Enumerable.Range(0,body.text.Length).First(i=>!char.IsWhiteSpace(body.text[i]));bool matched=NativeTextGlyphMetrics.TryBaseline(body,firstInk,out float baseline,out int raster,out _);float expectedBaseline=NativeBodyText.Pen(body,firstInk).y-native.RequestedSize*41/40;uv&=matched&&raster==40&&Mathf.Abs(baseline-expectedBaseline)<.01f;atlasDetail+="style="+style+" atlas="+(active!=null)+" shader="+body.materialForRendering.shader.name+" firstInk="+firstInk+" uv="+matched+" raster="+raster+" baseline="+baseline+" expected="+expectedBaseline+"; ";
    yield return CaptureFrame(Path.Combine(SmokeRoot,"native-font-style"+style+"-"+Screen.width+".png"));
   }
   PutSetting(20,priorSetting);ApplyBodyWindow();AuditCheckResult("body and ruby use original40px cache and actual family style",atlas&&uv,"both styles0/2,2778 retained story glyphs plus original repeat alias; actual meshUV and baseline verified; no physical-size reraster; "+atlasDetail);
   AuditNativeFontGpu();
   yield return AuditNativeRubyReveal();
  }
  IEnumerator AuditTrainPackedDash()
  {
   int prior=Setting(20);bool correct=true,negative=true;string detail="";
   string input=chapter.lines.First(l=>l.id==1240).ja+"\n"+chapter.lines.First(l=>l.id==1241).ja;
   foreach(int setting in new[]{0,1})
   {
    PutSetting(20,setting);ApplyBodyWindow();ruby.SetText(input);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    var native=(NativeBodyText)body;var atlas=native.SourceAtlas;var mesh=body.canvasRenderer.GetMesh();int stride=bodyShadow.enabled?6:4,main=bodyShadow.enabled?mesh.vertexCount/2:0;var uv=mesh.uv;
    bool local=native.FlowQualified&&atlas!=null&&native.GlyphCharacter(1)=='―';
    if(local&&atlas.TryGlyph('―',out var bar)&&atlas.TryGlyph('Œ',out var oe)&&main+2*stride<=uv.Length)
    {
     var expected=atlas.Info(bar);var actual=uv.Skip(main+stride).Take(stride).ToArray();
     local&=Mathf.Abs(actual.Min(v=>v.x)-expected.uvTopLeft.x)<.00001f&&Mathf.Abs(actual.Max(v=>v.x)-expected.uvTopRight.x)<.00001f&&Mathf.Abs(actual.Min(v=>v.y)-expected.uvBottomLeft.y)<.00001f&&Mathf.Abs(actual.Max(v=>v.y)-expected.uvTopLeft.y)<.00001f;
     local&=bar.width>=40&&bar.height<=6;negative&=oe.height>20&&oe.bitmapSha256!=bar.bitmapSha256;
     for(int i=2;i<=6;i++)local&=native.IsSuppressed(i);
     detail+=" style="+atlas.Style+" bar="+bar.width+"x"+bar.height+" OE="+oe.width+"x"+oe.height+" meshUV="+local;
    }
    else local=false;
    correct&=local;yield return CaptureFrame(Path.Combine(SmokeRoot,"train-dash-1240-1241-setting"+setting+"-"+Screen.width+".png"));
   }
   PutSetting(20,prior);ApplyBodyWindow();AuditCheckResult("reported train page renders a horizontal bar and rejects stretched OE pixels",correct&&negative,"actual IDs1240/1241, both font settings;"+detail);
  }
 }
}
