using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class BacklogRollbackReport
  {public bool passed,isolatedSaveDataChecked;public string method="Focused fixture with smoke=true accelerated waits/presentation; production Run/CaptureCheckpoint and R/B handlers, actual Text controls, temporary Load, ATSV and JsonUtility ring copy. Not a full-route timing test.";public List<AuditCheck> checks=new List<AuditCheck>();}
  IEnumerator BacklogRollbackIdle()
  {
   float deadline=Time.realtimeSinceStartup+30;
   while((busy||machine==null||!machine.State.awaitingLine)&&Time.realtimeSinceStartup<deadline)yield return null;
   if(busy||machine==null||!machine.State.awaitingLine)throw new TimeoutException("Backlog rollback audit did not reach an idle body");
   yield return null;
  }
  IEnumerator BacklogRollbackAudit()
  {
   var report=new BacklogRollbackReport{isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")&&SaveRoot!=LegacyFullStorySaveRoot};
   if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("Backlog rollback audit requires isolated saves");
   Directory.CreateDirectory(SmokeRoot);
   void Check(string name,bool ok,string detail="")
   {report.checks.Add(new AuditCheck{name=name,passed=ok,detail=detail});if(!ok)Debug.LogError("BACKLOG ROLLBACK "+name+" "+detail);}
   IEnumerator CheckUi(string name,string[] expected)
   {
    HandlePcInput(new PcInput{history=true});yield return null;Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
    var scroll=backlogRoot.GetComponentInChildren<ScrollRect>();
    var labels=scroll.content.GetComponentsInChildren<Text>().Where(t=>!string.IsNullOrEmpty(t.text)).ToArray();
    Check(name,backlog&&backlogRoot.gameObject.activeInHierarchy&&string.Concat(labels.Select(t=>t.text))==string.Join("\n\n",expected),"expected entries="+expected.Length+" actual entries="+history.Count);
    Check(name+" rendered",labels.Length>0&&labels.All(t=>(t.canvasRenderer.GetMesh()?.vertexCount??0)>0));
    HandlePcInput(new PcInput{right=true});yield return null;
   }
   pcInputAuditRunning=uiAuditManual=true;smoke=true;nativeSkip=auto=false;NewGame(300);yield return BacklogRollbackIdle();
   Check("NewGame normal Run captures initial transcript",history.Count>0&&nativeHistory.count>0&&nativeHistory.FromNewest(0).hasTranscript);
   string[] predecessor=null,forward=null;int predecessorPc=-1;
   // Three ordinary advances only; this is a focused input regression, not a route replay.
   for(int i=0;i<3;i++)
   {
    predecessor=history.ToArray();predecessorPc=machine.State.pc;
    CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return BacklogRollbackIdle();
   }
   forward=history.ToArray();Check("Normal advance produced later text",!forward.SequenceEqual(predecessor));
   HandlePcInput(new PcInput{rollback=true});yield return BacklogRollbackIdle();
   Check("R restores preceding body and trims future text",machine.State.pc==predecessorPc&&history.SequenceEqual(predecessor));
   yield return CheckUi("B displays exact pre-advance transcript",predecessor);
   yield return CaptureFrame(Path.Combine(SmokeRoot,"backlog-rollback-dialogue.png"));
   CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return BacklogRollbackIdle();
   Check("Forward replay appends once with no stale duplicate",history.SequenceEqual(forward));
   // Load through the real handler, using only the isolated test slot.
   string path=Path.Combine(SaveRoot,"backlog-rollback-load.json");Directory.CreateDirectory(SaveRoot);
   var loadedPage=Enumerable.Range(0,machine.State.pageLines.Count).Select(i=>Plain(machine.MessageAt(i))).Where(t=>!string.IsNullOrEmpty(t)).ToArray();
   SaveTo(path);Check("Temporary save written",File.Exists(path));
   CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return BacklogRollbackIdle();
   LoadFrom(path);yield return BacklogRollbackIdle();Check("Load seeds current page transcript",history.SequenceEqual(loadedPage)&&nativeHistory.transcriptSequence==loadedPage.Length);
   CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return BacklogRollbackIdle();
   HandlePcInput(new PcInput{rollback=true});yield return BacklogRollbackIdle();Check("R after Load uses seeded origin",history.SequenceEqual(loadedPage));
   yield return CheckUi("B after Load and R has no later text",loadedPage);
   // Reuse the established ATSV production fixture instead of a second fixture engine.
   nativeAutoScanAuditSource=chapter;PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("ZM","ZM00101","$000001"),ScanAuditCommand("ATSV",null,"0"),ScanAuditCommand("WKAD",null,"F056","1"),ScanAuditCommand("ZM","ZM00201","$000002")});
   PutSetting(94,0);execution=StartCoroutine(Run());yield return WaitNativeAutoScanFixtureLine(1);var firstBody=history.ToArray();
   CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return WaitNativeAutoScanFixtureLine();var secondBody=history.ToArray();
   Check("ATSV bookmark shares current transcript position",nativeHistory.count==3&&nativeHistory.FromNewest(1).kind==6&&nativeHistory.FromNewest(1).transcriptSequence==firstBody.Length);
   HandlePcInput(new PcInput{rollback=true});yield return WaitNativeAutoScanFixtureLine(1);Check("R traverses ATSV and drops future body",history.SequenceEqual(firstBody)&&machine.Get("F056")==0);
   yield return CheckUi("ATSV rollback renders prior transcript",firstBody);
   CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return WaitNativeAutoScanFixtureLine();Check("ATSV forward replay has no duplicate body",history.SequenceEqual(secondBody)&&machine.Get("F056")==1);
   // Flow/Ending replay uses this exact JSON copy helper and restores its parallel text list.
   var copied=CopyNativeHistoryWithAutoSave();var copiedText=history.ToList();var copiedState=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State));
   Check("Flow copy preserves transcript markers",copied.transcriptSequence==nativeHistory.transcriptSequence&&Enumerable.Range(0,nativeHistory.count).All(i=>copied.FromNewest(i).hasTranscript&&copied.FromNewest(i).transcriptSequence==nativeHistory.FromNewest(i).transcriptSequence&&copied.FromNewest(i).transcriptTail==nativeHistory.FromNewest(i).transcriptTail));
   ClearNativeHistory();history.Clear();machine.Restore(copiedState);nativeHistory=copied;history.AddRange(copiedText);
   HandlePcInput(new PcInput{rollback=true});yield return WaitNativeAutoScanFixtureLine(1);Check("R on restored Flow copy maps to predecessor transcript",history.SequenceEqual(firstBody)&&machine.Get("F056")==0);
   yield return CheckUi("Copied ring rollback renders exact prior text",firstBody);
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"backlog-rollback-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}

