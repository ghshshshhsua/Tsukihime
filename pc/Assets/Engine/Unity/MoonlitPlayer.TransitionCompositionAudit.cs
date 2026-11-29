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
  IEnumerator AuditNativeTransitionComposition(CropAuditReport report)
  {
   // Keep the older, separate whole-group negative control isolated.
   if(Environment.GetCommandLineArgs().Contains("--moonlit-composition-legacy"))yield break;
   bool legacy=Environment.GetCommandLineArgs().Contains("--moonlit-transition-composition-legacy"),priorMenu=menuOpen;menuOpen=true;
   void Check(string name,bool pass,string detail=""){report.checks.Add(new MotionAuditCheck{name="Transition group RT: "+name,passed=pass,detail=detail});if(!pass)Debug.LogError("TRANSITION GROUP RT AUDIT "+name+": "+detail);}
   float Error(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
   Color Rgba(float[] c)=>new Color(c[0],c[1],c[2],c[3]);
   float RgbaError(Color a,float[] b)=>Mathf.Max(Error(a,Rgba(b)),Mathf.Abs(a.a-b[3]));
   var golden=JsonUtility.FromJson<NativeCompositionRtGpuSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-rt-gpu.json"))).cases.Single(s=>s.firstAlpha==1&&s.secondAlpha==.5f&&s.background[0]==0&&s.background[1]==0&&s.background[2]==0);
   var white=resources.Info("WHITE");Layer L(int slot,int priority)=>new Layer{slot=slot,asset="WHITE",priority=priority,centerX=white.centerX,centerY=white.centerY};
   var first=L(11,110);var second=L(12,120);first.alpha=golden.firstAlpha;second.alpha=golden.secondAlpha;second.cropReference=11;
   foreach(var l in new[]{first,second}){l.cropX=400;l.cropY=200;l.cropWidth=800;l.cropHeight=600;l.cropMargin=30;l.cropMode=0;}
   // Preserve the original36520 golden's centered source after37f50 translation.
   second.x=240-400.0/4;second.y=(540-200.0)*272/1080;
   var target=new RuntimeState{stageCommitted=true,nativeTransitionMode=0,nativeTransitionMask=0,nativeTransitionTypes=new int[40],visibleLayers=new List<Layer>{L(1,50),first,second}};
   var old=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{L(1,50)}};
   Texture2D Texture(string name,Color32 c){var t=new Texture2D(1,1,TextureFormat.RGBA32,false,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};t.SetPixels32(new[]{c});t.Apply();return t;}
   var red=Texture("Transition original noalpha red",new Color32(255,0,0,64));var green=Texture("Transition original noalpha green",new Color32(0,255,0,64));var black=Texture("Transition target black",new Color32(0,0,0,255));var oldTexture=Texture("Transition captured independent old buffer",new Color32(32,64,128,255));
   Color oldColor=new Color32(32,64,128,255);var points=new[]{new Vector2Int(800,579),new Vector2Int(405,579),new Vector2Int(300,579)};
   void OverrideTarget(){stage.View(1).texture=black;stage.View(11).texture=red;stage.View(12).texture=green;stage.Render();}
   void SeedOld(){stage.BeginTransition(new RuntimeState(),0);stage.BeginTransition(old,0);stage.View(1).texture=oldTexture;stage.Render();}
   void StartTarget(){SeedOld();stage.BeginTransitionForAudit(target);OverrideTarget();}
   void Phase(float progress,string label)
   {
    bool connected=stage.CompositionRt.ActiveGroupCount==1&&stage.CompositionRt.Plans.Count==1&&stage.CompositionRt.Plans[0].jobs.Count==11;
    Check("native target remains connected at "+label,connected,"progress="+stage.TransitionProgress+" groups="+stage.CompositionRt.ActiveGroupCount+" legacy="+legacy);
    var pixels=stage.CompositePixels(points);report.probes+=3;Color expected=Color.Lerp(oldColor,Rgba(golden.result),progress);Color outside=Color.Lerp(oldColor,Color.black,progress);float error=Mathf.Max(Error(pixels[0],expected),Error(pixels[1],Color.Lerp(oldColor,Rgba(golden.edgeResult),progress)),Error(pixels[2],outside));report.worstError=Mathf.Max(report.worstError,error);
    Check("captured previous mixes with native target at "+label,error<=3.1f/255,"expected="+expected+" actual="+pixels[0]+" edge="+pixels[1]+" outside="+pixels[2]);
    if(legacy&&progress<1){Check("native scratch RGBA at "+label,true,"Dedicated negative control deliberately supplies unknown type provenance; scratch is not allocated until stable completion.");return;}
    if(!connected){Check("native scratch RGBA at "+label,false,"Expected actual private RT readback but group is disconnected");return;}
    var p2=stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.P2,800,579);var group=stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Group,800,579);var alpha=stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Alpha,800,579);var p3=stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.P3,800,579);report.probes+=4;
    Check("native scratch RGBA at "+label,RgbaError(p2,golden.p2)<=1.1f/255&&RgbaError(group,golden.group)<=2.1f/255&&RgbaError(alpha,golden.alphaTarget)<=1.1f/255&&RgbaError(p3,golden.p3)<=2.1f/255,"P2="+p2+" G="+group+" A="+alpha+" P3="+p3);
   }
   try
   {
    if(legacy)target.nativeTransitionTypes=null;
    StartTarget();yield return new WaitForEndOfFrame();Phase(0,"start");
    stage.SetTransitionProgressForAudit(.25f);Phase(.25f,"quarter");
    // Production animation Sync must retain the permission for this same FADS.
    stage.Sync(target);OverrideTarget();var retained=stage.CompositePixels(points);report.probes+=3;
    Check("animation Sync retains native target",stage.IsTransitioning&&Mathf.Abs(stage.TransitionProgress-.25f)<.0001f&&stage.CompositionRt.ActiveGroupCount==1,"progress="+stage.TransitionProgress+" groups="+stage.CompositionRt.ActiveGroupCount);
    Check("animation Sync retains native mixed pixels",Error(retained[0],Color.Lerp(oldColor,Rgba(golden.result),.25f))<=3.1f/255&&Error(retained[1],Color.Lerp(oldColor,Rgba(golden.edgeResult),.25f))<=2.1f/255,"center="+retained[0]+" edge="+retained[1]);
    stage.SetTransitionProgressForAudit(.75f);Phase(.75f,"three quarters");stage.SetTransitionProgressForAudit(1);OverrideTarget();Phase(1,"complete");
    foreach(int mode in new[]{1,2})
    {
     target.nativeTransitionMode=mode;target.nativeTransitionMask=0;target.nativeTransitionTypes=new int[40];
     StartTarget();Phase(0,"mode"+mode+" start");stage.SetTransitionProgressForAudit(.25f);Phase(.25f,"mode"+mode+" quarter");stage.SetTransitionProgressForAudit(1);OverrideTarget();Phase(1,"mode"+mode+" complete");
    }
    foreach(string reason in new[]{"unknown types","earlier nonzero type","member nonzero type"})
    {
     target.nativeTransitionMode=reason=="mode1"?1:reason=="mode2"?2:0;target.nativeTransitionMask=reason=="positive mask"?13:0;target.nativeTransitionTypes=reason=="unknown types"?null:new int[40];if(reason=="earlier nonzero type")target.nativeTransitionTypes[0]=1;if(reason=="member nonzero type")target.nativeTransitionTypes[12]=1;
     StartTarget();stage.SetTransitionProgressForAudit(.25f);var pixel=stage.CompositePixel(800,579);report.probes++;
     Check("unsupported "+reason+" keeps prior route",stage.IsTransitioning&&stage.CompositionRt.ActiveGroupCount==0&&stage.View(11).gameObject.activeSelf&&stage.View(12).gameObject.activeSelf,"pixel="+pixel+" groups="+stage.CompositionRt.ActiveGroupCount);
     if(reason=="unknown types"||reason=="earlier nonzero type"||reason=="member nonzero type")
     {
      float a=64f/255,b=a*.5f;var oldTarget=new Color(a*(1-b),b,0,1);var expected=Color.Lerp(oldColor,oldTarget,.25f);
      Check("unsupported "+reason+" has observable prior-path pixels",Error(pixel,expected)<=3.1f/255,"expected="+expected+" actual="+pixel+"; this checks fallback, not original nonzero-type choreography");
     }
     stage.SetTransitionProgressForAudit(1);
    }
   }
   finally{stage.BeginTransition(new RuntimeState(),0);menuOpen=priorMenu;Destroy(red);Destroy(green);Destroy(black);Destroy(oldTexture);}
  }
 }
}
