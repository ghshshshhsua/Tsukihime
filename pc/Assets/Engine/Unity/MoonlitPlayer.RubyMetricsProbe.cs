using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class RubyMetricObservation {public string role,text,fontName;public float requested,pixelsPerUnit,scale,fontAscent,fontLineHeight;public int rasterSize,physicalRasterSize;public Vector2 cursor,sharedPen,generatedTopBottom,renderedTopBottom;public bool characterInfo;public int minX,maxX,minY,maxY,advance;public float generatedBaseline,renderedBaseline;}
  [Serializable] sealed class RubyMetricsReport {public int width,height;public List<RubyMetricObservation> observations=new List<RubyMetricObservation>();}
  IEnumerator RubyMetricsProbe()
  {
   pcInputAuditRunning=uiAuditManual=true;StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=false;
   var report=new RubyMetricsReport{width=Screen.width,height=Screen.height};body.gameObject.SetActive(true);var native=body as NativeBodyText;native.ApplySourceMetrics();
   foreach(string value in new[]{"日","に","ほ","ん","Ā"})
   {
    ruby.SetText(value);CompleteTextReveal();yield return null;yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    if(value!="Ā")report.observations.Add(ObserveRubyMetrics(body,"actual-body",value,native.RequestedSize));
   }
   var temporary=new List<GameObject>();
   foreach(string role in new[]{"story","system","caption"})foreach(float requested in new[]{native.RequestedSize,native.RequestedSize*.52f})foreach(string value in new[]{"日","に","ほ","ん","Ā"})
   {
    var font=originalUi.Font(role);if(!originalUi.SourceHasCharacter(font,value[0]))continue;
    var go=new GameObject("RubyMetrics "+role,typeof(RectTransform));temporary.Add(go);var rect=(RectTransform)go.transform;rect.SetParent(body.transform,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.sizeDelta=new Vector2(1000,200);
    var text=go.AddComponent<Text>();text.font=font;text.fontSize=Mathf.CeilToInt(requested);rect.localScale=Vector3.one*(requested/text.fontSize);text.text=value;text.color=Color.white;text.alignment=TextAnchor.UpperLeft;text.supportRichText=false;text.raycastTarget=false;text.horizontalOverflow=HorizontalWrapMode.Overflow;text.verticalOverflow=VerticalWrapMode.Overflow;
    yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();report.observations.Add(ObserveRubyMetrics(text,role,value,requested));go.SetActive(false);
   }
   foreach(var go in temporary)Destroy(go);Directory.CreateDirectory(SmokeRoot);string path=Path.Combine(SmokeRoot,"ruby-metrics-probe-"+Screen.width+"x"+Screen.height+".json");File.WriteAllText(path,JsonUtility.ToJson(report,true));Debug.Log("MOONLIT_RUBY_METRICS "+path);yield return null;Application.Quit(0);
  }
  static RubyMetricObservation ObserveRubyMetrics(Text text,string role,string value,float requested)
  {
   int rasterSize=text.fontSize;float units=Mathf.Max(.0001f,text.pixelsPerUnit);float scale=text is NativeBodyText?requested/rasterSize:text.rectTransform.localScale.y;
   // UGUI Text.GetGenerationSettings uses pixelsPerUnit as scaleFactor for dynamic
   // fonts. Query the actual physical raster size, not the logical Text.fontSize.
   int physicalRasterSize;float actualBaseline;CharacterInfo info;bool got=NativeTextGlyphMetrics.TryBaseline(text,0,out actualBaseline,out physicalRasterSize,out info);
   var verts=text.cachedTextGenerator.verts;float top=float.NegativeInfinity,bottom=float.PositiveInfinity;for(int i=0;i<Mathf.Min(4,verts.Count);i++){top=Mathf.Max(top,verts[i].position.y/units);bottom=Mathf.Min(bottom,verts[i].position.y/units);}
   var mesh=text.canvasRenderer.GetMesh();float meshTop=float.NegativeInfinity,meshBottom=float.PositiveInfinity;var points=mesh.vertices;var shadow=text.GetComponent<Shadow>();int start=shadow!=null&&shadow.enabled?points.Length/2:0;for(int i=start;i<points.Length;i++){meshTop=Mathf.Max(meshTop,points[i].y);meshBottom=Mathf.Min(meshBottom,points[i].y);}
   return new RubyMetricObservation{role=role,text=value,fontName=text.font.name,requested=requested,pixelsPerUnit=units,scale=scale,fontAscent=text.font.ascent,fontLineHeight=text.font.lineHeight,rasterSize=rasterSize,physicalRasterSize=physicalRasterSize,cursor=text.cachedTextGenerator.characters.Count>0?text.cachedTextGenerator.characters[0].cursorPos/units:Vector2.zero,sharedPen=NativeBodyText.Pen(text,0),generatedTopBottom=new Vector2(top,bottom),renderedTopBottom=new Vector2(meshTop,meshBottom),characterInfo=got,minX=info.minX,maxX=info.maxX,minY=info.minY,maxY=info.maxY,advance=info.advance,generatedBaseline=top-info.maxY/units,renderedBaseline=text is NativeBodyText?meshTop-info.maxY/units*scale:(meshTop-info.maxY/units)*scale};
  }
 }
}
