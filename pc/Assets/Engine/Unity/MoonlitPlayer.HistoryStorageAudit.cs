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
  // Diagnostic readers decode on demand; gameplay keeps only the native ring.
  IEnumerable<RuntimeState> NativeHistoryStates()=>nativeHistory.Ordered().Select(e=>JsonUtility.FromJson<RuntimeState>(e.snapshot));
  [Serializable] sealed class HistoryStorageReport
  {
   public bool passed,isolatedSaveDataChecked;public int captures,retained;
   public long serializedCharacters,monoWithRing,monoWithLegacyMirror,monoAfterMirrorRelease,avoidableLiveBytes;
   public string method="Isolated actual Unity serialization of a captured scene385 state. Fill and wrap the production799-entry history, then reconstruct and release the former eager decoded mirror only to measure its additional live managed memory. This is not an OS working-set or original hardware measurement.";
   public List<AuditCheck> checks=new List<AuditCheck>();
  }
  static long HistoryAuditManagedBytes(){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();return GC.GetTotalMemory(true);}
  IEnumerator HistoryStorageAudit()
  {
   var report=new HistoryStorageReport{isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")&&SaveRoot!=LegacyFullStorySaveRoot};
   if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("History storage audit requires isolated saves");
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("HISTORY STORAGE "+name+" "+detail);}
   StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();pcInputAuditRunning=uiAuditManual=true;
   titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;
   var state=JsonUtility.FromJson<RuntimeState>(File.ReadAllText(Path.Combine(SmokeRoot,"history-storage-state.json")));
   machine=new StoryMachine(chapter);machine.Restore(state);ClearNativeHistory();
   for(int i=0;i<850;i++)
   {
    machine.State.pc=10000+i;CaptureNativeHistory(0,9999+i);report.captures++;
    if(i%50==49)yield return null;
   }
   report.retained=nativeHistory.count;report.serializedCharacters=nativeHistory.Ordered().Sum(e=>(long)e.snapshot.Length);
   Check("original799-entry capacity retained",nativeHistory.count==799&&nativeHistory.wrapped);
   foreach(int offset in new[]{0,1,398,798})
   {
    var entry=nativeHistory.FromNewest(offset);var restored=JsonUtility.FromJson<RuntimeState>(entry.snapshot);
    Check("wrapped history retains exact state "+offset,restored.pc==10849-offset&&entry.sourcePc==restored.pc-1&&entry.ResumePc==restored.pc&&restored.scene==state.scene);
   }
   report.monoWithRing=HistoryAuditManagedBytes();
   var legacyMirror=NativeHistoryStates().ToList();yield return null;
   report.monoWithLegacyMirror=HistoryAuditManagedBytes();report.avoidableLiveBytes=report.monoWithLegacyMirror-report.monoWithRing;
   Check("legacy mirror adds significant retained memory",legacyMirror.Count==799&&report.avoidableLiveBytes>1024*1024,"bytes="+report.avoidableLiveBytes);
   legacyMirror.Clear();legacyMirror=null;yield return null;
   report.monoAfterMirrorRelease=HistoryAuditManagedBytes();
   Check("decoded mirror memory is released",report.monoWithLegacyMirror-report.monoAfterMirrorRelease>report.avoidableLiveBytes*.8);
   Check("rewind retains native entry identity",nativeHistory.Rewind(10)&&nativeHistory.count==789&&nativeHistory.FromNewest(0).nextPc==10839);
   machine.State.pc=20000;CaptureNativeHistory(0,19999);
   Check("new branch replaces abandoned future",nativeHistory.count==790&&nativeHistory.FromNewest(0).nextPc==20000&&nativeHistory.FromNewest(1).nextPc==10839);
   ClearNativeHistory();Check("clearing removes all retained history",nativeHistory.count==0&&!nativeHistory.Ordered().Any());
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"history-storage-report.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
