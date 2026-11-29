using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 [Serializable] sealed class NativeTemporalPoint {public int x,y;public float[] result;}
 [Serializable] sealed class NativeTemporalSource {public int[] rgba;}
 [Serializable] sealed class NativeTemporalFrame {public int display;public NativeFrameCrop[] crops;public int[] references,blends;public float[] alphas;public NativeTemporalSource[] sources;public NativeTemporalPoint[] points;}
 [Serializable] sealed class NativeTemporalCase {public string label;public int[] background;public NativeTemporalFrame[] frames;}
 [Serializable] sealed class NativeTemporalSet {public NativeTemporalCase[] cases;}
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditTemporalComposition(CropAuditReport report)
  {
   var path=Path.Combine(SmokeRoot,"native-temporal-zero-gpu.json");if(!File.Exists(path))yield break;
   var data=JsonUtility.FromJson<NativeTemporalSet>(File.ReadAllText(path));var white=resources.Info("WHITE");
   Texture2D Solid(string name,int[] rgba){var t=new Texture2D(4,4,TextureFormat.RGBA32,false,false){name=name,filterMode=FilterMode.Point};t.SetPixels32(Enumerable.Repeat(new Color32((byte)rgba[0],(byte)rgba[1],(byte)rgba[2],(byte)rgba[3]),16).ToArray());t.Apply();return t;}
   float Error(Color actual,float[] expected)=>Mathf.Max(Mathf.Abs(actual.r-expected[0]),Mathf.Abs(actual.g-expected[1]),Mathf.Abs(actual.b-expected[2]));
   void Check(string name,bool passed,string detail){report.checks.Add(new MotionAuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("TEMPORAL AUDIT "+name+" "+detail);}
   foreach(var sample in data.cases)
   {
    // Cross-display native evidence is retained separately; this fixture
    // exercises one renderer's consecutive committed display states only.
    if(sample.frames.Any(f=>f.display!=0))continue;
    var parent=new GameObject("Temporal composition audit",typeof(RectTransform));
    var probe=new StageRenderer(parent.GetComponent<RectTransform>(),resources);
    var textures=new List<Texture2D>();var background=Solid("Temporal backdrop",sample.background);textures.Add(background);bool bindingPreserved=true;
    try
    {
     for(int frameIndex=0;frameIndex<sample.frames.Length;frameIndex++)
     {
      var frame=sample.frames[frameIndex];var layers=new List<Layer>{new Layer{slot=1,asset="WHITE",priority=50,centerX=white.centerX,centerY=white.centerY}};
      for(int i=0;i<frame.references.Length;i++){
       var c=frame.crops[i].values;var l=new Layer{slot=11+i,asset="WHITE",priority=110+i,centerX=white.centerX,centerY=white.centerY,alpha=frame.alphas[i],blend=frame.blends[i],cropReference=frame.references[i]<0?-1:11+frame.references[i],cropX=c[0],cropY=c[1],cropWidth=c[2],cropHeight=c[3],cropMargin=c[4],cropMode=c[5]};
       if(l.cropReference>=0){var basis=frame.crops[frame.references[i]].values;l.x=240-basis[0]/4.0;l.y=(540-basis[1])*272.0/1080;}
       layers.Add(l);
      }
      var state=new RuntimeState{stageCommitted=true,visibleLayers=layers};var active=RenderTexture.active;if(!probe.BeginNativeTransition(state))throw new InvalidOperationException("Zero-duration FADS rejected");bindingPreserved&=RenderTexture.active==active;probe.View(1).texture=background;
      var frameTextures=new Texture2D[frame.sources.Length];
      for(int i=0;i<frame.sources.Length;i++){var texture=Solid(sample.label+" frame"+frameIndex+" member"+i,frame.sources[i].rgba);textures.Add(texture);frameTextures[i]=texture;probe.View(11+i).texture=texture;}
      void Refresh(){probe.Sync(state);probe.View(1).texture=background;for(int i=0;i<frameTextures.Length;i++)probe.View(11+i).texture=frameTextures[i];probe.Render();}
      probe.Render();yield return new WaitForEndOfFrame();
      var points=frame.points.Select(p=>new Vector2Int(p.x,p.y)).ToArray();var pixels=probe.CompositePixels(points);report.probes+=points.Length;
      float error=0;for(int i=0;i<points.Length;i++)error=Mathf.Max(error,Error(pixels[i],frame.points[i].result));report.worstError=Mathf.Max(report.worstError,error);
      Check("temporal native Canvas "+sample.label+" frame"+frameIndex,error<=3.1f/255,"RGB error="+error+" outputs="+probe.CompositionRt.Plans.Count);
      probe.Render();var repeated=probe.CompositePixels(points);report.probes+=points.Length;float repeatError=0;
      for(int i=0;i<points.Length;i++)repeatError=Mathf.Max(repeatError,Error(repeated[i],new[]{pixels[i].r,pixels[i].g,pixels[i].b}));
      Check("temporal idempotent redraw "+sample.label+" frame"+frameIndex,repeatError<=1.1f/255,"RGB error="+repeatError);
      // WaitForEndOfFrame above has already moved to the host frame used by
      // repeated UI synchronization. Prime that frame, then re-sync it twice.
      // Compare these redraws to each other, not to the preceding native frame.
      // The next committed fixture has its own RuntimeState identity.
      if(frameIndex==sample.frames.Length-1)
      {
       Refresh();var synchronized=probe.CompositePixels(points);Refresh();var again=probe.CompositePixels(points);float syncError=0;
       for(int i=0;i<points.Length;i++)syncError=Mathf.Max(syncError,Error(again[i],new[]{synchronized[i].r,synchronized[i].g,synchronized[i].b}));
       Check("temporal repeated Sync "+sample.label,syncError<=1.1f/255,"RGB error="+syncError);
       active=RenderTexture.active;probe.CompositionRt.Resize(1280,720);bindingPreserved&=RenderTexture.active==active;Refresh();var resized=probe.CompositePixels(points);float resizeError=0;
       for(int i=0;i<points.Length;i++)resizeError=Mathf.Max(resizeError,Error(resized[i],new[]{synchronized[i].r,synchronized[i].g,synchronized[i].b}));
       Check("temporal resized history "+sample.label,resizeError<=3.1f/255,"RGB error="+resizeError);
       Check("temporal render target binding "+sample.label,bindingPreserved,"History copies and resize restore the caller render target");
       probe.BeginTransition(state,0);Refresh();
       Check("temporal reset discards prior scene "+sample.label,!probe.CompositionRt.HasTemporalFrame&&probe.CompositionRt.ActiveGroupCount==0,"active="+probe.CompositionRt.ActiveGroupCount);
      }
     }
    }
    finally{probe.Dispose();Destroy(parent);foreach(var t in textures)Destroy(t);}
   }
  }
 }
}
