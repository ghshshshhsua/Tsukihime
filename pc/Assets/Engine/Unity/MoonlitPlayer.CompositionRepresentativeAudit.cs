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
  [Serializable] sealed class CompositionRepresentativeChoice {public int scene,pc,index;}
  [Serializable] sealed class CompositionRepresentativeCase
  {
   public int id,entry,scene,line,pc,groupFirst,groupLast;
   public string[] assets,tags;
   public CompositionRepresentativeChoice[] choices;
   public bool requireRt=true;
  }
  [Serializable] sealed class CompositionRepresentativeRun {public int id,entry;public int[] caseIds;public CompositionRepresentativeChoice[] choices;}
  [Serializable] sealed class CompositionRepresentativeManifest {public CompositionRepresentativeCase[] cases;public CompositionRepresentativeRun[] runs;}
  [Serializable] sealed class CompositionRepresentativeReport
  {
   public bool passed,isolatedSaveDataChecked;
   public int cases,runs,transients,dialogues,frames;
   public string method="Normal Run from each manifest original entry, matching actual source choice locations. Captures complete production canvas and states on arrival and 15/60 display callbacks. Checks active complete RT path, resource identity and source-alpha-zero invariance for neutral two-member groups. Other blend/filter pixels require the independent native GPU oracle; screenshots and route checks do not prove exact identity.";
   public List<AuditCheck> checks=new List<AuditCheck>();
  }
  // Integration contract: register --moonlit-composition-representative-audit in
  // IsVerification and Start, then copy generated live-manifest.json into
  // SmokeRoot/composition-representatives.json. No production behavior is changed.
  IEnumerator CompositionRepresentativeAudit()
  {
   Directory.CreateDirectory(SmokeRoot);
   var manifest=JsonUtility.FromJson<CompositionRepresentativeManifest>(File.ReadAllText(Path.Combine(SmokeRoot,"composition-representatives.json")));
   var report=new CompositionRepresentativeReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("COMPOSITION REPRESENTATIVE "+name+" "+detail);}
   Check("isolated save data",report.isolatedSaveDataChecked);
   var only=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--moonlit-composition-case="));
   var requested=only==null?null:new HashSet<int>(only.Split('=')[1].Split(',').Select(int.Parse));
   bool transientOnly=Environment.GetCommandLineArgs().Contains("--moonlit-composition-transient-only");
   pcInputAuditRunning=true;uiAuditManual=false;nativeTransitionManual=nativeGlobalFadeManual=false;
   smoke=nativeSkip=auto=sceneJumping=false;
   var runs=manifest.runs??manifest.cases.Select(c=>new CompositionRepresentativeRun{id=c.id,entry=c.entry,choices=c.choices,caseIds=new[]{c.id}}).ToArray();
   foreach(var run in transientOnly?Array.Empty<CompositionRepresentativeRun>():runs)
   {
    var targets=manifest.cases.Where(c=>run.caseIds.Contains(c.id)&&(requested==null||requested.Contains(c.id))).ToArray();if(targets.Length==0)continue;
    report.runs++;report.cases+=targets.Length;var reached=new HashSet<int>();StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();
    titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;
    NewGame(run.entry);int choiceIndex=0,lastLine=-1,waitingFrames=0;float deadline=Time.realtimeSinceStartup+1800;
    while(Time.realtimeSinceStartup<deadline&&machine!=null&&!machine.State.ended)
    {
     yield return new WaitForEndOfFrame();report.frames++;var state=machine.State;
     if(!busy&&state.awaitingLine)
     {
      if(lastLine!=state.lineId){lastLine=state.lineId;waitingFrames=0;report.dialogues++;}
      CompleteTextReveal();waitingFrames++;
      var target=targets.FirstOrDefault(c=>!reached.Contains(c.id)&&c.scene==state.scene&&c.line==state.lineId);
      if(target!=null)
      {
       reached.Add(target.id);
       Check("source target reached "+target.id,!Fast&&!smoke&&!sceneJumping,"scene="+state.scene+" line="+state.lineId+" pc="+state.pc);
       for(int frame=0;frame<=60;frame++)
       {
        if(frame>0)yield return new WaitForEndOfFrame();
        if(frame!=0&&frame!=15&&frame!=60)continue;
        string stem="composition-"+target.id+"-frame-"+frame;
        var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,stem+".png"),image.EncodeToPNG());Destroy(image);
        File.WriteAllText(Path.Combine(SmokeRoot,stem+"-state.json"),JsonUtility.ToJson(machine.State,true));
       }
       for(int settle=0;settle<600&&(stage.IsTransitioning||pendingNativeStageOwner!=null);settle++)yield return new WaitForEndOfFrame();
       Check("source target transition settled "+target.id,!stage.IsTransitioning&&pendingNativeStageOwner==null);
       var plan=stage.CompositionRt.Plans.FirstOrDefault(p=>p.firstSlot==target.groupFirst&&p.lastSlot==target.groupLast);
       bool resourceIdentity=plan!=null&&plan.members.Select(m=>m.asset).SequenceEqual(target.assets,StringComparer.OrdinalIgnoreCase);
       Check("source group identity "+target.id,resourceIdentity,"group="+target.groupFirst+"->"+target.groupLast);
       if(target.requireRt)Check("complete group RT path without ordinary fallback "+target.id,resourceIdentity&&stage.CompositionRt.ActiveGroupCount>0&&plan.members.All(m=>stage.View(m.slot)!=null&&!stage.View(m.slot).gameObject.activeSelf));
       // A fully transparent neutral follower cannot alter any underlying pixel.
       // Eligibility is deliberately narrow; complex blend correctness is tested
       // by native shader/queue pixel references rather than this invariant.
       if(plan!=null&&plan.members.Count==2&&plan.members.All(m=>m.blend==0&&m.filter==0&&m.alpha==1&&m.red==1&&m.green==1&&m.blue==1&&m.brightness==1&&m.contrast==1)&&resources.ImageHasTransparency(resources.Image(plan.members[1].asset)))
        Check("source alpha-zero preserves background "+target.id,CheckTrainTransparentPixels(machine.State,plan.firstSlot,plan.lastSlot,out string detail),detail);
       if(reached.Count==targets.Length)break;
      }
      if(waitingFrames>=3&&!stage.IsTransitioning&&pendingNativeStageOwner==null){Advance();waitingFrames=0;}
     }
     else if(!busy&&state.awaitingChoice)
     {
      var choice=choiceIndex<(run.choices?.Length??0)?run.choices[choiceIndex]:null;
      bool matches=choice!=null&&choice.scene==state.scene&&choice.pc==state.pc;
      Check("source choice route "+run.id+" hop "+choiceIndex,matches,"scene="+state.scene+" pc="+state.pc);
      if(!matches)break;
      for(int i=0;i<180&&!nativeChoice.Ready;i++)yield return null;
      Check("choice ready "+run.id+" hop "+choiceIndex,nativeChoice.Ready);
      for(int i=0;i<=choice.index;i++)HandlePcInput(new PcInput{down=true});
      HandlePcInput(new PcInput{enter=true});
      for(int i=0;i<180&&machine.State.awaitingChoice;i++)yield return null;
      Check("choice completed "+run.id+" hop "+choiceIndex,!machine.State.awaitingChoice);choiceIndex++;
     }
    }
    foreach(var target in targets)Check("required target captured "+target.id,reached.Contains(target.id));
   }
   StopExecution();StopAudio();yield return CompositionTransientFixtures(report);Check("at least one representative executed",report.cases+report.transients>0);
   report.passed=report.checks.All(c=>c.passed);
   File.WriteAllText(Path.Combine(SmokeRoot,"composition-representative-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
