using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditCompleteRtTransitions(CropAuditReport report)
  {
   bool priorMenu=menuOpen;menuOpen=true;
   void Check(string name,bool pass,string detail=""){report.checks.Add(new MotionAuditCheck{name="Complete RT transition: "+name,passed=pass,detail=detail});if(!pass)Debug.LogError("COMPLETE RT TRANSITION "+name+" "+detail);}
   float Error(Color a,float[] b)=>Mathf.Max(Mathf.Abs(a.r-b[0]),Mathf.Abs(a.g-b[1]),Mathf.Abs(a.b-b[2]));
   float ColorError(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
   Color ColorOf(float[] rgba)=>new Color(rgba[0],rgba[1],rgba[2],rgba[3]);
   var set=JsonUtility.FromJson<NativeComplexSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-mode2-gpu.json")));
   var masks=JsonUtility.FromJson<NativeMaskedTransitionGpuSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-complete-transition-mask-golden.json")));
   var compact=set.cases.Where(c=>c.points.Length==4&&c.crop[5]==0&&c.cropAngle==0).ToArray();
   var clear=compact.First(c=>c.crop[4]==0&&c.blends.All(b=>b==0)&&c.alphas.All(a=>a==1)&&c.filters.All(f=>f==0));
   var fractional=compact.First(c=>c.crop[4]>0&&c.blends.All(b=>b==0)&&c.alphas[0]>0&&c.alphas[0]<1&&c.filters.All(f=>f==0));
   var filtered=compact.First(c=>c.crop[4]>0&&c.blends.Any(b=>b!=0)&&c.filters.Any(f=>f!=0));
   var samples=new[]{clear,fractional,filtered};var white=resources.Info("WHITE");
   var points=new[]{new Vector2Int(500,350),new Vector2Int(1100,350),new Vector2Int(500,750),new Vector2Int(1100,750)};
   RuntimeState State(NativeComplexCase sample)
   {
    Layer L(int slot,int priority)=>new Layer{slot=slot,asset="WHITE",priority=priority,centerX=white.centerX,centerY=white.centerY};
    var layers=new List<Layer>{L(1,50)};
    for(int i=0;i<sample.blends.Length;i++)
    {
     var l=L(11+i,110+i);l.cropReference=i==0?-1:11;l.blend=sample.blends[i];l.alpha=sample.alphas[i];l.cropX=sample.crop[0];l.cropY=sample.crop[1];l.cropWidth=sample.crop[2];l.cropHeight=sample.crop[3];l.cropMargin=sample.crop[4];l.cropMode=sample.crop[5];l.deformRotation=sample.cropAngle;
     if(sample.filters!=null){l.filter=sample.filters[i];l.brightness=sample.brightness[i];l.contrast=sample.contrast[i];}
     if(sample.gains!=null){l.red=sample.gains[i].rgba[0]/255.0;l.green=sample.gains[i].rgba[1]/255.0;l.blue=sample.gains[i].rgba[2]/255.0;}
     if(i>0){l.x=240-sample.crop[0]/4.0;l.y=(540-sample.crop[1])*272.0/1080;}
     layers.Add(l);
    }
    return new RuntimeState{stageCommitted=true,nativeTransitionTypes=new int[40],nativeTransitionDurationMs=1000,visibleLayers=layers};
   }
   Texture2D Texture(string name,NativeComplexColor[] quadrants)
   {
    var image=new Texture2D(2,2,TextureFormat.RGBA32,false,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};image.SetPixels32(quadrants.Select(c=>new Color32((byte)c.rgba[0],(byte)c.rgba[1],(byte)c.rgba[2],(byte)c.rgba[3])).ToArray());image.Apply();return image;
   }
   var textures=new Dictionary<NativeComplexCase,Texture2D[]>();
   foreach(var sample in samples)textures.Add(sample,new[]{Texture("Native transition RT independent background",Enumerable.Repeat(new NativeComplexColor{rgba=sample.background},4).ToArray())}.Concat(sample.sources.Select((s,i)=>Texture("Native transition RT member "+i,s.quadrants))).ToArray());
   void Override(NativeComplexCase sample){var t=textures[sample];stage.View(1).texture=t[0];for(int i=1;i<t.Length;i++)stage.View(10+i).texture=t[i];stage.Render();}
   try
   {
    for(int index=0;index<samples.Length;index++)
    {
     var targetSample=samples[index];var sourceSample=index==0?fractional:clear;
     foreach(var request in new[]{new[]{0,0},new[]{1,0},new[]{2,0},new[]{2,13},new[]{2,19},new[]{2,23},new[]{2,29}})
     {
      string label="sample"+index+" FADS"+request[0]+" mask"+request[1];
      stage.BeginTransition(new RuntimeState(),0);stage.BeginTransition(State(sourceSample),0);Override(sourceSample);
      var sourcePixels=stage.CompositePixels(points);report.probes+=points.Length;float sourceError=0;
      for(int i=0;i<points.Length;i++)sourceError=Mathf.Max(sourceError,Error(sourcePixels[i],sourceSample.points[i].result));
      Check(label+" source is complete native RT",stage.CompositionRt.ActiveGroupCount==1&&sourceError<=3.1f/255,"error="+sourceError);
      var target=State(targetSample);target.nativeTransitionMode=request[0];target.nativeTransitionMask=request[1];
      Check(label+" real fresh-game target qualified",NativeTransitionComposition.AllowsPlainTarget(request[0],request[1],target.nativeTransitionTypes));
      stage.BeginTransitionForAudit(target);Override(targetSample);
      foreach(float progress in new[]{0,.25f,.5f,.75f,1})
      {
       stage.SetTransitionProgressForAudit(progress);Override(targetSample);
       // Same-state animation Sync occurs during real FADS. It must retain the
       // complete target route and cannot replace the captured source buffer.
       if(progress==.25f){stage.Sync(target);Override(targetSample);}
       var actual=stage.CompositePixels(points);report.probes+=points.Length;float worst=0;
       var weights=request[1]==0?null:masks.gpuCases.Single(c=>c.mask==request[1]&&Mathf.Abs(c.progress-progress)<.000001f);
       for(int i=0;i<points.Length;i++)
       {
        float oldWeight=weights==null?1-progress:weights.points.Single(p=>p.x==points[i].x&&p.y==points[i].y).alpha;
        var expected=Color.Lerp(ColorOf(targetSample.points[i].result),ColorOf(sourceSample.points[i].result),oldWeight);
        worst=Mathf.Max(worst,ColorError(actual[i],expected));
       }
       report.worstError=Mathf.Max(report.worstError,worst);
       bool group=stage.CompositionRt.ActiveGroupCount==1&&target.visibleLayers.Skip(1).All(l=>stage.View(l.slot)!=null&&!stage.View(l.slot).gameObject.activeSelf);
       Check(label+" complete target connected at "+progress,group&&Mathf.Abs(stage.TransitionProgress-progress)<.000001f);
       Check(label+" original source-target pixels at "+progress,worst<=3.1f/255,"RGB error="+worst);
      }
      yield return null;
     }
    }
   }
   finally{stage.BeginTransition(new RuntimeState(),0);menuOpen=priorMenu;foreach(var list in textures.Values)foreach(var texture in list)Destroy(texture);}
  }
 }
}
