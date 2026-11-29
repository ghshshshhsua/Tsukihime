using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditNativeReferenceOpacity(CropAuditReport report)
  {
   if(Environment.GetCommandLineArgs().Any(a=>a.StartsWith("--moonlit-")&&!a.Contains("=")&&a.EndsWith("-legacy")))yield break;
   void Check(string name,bool ok,string detail=""){report.checks.Add(new MotionAuditCheck{name="Reference first frame: "+name,passed=ok,detail=detail});if(!ok)Debug.LogError("REFERENCE OPACITY "+name+": "+detail);}
   float Error(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
   var golden=JsonUtility.FromJson<NativeCompositionTailSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-tail-gpu.json")));
   var white=resources.Info("WHITE");Layer L(int slot,int priority)=>new Layer{slot=slot,priority=priority,asset="WHITE",centerX=white.centerX,centerY=white.centerY};
   var old=L(1,50);old.red=.1;old.green=.2;old.blue=.3;
   var basis=L(11,110);basis.red=0;basis.green=0;basis.blue=1;basis.filter=1;
   var follower=L(12,120);follower.cropReference=11;follower.filter=1;follower.red=1;follower.green=0;follower.blue=0;
   foreach(var l in new[]{basis,follower}){l.cropX=0;l.cropY=0;l.cropWidth=1920;l.cropHeight=1080;}
   // Null type provenance deliberately exercises the conservative fallback.
   // Filter1 keeps color in pre_alter and isolates alpha from nonwhite-RGB override.
   var target=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{basis,follower},nativeTransitionTypes=null};
   try
   {
    // Unknown imported type provenance is explicitly unsupported by the RT
    // scheduler. Its ordinary fallback is not an original-pixel-equivalent path.
    basis.alpha=.5;stage.BeginTransitionForAudit(target);
    Check("unknown type provenance remains explicitly unsupported",stage.CompositionRt.ActiveGroupCount==0&&stage.CompositionPlan==null,"No original equivalence is asserted for this fallback.");
    stage.SetTransitionProgressForAudit(1);
    // Fresh original lifecycle has forty zero types. Test the supported route
    // throughout FADS. Filter1 preserves first alpha for deferred application;
    // a non-filter1 nonwhite gain forces deferred alpha255 in original36520.
    target.nativeTransitionTypes=new int[40];
    foreach(int basisFilter in new[]{1,0})foreach(float a in new[]{.25f,.5f,1f})
    {
     basis.filter=basisFilter;basis.alpha=a;stage.BeginTransition(new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{old}},0);var oldPixel=stage.CompositePixel(960,540);
     stage.BeginTransitionForAudit(target);var first=stage.CompositePixel(960,540);report.probes+=2;
     // Original37f50 caller modes, source PRE, native queue, BNSH and fixed
     // blending are evaluated independently in native-composition-tail-gpu.
     var reference=golden.opacity.Single(v=>v.basisFilter==basisFilter&&v.alpha==a).result;
     var expected=new Color(reference[0],reference[1],reference[2],reference[3]);
     string label="filter "+basisFilter+" alpha "+a;
     Check("zero-type group active on first FADS frame "+label,stage.CompositionRt.ActiveGroupCount==1&&Error(first,oldPixel)<=2.1f/255,"groups="+stage.CompositionRt.ActiveGroupCount+" first="+first+" old="+oldPixel);
     stage.SetTransitionProgressForAudit(.5f);var half=stage.CompositePixel(960,540);report.probes++;
     Check("zero-type native double/deferred alpha during FADS "+label,Error(half,Color.Lerp(oldPixel,expected,.5f))<=3.1f/255,"actual="+half+" expected="+Color.Lerp(oldPixel,expected,.5f));
     stage.Sync(target);var again=stage.CompositePixel(960,540);report.probes++;
     Check("repeated supported Sync preserves pixels "+label,Error(again,half)<=1.1f/255,"before="+half+" after="+again);
     stage.SetTransitionProgressForAudit(1);var finished=stage.CompositePixel(960,540);report.probes++;
     Check("zero-type native double/deferred alpha after FADS "+label,stage.CompositionRt.ActiveGroupCount==1&&Error(finished,expected)<=3.1f/255,"actual="+finished+" expected="+expected);
     yield return new WaitForEndOfFrame();
    }
    // Seven captured train groups have a zero basis. Original37f50 suppresses
    // their followers too; falling back from the RT plan must remain invisible.
    foreach(int basisFilter in new[]{0,1})foreach(int followerBlend in new[]{0,22})
    {
     basis.filter=basisFilter;basis.alpha=0;follower.alpha=1;follower.blend=followerBlend;
     var transparent=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{old,basis,follower},nativeTransitionTypes=new int[40]};
     stage.BeginTransition(new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{old}},0);var background=stage.CompositePixel(960,540);
     stage.BeginTransition(transparent,0);var composite=stage.CompositePixel(960,540);report.probes+=2;
     Check("zero-basis suppresses real fallback follower filter "+basisFilter+" blend "+followerBlend,stage.CompositionRt.ActiveGroupCount==0&&!stage.View(12).gameObject.activeSelf&&Error(composite,background)<=1.1f/255,"follower="+stage.View(12).color+" actual="+composite+" backdrop="+background);
     stage.Sync(transparent);var repeated=stage.CompositePixel(960,540);report.probes++;
     Check("zero-basis repeated Sync remains invisible filter "+basisFilter+" blend "+followerBlend,Error(repeated,background)<=1.1f/255,"actual="+repeated);
    }
   }
   finally{stage.BeginTransition(new RuntimeState(),0);}
  }
 }
}
