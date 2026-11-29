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
        IEnumerator AuditNativeAutoSaves(Action<string,bool> check)
        {
            if(SaveRoot==Application.persistentDataPath)throw new InvalidOperationException("Autosave audit requires isolated saves");
            StopExecution();StopTitleMovie();
            var savedGallery=galleryProgress;var savedBank=nativeGlobalWork;var savedOwner=nativeGlobalWorkOwner;var savedObserved=nativeGlobalWorkObservedMachine;long savedRevision=nativeGlobalWorkObservedRevision,savedChoiceRevision=nativeGlobalChoiceObservedRevision;
            byte[] galleryFile=File.Exists(GalleryPath)?File.ReadAllBytes(GalleryPath):null;
            bool savedBusy=busy,savedMenuOpen=menuOpen,savedMenuActive=menu.gameObject.activeSelf,savedTitleActive=titleRoot.gameObject.activeSelf,savedPauseActive=pauseRoot.gameObject.activeSelf,savedAuxActive=auxiliaryRoot.gameObject.activeSelf;string savedAuxPage=auxiliaryPage;
            galleryProgress=NativeAutoScanCopy(galleryProgress);nativeGlobalWork=null;nativeGlobalWorkOwner=null;
            bool priorReplay=flowReplayActive,priorReturning=flowReplayReturning,priorTitle=flowReplayTitle;int priorTab=flowReplayReturnTab;var priorReturn=flowReplayReturn;var priorReplayRing=flowReplayNativeHistory;var priorHistory=flowReplayHistory;var priorCheckpoints=flowReplayCheckpoints;
            var savedMachine=machine;var savedRing=nativeHistory;var savedHistory=history.ToArray();var savedCheckpoints=sceneCheckpoints.ToArray();string savedRoot=saveSlotAuditRoot;
            var savedFixture=titleSavedFixture;bool savedInitialized=nativeTitleInitialized;var savedTitleVariant=nativeTitleVariant;bool savedGalleryReturn=galleryReturnToTitle;
            saveSlotAuditRoot=Path.Combine(SaveRoot,"autosave-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(saveSlotAuditRoot);
            string quickFile=SavePath;byte[] quick=File.Exists(quickFile)?File.ReadAllBytes(quickFile):null,quickPreview=File.Exists(quickFile+".preview.json")?File.ReadAllBytes(quickFile+".preview.json"):null;
            var scene=chapter.scenes.OrderByDescending(s=>s.commands.Length).First();
            void Fixture(int pc,int kind=0)
            {
                machine=new StoryMachine(chapter,scene.id);machine.State.pc=pc;machine.State.awaitingLine=kind==0;machine.State.lineId=chapter.lines[0].id;
                machine.State.pageLines.Add(chapter.lines[0].id);machine.State.visibleLayers.Add(new Layer{slot=0,asset="BLACK",x=240+pc,y=136});
                machine.State.layers.Add(machine.State.visibleLayers[0].Copy());CaptureNativeHistory(kind,Math.Max(0,pc-1));
            }
            void Work(string name,int value){var v=machine.State.variables.FirstOrDefault(w=>w.name==name);if(v==null)machine.State.variables.Add(new Variable{name=name,value=value});else v.value=value;machine.Restore(machine.State);if(machine.Get(name)!=value)throw new InvalidOperationException("Fixture work variable was not restored: "+name);}
            void ResetRing(){nativeHistory=new NativeHistoryRing();}
            try
            {
                titleSavedFixture=null;ResetRing();Fixture(1);
                check("Autosave history preparation performs no disk write",!File.Exists(AutoSavePath(100)));
                machine.State.visibleLayers[0].x=900;
                check("Autosave commits the prepared body snapshot",CommitNativeAutoSave()&&NativeSaveSlotStore.Read(AutoSavePath(100),100).state.visibleLayers[0].x==241);
                check("Body autosave restores nextPC",NativeSaveSlotStore.Read(AutoSavePath(100),100).state.pc==1);
                var restoredPrompt=NativeSaveSlotStore.Read(AutoSavePath(100),100).state;
                check("Automatic save sets original F1118 only in stored clone",AutoSaveWork(restoredPrompt,"F1118")==1&&machine.Get("F1118")==0);
                var promptPack=new Chapter{format=1,entryScene=1,media=Array.Empty<Media>(),lines=Array.Empty<Line>(),scenes=new[]{new Scene{id=1,commands=new[]{new Command{op="ZZ",args=new[]{"START"}},new Command{op="SELA",args=new[]{"F000"}}}}}};
                var freshPrompt=new StoryMachine(promptPack);var loadedPrompt=new StoryMachine(promptPack);loadedPrompt.State.variables=NativeAutoScanCopy(restoredPrompt).variables;loadedPrompt.Restore(loadedPrompt.State);
                check("Saved F1118 prevents SELA prompting again after restore",freshPrompt.Step().kind==EventKind.Choices&&loadedPrompt.Step().kind==EventKind.Continue&&!loadedPrompt.State.awaitingChoice);
                string first=File.ReadAllText(AutoSavePath(100));
                check("Duplicate four-field bookmark does not rotate",!CommitNativeAutoSave()&&!File.Exists(AutoSavePath(101))&&File.ReadAllText(AutoSavePath(100))==first);
                var obsolete=NativeSaveSlotStore.Read(AutoSavePath(100),100).state;var obsoleteIdentity=ReadNativeAutoSaveBookmark(AutoSavePath(100));obsolete.contentHash="obsolete-content";NativeSaveSlotStore.Write(AutoSavePath(100),obsolete,null,"");obsoleteIdentity.stateHash=NativeSaveSlotStore.Hash(File.ReadAllText(AutoSavePath(100)));File.WriteAllText(AutoSavePath(100)+".bookmark.json",JsonUtility.ToJson(obsoleteIdentity));
                check("Obsolete-content slot cannot suppress matching new-content bookmark",CommitNativeAutoSave()&&NativeTitleSlotValid(AutoSavePath(100)));first=File.ReadAllText(AutoSavePath(100));
                Fixture(2,3);check("Choice record retains previous qualified payload",!CommitNativeAutoSave());
                Work("F823",2);CaptureNativeHistory(0,3);check("F823 blocked body cannot replace candidate",!CommitNativeAutoSave());
                Work("F823",0);Work("F929",1);CaptureNativeHistory(0,4);check("F929 suppresses prepared body",!CommitNativeAutoSave());
                Work("F929",0);Work("F1102",1);CaptureNativeHistory(6,5);check("F1102 suppresses ATSV but retains older candidate",!CommitNativeAutoSave());
                Work("F1102",0);machine.State.nativeScriptInputLock=true;Work("F036",1);CaptureNativeHistory(0,6);check("XSTP input task blocks candidate replacement",!CommitNativeAutoSave());Work("F036",0);CaptureNativeHistory(0,7);check("XSTP stale boolean with cleared F036 allows current candidate",nativeAutoSaveCandidates.TryGetValue(nativeHistory,out var unlocked)&&unlocked.entry.sourcePc==7);machine.State.nativeScriptInputLock=false;Fixture(1);
                Fixture(3,6);check("ATSV prepares memory without rotating files",File.ReadAllText(AutoSavePath(100))==first);
                check("ATSV autosave uses sourcePC for replay",CommitNativeAutoSave()&&NativeSaveSlotStore.Read(AutoSavePath(100),100).state.pc==2);
                Fixture(4);Work("F025",1);check("F025 forbids menu autosave",!CommitNativeAutoSave());Work("F025",0);
                Work("F024",1);RequestNativeReturnToTitle();check("Returning to title with F024 asks original confirmation",ConfirmationOpen);
                CloseNativeConfirmation(false);check("Cancelling title return leaves automatic slots unchanged",ReadNativeAutoSaveBookmark(AutoSavePath(100)).nextPc==3);
                RequestNativeReturnToTitle();CloseNativeConfirmation(true);StopTitleMovie();check("Accepted title confirmation saves prepared history",ReadNativeAutoSaveBookmark(AutoSavePath(100)).nextPc==4);
                Fixture(5);Work("F024",0);RequestNativeReturnToTitle();StopTitleMovie();check("F024 zero returns directly and saves without a dialog",!ConfirmationOpen&&ReadNativeAutoSaveBookmark(AutoSavePath(100)).nextPc==5);
                Fixture(6);var priorRing=nativeHistory;var copied=CopyNativeHistoryWithAutoSave();ResetRing();Fixture(7);nativeHistory=copied;
                check("Replay history copy preserves predecessor candidate",CommitNativeAutoSave()&&ReadNativeAutoSaveBookmark(AutoSavePath(100)).nextPc==6);
                nativeHistory=priorRing;Fixture(8);nativeHistory.Rewind(1);RewindNativeAutoSaveCandidate();
                check("Rewind removes future automatic bookmark",!CommitNativeAutoSave());
                var frozen=nativeHistory.FromNewest(0);nativeHistory.Add(frozen.scene,90,91,0,frozen.snapshot);nativeAutoSaveEligibility.Add(nativeHistory.FromNewest(0),new NativeAutoSaveEligibility{eligible=false});RewindNativeAutoSaveCandidate();
                check("Rewind respects task eligibility captured outside RuntimeState",nativeAutoSaveCandidates.TryGetValue(nativeHistory,out var eligiblePast)&&eligiblePast.entry.nextPc==6);
                ClearNativeHistory();check("New-game history clear cannot reuse previous bookmark",!CommitNativeAutoSave());
                ResetRing();Fixture(9);NativeSaveSlotStore.Write(SlotPath(1),machine.State,null,"");NativeSaveSlotStore.Write(quickFile,machine.State,null,"");
                string manual=File.ReadAllText(SlotPath(1)),quickState=File.ReadAllText(quickFile);
                bool rotated=true;for(int pc=10;pc<50;pc++){Fixture(pc);rotated&=CommitNativeAutoSave();}
                check("Forty writes retain exactly39 newest automatic slots",rotated&&Enumerable.Range(100,39).All(slot=>ReadNativeAutoSaveBookmark(AutoSavePath(slot))?.nextPc==149-slot)&&!File.Exists(AutoSavePath(139)));
                check("Automatic rotation preserves manual and Q.SAVE files",File.ReadAllText(SlotPath(1))==manual&&File.ReadAllText(quickFile)==quickState);
                var stamp=new DateTime(2025,1,2,3,4,5,DateTimeKind.Utc);File.SetLastWriteTimeUtc(SlotPath(1),stamp);foreach(int slot in Enumerable.Range(100,39))File.SetLastWriteTimeUtc(AutoSavePath(slot),stamp.AddSeconds(-1));File.SetLastWriteTimeUtc(AutoSavePath(100),stamp);File.SetLastWriteTimeUtc(quickFile,stamp.AddDays(1));
                SelectLatestNativeContinue();RefreshNativeTitleContinue();check("Same-second CONTINUE tie retains manual native slot0",nativeTitleContinuePath==SlotPath(1));
                File.SetLastWriteTimeUtc(AutoSavePath(138),stamp.AddSeconds(1));SelectLatestNativeContinue();RefreshNativeTitleContinue();check("CONTINUE can resolve automatic slot138 while excluding quick",nativeTitleContinueAvailable&&nativeTitleContinuePath==AutoSavePath(138));
                File.Delete(NativeTitleResumePath);RefreshNativeTitleContinue();check("Legacy latest-slot migration includes automatic39 slots",nativeTitleContinuePath==AutoSavePath(138));
                File.WriteAllText(NativeTitleResumePath,JsonUtility.ToJson(new NativeTitleResumeData{file=Path.GetFileName(SavePath)}));RefreshNativeTitleContinue();check("Old PC quick metadata migrates to valid original-range slot",nativeTitleContinuePath==AutoSavePath(138));
                string populatedRoot=saveSlotAuditRoot;saveSlotAuditRoot=Path.Combine(populatedRoot,"quick-only");Directory.CreateDirectory(saveSlotAuditRoot);File.WriteAllText(NativeTitleResumePath,JsonUtility.ToJson(new NativeTitleResumeData{file=Path.GetFileName(SavePath)}));RefreshNativeTitleContinue();check("Quick-only legacy metadata still cannot enable CONTINUE",!nativeTitleContinueAvailable);saveSlotAuditRoot=populatedRoot;
                LoadFrom(AutoSavePath(138));float deadline=Time.realtimeSinceStartup+10;while(busy&&Time.realtimeSinceStartup<deadline)yield return null;StopExecution();
                check("Actual automatic-slot load restores body PC layer and F1118",!busy&&machine.Get("F1118")==1&&machine.State.pc==11&&machine.State.visibleLayers.Any(l=>l.slot==0&&Math.Abs(l.x-251)<.01));
                check("Loaded automatic bookmark retains original identity",nativeAutoSaveCandidates.TryGetValue(nativeHistory,out var restored)&&restored.entry.nextPc==11&&restored.entry.sourcePc==10);
                Fixture(50);busy=false;bool sameSecond=false;for(int attempt=0;attempt<3&&!sameSecond;attempt++){File.SetLastWriteTimeUtc(SlotPath(1),DateTime.UtcNow);SaveTo(SlotPath(2));sameSecond=File.GetLastWriteTimeUtc(SlotPath(1)).Ticks/TimeSpan.TicksPerSecond==File.GetLastWriteTimeUtc(SlotPath(2)).Ticks/TimeSpan.TicksPerSecond;}
                check("Actual manual SaveTo uses original ascending-slot same-second tie",sameSecond&&nativeTitleContinuePath==SlotPath(1));
                check("Manual save sets F1118 in clone without changing live script",AutoSaveWork(NativeSaveSlotStore.Read(SlotPath(2),1).state,"F1118")==1&&machine.Get("F1118")==0);
                OpenNativeSaveBrowser(true);check("Original LOAD browser still lists100manual range only",saveSlots.Length==100&&saveOrder.All(slot=>slot<100)&&saveOrder.Contains(0));CloseAuxiliary();
                Fixture(51);CancelFlowReplay();CloseNativeConfirmation(false);check("Cancelling scene-replay exit performs no autosave",ReadNativeAutoSaveBookmark(AutoSavePath(100)).nextPc==49);
                flowReplayActive=true;flowReplayReturning=false;flowReplayTitle=false;flowReplayReturnTab=2;flowReplayReturn=NativeAutoScanCopy(machine.State);flowReplayNativeHistory=CopyNativeHistoryWithAutoSave();flowReplayHistory=history.ToList();flowReplayCheckpoints=sceneCheckpoints.ToList();ResetRing();Fixture(52);
                CancelFlowReplay();check("Scene-replay manual exit uses confirmation",ConfirmationOpen);CloseNativeConfirmation(true);
                check("Accepted scene-replay exit saves before restoring predecessor",ReadNativeAutoSaveBookmark(AutoSavePath(100)).nextPc==52);
                deadline=Time.realtimeSinceStartup+10;while(flowReplayReturning&&Time.realtimeSinceStartup<deadline)yield return null;
                check("Scene-replay return restores its independent prepared candidate",!flowReplayReturning&&!flowReplayActive&&nativeAutoSaveCandidates.TryGetValue(nativeHistory,out var returned)&&returned.entry.nextPc==51);
            }
            finally
            {
                if(ConfirmationOpen)CloseNativeConfirmation(false);StopExecution();StopTitleMovie();CloseAuxiliary();machine=savedMachine;nativeHistory=savedRing;history.Clear();history.AddRange(savedHistory);sceneCheckpoints.Clear();sceneCheckpoints.AddRange(savedCheckpoints);
                flowReplayActive=priorReplay;flowReplayReturning=priorReturning;flowReplayTitle=priorTitle;flowReplayReturnTab=priorTab;flowReplayReturn=priorReturn;flowReplayNativeHistory=priorReplayRing;flowReplayHistory=priorHistory;flowReplayCheckpoints=priorCheckpoints;
                saveSlotAuditRoot=savedRoot;titleSavedFixture=savedFixture;nativeTitleInitialized=savedInitialized;nativeTitleVariant=savedTitleVariant;galleryReturnToTitle=savedGalleryReturn;
                if(quick==null){if(File.Exists(quickFile))File.Delete(quickFile);}else File.WriteAllBytes(quickFile,quick);
                if(quickPreview==null){if(File.Exists(quickFile+".preview.json"))File.Delete(quickFile+".preview.json");}else File.WriteAllBytes(quickFile+".preview.json",quickPreview);
                galleryProgress=savedGallery;nativeGlobalWork=savedBank;nativeGlobalWorkOwner=savedOwner;nativeGlobalWorkObservedMachine=savedObserved;nativeGlobalWorkObservedRevision=savedRevision;nativeGlobalChoiceObservedRevision=savedChoiceRevision;
                if(galleryFile==null){if(File.Exists(GalleryPath))File.Delete(GalleryPath);}else File.WriteAllBytes(GalleryPath,galleryFile);
                busy=savedBusy;menuOpen=savedMenuOpen;menu.gameObject.SetActive(savedMenuActive);titleRoot.gameObject.SetActive(savedTitleActive);pauseRoot.gameObject.SetActive(savedPauseActive);auxiliaryRoot.gameObject.SetActive(savedAuxActive);auxiliaryPage=savedAuxPage;
                RefreshNativeTitleContinue();
            }
        }
    }
}
