using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 [Serializable] sealed class CompositionMaskPixelProbe {public int x,y;public float value;public bool rasterBoundary;}
 [Serializable] sealed class CompositionMaskPixelCase {public int[] crop;public int angle;public float layerAngle;public CompositionMaskPixelProbe[] probes;}
 [Serializable] sealed class CompositionMaskPixelSet {public CompositionMaskPixelCase[] cases;}
 public sealed partial class MoonlitPlayer
 {
  IEnumerator CompositionMode2Audit()
  {
   Directory.CreateDirectory(SmokeRoot);pcInputAuditRunning=uiAuditManual=true;
   StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);
   var report=new CropAuditReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath,source="Original37f50 caller-selected mode0/mode2, complete36520/a74b0 jobs, original BNSH/fixed blend pixel oracle. GPU raster checked independently."};bool legacy=false;
   void Check(string n,bool ok,string d=""){report.checks.Add(new MotionAuditCheck{name=n,passed=ok,detail=d});if(!ok)Debug.LogError("MODE2 AUDIT "+n+": "+d);}
   Check("isolated save root",SaveRoot!=Application.persistentDataPath);
   float Error(Color a,float[] b)=>Mathf.Max(Mathf.Abs(a.r-b[0]),Mathf.Abs(a.g-b[1]),Mathf.Abs(a.b-b[2]));
   float RgbaError(Color a,float[] b)=>Mathf.Max(Error(a,b),Mathf.Abs(a.a-b[3]));
   var golden=JsonUtility.FromJson<NativeComplexSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-mode2-gpu.json")));var white=resources.Info("WHITE");
   Layer L(int slot,int priority)=>new Layer{slot=slot,asset="WHITE",priority=priority,centerX=white.centerX,centerY=white.centerY};
   Texture2D Pattern(string name,NativeComplexColor[] colors){var t=new Texture2D(2,2,TextureFormat.RGBA32,false,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};t.SetPixels32(colors.Select(c=>new Color32((byte)c.rgba[0],(byte)c.rgba[1],(byte)c.rgba[2],(byte)c.rgba[3])).ToArray());t.Apply();return t;}
   foreach(var sample in golden.cases)
   {
    var positions=sample.points.Length==4?new[]{new Vector2Int(500,350),new Vector2Int(1100,350),new Vector2Int(500,750),new Vector2Int(1100,750)}:sample.points.Select(p=>new Vector2Int(p.x,p.y)).ToArray();
    var textures=sample.sources.Select((s,i)=>Pattern("Original complex member "+i,s.quadrants)).ToArray();var bg=Pattern("Independent Canvas backdrop",Enumerable.Repeat(new NativeComplexColor{rgba=sample.background},4).ToArray());
    var layers=new List<Layer>{L(1,50)};
    for(int i=0;i<sample.blends.Length;i++){var l=L(11+i,110+i);l.cropReference=i==0?-1:11;l.blend=sample.blends[i];if(sample.filters!=null){l.filter=sample.filters[i];l.brightness=sample.brightness[i];l.contrast=sample.contrast[i];}if(sample.gains!=null){l.red=sample.gains[i].rgba[0]/255.0;l.green=sample.gains[i].rgba[1]/255.0;l.blue=sample.gains[i].rgba[2]/255.0;}l.alpha=sample.alphas[i];l.cropX=sample.crop[0];l.cropY=sample.crop[1];l.cropWidth=sample.crop[2];l.cropHeight=sample.crop[3];l.cropMargin=sample.crop[4];l.cropMode=sample.crop[5];layers.Add(l);}
    foreach(var l in layers.Skip(1))l.deformRotation=sample.cropAngle;
    if(sample.edgeModes!=null)for(int i=0;i<sample.edgeModes.Length;i++)layers[i+1].cropMode=sample.edgeModes[i];
    if(sample.edgeMargins!=null)for(int i=0;i<sample.edgeMargins.Length;i++)layers[i+1].cropMargin=sample.edgeMargins[i];
    if(sample.straModes!=null)for(int i=0;i<sample.straModes.Length;i++)layers[i+1].nativeStra=new NativeStraState{mode=sample.straModes[i],clock=0};
    // Original fixtures enter36520 with already centered source geometry;
    // compensate37f50's upstream reference-origin addition, retaining golden.
    foreach(var l in layers.Skip(2)){l.x=240-sample.crop[0]/4.0;l.y=(540-sample.crop[1])*272.0/1080;}
    try
    {
     stage.BeginTransition(new RuntimeState{stageCommitted=true,visibleLayers=layers},0);stage.View(1).texture=bg;for(int i=0;i<textures.Length;i++)stage.View(11+i).texture=textures[i];stage.Render();yield return new WaitForEndOfFrame();
     string label=(sample.edgeModes==null?"":"finish edges "+string.Join(",",sample.edgeModes)+" margins "+string.Join(",",sample.edgeMargins)+" ")+(sample.straModes==null?"":"STRA "+string.Join(",",sample.straModes)+" ")+"blends "+string.Join(",",sample.blends)+" margin "+sample.crop[4]+" cropMode "+sample.crop[5]+" cropAngle "+sample.cropAngle+(sample.filters==null?"":" filters "+string.Join(",",sample.filters))+(sample.gains==null?"":" RGB "+string.Join("/",sample.gains.Select(g=>string.Join(",",g.rgba))));bool connected=stage.CompositionRt.ActiveGroupCount==1;
     Check("original route "+label,stage.CompositionRt.Plans.Count==1&&(legacy||connected),"active="+stage.CompositionRt.ActiveGroupCount+" legacy="+legacy);
     var pixels=stage.CompositePixels(positions);float error=0;for(int i=0;i<positions.Length;i++)error=Mathf.Max(error,Error(pixels[i],sample.points[i].result));report.probes+=positions.Length;report.worstError=Mathf.Max(report.worstError,error);
     Check("original nonuniform Canvas "+label,error<=3.1f/255,"maximum RGB error="+error);
     if(!legacy)
     {
      // Exercise Unity's real save/load serializer, including empty effect
      // records, then sample the same production RT path again.
      var restored=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(new RuntimeState{stageCommitted=true,visibleLayers=layers}));
      foreach(var l in restored.visibleLayers){l.shakePosition=l.shakePosition??new NativeShakeState();l.shakeOther=l.shakeOther??new NativeShakeState();l.cropTween=l.cropTween??new NativeCropTween();}
      stage.BeginTransition(restored,0);stage.View(1).texture=bg;for(int i=0;i<textures.Length;i++)stage.View(11+i).texture=textures[i];stage.Render();
      var restoredPixels=stage.CompositePixels(positions);float roundtripError=0;for(int i=0;i<positions.Length;i++)roundtripError=Mathf.Max(roundtripError,Mathf.Abs(restoredPixels[i].r-pixels[i].r),Mathf.Abs(restoredPixels[i].g-pixels[i].g),Mathf.Abs(restoredPixels[i].b-pixels[i].b));report.probes+=positions.Length;
      Check("Unity JSON inactive records preserve original GPU route "+label,stage.CompositionRt.ActiveGroupCount==1&&roundtripError<=1.1f/255,"groups="+stage.CompositionRt.ActiveGroupCount+" RGB difference="+roundtripError);
     }
     if(legacy&&!connected)Check("private targets "+label,true,"Negative control intentionally bypasses new route.");
     else if(!connected)Check("private targets "+label,false,"No group RT");
     else{float scratch=0;string difference="";for(int i=0;i<positions.Length;i++){var p=positions[i];var targets=new[]{NativeCompositionRtTarget.Group,NativeCompositionRtTarget.Alpha,NativeCompositionRtTarget.P3};var expected=new[]{sample.points[i].group,sample.points[i].alphaTarget,sample.points[i].p3};for(int t=0;t<targets.Length;t++){var actual=stage.CompositionRt.Pixel(11,targets[t],p.x,p.y);float delta=RgbaError(actual,expected[t]);if(delta>scratch){scratch=delta;difference=" target="+targets[t]+" point="+i+" expected="+string.Join(",",expected[t])+" actual="+actual;}}report.probes+=3;}Check("private targets "+label,scratch<=3.1f/255,"maximum RGBA error="+scratch+difference);}
    }
    finally{stage.BeginTransition(new RuntimeState(),0);foreach(var texture in textures)Destroy(texture);Destroy(bg);}
   }
   yield return AuditSharedComposition(report);
   var masks=JsonUtility.FromJson<CompositionMaskPixelSet>(File.ReadAllText(Path.Combine(SmokeRoot,"composition-mask-pixels.json")));
   foreach(var sample in masks.cases)
   {
    var c=sample.crop;var crop=new Layer{cropX=c[0],cropY=c[1],cropWidth=c[2],cropHeight=c[3],cropMargin=c[4],cropMode=c[5],deformRotation=sample.angle,rotation=sample.layerAngle/100f};
    var pixels=stage.CompositionRt.AuditMaskPixels(crop,sample.probes.Select(p=>new Vector2Int(p.x,p.y)).ToArray());float error=0;string detail="";
    int boundary=0;for(int i=0;i<pixels.Length;i++){if(sample.probes[i].rasterBoundary){boundary++;continue;}float delta=Mathf.Abs(pixels[i].a-sample.probes[i].value);if(delta>error){error=delta;detail=sample.probes[i].x+","+sample.probes[i].y+" expected "+sample.probes[i].value+" actual "+pixels[i].a;}}
    report.probes+=pixels.Length-boundary;report.worstError=Mathf.Max(report.worstError,error);Check("original32e30 GPU mask "+string.Join(",",c)+" angle "+sample.angle,error<=2.1f/255,detail+" max error="+error+"; continuous-geometry subpixel boundary points recorded but excluded="+boundary);
    yield return null;
   }
   yield return AuditCompleteRtTransitions(report);
   report.passed=report.checks.All(c=>c.passed);
   File.WriteAllText(Path.Combine(SmokeRoot,"composition-mode2-audit.json"),JsonUtility.ToJson(report,true));
   Application.Quit(report.passed?0:1);
  }
 }
}
