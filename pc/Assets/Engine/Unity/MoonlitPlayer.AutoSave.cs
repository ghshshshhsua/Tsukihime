using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    [Serializable] sealed class NativeAutoSaveBookmark
    {
        public int format=1,scene,sourcePc,nextPc,group,kind;public string stateHash;
        public bool Same(NativeAutoSaveBookmark other)=>other!=null&&scene==other.scene&&sourcePc==other.sourcePc&&nextPc==other.nextPc&&group==other.group;
    }
    sealed class NativeAutoSaveEligibility {public bool eligible;public int group;}
    sealed class NativeAutoSaveCandidate {public NativeHistoryEntry entry;public int group;}
    public sealed partial class MoonlitPlayer
    {
        const int NativeAutoSaveFirst=100,NativeAutoSaveLast=138;
        readonly ConditionalWeakTable<NativeHistoryRing,NativeAutoSaveCandidate> nativeAutoSaveCandidates=new ConditionalWeakTable<NativeHistoryRing,NativeAutoSaveCandidate>();
        readonly ConditionalWeakTable<NativeHistoryEntry,NativeAutoSaveEligibility> nativeAutoSaveEligibility=new ConditionalWeakTable<NativeHistoryEntry,NativeAutoSaveEligibility>();
        string AutoSavePath(int slot)=>Path.Combine(saveSlotAuditRoot??SaveRoot,"chapter01-auto-"+slot.ToString("D3")+".json");
        IEnumerable<string> NativeContinuePaths()=>Enumerable.Range(1,NativeSaveBrowser.Capacity).Select(SlotPath).Concat(Enumerable.Range(NativeAutoSaveFirst,NativeAutoSaveLast-NativeAutoSaveFirst+1).Select(AutoSavePath));
        static int AutoSaveWork(RuntimeState state,string name)=>(int)(state.variables.FirstOrDefault(v=>v.name==name)?.value??0);
        static bool NativeAutoSaveHistoryEligible(NativeHistoryEntry entry,RuntimeState state)=>entry!=null&&state!=null&&(entry.kind==0||entry.kind==6||entry.kind==7)&&AutoSaveWork(state,"F823")<2&&AutoSaveWork(state,"F929")==0&&(entry.kind==0||AutoSaveWork(state,"F1102")==0)&&(entry.kind==0||!state.nativeTextNoBookmark)&&!(state.nativeScriptInputLock&&unchecked((short)AutoSaveWork(state,"F036"))!=0);
        void ObserveNativeAutoSaveHistory(NativeHistoryEntry entry)
        {
            // 6e0d0 / 77790 -> 527f0. A later ineligible record leaves the
            // prepared payload intact; a choice is not a body bookmark.
            if(entry==null)return;
            var qualification=new NativeAutoSaveEligibility{eligible=machine!=null&&!NativeStoryMovieActive&&!machine.NativeScriptInputLocked&&NativeAutoSaveHistoryEligible(entry,machine.State),group=machine?.State.nativeReadCursor?.group??0};
            nativeAutoSaveEligibility.Remove(entry);nativeAutoSaveEligibility.Add(entry,qualification);
            if(qualification.eligible)SetNativeAutoSaveCandidate(entry,qualification.group);
        }
        void SetNativeAutoSaveCandidate(NativeHistoryEntry entry,int group)
        {var candidate=nativeAutoSaveCandidates.GetValue(nativeHistory,_=>new NativeAutoSaveCandidate());candidate.entry=entry;candidate.group=group;}
        void RewindNativeAutoSaveCandidate()
        {
            nativeAutoSaveCandidates.Remove(nativeHistory);
            for(int offset=0;offset<nativeHistory.count;offset++)
            {
                var entry=nativeHistory.FromNewest(offset);
                if(nativeAutoSaveEligibility.TryGetValue(entry,out var qualification)&&qualification.eligible){SetNativeAutoSaveCandidate(entry,qualification.group);break;}
            }
        }
        void RestoreNativeAutoSaveCandidate(string path)
        {
            if(!Enumerable.Range(NativeAutoSaveFirst,39).Any(slot=>string.Equals(Path.GetFullPath(path),Path.GetFullPath(AutoSavePath(slot)),StringComparison.OrdinalIgnoreCase)))return;
            var data=ReadNativeAutoSaveBookmark(path);if(data==null)return;
            string savedSnapshot=File.ReadAllText(path);var seeded=nativeHistory.FromNewest(0);
            bool sameSeed=seeded!=null&&seeded.scene==data.scene&&seeded.sourcePc==data.sourcePc&&seeded.nextPc==data.nextPc&&seeded.kind==data.kind&&JsonUtility.ToJson(JsonUtility.FromJson<RuntimeState>(seeded.snapshot))==JsonUtility.ToJson(JsonUtility.FromJson<RuntimeState>(savedSnapshot));
            var prepared=sameSeed?seeded:new NativeHistoryEntry{scene=data.scene,sourcePc=data.sourcePc,nextPc=data.nextPc,kind=data.kind,snapshot=savedSnapshot};
            // 527a0 / 50fc0 load copies the entire saved prepared buffer,
            // including its display body, independently of restored globals.
            var preview=NativeSaveSlotStore.Read(path,0).preview;
            if(preview!=null&&preview.hasMessageTokens&&preview.stateHash==NativeSaveSlotStore.Hash(savedSnapshot)){prepared.hasDisplayMessage=true;prepared.displayMessageTokens=preview.messageTokens??"";}
            SetNativeAutoSaveCandidate(prepared,data.group);
        }
        NativeHistoryRing CopyNativeHistoryWithAutoSave()
        {
            var copy=NativeAutoScanCopy(nativeHistory);
            for(int offset=0;offset<nativeHistory.count;offset++)if(nativeAutoSaveEligibility.TryGetValue(nativeHistory.FromNewest(offset),out var qualification))nativeAutoSaveEligibility.Add(copy.FromNewest(offset),qualification);
            if(nativeAutoSaveCandidates.TryGetValue(nativeHistory,out var source)&&source.entry!=null)
            {
                var prepared=source.entry;
                for(int offset=0;offset<nativeHistory.count;offset++)if(ReferenceEquals(nativeHistory.FromNewest(offset),source.entry)){prepared=copy.FromNewest(offset);break;}
                nativeAutoSaveCandidates.Add(copy,new NativeAutoSaveCandidate{entry=prepared,group=source.group});
            }
            return copy;
        }
        static void CopyNativeAutoSaveFile(string from,string to)
        {
            if(!File.Exists(from)){if(File.Exists(to))File.Delete(to);return;}
            string temporary=to+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.Copy(from,temporary);File.SetLastWriteTimeUtc(temporary,File.GetLastWriteTimeUtc(from));if(File.Exists(to))File.Replace(temporary,to,null);else File.Move(temporary,to);}
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        NativeAutoSaveBookmark ReadNativeAutoSaveBookmark(string path)
        {
            try{var value=JsonUtility.FromJson<NativeAutoSaveBookmark>(File.ReadAllText(path+".bookmark.json"));return value?.format==1&&File.Exists(path)&&value.stateHash==NativeSaveSlotStore.Hash(File.ReadAllText(path))?value:null;}catch(Exception){return null;}
        }
        void SelectLatestNativeContinue()
        {
            // 4ec60(2): strict greater-than over0..138; ties retain the smaller
            // native slot. Q.SAVE139 is deliberately outside this sequence.
            var latest=NativeContinuePaths().Where(NativeTitleSlotValid).OrderByDescending(p=>File.GetLastWriteTimeUtc(p).Ticks/TimeSpan.TicksPerSecond).FirstOrDefault();
            if(latest!=null)RememberNativeTitleSlot(latest);
        }
        static void SetNativeSavedPromptFlag(RuntimeState snapshot)
        {
            // 52aa0 / 50fc0 -> 53f00(payload+8,1118,1). This belongs to
            // the saved copy; the currently running scene remains unchanged.
            var flag=snapshot.variables.FirstOrDefault(v=>v.name=="F1118");if(flag==null)snapshot.variables.Add(new Variable{name="F1118",value=1});else flag.value=1;
        }
        static RuntimeState NativeManualSaveSnapshot(RuntimeState state){var snapshot=NativeAutoScanCopy(state);SetNativeSavedPromptFlag(snapshot);return snapshot;}
        bool CommitNativeAutoSave()
        {
            if(machine==null||machine.Get("F025")!=0||!nativeAutoSaveCandidates.TryGetValue(nativeHistory,out var candidate)||candidate.entry==null)return false;
            var entry=candidate.entry;var identity=new NativeAutoSaveBookmark{scene=entry.scene,sourcePc=entry.sourcePc,nextPc=entry.nextPc,group=candidate.group,kind=entry.kind};
            if(NativeTitleSlotValid(AutoSavePath(NativeAutoSaveFirst))&&identity.Same(ReadNativeAutoSaveBookmark(AutoSavePath(NativeAutoSaveFirst))))return false;
            try
            {
                var snapshot=JsonUtility.FromJson<RuntimeState>(entry.snapshot);
                var scene=chapter.scenes.FirstOrDefault(s=>s.id==snapshot?.scene);
                if(snapshot==null||snapshot.version!=1||snapshot.contentHash!=StoryMachine.Fingerprint(chapter)||scene==null||entry.ResumePc<0||entry.ResumePc>scene.commands.Length)return false;
                snapshot.pc=entry.ResumePc;SetNativeSavedPromptFlag(snapshot);
                Directory.CreateDirectory(saveSlotAuditRoot??SaveRoot);
                for(int slot=NativeAutoSaveLast;slot>NativeAutoSaveFirst;slot--)foreach(string suffix in new[]{"",".preview.json",".bookmark.json"})CopyNativeAutoSaveFile(AutoSavePath(slot-1)+suffix,AutoSavePath(slot)+suffix);
                string path=AutoSavePath(NativeAutoSaveFirst);
                // This is the prepared history picture, not the current menu
                // frame. No screenshot is invented when none was captured.
                NativeSaveSlotStore.Write(path,snapshot,null,SavePreviewText(snapshot),entry.hasDisplayMessage?entry.displayMessageTokens??"":null);
                identity.stateHash=NativeSaveSlotStore.Hash(File.ReadAllText(path));File.WriteAllText(path+".bookmark.json",JsonUtility.ToJson(identity));
                SelectLatestNativeContinue();return true;
            }
            catch(Exception ex){Record("Automatic save: "+ex.Message);Toast("保存に失敗しました");return false;}
        }
        void RequestNativeReturnToTitle()
        {
            Action accepted=()=>{CommitNativeAutoSave();CaptureAudioPositions();StopAudio();ShowTitle();};
            if(machine!=null&&machine.Get("F024")!=0)ConfirmNativeAction(229,accepted);else accepted();
        }
        void OpenNativeSystemFourth(){if(flowReplayActive)CancelFlowReplay();else OpenChapters();}
    }
}
