using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 [Serializable] sealed class NativeActualFrameOutput {public string label,sourceSha256;public int[] outputs;public bool allowPrivate;}
 [Serializable] sealed class NativeActualFrameOutputs {public NativeActualFrameOutput[] cases;}
 [Serializable] sealed class NativeSharedRotationPoint {public int[] source;public float[] result;}
 [Serializable] sealed class NativeSharedRotationSet {public NativeSharedRotationPoint[] points;}
 [Serializable] sealed class NativeFrameCrop {public int[] values;}
 [Serializable] sealed class NativeFrameCase {public string label;public int straClock,expectedOutputs=-1;public int[] order,references,counts,crop,blends,background,filters,straModes,uncroppedSlots,missingSlots,independentSlots,cropAngles;public NativeFrameCrop[] crops,fills;public float[] alphas,brightness,contrast,rotations;public NativeComplexTexture[] sources;public NativeComplexPoint[] points;}
 [Serializable] sealed class NativeFrameSet {public NativeFrameCase[] cases;}
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditSharedComposition(CropAuditReport report)
  {
   var path=Path.Combine(SmokeRoot,"native-composition-frame-gpu.json");if(!File.Exists(path))yield break;
   var golden=JsonUtility.FromJson<NativeFrameSet>(File.ReadAllText(path));var white=resources.Info("WHITE");
   yield return AuditTemporalComposition(report);
   yield return AuditActualHistorySequences(report);
   void Check(string name,bool ok,string detail=""){report.checks.Add(new MotionAuditCheck{name=name,passed=ok,detail=detail});if(!ok)Debug.LogError("FRAME AUDIT "+name+": "+detail);}
   float Error(Color a,float[] b,bool rgba=false)=>Mathf.Max(Mathf.Abs(a.r-b[0]),Mathf.Abs(a.g-b[1]),Mathf.Abs(a.b-b[2]),rgba?Mathf.Abs(a.a-b[3]):0);
   Texture2D Pattern(string name,NativeComplexColor[] colors)
   {
    // A 2x2 point texture magnifies sampler coordinate quantization at its
    // quadrant boundary. Keep the same colors with sufficient texel density
    // so half-pixel probes test the wave, not a tiny-texture sampling artifact.
    const int size=64;var t=new Texture2D(size,size,TextureFormat.RGBA32,false,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
    var rgba=colors.Select(c=>new Color32((byte)c.rgba[0],(byte)c.rgba[1],(byte)c.rgba[2],(byte)c.rgba[3])).ToArray();var pixels=new Color32[size*size];
    for(int y=0;y<size;y++)for(int x=0;x<size;x++)pixels[y*size+x]=rgba[(x<size/2?0:1)+(y<size/2?0:2)];
    t.SetPixels32(pixels);t.Apply();return t;
   }
   // Original full caller + fragment bytecode determines the translucent
   // texel values; native CPU/vertex evidence determines the signed rotation.
   var rotationPath=Path.Combine(SmokeRoot,"native-shared-rotation-pixels.json");
   if(File.Exists(rotationPath))
   {
    var reference=JsonUtility.FromJson<NativeSharedRotationSet>(File.ReadAllText(rotationPath));
    var pattern=Pattern("Native rotated quadrants",reference.points.Select(p=>new NativeComplexColor{rgba=p.source}).ToArray());
    var empty=Pattern("Transparent later shared snapshot",Enumerable.Repeat(new NativeComplexColor{rgba=new[]{0,0,0,0}},4).ToArray());
    var rejected=Pattern("Own-zero reference must not draw",Enumerable.Repeat(new NativeComplexColor{rgba=new[]{255,0,255,255}},4).ToArray());
    var black=Pattern("Native rotation backdrop",Enumerable.Repeat(new NativeComplexColor{rgba=new[]{0,0,0,255}},4).ToArray());
    try
    {
     foreach(float angle in new[]{0f,37f,-37f,90f})foreach(float scale in new[]{1f,-1f})
     {
      var a=new Layer{slot=11,priority=110,asset="WHITE",centerX=white.centerX,centerY=white.centerY,cropWidth=1920,cropHeight=1080,rotation=angle,scaleX=scale*.5,scaleY=.5};
      var b=a.Copy();b.slot=12;b.priority=120;b.cropReference=11;b.alpha=0;
      var c=a.Copy();c.slot=13;c.priority=130;c.rotation=-angle;
      var d=b.Copy();d.slot=14;d.priority=140;d.cropReference=13;
      var state=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{new Layer{slot=1,priority=50,asset="WHITE",centerX=white.centerX,centerY=white.centerY},a,b,c,d}};
      float radians=-NativeSpriteRotation.Degrees(angle)*Mathf.Deg2Rad,cos=Mathf.Cos(radians),sin=Mathf.Sin(radians);
      var points=new Vector2Int[4];for(int i=0;i<4;i++){float x=(i%2==0?-300:300)*scale,y=i<2?-130:130;points[i]=new Vector2Int(Mathf.RoundToInt(960+cos*x-sin*y),Mathf.RoundToInt(540+sin*x+cos*y));}
      Color[] Draw(RuntimeState input){stage.BeginTransition(input,0);stage.View(1).texture=black;stage.View(11).texture=pattern;stage.View(12).texture=rejected;stage.View(13).texture=empty;stage.View(14).texture=rejected;stage.Render();report.probes+=4;return stage.CompositePixels(points);}
      float Difference(Color[] pixels){float e=0;for(int i=0;i<4;i++)e=Mathf.Max(e,Error(pixels[i],reference.points[i].result));return e;}
      string label="angle="+angle+" scale="+scale;var first=Draw(state);float error=Difference(first);report.worstError=Mathf.Max(report.worstError,error);
      Check("shared rotation routes "+label,stage.CompositionRt.Plans.Count==2&&stage.CompositionRt.Plans.All(p=>p.sharedFrame),"groups="+stage.CompositionRt.Plans.Count);
      Check("shared rotation native texels "+label,error<=3.1f/255,"RGB error="+error);
      stage.Render();report.probes+=4;Check("shared rotation repeat "+label,Difference(stage.CompositePixels(points))<=3.1f/255);
      Check("shared rotation save roundtrip "+label,Difference(Draw(JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(state))))<=3.1f/255);
      if(angle!=0){a.rotation=-angle;float wrong=Difference(Draw(state));Check("shared rotation wrong sign is detectable "+label,wrong>.05f,"RGB error="+wrong);}
     }
    }
    finally{stage.BeginTransition(new RuntimeState(),0);Destroy(pattern);Destroy(empty);Destroy(rejected);Destroy(black);}
   }
   foreach(var sample in golden.cases)
   {
    var layers=new List<Layer>{new Layer{slot=1,asset="WHITE",priority=50,centerX=white.centerX,centerY=white.centerY}};
    for(int i=0;i<sample.references.Length;i++)
    {
     if((sample.missingSlots??Array.Empty<int>()).Contains(i))continue;
     var crop=sample.crops==null?sample.crop:sample.crops[i].values;
     int orderIndex=Array.IndexOf(sample.order,i);
     var l=new Layer{slot=11+i,asset="WHITE",priority=orderIndex<0?0:110+orderIndex,centerX=white.centerX,centerY=white.centerY,alpha=sample.alphas[i],blend=sample.blends[i],cropReference=sample.references[i]<0?-1:11+sample.references[i],cropX=crop[0],cropY=crop[1],cropWidth=crop[2],cropHeight=crop[3],cropMargin=crop[4],cropMode=crop[5]};
     l.cropIndependent=(sample.independentSlots??Array.Empty<int>()).Contains(i);
     if(l.cropReference>=0&&!l.cropIndependent){var basisCrop=sample.crops==null?sample.crop:sample.crops[sample.references[i]].values;l.x=240-basisCrop[0]/4.0;l.y=(540-basisCrop[1])*272.0/1080;}
     if(sample.uncroppedSlots!=null&&sample.uncroppedSlots.Contains(i)){l.cropX=l.cropY=l.cropWidth=l.cropHeight=l.cropMargin=0;}
     if(sample.filters!=null)l.filter=sample.filters[i];
     if(sample.brightness!=null)l.brightness=sample.brightness[i];
     if(sample.contrast!=null)l.contrast=sample.contrast[i];
     if(sample.rotations!=null)l.rotation=sample.rotations[i];
     if(sample.cropAngles!=null)l.deformRotation=sample.cropAngles[i];
     if(sample.fills!=null){l.red=sample.fills[i].values[0]/255.0;l.green=sample.fills[i].values[1]/255.0;l.blue=sample.fills[i].values[2]/255.0;}
     if(sample.straModes!=null)l.nativeStra=new NativeStraState{mode=sample.straModes[i],clock=sample.straClock};
     layers.Add(l);
    }
    var textures=sample.sources.Select((s,i)=>Pattern("Frame member "+i,s.quadrants)).ToArray();var bg=Pattern("Frame backdrop",Enumerable.Repeat(new NativeComplexColor{rgba=sample.background},4).ToArray());
    var points=sample.points.Select(p=>new Vector2Int(p.x,p.y)).ToArray();int expectedGroups=sample.counts.Select((c,i)=>new{c,slot=sample.order[i]}).Count(s=>s.c==2||s.c==0&&((((sample.crops==null?sample.crop:sample.crops[s.slot].values)[2]>0&&(sample.crops==null?sample.crop:sample.crops[s.slot].values)[3]>0)&&!(sample.uncroppedSlots??Array.Empty<int>()).Contains(s.slot))||(sample.straModes!=null&&sample.straModes[s.slot]!=0)||!new[]{0,2,3,27}.Contains(sample.blends[s.slot])));
    try
    {
     if(sample.expectedOutputs>=0)expectedGroups=sample.expectedOutputs;
     var state=new RuntimeState{stageCommitted=true,visibleLayers=layers};
     stage.BeginTransition(state,0);stage.View(1).texture=bg;for(int i=0;i<textures.Length;i++)if(!(sample.missingSlots??Array.Empty<int>()).Contains(i))stage.View(11+i).texture=textures[i];stage.Render();yield return new WaitForEndOfFrame();
     Check("frame outputs "+sample.label,stage.CompositionRt.ActiveGroupCount==expectedGroups,"actual="+stage.CompositionRt.ActiveGroupCount+" expected="+expectedGroups);
     var pixels=stage.CompositePixels(points);float error=0;string pixelDetail="";for(int i=0;i<points.Length;i++){float delta=Error(pixels[i],sample.points[i].result);if(delta>error){error=delta;pixelDetail=" at "+points[i]+" actual="+pixels[i]+" expected="+string.Join(",",sample.points[i].result);}}report.probes+=points.Length;report.worstError=Mathf.Max(report.worstError,error);
     Check("frame original Canvas "+sample.label,error<=3.1f/255,"maximum RGB error="+error+pixelDetail);
     if(expectedGroups>0&&stage.CompositionRt.ActiveGroupCount==expectedGroups)
     {
      int key=stage.CompositionRt.Plans.Last().firstSlot;float scratch=0;string detail="";
      for(int i=0;i<points.Length;i++)
      {
       var expected=new[]{sample.points[i].group,sample.points[i].alphaTarget,sample.points[i].p3};var targets=new[]{NativeCompositionRtTarget.Group,NativeCompositionRtTarget.Alpha,NativeCompositionRtTarget.P3};
       for(int t=0;t<targets.Length;t++){if(expected[t]==null||expected[t].Length!=4)continue;var actual=stage.CompositionRt.Pixel(key,targets[t],points[i].x,points[i].y);float delta=Error(actual,expected[t],true);if(delta>scratch){scratch=delta;detail=targets[t]+" at "+points[i]+" actual="+actual+" expected="+string.Join(",",expected[t]);}report.probes++;}
      }
      Check("frame original shared targets "+sample.label,scratch<=3.1f/255,"maximum RGBA error="+scratch+" "+detail);
     }
     stage.Render();var repeat=stage.CompositePixels(points);float repeatedError=0;for(int i=0;i<points.Length;i++)repeatedError=Mathf.Max(repeatedError,Error(repeat[i],new[]{pixels[i].r,pixels[i].g,pixels[i].b,pixels[i].a}));report.probes+=points.Length;
     Check("frame repeated render is stable "+sample.label,repeatedError<=1.1f/255,"difference="+repeatedError);
     var restored=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(state));stage.BeginTransition(restored,0);stage.View(1).texture=bg;for(int i=0;i<textures.Length;i++)if(!(sample.missingSlots??Array.Empty<int>()).Contains(i))stage.View(11+i).texture=textures[i];stage.Render();var saved=stage.CompositePixels(points);float savedError=0;for(int i=0;i<points.Length;i++)savedError=Mathf.Max(savedError,Error(saved[i],sample.points[i].result));report.probes+=points.Length;
     Check("frame save roundtrip "+sample.label,stage.CompositionRt.ActiveGroupCount==expectedGroups&&savedError<=3.1f/255,"groups="+stage.CompositionRt.ActiveGroupCount+" RGB error="+savedError);
    }
    finally{stage.BeginTransition(new RuntimeState(),0);foreach(var texture in textures)Destroy(texture);Destroy(bg);}
   }
   // Full original37f50 gate is independent of byte-quantized opacity and
   // fragment blend mode. In particular noalpha must not resurrect a layer
   // whose own/reference alpha made the caller skip36520 entirely.
   foreach(int blend in new[]{0,8,26})foreach(float own in new[]{0f,.0001f,.5f,1f})foreach(int referenceCase in new[]{0,1,2,3})foreach(int geometryCase in new[]{0,1,2,3})
   {
    if(geometryCase!=0&&(referenceCase!=0||blend!=8))continue;
    bool referenced=referenceCase!=0,present=referenceCase!=3;float basis=referenceCase==1?0:1;
    string label="draw gate blend"+blend+" own"+own+" reference"+referenceCase+" geometry"+geometryCase;
    var layers=new List<Layer>{new Layer{slot=1,asset="WHITE",priority=50,centerX=white.centerX,centerY=white.centerY}};
    if(referenced&&present)layers.Add(new Layer{slot=11,asset="WHITE",priority=100,alpha=basis,centerX=white.centerX,centerY=white.centerY});
    layers.Add(new Layer{slot=12,asset="WHITE",priority=110,alpha=own,blend=blend,cropReference=referenced?11:-1,centerX=white.centerX,centerY=white.centerY,cropX=400,cropY=200,cropWidth=geometryCase>=2?800:0,cropHeight=geometryCase>=2?600:0,cropMargin=geometryCase>=2?30:0,nativeStra=geometryCase==1||geometryCase==3?new NativeStraState{mode=51,clock=37}:null});
    bool draws=own>0&&(!referenced||present&&basis>0);
    var bg=Pattern("gate backdrop",Enumerable.Repeat(new NativeComplexColor{rgba=new[]{32,64,96,255}},4).ToArray());
    var source=Pattern("gate source",Enumerable.Repeat(new NativeComplexColor{rgba=new[]{204,51,26,255}},4).ToArray());
    var points=new[]{new Vector2Int(500,350),new Vector2Int(1100,730)};
    try
    {
     var state=new RuntimeState{stageCommitted=true,visibleLayers=layers};stage.BeginTransition(state,0);
     stage.View(1).texture=bg;if(referenced&&present)stage.View(11).texture=bg;stage.View(12).texture=source;stage.Render();yield return new WaitForEndOfFrame();
     bool displayed=stage.View(12).gameObject.activeSelf||stage.CompositionRt.Plans.Any(p=>p.lastSlot==12);
     Check(label+" visibility",displayed==draws,"actual="+displayed+" expected="+draws);
     if(!draws||!referenced&&blend==8)
     {
      var expected=draws?new[]{204/255f,51/255f,26/255f,1}:new[]{32/255f,64/255f,96/255f,1};
      var pixels=stage.CompositePixels(points);float error=pixels.Max(p=>Error(p,expected));report.probes+=points.Length;report.worstError=Mathf.Max(report.worstError,error);
      Check(label+" pixels",error<=1.1f/255,"RGB error="+error);
     }
    }
    finally{stage.BeginTransition(new RuntimeState(),0);Destroy(source);Destroy(bg);}
   }
   var actualExpectedPath=Path.Combine(SmokeRoot,"native-actual-frame-outputs.json");
   var actualExpected=File.Exists(actualExpectedPath)?JsonUtility.FromJson<NativeActualFrameOutputs>(File.ReadAllText(actualExpectedPath)).cases:Array.Empty<NativeActualFrameOutput>();
   foreach(var actualPath in Directory.GetFiles(SmokeRoot,"shared-actual-*.json").Concat(Directory.GetFiles(SmokeRoot,"ordinary-actual-*.json")).Concat(Directory.GetFiles(SmokeRoot,"rebind-actual-*.json")).Concat(Directory.GetFiles(SmokeRoot,"hidden-actual-*.json")).Concat(Directory.GetFiles(SmokeRoot,"independent-actual-*.json")).Concat(Directory.GetFiles(SmokeRoot,"live-inputs-actual-*.json")).OrderBy(p=>p))
   {
    var actual=JsonUtility.FromJson<RuntimeState>(File.ReadAllText(actualPath));string label=Path.GetFileNameWithoutExtension(actualPath);
    try
    {
     stage.BeginTransition(actual,0);stage.Render();yield return new WaitForEndOfFrame();
     bool ordinary=label.StartsWith("ordinary-actual-"),rebound=label.StartsWith("rebind-actual-"),hidden=label.StartsWith("hidden-actual-"),independent=label.StartsWith("independent-actual-"),liveInputs=label.StartsWith("live-inputs-actual-");
     NativeCompositionPlan.TryBuildStableLayers(actual.visibleLayers,resources.Info,true,out var scheduled);
     int finishes=scheduled.steps.Count(s=>s.reference>=0&&s.count==2);
     bool routed=independent?stage.CompositionRt.Plans.Where(p=>!p.independentOutput).Select(p=>p.lastSlot).SequenceEqual(new[]{12,17,16,14})&&stage.CompositionRt.Plans.All(p=>p.sharedFrame):hidden?stage.CompositionRt.Plans.Where(p=>!p.independentOutput).Select(p=>p.lastSlot).SequenceEqual(new[]{26,31})&&stage.CompositionRt.Plans.All(p=>p.sharedFrame):rebound?stage.CompositionRt.Plans.Any(p=>!p.independentOutput):ordinary?stage.CompositionRt.Plans.Any(p=>p.independentOutput&&p.members.Count==1&&NativeCompositionRtPlan.HasStra(p.members[0])):finishes>=1&&stage.CompositionRt.Plans.Count(p=>!p.independentOutput)==finishes&&stage.CompositionRt.Plans.All(p=>p.sharedFrame);
     if(liveInputs)routed=stage.CompositionRt.Plans.Where(p=>!p.independentOutput).Select(p=>p.lastSlot).SequenceEqual(actual.scene==462?(actual.pc==369?new[]{32,21}:new[]{32}):new[]{15})&&stage.CompositionRt.Plans.All(p=>p.sharedFrame);
     var nativeOutputs=actualExpected.SingleOrDefault(v=>v.label==label);
     if(nativeOutputs!=null)
     {
      using(var sha=System.Security.Cryptography.SHA256.Create())
       if(!string.Equals(BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(actualPath))).Replace("-",""),nativeOutputs.sourceSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Actual frame differs from original caller evidence: "+label);
      routed=stage.CompositionRt.Plans.Where(p=>!p.independentOutput).Select(p=>p.lastSlot).SequenceEqual(nativeOutputs.outputs)&&(nativeOutputs.allowPrivate||stage.CompositionRt.Plans.All(p=>p.sharedFrame));
     }
     Check("actual frame route "+label,routed,"outputs="+stage.CompositionRt.ActiveGroupCount);
     var points=Enumerable.Range(0,72).Select(i=>new Vector2Int(80+i%12*160,60+i/12*180)).ToArray();var first=stage.CompositePixels(points);
     stage.Render();var second=stage.CompositePixels(points);float difference=0;
     for(int i=0;i<points.Length;i++)difference=Mathf.Max(difference,Error(second[i],new[]{first[i].r,first[i].g,first[i].b,first[i].a}));report.probes+=points.Length;
     Check("actual shared frame repeat "+label,difference<=1.1f/255,"RGB difference="+difference);
     yield return CaptureFrame(Path.Combine(SmokeRoot,label+".png"));
    }
    finally{stage.BeginTransition(new RuntimeState(),0);}
   }
  }
 }
}

