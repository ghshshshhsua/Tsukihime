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
  [Serializable] sealed class StoryEffectsGpuSet{public StoryTopSample[] topSamples;public StoryNoiseSample[] noiseSamples;public StoryFocusCase[] focusMeshes;public ParticleGpuSample[] particleSamples;public StoryNoiseGroup[] noiseGroups;}
  [Serializable] sealed class StoryNoiseGroup{public float firstAlpha,secondAlpha;public int blend,margin;public float[] result,group,alphaTarget,p3,outsideResult,outsideGroup,outsideAlpha,outsideP3;}
  [Serializable] sealed class StoryTopSample{public int mode,rule;public float alpha;public float[] source,result;}
  [Serializable] sealed class StoryNoiseSample{public int mode,frame,x,y;public float[] result;}
  [Serializable] sealed class StoryFocusCase{public int mode;public StoryFocusDraw[] draws;}
  [Serializable] sealed class StoryFocusDraw{public StoryVertex[] vertices;}
  // JsonUtility cannot decode jagged arrays; convert the independent golden
  // into named vertex records in the reference-generation tool.
  [Serializable] sealed class StoryVertex{public float[] value;}
  [Serializable] sealed class StoryEffectsGpuReport{public bool passed;public int topSamples,noiseSamples,focusVertices,focusGpuSamples,noiseGroupCases;public float topError,noiseError,focusError,focusGpuError,noiseGroupCanvasError,noiseGroupScratchError,noiseGroupOutsideError;public List<AuditCheck> checks=new List<AuditCheck>();}
  IEnumerator StoryEffectsGpuAudit()
  {
   Directory.CreateDirectory(SmokeRoot);var report=new StoryEffectsGpuReport();
   yield return AuditNativeStoryEffectsGpu(report);
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"story-effects-gpu-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
  IEnumerator AuditNativeStoryEffectsGpu(StoryEffectsGpuReport report)
  {
   void Check(string n,bool ok,string d=""){report.checks.Add(new AuditCheck{name=n,passed=ok,detail=d});Debug.Log("STORY_EFFECT_GPU "+n+" "+ok+" "+d);}
   var golden=JsonUtility.FromJson<StoryEffectsGpuSet>(File.ReadAllText(Path.Combine(SmokeRoot,"story-effect-gpu-golden.json")));
   Check("independent original shader/vertex oracle",golden.topSamples.Length==160&&golden.noiseSamples.Length==40&&golden.focusMeshes.Length==30);
   var mat=new Material(Shader.Find("Moonlit/NativeCompositionRt"));mat.SetFloat("_DirectRt",1);mat.SetMatrix("_RtProjection",GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(0,1920,0,1080,-1,1),true));mat.SetFloat("_SrcBlend",1);mat.SetFloat("_DstBlend",0);mat.SetFloat("_SrcBlendAlpha",1);mat.SetFloat("_DstBlendAlpha",0);mat.SetColor("_JobColor",Color.white);
   var mesh=new Mesh{vertices=new[]{new Vector3(0,0),new Vector3(0,1080),new Vector3(1920,1080),new Vector3(1920,0)},uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},triangles=new[]{0,1,2,0,2,3}};
   var source=new Texture2D(1,1,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point};var rule=new Texture2D(1,1,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point};
   var target=RenderTexture.GetTemporary(1920,1080,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);var prior=RenderTexture.active;bool srgb=GL.sRGBWrite;Texture2D capture=null;
   float Error(Color c,float[] x,bool alpha=true)=>Mathf.Max(Mathf.Abs(c.r-x[0]),Mathf.Abs(c.g-x[1]),Mathf.Abs(c.b-x[2]),alpha&&x.Length>3?Mathf.Abs(c.a-x[3]):0);
   void Draw(){RenderTexture.active=target;GL.Viewport(new Rect(0,0,1920,1080));GL.Clear(false,true,Color.clear);if(!mat.SetPass(0))throw new InvalidOperationException("Story effect GPU pass missing");Graphics.DrawMeshNow(mesh,Matrix4x4.identity);}
   try
   {
    GL.sRGBWrite=false;capture=new Texture2D(1920,1080,TextureFormat.RGBA32,false,true);
    foreach(var sample in golden.topSamples)
    {
     source.SetPixel(0,0,new Color(sample.source[0],sample.source[1],sample.source[2],sample.source[3]));source.Apply();rule.SetPixel(0,0,new Color(sample.rule/255f,0,0,1));rule.Apply();mat.SetTexture("_MainTex",source);mat.SetTexture("_TopRule",rule);mat.SetFloat("_Mode",4);mat.SetFloat("_TopMaskAlpha",sample.alpha);mat.SetFloat("_TopMaskMode",sample.mode);Draw();
     capture.ReadPixels(new Rect(900,500,1,1),0,0);report.topError=Mathf.Max(report.topError,Error(capture.GetPixel(0,0),sample.result));report.topSamples++;
    }
    Check("STTR original shader4 all modes and alpha endpoints",report.topSamples==160&&report.topError<=2.1f/255,"RGBA error="+report.topError);
    foreach(var group in golden.noiseSamples.GroupBy(s=>s.mode*10+s.frame))
    {
     var first=group.First();var l=new Layer{nativeNoise=new NativeNoiseState{mode=first.mode,frame=first.frame,offsetX=-20,offsetY=-33.75f}};NativeStoryEffectMaterial.Apply(mat,l,resources);mat.SetFloat("_Mode",60);Draw();capture.ReadPixels(new Rect(0,0,1920,1080),0,0);
     foreach(var sample in group){report.noiseError=Mathf.Max(report.noiseError,Error(capture.GetPixel(sample.x,sample.y),sample.result,false));report.noiseSamples++;}
    }
    Check("STNS original CPU quad UV with both real noise textures and4 flips",report.noiseSamples==40&&report.noiseError<=3.1f/255,"RGB error="+report.noiseError);
    // Compare actual production focus mesh to unmodified87150 vertices,
    // including sticky width arms, mode7 thickness, original alpha and UV.
    var focus=NativeFocusLineGraphic.Create(stageRoot,resources.StoryEffect("focus-lines"));
    try
    {
     foreach(var sample in golden.focusMeshes)
     {
      var state=new NativeFocusLineState{phase=2,mode=sample.mode,opacity=.8f};int[] angles={-32768,-23456,-8000,0,12345,27000};for(int i=0;i<6;i++)state.particles.Add(new NativeFocusParticle{angle=angles[i],x=300+i*3,y=200+i*2,alpha=.75f});focus.SetState(state);var actual=focus.MeshForAudit();
      try
      {
       var vertices=actual.vertices;var uv=actual.uv;var colors=actual.colors;int index=0;
       foreach(var draw in sample.draws)foreach(var vertex in draw.vertices)
       {
        var expected=vertex.value;float err=Mathf.Max(Mathf.Abs(vertices[index].x-expected[0]),Mathf.Abs(-vertices[index].y-expected[1]),Mathf.Abs(uv[index].x-expected[7]),Mathf.Abs(1-uv[index].y-expected[8]),Mathf.Abs(colors[index].a-expected[6]));report.focusError=Mathf.Max(report.focusError,err);report.focusVertices++;index++;
       }
      }
      finally{Destroy(actual);}
     }
     Check("FCLN production mesh matches30 original preset meshes",report.focusVertices==720&&report.focusError<=.0021f,"vertex/UV/opacity error="+report.focusError);
     Check("FCLN production shader uses original default mesh blend",focus.material.shader.name=="Moonlit/NativeTitleParticle");
     var smallTarget=RenderTexture.GetTemporary(4,4,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);var smallSource=new Texture2D(1,1,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point};var smallCapture=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
     var smallMesh=new Mesh{vertices=new[]{Vector3.zero,Vector3.right,Vector3.up,new Vector3(1,1)},uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one},triangles=new[]{0,1,2,1,3,2}};
     try
     {
      foreach(var sample in golden.particleSamples){var actual=DrawParticleGpuSample(focus.material,sample,smallTarget,smallSource,smallCapture,smallMesh);report.focusGpuError=Mathf.Max(report.focusGpuError,ParticleGpuError(actual,sample.result));report.focusGpuSamples++;}
      Check("FCLN production GPU shader and additive alpha match original BNSH",report.focusGpuSamples==32&&report.focusGpuError<=3f/255,"RGBA error="+report.focusGpuError);
     }
     finally{RenderTexture.active=target;GL.Viewport(new Rect(0,0,1920,1080));RenderTexture.ReleaseTemporary(smallTarget);Destroy(smallSource);Destroy(smallCapture);Destroy(smallMesh);}
     focus.SetState(new NativeFocusLineState{phase=0});Check("FCSP exit hides production graphic",!focus.gameObject.activeSelf);
    }
    finally{Destroy(focus.gameObject);}
   }
   finally{RenderTexture.active=prior;GL.sRGBWrite=srgb;RenderTexture.ReleaseTemporary(target);if(capture!=null)Destroy(capture);Destroy(mesh);Destroy(mat);Destroy(source);Destroy(rule);}
   // Exercise real renderer eligibility through its ordinary and grouped paths.
   var white=resources.Info("WHITE");Layer L(int slot,int priority)=>new Layer{slot=slot,asset="WHITE",priority=priority,centerX=white.centerX,centerY=white.centerY};
   var firstLayer=L(11,110);firstLayer.nativeTopMask=16;firstLayer.nativeNoise=new NativeNoiseState{mode=11};var runtime=new RuntimeState{stageCommitted=true,nativeTopMaskResource=16,visibleLayers=new List<Layer>{firstLayer}};
   stage.BeginTransition(runtime,0);yield return new WaitForEndOfFrame();
   Check("ordinary no-crop ignores STTR and enables STNS",stage.View(11).material.GetFloat("_TopMaskEnabled")==0&&stage.View(11).material.GetFloat("_NoiseEnabled")==1);
   firstLayer.cropX=400;firstLayer.cropY=200;firstLayer.cropWidth=800;firstLayer.cropHeight=600;stage.Sync(runtime);yield return new WaitForEndOfFrame();
   Check("ordinary crop ignores STTR and STNS",stage.View(11).material.GetFloat("_TopMaskEnabled")==0&&stage.View(11).material.GetFloat("_NoiseEnabled")==0);
   var follower=L(12,120);follower.cropReference=11;follower.x=140;follower.y=(540-200)*272f/1080;follower.nativeNoise=new NativeNoiseState{mode=12};runtime.visibleLayers.Add(follower);stage.Sync(runtime);yield return new WaitForEndOfFrame();
   Check("group selects original basis STTR and follower STNS jobs",stage.CompositionRt.ActiveGroupCount==1&&stage.CompositionRt.Plans.Single().jobs.Any(j=>j.member==0&&j.shader==4)&&stage.CompositionRt.Plans.Single().jobs.Any(j=>j.member==1&&j.source==NativeCompositionRtTarget.Noise));
   runtime.nativeFocusLines=new NativeFocusLineState{phase=2,mode=4,opacity=1};stage.Sync(runtime);
   Check("FCLN is drawn after final stage fade and before NVL",stage.FocusLines!=null&&stage.FocusLines.transform.parent==stageRoot&&stageRoot.GetSiblingIndex()<body.transform.GetSiblingIndex());
   stage.BeginTransition(new RuntimeState(),0);
   Texture2D Solid(string name,Color32 color){var t=new Texture2D(1,1,TextureFormat.RGBA32,false,true){name=name,filterMode=FilterMode.Point};t.SetPixel(0,0,color);t.Apply();return t;}
   var bg=Solid("Independent STNS backdrop",new Color32(32,64,96,255));var src=Solid("Independent STNS source silhouette",new Color32(153,77,26,128));
   try
   {
    foreach(var sample in golden.noiseGroups)
    {
     var background=L(1,50);var a=L(11,110);var b=L(12,120);a.alpha=sample.firstAlpha;b.alpha=sample.secondAlpha;b.blend=sample.blend;b.cropReference=11;b.x=140;b.y=(540-200)*272f/1080;b.nativeNoiseMode=11;b.nativeNoise=new NativeNoiseState{mode=11};
     foreach(var l in new[]{a,b}){l.cropX=400;l.cropY=200;l.cropWidth=800;l.cropHeight=600;l.cropMargin=sample.margin;}
     var s=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{background,a,b}};stage.BeginTransition(s,0);stage.View(1).texture=bg;stage.View(11).texture=src;stage.Render();yield return new WaitForEndOfFrame();
     bool group=stage.CompositionRt.ActiveGroupCount==1;string label="STNS group blend="+sample.blend+" margin="+sample.margin+" alpha="+sample.firstAlpha+","+sample.secondAlpha;
     Check(label+" route",group);
     if(!group)continue;
     var pixels=stage.CompositePixels(new[]{new Vector2Int(800,579),new Vector2Int(200,579)});float canvasError=Error(pixels[0],sample.result,false);report.noiseGroupCanvasError=Mathf.Max(report.noiseGroupCanvasError,canvasError);
     float scratchError=Mathf.Max(Error(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Group,800,579),sample.group),Error(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Alpha,800,579),sample.alphaTarget),Error(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.P3,800,579),sample.p3));report.noiseGroupScratchError=Mathf.Max(report.noiseGroupScratchError,scratchError);report.noiseGroupCases++;
     float outsideError=Mathf.Max(Error(pixels[1],sample.outsideResult,false),Error(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Group,200,579),sample.outsideGroup),Error(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Alpha,200,579),sample.outsideAlpha),Error(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.P3,200,579),sample.outsideP3));report.noiseGroupOutsideError=Mathf.Max(report.noiseGroupOutsideError,outsideError);
     Check(label+" actual final Canvas and private RGBA",canvasError<=3.1f/255&&scratchError<=3.1f/255&&outsideError<=2.1f/255,"Canvas RGB="+canvasError+" G/A/P3 RGBA="+scratchError+" outside Canvas/G/A/P3="+outsideError+" outside actual="+pixels[1]+" expected="+string.Join(",",sample.outsideResult));
    }
    Check("all24 original STNS translucent group pipelines executed",report.noiseGroupCases==24,"Canvas max="+report.noiseGroupCanvasError+" scratch max="+report.noiseGroupScratchError);
   }
   finally{stage.BeginTransition(new RuntimeState(),0);Destroy(bg);Destroy(src);}
  }
 }
}
