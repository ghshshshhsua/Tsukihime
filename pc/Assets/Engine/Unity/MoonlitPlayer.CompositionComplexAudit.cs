using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 [Serializable] public sealed class NativeComplexColor {public int[] rgba;}
 [Serializable] public sealed class NativeComplexTexture {public NativeComplexColor[] quadrants;}
 [Serializable] public sealed class NativeComplexPoint {public int quadrant,x,y;public float[] result,group,alphaTarget,p3;}
 [Serializable] public sealed class NativeComplexCase {public int cropAngle;public int[] blends,crop,background,filters,straModes,edgeModes,edgeMargins;public float[] alphas,brightness,contrast;public NativeComplexTexture[] sources;public NativeComplexColor[] gains;public NativeComplexPoint[] points;}
 [Serializable] public sealed class NativeComplexSet {public NativeComplexCase[] cases;}
 [Serializable] public sealed class NativeReferenceOpacityCase {public int basisFilter;public float alpha;public float[] result;}
 [Serializable] public sealed class NativeRotationTailCase {public int angle,scale,cropAngle;public NativeComplexPoint[] points;}
 [Serializable] public sealed class NativeInheritedTailCase {public int cropMode;public NativeComplexPoint[] points;public float wrongInheritedEdgeMaxError;}
 [Serializable] public sealed class NativeCompositionTailSet {public NativeReferenceOpacityCase[] opacity;public NativeRotationTailCase[] rotation;public NativeInheritedTailCase[] inherited;}
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditNativeCompositionComplex(CropAuditReport report)
  {
   var args=Environment.GetCommandLineArgs();if(args.Any(a=>a.StartsWith("--moonlit-")&&!a.Contains("=")&&a.EndsWith("-legacy")&&a!="--moonlit-complex-composition-legacy"))yield break;
   bool legacy=args.Contains("--moonlit-complex-composition-legacy");
   void Check(string n,bool ok,string d=""){report.checks.Add(new MotionAuditCheck{name="Complex group: "+n,passed=ok,detail=d});if(!ok)Debug.LogError("COMPLEX GROUP AUDIT "+n+": "+d);}
   float Error(Color a,float[] b)=>Mathf.Max(Mathf.Abs(a.r-b[0]),Mathf.Abs(a.g-b[1]),Mathf.Abs(a.b-b[2]));
   float RgbaError(Color a,float[] b)=>Mathf.Max(Error(a,b),Mathf.Abs(a.a-b[3]));
   var golden=JsonUtility.FromJson<NativeComplexSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-complex-gpu.json")));var borderGolden=JsonUtility.FromJson<NativeComplexSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-border-gpu.json")));var filterGolden=JsonUtility.FromJson<NativeComplexSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-filter-gpu.json")));var white=resources.Info("WHITE");
   Layer L(int slot,int priority)=>new Layer{slot=slot,asset="WHITE",priority=priority,centerX=white.centerX,centerY=white.centerY};
   Texture2D Pattern(string name,NativeComplexColor[] colors){var t=new Texture2D(2,2,TextureFormat.RGBA32,false,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};t.SetPixels32(colors.Select(c=>new Color32((byte)c.rgba[0],(byte)c.rgba[1],(byte)c.rgba[2],(byte)c.rgba[3])).ToArray());t.Apply();return t;}
   var rotatedBorderGolden=JsonUtility.FromJson<NativeComplexSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-rotated-border-gpu.json")));
   foreach(var sample in golden.cases.Concat(borderGolden.cases).Concat(filterGolden.cases).Concat(rotatedBorderGolden.cases))
   {
    var positions=sample.points.Length==4?new[]{new Vector2Int(500,350),new Vector2Int(1100,350),new Vector2Int(500,750),new Vector2Int(1100,750)}:sample.points.Select(p=>new Vector2Int(p.x,p.y)).ToArray();
    var textures=sample.sources.Select((s,i)=>Pattern("Original complex member "+i,s.quadrants)).ToArray();var bg=Pattern("Independent Canvas backdrop",Enumerable.Repeat(new NativeComplexColor{rgba=sample.background},4).ToArray());
    var layers=new List<Layer>{L(1,50)};
    for(int i=0;i<sample.blends.Length;i++){var l=L(11+i,110+i);l.cropReference=i==0?-1:11;l.blend=sample.blends[i];if(sample.filters!=null){l.filter=sample.filters[i];l.brightness=sample.brightness[i];l.contrast=sample.contrast[i];}if(sample.gains!=null){l.red=sample.gains[i].rgba[0]/255.0;l.green=sample.gains[i].rgba[1]/255.0;l.blue=sample.gains[i].rgba[2]/255.0;}l.alpha=sample.alphas[i];l.cropX=sample.crop[0];l.cropY=sample.crop[1];l.cropWidth=sample.crop[2];l.cropHeight=sample.crop[3];l.cropMargin=sample.crop[4];l.cropMode=sample.crop[5];layers.Add(l);}
    foreach(var l in layers.Skip(1))l.deformRotation=sample.cropAngle;
    // Original fixtures enter36520 with already centered source geometry;
    // compensate37f50's upstream reference-origin addition, retaining golden.
    foreach(var l in layers.Skip(2)){l.x=240-sample.crop[0]/4.0;l.y=(540-sample.crop[1])*272.0/1080;}
    try
    {
     stage.BeginTransition(new RuntimeState{stageCommitted=true,visibleLayers=layers},0);stage.View(1).texture=bg;for(int i=0;i<textures.Length;i++)stage.View(11+i).texture=textures[i];stage.Render();yield return new WaitForEndOfFrame();
     string label="blends "+string.Join(",",sample.blends)+" cropMode "+sample.crop[5]+" cropAngle "+sample.cropAngle+(sample.filters==null?"":" filters "+string.Join(",",sample.filters))+(sample.gains==null?"":" RGB "+string.Join("/",sample.gains.Select(g=>string.Join(",",g.rgba))));bool connected=stage.CompositionRt.ActiveGroupCount==1;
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
     else{float scratch=0;int stride=positions.Length>4?17:1;for(int i=0;i<positions.Length;i+=stride){var p=positions[i];scratch=Mathf.Max(scratch,RgbaError(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Group,p.x,p.y),sample.points[i].group),RgbaError(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Alpha,p.x,p.y),sample.points[i].alphaTarget),RgbaError(stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.P3,p.x,p.y),sample.points[i].p3));report.probes+=3;}Check("private targets "+label,scratch<=3.1f/255,"maximum RGBA error="+scratch);}
    }
    finally{stage.BeginTransition(new RuntimeState(),0);foreach(var texture in textures)Destroy(texture);Destroy(bg);}
   }
   if(!legacy)
   {
    var tail=JsonUtility.FromJson<NativeCompositionTailSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-tail-gpu.json")));
    // Original37f50 CPU+embedded vertex evidence (full-rotation-pivot.json)
    // rotates in positive native screen direction. Original clip Y follows
    // native screen Y (border-vertices.json); Unity Y is reversed. Exercise texels in
    // final Canvas, so changing the sign or introducing an RT flip must fail.
    var colors=new[]{new NativeComplexColor{rgba=new[]{231,31,19,64}},new NativeComplexColor{rgba=new[]{23,219,41,64}},new NativeComplexColor{rgba=new[]{29,47,227,64}},new NativeComplexColor{rgba=new[]{217,193,37,64}}};
    var pattern=Pattern("Original rotated mirrored quadrants",colors);var rejected=Pattern("Zero alpha child must not be drawn",Enumerable.Repeat(new NativeComplexColor{rgba=new[]{255,0,255,255}},4).ToArray());
    try
    {
     foreach(float angle in new[]{0f,37f,-37f,90f})foreach(float scale in new[]{1f,-1f})foreach(int cropAngle in new[]{0,1386,-32768})
     {
      var a=L(11,110);a.cropWidth=cropAngle==0?1920:320;a.cropHeight=cropAngle==0?1080:180;a.cropX=cropAngle==0?0:800;a.cropY=cropAngle==0?0:450;a.deformRotation=cropAngle;a.rotation=angle;a.scaleX=scale*.5;a.scaleY=.5;
      var b=a.Copy();b.slot=12;b.priority=120;b.cropReference=11;b.alpha=0;
      stage.BeginTransition(new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{a,b}},0);stage.View(11).texture=pattern;stage.View(12).texture=rejected;stage.Render();
      float radians=-NativeSpriteRotation.Degrees(angle)*Mathf.Deg2Rad,c=Mathf.Cos(radians),s=Mathf.Sin(radians);
      var points=new Vector2Int[4];for(int i=0;i<4;i++){float x=(i%2==0?-300:300)*scale,y=i<2?-130:130;points[i]=new Vector2Int(Mathf.RoundToInt(960+c*x-s*y),Mathf.RoundToInt(540+s*x+c*y));}
      var reference=tail.rotation.Single(v=>v.angle==angle&&v.scale==scale&&v.cropAngle==cropAngle);
      if(!points.Select((p,i)=>p.x==reference.points[i].x&&p.y==reference.points[i].y).All(v=>v))throw new InvalidDataException("Native rotation sample positions changed");
      var pixels=stage.CompositePixels(points);float error=0;for(int i=0;i<4;i++)error=Mathf.Max(error,Error(pixels[i],reference.points[i].result));report.probes+=4;
      string label="angle="+angle+" scale="+scale+" cropAngle="+cropAngle;
      Check("rotated/mirrored original vertex route "+label,stage.CompositionRt.ActiveGroupCount==1,"groups="+stage.CompositionRt.ActiveGroupCount);
      Check("rotated/mirrored original texel orientation and alpha0 finish "+label,error<=3.1f/255,"RGB error="+error);

     }
    }
    finally{stage.BeginTransition(new RuntimeState(),0);Destroy(pattern);Destroy(rejected);}
    // Full35-script scan found stale follower rectangles and live SQK2 in325.
    // Expected motion is separately resolved from original34440/32050: image
    // (+18,+74.117647 down), crop (+27,+90 down). A cropped reference's image
    // adds (+27,+90) upstream in37f50. Controls omit each operation separately.
    var source=Pattern("Inherited crop / SQK2 nonuniform source",colors);
    var transparent=Pattern("Transparent terminating member",Enumerable.Repeat(new NativeComplexColor{rgba=new[]{0,0,0,0}},4).ToArray());
    var points2=(from x in new[]{405,420,440,470,800,950,970,990,1180,1210,1240} from y in new[]{230,260,300,500,530,550,600,760,800,850,890} select new Vector2Int(x,y)).ToArray();
    float Difference(Color[] a,Color[] b){float e=0;for(int i=0;i<a.Length;i++)e=Mathf.Max(e,Mathf.Abs(a[i].r-b[i].r),Mathf.Abs(a[i].g-b[i].g),Mathf.Abs(a[i].b-b[i].b));return e;}
    Color[] Draw(Layer a,Layer b){stage.BeginTransition(new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{a,b}},0);stage.View(11).texture=source;stage.View(12).texture=transparent;stage.Render();report.probes+=points2.Length;return stage.CompositePixels(points2);}
    try
    {
     foreach(int mode in new[]{0,2})
     {
      var a=L(11,110);a.y=136;a.cropX=400;a.cropY=200;a.cropWidth=800;a.cropHeight=600;a.cropMode=mode;a.cropMargin=mode==0?0:30;
      var b=a.Copy();b.slot=12;b.priority=120;b.cropReference=11;b.alpha=0;b.x=240-400/4.0;b.y=(540-200)*272.0/1080;
      var expected=Draw(a,b);b.cropX=40;b.cropY=50;b.cropWidth=120;b.cropHeight=160;b.cropMode=5;b.cropMargin=13;b.deformRotation=2187;
      var inheritedPixels=Draw(a,b);var reference=tail.inherited.Single(v=>v.cropMode==mode);
      if(!points2.Select((p,i)=>p.x==reference.points[i].x&&p.y==reference.points[i].y).All(v=>v))throw new InvalidDataException("Native inherited crop sample positions changed");
      float inheritedError=0;for(int i=0;i<points2.Length;i++)inheritedError=Mathf.Max(inheritedError,Error(inheritedPixels[i],reference.points[i].result));
      Check("transparent follower inherits rectangle and retains own edge mode="+mode,stage.CompositionRt.ActiveGroupCount==1&&inheritedError<=3.1f/255,"native RGB error="+inheritedError);
      Check("effective crop does not overwrite stored state mode="+mode,b.cropX==40&&b.cropWidth==120&&b.deformRotation==2187&&stage.CompositionRt.Plans[0].members[1].cropX==400);
      // Original37ea0 copies only rectangle/deform angle for own-alpha-zero.
      // Copying basis edge style too is independently known to change pixels.
      Check("incorrect transparent follower edge inheritance is detectable mode="+mode,Difference(expected,inheritedPixels)>.05f&&reference.wrongInheritedEdgeMaxError>.05f,"difference="+Difference(expected,inheritedPixels));
      b=a.Copy();b.slot=12;b.priority=120;b.cropReference=11;b.alpha=0;b.x=240-400/4.0;b.y=(540-200)*272.0/1080;
      a.shakePosition=new NativeShakeState{mode=1,x=27,y=112};b.shakePosition=new NativeShakeState{mode=1,x=9,y=12};
      var moving=Draw(a,b);var basisPosition=stage.View(11).rectTransform.anchoredPosition;var childPosition=stage.View(12).rectTransform.anchoredPosition;
      Check("SQK2 original image/reference displacement mode="+mode,Mathf.Abs(basisPosition.x-18)<.001f&&Mathf.Abs(basisPosition.y+74.117647f)<.001f&&Mathf.Abs(childPosition.x-27)<.001f&&Mathf.Abs(childPosition.y+90)<.001f,"basis="+basisPosition+" child="+childPosition);
      Check("SQK2 original inherited crop displacement mode="+mode,stage.CompositionRt.ActiveGroupCount==1&&stage.CompositionRt.Plans[0].cropOffsetX.All(x=>Mathf.Abs(x-27)<.0001f)&&stage.CompositionRt.Plans[0].cropOffsetY.All(y=>Mathf.Abs(y-90)<.0001f));
      var resolvedA=a.Copy();var resolvedB=b.Copy();resolvedA.shakePosition=null;resolvedB.shakePosition=null;resolvedA.x+=4.5;resolvedA.y+=112.0/6;resolvedA.cropX+=27;resolvedA.cropY+=90;resolvedB.cropX+=27;resolvedB.cropY+=90;
      var resolved=Draw(resolvedA,resolvedB);Check("SQK2 image and crop match independently resolved native coordinates mode="+mode,Difference(moving,resolved)<=3.1f/255,"difference="+Difference(moving,resolved));
      var omittedImage=resolvedA.Copy();omittedImage.x-=4.5;omittedImage.y-=112.0/6;var missingImage=Draw(omittedImage,resolvedB);
      Check("SQK2 omitted image displacement negative control mode="+mode,Difference(moving,missingImage)>.05f,"difference="+Difference(moving,missingImage));
      var omittedCrop=resolvedA.Copy();omittedCrop.cropX-=27;omittedCrop.cropY-=90;var missingCrop=Draw(omittedCrop,resolvedB);
      Check("SQK2 omitted crop displacement negative control mode="+mode,Difference(moving,missingCrop)>.05f,"difference="+Difference(moving,missingCrop));
     }
    }
    finally{stage.CompositionRt.Legacy=false;stage.BeginTransition(new RuntimeState(),0);Destroy(source);Destroy(transparent);}
   }
  }
 }
}

