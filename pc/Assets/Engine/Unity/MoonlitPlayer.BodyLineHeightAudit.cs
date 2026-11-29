using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class BodyWriterGolden {public bool passed;public BodyWriterSample[] samples;}
  [Serializable] sealed class BodyWriterSample {public int width,height;public float physicalBaselineDelta,fontHeightTimesScale,measureHeight,singleMeasureHeight;}
  BodyWriterSample ReadNativeBodyWriterGolden()
  {
   var reference=JsonUtility.FromJson<BodyWriterGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-body-writer-reference.json")));
   if(!reference.passed)throw new InvalidOperationException("Original body-writer golden failed");
   var sample=reference.samples.FirstOrDefault(s=>s.width==Screen.width&&s.height==Screen.height);
   if(sample==null)throw new InvalidOperationException("No original body-writer fixture for actual output size");
   return sample;
  }
  IEnumerator AuditNativeBodyLineHeight()
  {
   var native=(NativeBodyText)body;var source=ReadNativeBodyWriterGolden();
   ruby.SetText("日\n日");CompleteTextReveal();yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   var first=NativeBodyText.Pen(body,0);var second=NativeBodyText.Pen(body,2);float units=Screen.height/1080f;
   var actualMesh=body.canvasRenderer.GetMesh();var vertices=actualMesh.vertices;bool shadow=bodyShadow!=null&&bodyShadow.enabled;int stride=shadow?6:4,main=shadow?vertices.Length/2:0;
   float penDelta=(first.y-second.y)*units,meshDelta=vertices.Length>=main+2*stride?(vertices[main].y-vertices[main+stride].y)*units:float.NaN;
   AuditCheckResult("explicit two-line production pens and mesh match original physical baseline delta",Mathf.Abs(penDelta-source.physicalBaselineDelta)<.01f&&Mathf.Abs(meshDelta-source.physicalBaselineDelta)<.01f,"original="+source.physicalBaselineDelta+" pen="+penDelta+" mesh="+meshDelta);
   float oldAdvance=(native.RequestedSize+native.ExtraLineSpacing)*units;
   AuditCheckResult("old requested-size line advance fails actual original two-line geometry",Mathf.Abs(penDelta-oldAdvance)>6&&Mathf.Abs(meshDelta-oldAdvance)>6,"old="+oldAdvance+" original="+source.physicalBaselineDelta+" actual="+penDelta);
   float measured=native.MeasureSourceLayout()*units;
   AuditCheckResult("production two-line measure includes original source height on final line",Mathf.Abs(measured-source.measureHeight)<.01f,"original="+source.measureHeight+" actual="+measured);
   ruby.SetText("日");CompleteTextReveal();float single=native.MeasureSourceLayout()*units;
   AuditCheckResult("production single-line measure uses original source font height",Mathf.Abs(single-source.singleMeasureHeight)<.01f&&Mathf.Abs(native.SourceFontHeight*units-source.fontHeightTimesScale)<.01f,"original="+source.singleMeasureHeight+" actual="+single+" sourceHeight="+native.SourceFontHeight);
  }
 }
}
