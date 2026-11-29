using System;using System.Collections;using System.Collections.Generic;using System.IO;using System.Linq;using Moonlit.Core;using UnityEngine;using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class MessageBookmarkReport {public bool passed,isolatedSaveDataChecked;public string method="Focused synthetic chapter with smoke=true accelerated waits/presentation; production Run, @n/MSAD/ATSV capture, R/B input and isolated automatic save/Load. Not a full-route timing test.";public List<AuditCheck> checks=new List<AuditCheck>();}
  [Serializable] sealed class LegacyMessagePreview {public int format=1;public string stateHash,thumbnail="",caption="legacy";}
  IEnumerator MessageBookmarkAudit()
  {
   var report=new MessageBookmarkReport{isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")&&SaveRoot!=LegacyFullStorySaveRoot};
   if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("Message bookmark audit requires isolated saves");Directory.CreateDirectory(SmokeRoot);
   void Check(string name,bool ok,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=ok,detail=detail});if(!ok)Debug.LogError("MESSAGE BOOKMARK "+name+" "+detail);}
   IEnumerator CheckBacklog(string name,string[] expected)
   {
    HandlePcInput(new PcInput{history=true});yield return null;Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
    var labels=backlogRoot.GetComponentInChildren<ScrollRect>().content.GetComponentsInChildren<Text>().Where(t=>!string.IsNullOrEmpty(t.text)).ToArray();
    Check(name,backlog&&string.Concat(labels.Select(t=>t.text))==string.Join("\n\n",expected)&&labels.All(t=>(t.canvasRenderer.GetMesh()?.vertexCount??0)>0));
    HandlePcInput(new PcInput{right=true});yield return null;
   }
   nativeAutoScanAuditSource=chapter;pcInputAuditRunning=uiAuditManual=true;smoke=true;
   void Prepare(bool automatic)
   {
    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("ZM","ZM00101","$000001"),ScanAuditCommand("ZM","ZM00201",automatic?"$000002@n":"$000002"),ScanAuditCommand("ATSV",null,"0"),ScanAuditCommand("WKAD",null,"F056","1"),ScanAuditCommand("MSAD",null," +middle@n"),ScanAuditCommand("ATSV",null,"0"),ScanAuditCommand("WKAD",null,"F056","1"),ScanAuditCommand("MSAD",null," +end"),ScanAuditCommand("ZM","ZM00102","$000001")});PutSetting(94,0);execution=StartCoroutine(Run());
   }
   Prepare(true);yield return WaitNativeAutoScanFixtureLine(1);var previous=history.ToArray();CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return WaitNativeAutoScanFixtureLine();
   var continued=history.ToArray();var initial=nativeHistory.Ordered().FirstOrDefault(e=>e!=null&&e.kind==0&&e.sourcePc==4);
   Check("@n and two MSADs retain exactly one body bookmark",nativeHistory.count==2&&initial!=null&&nativeHistory.FromNewest(0)==initial,"ring="+nativeHistory.count);
   Check("MSAD keeps initial snapshot and resume PC",initial!=null&&initial.nextPc==5&&JsonUtility.FromJson<RuntimeState>(initial.snapshot).nativeTextNoBookmark&&AutoSaveWork(JsonUtility.FromJson<RuntimeState>(initial.snapshot),"F056")==0);
   Check("MSAD replaces last transcript entry",history.Count==2&&history[0]==previous[0]&&history[1]==Plain(machine.Text(2))+" +middle +end"&&machine.Get("F056")==2);
   Check("ATSV suppressed between @n fragments",nativeHistory.Ordered().All(e=>e.kind==0));
   Check("@n body is prepared automatic-save candidate",initial!=null&&nativeAutoSaveCandidates.TryGetValue(nativeHistory,out var prepared)&&ReferenceEquals(prepared.entry,initial));
   var replayCopy=CopyNativeHistoryWithAutoSave();
   Check("Flow copy retains prepared candidate alias and display tokens",nativeAutoSaveCandidates.TryGetValue(replayCopy,out var copiedCandidate)&&ReferenceEquals(copiedCandidate.entry,replayCopy.FromNewest(0))&&copiedCandidate.entry.hasDisplayMessage&&copiedCandidate.entry.displayMessageTokens==nativeHistory.FromNewest(0).displayMessageTokens);
   yield return CheckBacklog("B displays merged continuation once",continued);
   HandlePcInput(new PcInput{rollback=true});yield return WaitNativeAutoScanFixtureLine(1);Check("R skips current MSAD body despite different current PC",nativeHistory.count==1&&history.SequenceEqual(previous)&&machine.Get("F056")==0);
   CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return WaitNativeAutoScanFixtureLine();Check("Forward replays intermediate commands exactly once",nativeHistory.count==2&&history.SequenceEqual(continued)&&machine.Get("F056")==2);
   CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return WaitNativeAutoScanFixtureLine(1);HandlePcInput(new PcInput{rollback=true});yield return WaitNativeAutoScanFixtureLine();
   Check("R from later body replays original @n and MSAD once",nativeHistory.count==2&&history.SequenceEqual(continued)&&machine.Get("F056")==2&&machine.State.pc==11);
   yield return CheckBacklog("B after rollback has no doubled continuation or future",continued);
   bool saved=CommitNativeAutoSave();Check("Prepared automatic save writes only isolated fixture slot",saved&&File.Exists(AutoSavePath(100))&&Path.GetFullPath(AutoSavePath(100)).StartsWith(Path.GetFullPath(SaveRoot)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase));
   if(saved)
   {
    var payload=JsonUtility.FromJson<RuntimeState>(File.ReadAllText(AutoSavePath(100)));Check("Automatic save retains base state before continuation",payload.pc==5&&payload.nativeTextNoBookmark&&AutoSaveWork(payload,"F056")==0);
    var slot=NativeSaveSlotStore.Read(AutoSavePath(100),100);Check("Bound preview shows merged body while payload remains initial",slot.preview!=null&&slot.preview.hasMessageTokens&&SaveBrowserCaption(slot)==continued.Last()&&payload.nativeMessageTokens=="$000002");
    string originalLine=chapter.lines.First(l=>l.id==2).ja;chapter.lines.First(l=>l.id==2).ja="另一种语言的正文";Check("Preview tokens resolve currently selected translation",SaveBrowserCaption(slot)=="另一种语言的正文 +middle +end");chapter.lines.First(l=>l.id==2).ja=originalLine;
    string legacyPath=Path.Combine(SaveRoot,"message-legacy-preview.json");File.Copy(AutoSavePath(100),legacyPath,true);File.WriteAllText(legacyPath+".preview.json",JsonUtility.ToJson(new LegacyMessagePreview{stateHash=NativeSaveSlotStore.Hash(File.ReadAllText(legacyPath))}));var legacy=NativeSaveSlotStore.Read(legacyPath,1);Check("Old preview without tokens uses existing state fallback",legacy.preview!=null&&!legacy.preview.hasMessageTokens&&SaveBrowserCaption(legacy)==Plain(originalLine));
    string mismatchPath=Path.Combine(SaveRoot,"message-mismatch-preview.json");File.Copy(AutoSavePath(100),mismatchPath,true);File.Copy(AutoSavePath(100)+".preview.json",mismatchPath+".preview.json",true);File.AppendAllText(mismatchPath,"\n");var mismatch=NativeSaveSlotStore.Read(mismatchPath,1);Check("Mismatched sidecar cannot inject display tokens",mismatch.preview==null&&SaveBrowserCaption(mismatch)==Plain(originalLine));
    string committedMain=File.ReadAllText(AutoSavePath(100)),committedPreview=File.ReadAllText(AutoSavePath(100)+".preview.json");bool had101=File.Exists(AutoSavePath(101));string slot101=had101?File.ReadAllText(AutoSavePath(101)):null;var preparedEntry=nativeHistory.FromNewest(0);string beforeTokens=preparedEntry.displayMessageTokens;preparedEntry.displayMessageTokens=beforeTokens+" PREPARED-CHANGE";bool duplicate=CommitNativeAutoSave();preparedEntry.displayMessageTokens=beforeTokens;Check("Same identity preserves persisted body and preview without rotating",!duplicate&&File.ReadAllText(AutoSavePath(100))==committedMain&&File.ReadAllText(AutoSavePath(100)+".preview.json")==committedPreview&&File.Exists(AutoSavePath(101))==had101&&(!had101||File.ReadAllText(AutoSavePath(101))==slot101));
    LoadFrom(AutoSavePath(100));yield return WaitNativeAutoScanFixtureLine();Check("Loaded automatic save rebuilds continuation without duplicate work",machine.State.pc==11&&machine.Get("F056")==2&&history.SequenceEqual(continued));
    var seeded=nativeHistory.FromNewest(0);bool identicalSeed=JsonUtility.ToJson(JsonUtility.FromJson<RuntimeState>(seeded.snapshot))==JsonUtility.ToJson(JsonUtility.FromJson<RuntimeState>(committedMain));Check("Load reuses seed only for exact normalized snapshot",nativeAutoSaveCandidates.TryGetValue(nativeHistory,out var loadedPrepared)&&(identicalSeed?ReferenceEquals(loadedPrepared.entry,seeded):!ReferenceEquals(loadedPrepared.entry,seeded)&&loadedPrepared.entry.snapshot==committedMain));
    yield return CheckBacklog("B after automatic Load displays continuation once",continued);
    CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return WaitNativeAutoScanFixtureLine(1);bool savedNewer=CommitNativeAutoSave();Check("Newer body moves earlier prepared save into older slot",savedNewer&&File.Exists(AutoSavePath(101)));
    if(savedNewer)
    {
     string olderPath=AutoSavePath(101),olderMain=File.ReadAllText(olderPath),olderPreview=File.ReadAllText(olderPath+".preview.json"),olderBookmark=File.ReadAllText(olderPath+".bookmark.json");
     LoadFrom(olderPath);yield return WaitNativeAutoScanFixtureLine();var olderSeed=nativeHistory.FromNewest(0);string beforeSeed=olderSeed.snapshot;var changedSeed=JsonUtility.FromJson<RuntimeState>(beforeSeed);changedSeed.variables.Add(new Variable{name="F056",value=99});olderSeed.snapshot=JsonUtility.ToJson(changedSeed);RestoreNativeAutoSaveCandidate(olderPath);olderSeed.snapshot=beforeSeed;
     Check("Older Load preserves bound display body with different normalized globals",nativeAutoSaveCandidates.TryGetValue(nativeHistory,out var olderPrepared)&&!ReferenceEquals(olderPrepared.entry,olderSeed)&&olderPrepared.entry.snapshot==olderMain&&olderPrepared.entry.hasDisplayMessage&&NativeMessageTokens.Expand(olderPrepared.entry.displayMessageTokens,machine.Text)==continued.Last());
     bool savedOlder=CommitNativeAutoSave();Check("Recommitting older Load retains merged caption and initial replay body",savedOlder&&SaveBrowserCaption(NativeSaveSlotStore.Read(AutoSavePath(100),100))==continued.Last()&&JsonUtility.FromJson<RuntimeState>(File.ReadAllText(AutoSavePath(100))).nativeMessageTokens=="$000002");
     string invalidPath=AutoSavePath(103);File.WriteAllText(invalidPath,olderMain);File.WriteAllText(invalidPath+".bookmark.json",olderBookmark);var invalidPreview=JsonUtility.FromJson<NativeSavePreview>(olderPreview);invalidPreview.stateHash="invalid";File.WriteAllText(invalidPath+".preview.json",JsonUtility.ToJson(invalidPreview));olderSeed.snapshot=JsonUtility.ToJson(changedSeed);RestoreNativeAutoSaveCandidate(invalidPath);olderSeed.snapshot=beforeSeed;Check("Loaded prepared fallback rejects mismatched preview hash",nativeAutoSaveCandidates.TryGetValue(nativeHistory,out var invalidPrepared)&&!invalidPrepared.entry.hasDisplayMessage);
    }
   }
   Prepare(false);yield return WaitNativeAutoScanFixtureLine(1);CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return WaitNativeAutoScanFixtureLine();
   initial=nativeHistory.FromNewest(0);var ordinary=history.ToArray();CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return WaitNativeAutoScanFixtureLine();
   Check("Ordinary ATSV remains while MSAD does not add body",nativeHistory.count==3&&nativeHistory.FromNewest(0).kind==6&&ReferenceEquals(nativeHistory.FromNewest(1),initial));
   Check("MSAD changes latest ATSV display buffer, not earlier body backlog",history.SequenceEqual(ordinary)&&nativeHistory.FromNewest(0).hasDisplayMessage&&NativeMessageTokens.Expand(nativeHistory.FromNewest(0).displayMessageTokens,machine.Text)==machine.MessageAt(machine.State.pageLines.Count-1));
   bool ordinarySaved=CommitNativeAutoSave();Check("Ordinary ATSV save has merged display and original replay state",ordinarySaved&&SaveBrowserCaption(NativeSaveSlotStore.Read(AutoSavePath(100),100))==continued.Last()&&AutoSaveWork(JsonUtility.FromJson<RuntimeState>(File.ReadAllText(AutoSavePath(100))),"F056")==0);
   HandlePcInput(new PcInput{rollback=true});yield return WaitNativeAutoScanFixtureLine();
   Check("Ordinary body restore waits before its original MSAD",machine.State.pc==5&&machine.Get("F056")==0&&history.SequenceEqual(ordinary));
   CompleteTextReveal();HandlePcInput(new PcInput{enter=true});yield return WaitNativeAutoScanFixtureLine();Check("Ordinary continuation replay executes work only once",machine.State.pc==11&&machine.Get("F056")==2&&history.SequenceEqual(ordinary));
   yield return CheckBacklog("ATSV continuation does not alter earlier body backlog",ordinary);
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"message-bookmark-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
