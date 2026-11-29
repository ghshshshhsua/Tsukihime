using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 [Serializable] public sealed class NativeMaskedTransitionGpuSet {public string source;public NativeMaskedTransitionGpuCase[] gpuCases;}
 [Serializable] public sealed class NativeMaskedTransitionGpuCase {public int mask;public float progress;public NativeMaskedTransitionGpuPoint[] points;}
 [Serializable] public sealed class NativeMaskedTransitionGpuPoint {public int x,y;public float alpha;}
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditNativeMaskedTransitions(CropAuditReport report)
  {
   // Other negative-control scripts intentionally do not copy this fixture.
   if(Environment.GetCommandLineArgs().Any(a=>a.StartsWith("--moonlit-",StringComparison.Ordinal)&&a.IndexOf('=')<0&&a.EndsWith("-legacy",StringComparison.OrdinalIgnoreCase)))yield break;
   bool priorMenu=menuOpen;menuOpen=true;
   void Check(string name,bool pass,string detail=""){report.checks.Add(new MotionAuditCheck{name="Masked transition: "+name,passed=pass,detail=detail});if(!pass)Debug.LogError("MASKED TRANSITION AUDIT "+name+": "+detail);}
   float Error(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
   var golden=JsonUtility.FromJson<NativeMaskedTransitionGpuSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-transition-mask-golden.json")));
   int[] masks={13,19,23,29};float[] phases={0,.25f,.5f,.75f,1};
   bool valid=golden.gpuCases!=null&&golden.gpuCases.Length==20&&masks.All(mask=>phases.All(p=>golden.gpuCases.Count(c=>c.mask==mask&&Mathf.Abs(c.progress-p)<.00001f&&c.points!=null&&c.points.Length==8)==1));
   Check("original fixture contains twenty eight-point cases",valid);if(!valid){menuOpen=priorMenu;yield break;}
   Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
   var white=resources.Info("WHITE");var oldState=new RuntimeState{stageCommitted=true,nativeTransitionMode=0,nativeTransitionMask=0,nativeTransitionTypes=new int[40],visibleLayers=new List<Layer>{new Layer{slot=11,asset="WHITE",priority=110,centerX=white.centerX,centerY=white.centerY}}};
   Texture2D Texture(string name,Color32 c){var t=new Texture2D(1,1,TextureFormat.RGBA32,false,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};t.SetPixels32(new[]{c});t.Apply();return t;}
   var red=Texture("Mask audit captured opaque red",new Color32(255,0,0,255));var blue=Texture("Mask audit current opaque blue",new Color32(0,0,255,255));
   var groupRed=Texture("Masked group original source red",new Color32(255,0,0,64));var groupGreen=Texture("Masked group original source green",new Color32(0,255,0,64));
   var groupGolden=JsonUtility.FromJson<NativeCompositionRtGpuSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-rt-gpu.json"))).fullCrop;
   void SeedRed(){stage.BeginTransition(new RuntimeState(),0);stage.BeginTransition(oldState,0);stage.View(11).texture=red;stage.Render();}
   void RenderBlue(){stage.View(11).texture=blue;stage.Render();}
   try
   {
    foreach(int mask in masks)
    {
     var texture=resources.TransitionMask(mask);
     Check("original RULE texture "+mask,texture!=null&&texture.width==1280&&texture.height==720&&texture.filterMode==FilterMode.Bilinear&&texture.wrapMode==TextureWrapMode.Clamp,"actual="+(texture==null?"null":texture.width+"x"+texture.height+" "+texture.filterMode+" "+texture.wrapMode));
     var fixture=new Chapter{format=1,entryScene=1,media=chapter.media,animations=chapter.animations,filters=chapter.filters,lines=Array.Empty<Line>(),scenes=new[]{new Scene{id=1,name="Native masked FADS "+mask,sha256="isolated masked FADS",commands=new[]{C("ZZ","START"),C("STCH","11","WHITE","240","136","1000","255","110"),C("FADS","2","1000",mask.ToString()),C("ZZ","END")}}}};
     var vm=new StoryMachine(fixture,1);RuntimeEvent commit=null;for(int budget=0;budget<8;budget++){var e=vm.Step();if(e.command?.op=="FADS"){commit=e;break;}if(e.kind==EventKind.End)break;}
     bool committed=commit!=null&&commit.kind==EventKind.Stage&&Math.Abs(commit.seconds-1)<.000001&&vm.State.stageCommitted&&vm.State.nativeTransitionMode==2&&vm.State.nativeTransitionMask==mask&&vm.State.nativeTransitionTypes!=null&&vm.State.nativeTransitionTypes.Length==40&&vm.State.nativeTransitionTypes.All(t=>t==0);
     Check("actual StoryMachine FADS parameters "+mask,committed,"mode="+vm.State.nativeTransitionMode+" mask="+vm.State.nativeTransitionMask+" seconds="+commit?.seconds);
     if(!committed)throw new InvalidOperationException("Masked FADS fixture did not commit");
     SeedRed();stage.BeginTransitionForAudit(vm.State);RenderBlue();yield return new WaitForEndOfFrame();
     foreach(var sample in golden.gpuCases.Where(c=>c.mask==mask).OrderBy(c=>c.progress))
     {
      stage.SetTransitionProgressForAudit(sample.progress);RenderBlue();
      var pixels=stage.CompositePixels(sample.points.Select(p=>new Vector2Int(p.x,p.y)).ToArray());report.probes+=pixels.Length;float worst=0;string detail="";
      for(int i=0;i<pixels.Length;i++){var point=sample.points[i];var expected=new Color(point.alpha,0,1-point.alpha,1);float error=Error(pixels[i],expected);if(error>worst){worst=error;detail=point.x+","+point.y+" expected="+expected+" actual="+pixels[i];}}
      report.worstError=Mathf.Max(report.worstError,worst);
      Check("original shader pixels mask "+mask+" progress "+sample.progress,worst<=3.1f/255&&Mathf.Abs(stage.TransitionProgress-sample.progress)<.00001f,detail+" error="+worst+"; coordinates are RT bottom-origin");
     }
     // Deliberately select the older ordinary dissolve with the identical red
     // and blue buffers. It must render a uniform half mix and disagree with
     // this mask's independent original-shader pixel golden.
     vm.State.nativeTransitionMode=0;vm.State.nativeTransitionMask=0;SeedRed();stage.BeginTransitionForAudit(vm.State);RenderBlue();stage.SetTransitionProgressForAudit(.5f);RenderBlue();
     var middle=golden.gpuCases.Single(c=>c.mask==mask&&Mathf.Abs(c.progress-.5f)<.00001f);var control=stage.CompositePixels(middle.points.Select(p=>new Vector2Int(p.x,p.y)).ToArray());report.probes+=control.Length;float ordinaryError=0,nativeGap=0;
     for(int i=0;i<control.Length;i++){ordinaryError=Mathf.Max(ordinaryError,Error(control[i],new Color(.5f,0,.5f,1)));nativeGap=Mathf.Max(nativeGap,Error(control[i],new Color(middle.points[i].alpha,0,1-middle.points[i].alpha,1)));}
     Check("ordinary crossfade is detected for mask "+mask,ordinaryError<=2.1f/255&&nativeGap>=.08f,"ordinary error="+ordinaryError+" distance from original mask="+nativeGap);
     stage.SetTransitionProgressForAudit(1);
     var a=new Layer{slot=11,asset="WHITE",priority=110,centerX=white.centerX,centerY=white.centerY,cropWidth=1920,cropHeight=1080};
     var b=a.Copy();b.slot=12;b.priority=120;b.alpha=.5;b.cropReference=11;
     var groupState=new RuntimeState{stageCommitted=true,nativeTransitionMode=2,nativeTransitionMask=mask,nativeTransitionTypes=new int[40],visibleLayers=new List<Layer>{a,b}};
     SeedRed();stage.BeginTransitionForAudit(groupState);
     foreach(var sample in golden.gpuCases.Where(c=>c.mask==mask).OrderBy(c=>c.progress))
     {
      stage.SetTransitionProgressForAudit(sample.progress);stage.View(11).texture=groupRed;stage.View(12).texture=groupGreen;stage.Render();
      var pixels=stage.CompositePixels(sample.points.Select(p=>new Vector2Int(p.x,p.y)).ToArray());report.probes+=pixels.Length;float worst=0;
      var target=new Color(groupGolden.result[0],groupGolden.result[1],groupGolden.result[2],1);
      for(int i=0;i<pixels.Length;i++)worst=Mathf.Max(worst,Error(pixels[i],Color.Lerp(target,Color.red,sample.points[i].alpha)));
      Check("original grouped target stays composed under RULE "+mask+" phase "+sample.progress,stage.CompositionRt.ActiveGroupCount==1&&worst<=3.1f/255,"groups="+stage.CompositionRt.ActiveGroupCount+" error="+worst);
     }
    }
   }
   finally{stage.BeginTransition(new RuntimeState(),0);menuOpen=priorMenu;Destroy(red);Destroy(blue);Destroy(groupRed);Destroy(groupGreen);}
  }
 }
}
