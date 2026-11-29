using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class CompositionTransientCase {public int id,scene,pc,line,groupFirst,groupLast,clock;public string phase;public Command trigger;public RuntimeState state;}
  [Serializable] sealed class CompositionTransientManifest {public CompositionTransientCase[] cases;}
  IEnumerator CompositionTransientFixtures(CompositionRepresentativeReport report)
  {
   var path=Path.Combine(SmokeRoot,"composition-transients.json");
   if(!File.Exists(path))yield break;
   var manifest=JsonUtility.FromJson<CompositionTransientManifest>(File.ReadAllText(path));
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("COMPOSITION TRANSIENT "+name+" "+detail);}
   StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();machine=null;
   titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;
   ruby.SetText("");SetTextHidden(true);status.gameObject.SetActive(false);choiceRoot.gameObject.SetActive(false);
   stageRoot.gameObject.SetActive(true);
   nativeTransitionManual=nativeGlobalFadeManual=true;uiAuditManual=true;
   foreach(var sample in manifest.cases)
   {
    report.transients++;
    var vm=new StoryMachine(chapter);vm.Restore(sample.state);
    stage.BeginTransition(vm.State,0);
    string before=JsonUtility.ToJson(vm.State);
    for(int frame=0;frame<=60;frame++)
    {
     // Same ordinary Tick(1,false) and StageRenderer.Sync path as LateUpdate;
     // host transition timing is excluded from this labelled state fixture.
     if(frame>0){vm.Tick(1,false);stage.Sync(vm.State);yield return new WaitForEndOfFrame();}
     if(frame!=0&&frame!=15&&frame!=60)continue;
     string stem="composition-transient-"+sample.id+"-frame-"+frame;
     // These isolated state fixtures have no narrative UI. CloseAuxiliary shows
     // the previous page shade; clearing ruby alone leaves that and its marker
     // over the stage when machine=null prevents normal UI refresh.
     SetTextHidden(true);stage.Render();
     stage.SaveComposite(Path.Combine(SmokeRoot,stem+"-stage.png"));
     var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,stem+".png"),image.EncodeToPNG());
     var points=Enumerable.Range(0,45).Select(i=>new Vector2Int((i%9+1)*Screen.width/10,(i/9+1)*Screen.height/6)).ToArray();
     var stagePoints=points.Select(p=>new Vector2Int(Mathf.FloorToInt((p.x+.5f)*1920/Screen.width),Mathf.FloorToInt((p.y+.5f)*1080/Screen.height))).ToArray();
     var raw=stage.CompositePixels(stagePoints);int matched=0;float largestError=0;
     for(int i=0;i<points.Length;i++){var actual=image.GetPixel(points[i].x,points[i].y);var expected=raw[i];float error=Mathf.Max(Mathf.Abs(actual.r-expected.r),Mathf.Abs(actual.g-expected.g),Mathf.Abs(actual.b-expected.b));largestError=Mathf.Max(largestError,error);if(error<=8f/255)matched++;}
     Check("transient canvas presents current raw stage "+sample.id+":"+frame,stageRoot.gameObject.activeInHierarchy&&!pageShade.gameObject.activeInHierarchy&&!pageIndicator.gameObject.activeInHierarchy&&matched>=40,"sampled RGB matches="+matched+"/45; maxError="+largestError+"; tolerance8/255, up to5 edge samples allowed for output resampling");
     Destroy(image);
     File.WriteAllText(Path.Combine(SmokeRoot,stem+"-state.json"),JsonUtility.ToJson(vm.State,true));
     var layers=vm.State.stageCommitted?vm.State.visibleLayers:vm.State.layers;
     var basis=layers.FirstOrDefault(l=>l.slot==sample.groupFirst);
     Check("transient source basis retained "+sample.id+":"+frame,basis!=null);
     if(basis!=null&&basis.alpha>0)
     {
      var plan=stage.CompositionRt.Plans.FirstOrDefault(p=>p.firstSlot==sample.groupFirst&&p.lastSlot==sample.groupLast);
      Check("transient complete RT route "+sample.id+":"+frame,plan!=null&&stage.CompositionRt.ActiveGroupCount>0&&plan.members.All(m=>stage.View(m.slot)!=null&&!stage.View(m.slot).gameObject.activeSelf));
     }
    }
    File.WriteAllText(Path.Combine(SmokeRoot,"composition-transient-"+sample.id+"-provenance.txt"),"Reachable Core state fixture; NOT natural Run or native pixel identity. Original scene="+sample.scene+" pc="+sample.pc+" trigger="+sample.trigger?.op+" source phase="+sample.phase+" source clock="+sample.clock+". Production Core ordinary Tick(1,false) + StageRenderer.Sync/Render at0/15/60 callbacks. Serialized state changed="+(before!=JsonUtility.ToJson(vm.State))+".");
   }
  }
 }
}
