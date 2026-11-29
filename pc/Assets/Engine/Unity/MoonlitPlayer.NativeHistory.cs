using System;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  NativeHistoryRing nativeHistory=new NativeHistoryRing();
  void ClearNativeHistory(){nativeAutoSaveCandidates.Remove(nativeHistory);nativeHistory.Clear();}
  void CaptureNativeHistory(int kind,int sourcePc)
  {
   string snapshot=JsonUtility.ToJson(machine.State);
   var captured=nativeHistory.Add(machine.State.scene,sourcePc,machine.State.pc,kind,snapshot);
   NativeHistoryTranscript.Mark(history,nativeHistory,captured);
   captured.hasDisplayMessage=true;captured.displayMessageTokens=machine.State.nativeMessageTokens;
   ObserveNativeAutoSaveHistory(nativeHistory.FromNewest(0));
   // The serialized ring owns history. Decode only the entry being restored;
   // retaining a second object graph for every entry duplicates its memory.
  }
  void CaptureNativeBookmark(Command command)
  {
   if(command?.op!="ATSV"||machine.State.nativeTextNoBookmark)return;
   int value=command.args!=null&&command.args.Length>0&&!string.IsNullOrEmpty(command.args[0])?(int)Expression.Evaluate(command.args[0],machine.Get):0;
   if((value&8)!=0)return; // Original ATSV bit8 suppresses5a910 entirely.
   CaptureAudioPositions();CaptureSceneCheckpoint();
   CaptureNativeHistory((value&3)==1?7:6,Math.Max(0,machine.State.pc-1));
  }
  void SeedNativeHistory()
  {
   ClearNativeHistory();
   // A loaded snapshot contains its current page, not the abandoned session's
   // transcript. Seed both history views from that same restored state.
   history.Clear();
   for(int i=0;i<machine.State.pageLines.Count;i++){string text=Plain(machine.MessageAt(i));if(!string.IsNullOrEmpty(text))history.Add(text);}
   nativeHistory.transcriptSequence=history.Count;
   CaptureNativeHistory(machine.State.awaitingLine?0:3,Math.Max(0,machine.State.pc-1));
  }
  bool RestoreNativeHistoryEntry(int newestOffset)
  {
   var entry=nativeHistory.FromNewest(newestOffset);if(entry==null)return false;
   var snapshot=JsonUtility.FromJson<RuntimeState>(entry.snapshot);
   // Original5baf0 uses the second PC for an already rebuilt body. ATSV6/7
   // uses the first PC so normal execution consumes that command again.
   snapshot.pc=entry.ResumePc;
   PreserveNativeGlobalProgress();StopExecution();machine.Restore(snapshot);ApplyNativeGlobalProgress(machine);nativeHistory.Rewind(newestOffset);RewindNativeAutoSaveCandidate();
   NativeHistoryTranscript.Restore(history,nativeHistory,entry,Enumerable.Range(0,machine.State.pageLines.Count).Select(i=>Plain(machine.MessageAt(i))).Where(t=>!string.IsNullOrEmpty(t)));
   StartCoroutine(Rebuild());return true;
  }
  void RollbackNativeHistory()
  {
   // Original814c0 traverses non-body bookmarks to the preceding body entry.
   // The newest body is the currently displayed line and must be skipped.
   bool currentSkipped=false;
   for(int offset=0;offset<nativeHistory.count;offset++)
   {
    var entry=nativeHistory.FromNewest(offset);if(entry==null||entry.kind!=0)continue;
    if(!currentSkipped&&machine.State.awaitingLine&&entry.scene==machine.State.scene&&(entry.nextPc==machine.State.pc||(offset==0&&entry.hasTranscript&&entry.transcriptSequence==nativeHistory.transcriptSequence))){currentSkipped=true;continue;}
    RestoreNativeHistoryEntry(offset);return;
   }
  }
 }
}
