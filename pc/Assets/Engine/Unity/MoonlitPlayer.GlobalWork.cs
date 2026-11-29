using Moonlit.Core;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        int[] nativeGlobalWork;
        GalleryProgress nativeGlobalWorkOwner;
        StoryMachine nativeGlobalWorkObservedMachine;
        long nativeGlobalWorkObservedRevision;
        long nativeGlobalChoiceObservedRevision;
        void EnsureNativeGlobalWork(StoryMachine legacySeed)
        {
            LoadGalleryProgress();
            if(nativeGlobalWork!=null&&nativeGlobalWorkOwner==galleryProgress)return;
            nativeGlobalWork=NativeGlobalWork.Session(galleryProgress.nativeGlobalWork);
            nativeGlobalWorkOwner=galleryProgress;
            // Old PC builds stored G only in individual slots. Migrate the first
            // active/loaded machine once; later old slots cannot roll G back.
            if(galleryProgress.nativeGlobalWorkFormat<1)
            {
                legacySeed?.CaptureNativeGlobalWork(nativeGlobalWork);
                galleryProgress.nativeGlobalWork=NativeGlobalWork.Persistent(nativeGlobalWork);
                galleryProgress.nativeGlobalWorkFormat=1;
                StoreGalleryProgress();
            }
        }
        bool CaptureNativeGlobalProgress(StoryMachine source,bool onlyChanged=false)
        {
            if(source==null)return false;EnsureNativeGlobalWork(source);
            bool changed=false;
            bool inspect=!onlyChanged||nativeGlobalWorkObservedMachine!=source||nativeGlobalWorkObservedRevision!=source.NativeGlobalWorkRevision;
            bool historyInspect=!onlyChanged||nativeGlobalWorkObservedMachine!=source||nativeGlobalChoiceObservedRevision!=source.NativeChoiceHistoryRevision;
            if(inspect&&source.CaptureNativeGlobalWork(nativeGlobalWork))
            {
                var saved=galleryProgress.nativeGlobalWork;
                if(saved==null||saved.Length!=NativeGlobalWork.PersistentWords){saved=new int[NativeGlobalWork.PersistentWords];galleryProgress.nativeGlobalWork=saved;changed=true;}
                for(int i=0;i<saved.Length;i++)if(saved[i]!=nativeGlobalWork[i]){saved[i]=nativeGlobalWork[i];changed=true;}
            }
            nativeGlobalWorkObservedMachine=source;nativeGlobalWorkObservedRevision=source.NativeGlobalWorkRevision;
            changed|=NativeGlobalWork.MergeFlags(galleryProgress.entered,source.State.globalEnteredNodeFlags);
            changed|=NativeGlobalWork.MergeFlags(galleryProgress.nodes,source.State.globalCompletedNodeFlags);
            changed|=NativeGlobalWork.MergeFlags(galleryProgress.secondaryNodes,source.State.globalSecondaryFlags);
            if(galleryProgress.nativeChoiceHistory==null||galleryProgress.nativeChoiceHistory.Length!=NativeChoiceHistory.Length){galleryProgress.nativeChoiceHistory=new byte[NativeChoiceHistory.Length];changed=historyInspect=true;}
            if(historyInspect)changed|=NativeChoiceHistory.Merge(galleryProgress.nativeChoiceHistory,source.State.nativeChoiceHistory);
            nativeGlobalChoiceObservedRevision=source.NativeChoiceHistoryRevision;
            return changed;
        }
        void PreserveNativeGlobalProgress(){if(CaptureNativeGlobalProgress(machine))StoreGalleryProgress();}
        void ApplyNativeGlobalProgress(StoryMachine target)
        {
            EnsureNativeGlobalWork(target);
            // A loaded old slot may contain global read flags absent from a
            // pre-upgrade gallery file; these monotonic sets can be unioned.
            bool changed=NativeGlobalWork.MergeFlags(galleryProgress.entered,target.State.globalEnteredNodeFlags);
            changed|=NativeGlobalWork.MergeFlags(galleryProgress.nodes,target.State.globalCompletedNodeFlags);
            changed|=NativeGlobalWork.MergeFlags(galleryProgress.secondaryNodes,target.State.globalSecondaryFlags);
            if(galleryProgress.nativeChoiceHistory==null||galleryProgress.nativeChoiceHistory.Length!=NativeChoiceHistory.Length){galleryProgress.nativeChoiceHistory=new byte[NativeChoiceHistory.Length];changed=true;}
            changed|=NativeChoiceHistory.Merge(galleryProgress.nativeChoiceHistory,target.State.nativeChoiceHistory);
            target.ImportNativeChoiceHistory(galleryProgress.nativeChoiceHistory);
            nativeGlobalChoiceObservedRevision=target.NativeChoiceHistoryRevision;
            target.ImportNativeGlobalWork(nativeGlobalWork);
            nativeGlobalWorkObservedMachine=target;nativeGlobalWorkObservedRevision=target.NativeGlobalWorkRevision;
            target.ImportNativeGlobalNodeProgress(galleryProgress.entered,galleryProgress.nodes,galleryProgress.secondaryNodes);
            if(changed)StoreGalleryProgress();
        }
        void CommitNativeAutoScanGlobalWork(StoryMachine candidate,GalleryProgress committed)
        {
            nativeGlobalWork=candidate.ExportNativeGlobalWork();nativeGlobalWorkOwner=committed;
            candidate.ImportNativeChoiceHistory(committed.nativeChoiceHistory);
            nativeGlobalChoiceObservedRevision=candidate.NativeChoiceHistoryRevision;
            nativeGlobalWorkObservedMachine=candidate;nativeGlobalWorkObservedRevision=candidate.NativeGlobalWorkRevision;
        }
    }
}
