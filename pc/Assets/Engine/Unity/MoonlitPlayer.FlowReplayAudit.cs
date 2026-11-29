using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class FlowReplayAuditReport{public bool passed,isolatedSaveDataChecked;public List<AuditCheck> checks=new List<AuditCheck>();}
  // Stage restoration re-evaluates the original draw residuals. JsonUtility's
  // decimal round trip may change their double representation by one ULP; run
  // the same presentation phase on both copies without omitting any state.
  static string FlowReplayStateSignature(RuntimeState state)
  {
   var copy=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(state));
   NativeStagePresentation.Apply(copy);return JsonUtility.ToJson(copy);
  }
  IEnumerator FlowReplayAudit()
  {
   var report=new FlowReplayAuditReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
   void Check(string name,bool ok){report.checks.Add(new AuditCheck{name=name,passed=ok});if(!ok)throw new InvalidOperationException(name);}
   Check("Isolated temporary saves",report.isolatedSaveDataChecked);pcInputAuditRunning=uiAuditManual=nativeAudioAuditManual=true;smoke=true;StopTitleMovie();NewGame(300);
   float deadline=Time.realtimeSinceStartup+20;while((busy||!machine.State.awaitingLine)&&Time.realtimeSinceStartup<deadline)yield return null;
   Check("Real Run reaches Day 01 dialogue",machine.State.awaitingLine&&!busy);StopExecution();
   LoadGalleryProgress();galleryProgress.nodes=nativeUi.Data.flowGroups.SelectMany(g=>g.nodes).Select(n=>n.values[0]).Where(i=>i>0).Distinct().ToList();galleryProgress.secondaryNodes=nativeUi.Data.flowGroups.SelectMany(g=>g.nodes).Select(n=>n.values[2]).Where(i=>i>=0).Distinct().ToList();
   var group=nativeUi.Data.flowGroups.First(g=>g.nodes.Any(n=>n.values[0]==1));var node=group.nodes.First(n=>n.values[0]==1);
   OpenNativeStoryFlow();ShowFlowPreview(node);yield return null;Check("Dedicated source image and both preview texts",flowPreview!=null&&flowPreview.childCount==3&&flowPreview.Find("Original node preview description")!=null);
   var entryValidator=new StoryMachine(chapter);var sourceNodes=nativeUi.Data.flowGroups.SelectMany(g=>g.nodes).Where(n=>n.values[0]>0).ToArray();
   Check("All flow entry gates follow imported source including flag wrappers",CanReplayFlowNode(node)&&sourceNodes.All(n=>CanReplayFlowNode(n)==entryValidator.CanStartNativeNodeReplay(n.values[3],n.values[0])));
   string initial=JsonUtility.ToJson(machine.State);SelectFlowNode(group,node);Check("Node selection opens confirmation",ConfirmationOpen);CloseNativeConfirmation(false);Check("Cancel leaves story state intact",JsonUtility.ToJson(machine.State)==initial);
   SelectFlowNode(group,node);CloseNativeConfirmation(true);deadline=Time.realtimeSinceStartup+20;while((busy||!machine.State.awaitingLine)&&Time.realtimeSinceStartup<deadline)yield return null;
   Check("Runtime flow rewind resumes normal source story",!machine.State.nodeReplay&&machine.State.scene==300&&machine.State.currentNode==1&&machine.State.awaitingLine);
   history.Add("predecessor-history-marker");OpenNativeGallery(2);string predecessor=JsonUtility.ToJson(machine.State);string restoredPredecessor=FlowReplayStateSignature(JsonUtility.FromJson<RuntimeState>(predecessor));SelectFlowNode(group,node);CloseNativeConfirmation(true);deadline=Time.realtimeSinceStartup+20;while((busy||!machine.State.awaitingLine)&&Time.realtimeSinceStartup<deadline)yield return null;
   Check("Gallery starts isolated node replay",flowReplayActive&&machine.State.nodeReplay&&machine.State.currentNode==1);HandlePcInput(new PcInput{escape=true});Check("Replay exit asks for confirmation",ConfirmationOpen);CloseNativeConfirmation(false);Check("Replay exit cancellation continues session",flowReplayActive);
   CancelFlowReplay();CloseNativeConfirmation(true);deadline=Time.realtimeSinceStartup+20;while(flowReplayReturning&&Time.realtimeSinceStartup<deadline)yield return null;
   File.WriteAllText(Path.Combine(SmokeRoot,"flow-predecessor-expected.json"),restoredPredecessor);File.WriteAllText(Path.Combine(SmokeRoot,"flow-predecessor-actual.json"),FlowReplayStateSignature(machine.State));
   Check("Replay exit returns to flow with predecessor",!flowReplayActive&&auxiliaryPage=="native-gallery"&&galleryTab==2&&FlowReplayStateSignature(machine.State)==restoredPredecessor&&history.Contains("predecessor-history-marker"));
   // The host clock is manual only for deterministic state comparison above.
   // AudioSource itself must still be restored and running, not suppressed to
   // manufacture equality of the portable decoder cursor.
   Check("Replay restores active predecessor audio devices",machine.State.audio.Where(a=>!a.finished).All(a=>channels.TryGetValue(a.channel,out var source)&&source.clip!=null&&playing.TryGetValue(a.channel,out var key)&&key==a.asset&&source.loop==a.loop&&source.timeSamples>=0&&source.timeSamples<source.clip.samples&&(source.isPlaying||!a.loop)));
   SelectFlowNode(group,node);CloseNativeConfirmation(true);deadline=Time.realtimeSinceStartup+20;while((busy||!machine.State.awaitingLine)&&Time.realtimeSinceStartup<deadline)yield return null;
   StopExecution();machine.State.awaitingLine=false;machine.State.pc=Array.FindIndex(chapter.scenes.First(s=>s.id==300).commands,c=>c.op=="RDED"&&c.args.FirstOrDefault()=="1");execution=StartCoroutine(Run());
   deadline=Time.realtimeSinceStartup+20;while((flowReplayActive||flowReplayReturning)&&Time.realtimeSinceStartup<deadline)yield return null;
   Check("Source RDED automatically returns to flow",!flowReplayActive&&galleryTab==2&&FlowReplayStateSignature(machine.State)==restoredPredecessor&&history.Contains("predecessor-history-marker"));
   string titlePredecessor=FlowReplayStateSignature(machine.State);ShowTitle();OpenNativeGallery(2);SelectFlowNode(group,node);CloseNativeConfirmation(true);deadline=Time.realtimeSinceStartup+20;while((busy||!machine.State.awaitingLine)&&Time.realtimeSinceStartup<deadline)yield return null;
   CancelFlowReplay();CloseNativeConfirmation(true);deadline=Time.realtimeSinceStartup+20;while(flowReplayReturning&&Time.realtimeSinceStartup<deadline)yield return null;
   Check("Title gallery replay retains suspended continue state",!flowReplayActive&&galleryReturnToTitle&&galleryTab==2&&FlowReplayStateSignature(machine.State)==titlePredecessor);
   machine=null;ShowTitle();OpenNativeGallery(2);SelectFlowNode(group,node);CloseNativeConfirmation(true);deadline=Time.realtimeSinceStartup+20;while((busy||!machine.State.awaitingLine)&&Time.realtimeSinceStartup<deadline)yield return null;
   CancelFlowReplay();CloseNativeConfirmation(true);deadline=Time.realtimeSinceStartup+20;while(flowReplayReturning&&Time.realtimeSinceStartup<deadline)yield return null;
   Check("Fresh-title gallery replay returns without creating continue state",!flowReplayActive&&galleryReturnToTitle&&machine==null&&galleryTab==2);
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"flow-replay-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
