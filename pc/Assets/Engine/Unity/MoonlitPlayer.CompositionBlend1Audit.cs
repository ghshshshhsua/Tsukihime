using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 [Serializable] public sealed class NativeBlend1GpuSet{public NativeBlend1GpuCase[] cases;}
 [Serializable] public sealed class NativeBlend1Color{public int[] rgba;}
 [Serializable] public sealed class NativeBlend1GpuCase{public float firstAlpha,secondAlpha;public NativeBlend1Color[] source1,source2;public int[] background;public NativeBlend1GpuPoint[] points;}
 [Serializable] public sealed class NativeBlend1GpuPoint{public int quadrant;public float[] result,group,snapshot,p2,alphaTarget,p3,legacy;public float legacyMaxError;}
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditNativeCompositionBlend1(CropAuditReport report)
  {
   var args=Environment.GetCommandLineArgs();if(args.Any(a=>a.StartsWith("--moonlit-")&&!a.Contains("=")&&a.EndsWith("-legacy")&&a!="--moonlit-blend1-legacy"))yield break;
   bool legacy=args.Contains("--moonlit-blend1-legacy");
   void Check(string n,bool ok,string d=""){report.checks.Add(new MotionAuditCheck{name="Group blend1: "+n,passed=ok,detail=d});if(!ok)Debug.LogError("BLEND1 AUDIT "+n+": "+d);}
   float Error(Color a,float[] b)=>Mathf.Max(Mathf.Abs(a.r-b[0]),Mathf.Abs(a.g-b[1]),Mathf.Abs(a.b-b[2]));
   float RgbaError(Color a,float[] b)=>Mathf.Max(Error(a,b),Mathf.Abs(a.a-b[3]));
   var golden=JsonUtility.FromJson<NativeBlend1GpuSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-blend1-gpu.json")));
   var white=resources.Info("WHITE");Layer L(int slot,int priority)=>new Layer{slot=slot,asset="WHITE",priority=priority,centerX=white.centerX,centerY=white.centerY};
   var back=L(1,50);var first=L(11,110);var last=L(12,120);last.cropReference=11;last.blend=1;
   foreach(var l in new[]{first,last}){l.cropX=400;l.cropY=200;l.cropWidth=800;l.cropHeight=600;l.cropMargin=30;}
   // Preserve the original36520 golden's centered source after37f50 translation.
   last.x=240-400.0/4;last.y=(540-200.0)*272/1080;
   var state=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{back,first,last}};
   Texture2D Pattern(string name,NativeBlend1Color[] colors){var t=new Texture2D(2,2,TextureFormat.RGBA32,false,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};t.SetPixels32(colors.Select(c=>new Color32((byte)c.rgba[0],(byte)c.rgba[1],(byte)c.rgba[2],(byte)c.rgba[3])).ToArray());t.Apply();return t;}
   var a=Pattern("Original ps_add nonuniform first",golden.cases[0].source1);var b=Pattern("Original ps_add nonuniform follower",golden.cases[0].source2);var bg=Pattern("Independent canvas backdrop",Enumerable.Repeat(new NativeBlend1Color{rgba=golden.cases[0].background},4).ToArray());
   var positions=new[]{new Vector2Int(500,350),new Vector2Int(1100,350),new Vector2Int(500,750),new Vector2Int(1100,750)};
   try
   {
    foreach(var sample in golden.cases)
    {
     first.alpha=sample.firstAlpha;last.alpha=sample.secondAlpha;stage.BeginTransition(state,0);stage.View(1).texture=bg;stage.View(11).texture=a;stage.View(12).texture=b;stage.Render();yield return new WaitForEndOfFrame();
     string label="alpha "+sample.firstAlpha+","+sample.secondAlpha;bool connected=stage.CompositionRt.ActiveGroupCount==1;
     Check("strict route "+label,stage.CompositionRt.Plans.Count==1&&(legacy||connected),"legacy="+legacy+" active="+stage.CompositionRt.ActiveGroupCount);
     var pixels=stage.CompositePixels(positions);float error=0;for(int i=0;i<4;i++)error=Mathf.Max(error,Error(pixels[i],sample.points[i].result));report.probes+=4;report.worstError=Mathf.Max(report.worstError,error);
     Check("original nonuniform ps_add pixels "+label,error<=3.1f/255,"maximum RGB error="+error+" legacy="+legacy);
     if(legacy)Check("original private RT RGBA "+label,true,"Dedicated old-path negative control has no private RTs.");
     else if(!connected)Check("original private RT RGBA "+label,false,"No private group render target");
     else
     {
      float scratch=0;for(int i=0;i<4;i++){var p=positions[i];scratch=Mathf.Max(scratch,RgbaError(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Group,p.x,p.y),sample.points[i].group),RgbaError(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Alpha,p.x,p.y),sample.points[i].alphaTarget),RgbaError(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.P3,p.x,p.y),sample.points[i].p3));}report.probes+=12;
      Check("original private RT RGBA "+label,scratch<=3.1f/255,"maximum RGBA error="+scratch+"; verifies G snapshot colors and shader27 A=1");
     }
     var outside=stage.CompositePixel(300,579);report.probes++;var color=sample.background.Select(x=>x/255f).ToArray();Check("outside crop backdrop "+label,Error(outside,color)<=2.1f/255);
    }
   }
   finally{stage.BeginTransition(new RuntimeState(),0);Destroy(a);Destroy(b);Destroy(bg);}
  }
 }
}
