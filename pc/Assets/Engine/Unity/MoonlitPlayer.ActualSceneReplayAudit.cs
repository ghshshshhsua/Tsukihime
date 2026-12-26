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
  [Serializable] sealed class ActualReplayFrame { public int frame,scene,pc,line,wrongTextures;public bool busy,waiting,transition,queued;public float progress;public Color[] pixels; }
  [Serializable] sealed class ActualReplayState {public int frame,scene,pc,line,bodyWindow,scheduledGroups,rtPlans,activeRtGroups;public string[] effectReferenceIdentity;public bool bodyQualified;public float bodyWidth;public string bodyReason,bodySource;public Layer[] pending,visible;public string[] views;}
  [Serializable] sealed class ActualReplayReport {public bool passed,isolatedSaveDataChecked;public int frames,dialogues;public string method="Continuous real Run from scene entry; normal FADS queue and LateUpdate, no smoke, skip or snapshot restore. Dialogue advances after the ordinary transition ends. Per-display pixels plus pending/live/view records are regression evidence, not console pixel identity.";public List<AuditCheck> checks=new List<AuditCheck>();}
  IEnumerator ActualSceneReplayAudit()
  {
   if(Environment.GetCommandLineArgs().Contains("--moonlit-stage-burst")){yield return StageBurstAudit();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--moonlit-message-bookmark-audit")){yield return MessageBookmarkAudit();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--moonlit-legacy-layer-audit")){yield return LegacyLayerAudit();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--moonlit-backlog-rollback-audit")){yield return BacklogRollbackAudit();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--moonlit-backlog-regression")){yield return BacklogRegressionAudit();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--moonlit-history-storage-audit")){yield return HistoryStorageAudit();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--moonlit-inline-text-audit")){yield return InlineTextRegressionAudit();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--moonlit-save-text-audit")){yield return SavedTextAudit();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--moonlit-natural-route")){yield return NaturalRouteAudit();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--moonlit-history-replay")){yield return NaturalHistoryAudit();yield break;}
   var report=new ActualReplayReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("ACTUAL SCENE AUDIT "+name+" "+detail);}
   Directory.CreateDirectory(SmokeRoot);Check("isolated saves",report.isolatedSaveDataChecked);
   pcInputAuditRunning=uiAuditManual=true;nativeTransitionManual=nativeGlobalFadeManual=false;
   smoke=nativeSkip=auto=sceneJumping=false;StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;
   var milestones=new HashSet<int>{285,286,287,1146,1147,1785,1786};var observed=new HashSet<int>();
   using(var frames=new StreamWriter(Path.Combine(SmokeRoot,"actual-scene-frames-"+Screen.width+"x"+Screen.height+".jsonl")))
   using(var states=new StreamWriter(Path.Combine(SmokeRoot,"actual-scene-states-"+Screen.width+"x"+Screen.height+".jsonl")))
   foreach(int entry in new[]{240,300,313})
   {
    NewGame(entry);float deadline=Time.realtimeSinceStartup+900;int priorPc=-1,priorScene=-1,waitingFrames=0,lastLine=-1,lines=0,textureErrors=0;bool reached=false;var textFallbacks=new HashSet<string>();
    while(Time.realtimeSinceStartup<deadline&&!machine.State.ended)
    {
     yield return new WaitForEndOfFrame();
     var s=machine.State;
     int wrong=0;foreach(var l in s.visibleLayers.Where(l=>!string.IsNullOrEmpty(l.asset)&&resources.Has(l.asset))){var v=stage.View(l.slot);if(v==null||v.texture!=resources.StageImage(l.asset))wrong++;}
     textureErrors+=wrong;
     frames.WriteLine(JsonUtility.ToJson(new ActualReplayFrame{frame=Time.frameCount,scene=s.scene,pc=s.pc,line=s.lineId,busy=busy,waiting=s.awaitingLine,transition=stage.IsTransitioning,queued=pendingNativeStageOwner!=null,progress=stage.TransitionProgress,pixels=MotionPixels(),wrongTextures=wrong}));report.frames++;
     if(s.pc!=priorPc||s.scene!=priorScene)
     {
      var nativeBody=(NativeBodyText)body;
      states.WriteLine(JsonUtility.ToJson(new ActualReplayState{frame=Time.frameCount,scene=s.scene,pc=s.pc,line=s.lineId,bodyQualified=nativeBody.FlowQualified,bodyWindow=nativeBody.WindowMode,bodyWidth=body.rectTransform.rect.width,bodyReason=nativeBody.FlowUnsupportedReason,bodySource=body.text,scheduledGroups=stage.CompositionPlan?.steps.Count(q=>q.count==2)??0,rtPlans=stage.CompositionRt.Plans.Count,activeRtGroups=stage.CompositionRt.ActiveGroupCount,effectReferenceIdentity=s.visibleLayers.Select(l=>l.slot+":positionNull="+(l.shakePosition==null)+":otherNull="+(l.shakeOther==null)+":cropTweenNull="+(l.cropTween==null)).ToArray(),pending=s.layers.ToArray(),visible=s.visibleLayers.ToArray(),views=s.visibleLayers.Select(l=>{var v=stage.View(l.slot);return l.slot+":"+l.asset+":"+(v==null?"missing":v.gameObject.activeSelf+":"+(v.texture==null?"null":v.texture.name)+":"+v.rectTransform.anchoredPosition+":"+v.rectTransform.localScale+":"+v.color);}).ToArray()}));priorPc=s.pc;priorScene=s.scene;
     }
     if(s.scene!=entry){reached=true;break;}
     if(!busy&&s.awaitingLine)
     {
      var nativeText=(NativeBodyText)body;if(body.text.Length>0&&!nativeText.FlowQualified)textFallbacks.Add(s.scene+":"+s.lineId+":"+nativeText.FlowUnsupportedReason);
      if(lastLine!=s.lineId){lastLine=s.lineId;waitingFrames=0;lines++;report.dialogues++;if(milestones.Contains(s.lineId)){var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"actual-scene-"+entry+"-line-"+s.lineId+"-arrival.png"),image.EncodeToPNG());Destroy(image);}}
      CompleteTextReveal();waitingFrames++;
      if(waitingFrames>=3&&!stage.IsTransitioning&&pendingNativeStageOwner==null)
      {
       if(milestones.Contains(s.lineId)&&observed.Add(s.lineId))
       {
        Check("source milestone reached through normal Run "+entry+":"+s.lineId,!Fast&&!smoke&&!sceneJumping,"pc="+s.pc);
        if(s.lineId==286)Check("Aoko SCH2 slot35 and exact670 target committed before dialogue",s.visibleLayers.Any(l=>l.slot==35&&l.asset=="AOK_A_00_00_N01"&&l.nativeCapture!=null&&l.nativeCapture.scaleMilliX==670),"source240 pc3390..3402");
        if(s.lineId==1146)Check("train source layers committed before dialogue",s.visibleLayers.Any(l=>l.slot==2&&l.asset=="IMG2345")&&s.visibleLayers.Any(l=>l.slot==6&&l.asset=="IMG0813_01_01"),"source300 pc77..122");
        if(s.lineId==1785)Check("mansion source background committed before dialogue",s.visibleLayers.Any(l=>l.slot==3&&l.asset=="IMG0046"),"source313 pc51..136");
        var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"actual-scene-"+entry+"-line-"+s.lineId+"-settled.png"),image.EncodeToPNG());Destroy(image);
       }
       if(entry==240&&s.lineId>=290){reached=true;break;}
       Advance();waitingFrames=0;
      }
     }
     else if(!busy&&s.awaitingChoice){machine.Choose(0);choiceRoot.gameObject.SetActive(false);execution=StartCoroutine(Run());}
    }
    Check("continuous source segment completes "+entry,reached,"scene="+machine.State.scene+" pc="+machine.State.pc+" line="+machine.State.lineId+" dialogues="+lines);
    Check("every sampled source live texture matches its actual view "+entry,textureErrors==0,"mismatches="+textureErrors);
    Check("all normal Run dialogue paragraphs use completed original layout "+entry,textFallbacks.Count==0,string.Join("; ",textFallbacks));
    StopExecution();StopAudio();frames.Flush();states.Flush();
   }
   foreach(int id in milestones)Check("required source dialogue observed "+id,observed.Contains(id));
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"actual-scene-audit-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
