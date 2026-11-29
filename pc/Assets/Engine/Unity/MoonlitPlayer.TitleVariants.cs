using System;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    [Serializable] sealed class NativeTitleResumeData{public int format=1;public string file;}
    public sealed partial class MoonlitPlayer
    {
        bool nativeTitleInitialized,nativeTitleContinueAvailable;
        NativeTitleVariant nativeTitleVariant=new NativeTitleVariant(0);
        string nativeTitleContinuePath;
        int nativeTitleMusicGeneration,nativeTitleMusicRequested=-1;
        bool NativeTitleMusicPlaying=>titleMusic!=null&&titleMusic.isPlaying&&titleMusic.clip!=null&&titleMusic.clip.name=="BGM:"+nativeTitleVariant.bgm;
        string NativeTitleMoviePath=>originalUi.TitleMovieFor(nativeTitleVariant.movie);
        string NativeTitleResumePath=>Path.Combine(saveSlotAuditRoot??SaveRoot,"original-title-resume.json");
        void ResetNativeTitleInitialization(){nativeTitleInitialized=false;}
        void EnsureNativeTitleVariant()
        {
            if(nativeTitleInitialized)return;
            PreserveNativeGlobalProgress();EnsureNativeGlobalWork(machine);
            nativeTitleVariant=NativeTitleVariant.Initialize(nativeGlobalWork[2],galleryProgress.entered.Contains);
            if(nativeGlobalWork[2]!=nativeTitleVariant.stage||nativeGlobalWork[10]!=0)
            {
                nativeGlobalWork[2]=nativeTitleVariant.stage;nativeGlobalWork[10]=0;galleryProgress.nativeGlobalWork=NativeGlobalWork.Persistent(nativeGlobalWork);galleryProgress.nativeGlobalWorkFormat=1;
                if(machine!=null){machine.ImportNativeGlobalWork(nativeGlobalWork);nativeGlobalWorkObservedMachine=machine;nativeGlobalWorkObservedRevision=machine.NativeGlobalWorkRevision;}
                StoreGalleryProgress();
            }
            nativeTitleInitialized=true;
            var background=titleBackground?.Find("Original moon background")?.GetComponent<RawImage>();
            if(background!=null)background.texture=originalUi.Texture("title/"+nativeTitleVariant.background.ToString("00"));
            if(titleVideo!=null&&titleVideo.url!=GameFiles.ResolvedPathIfCached(NativeTitleMoviePath)){titleVideo.Stop();titleMovieImage.gameObject.SetActive(false);}
        }
        bool NativeTitleSlotValid(string path)
        {
            if(string.IsNullOrEmpty(path)||!File.Exists(path)||chapter==null)return false;
            var state=NativeSaveSlotStore.Read(path,0).state;
            if(state==null||state.version!=1||state.contentHash!=StoryMachine.Fingerprint(chapter))return false;
            int scene=state.scene;
            if(chapter.nativeSceneIds&&!state.nativeSceneIds)scene=scene==239?110:scene==241?260:scene==242?270:scene;
            var found=chapter.scenes.FirstOrDefault(s=>s.id==scene);return found!=null&&state.pc>=0&&state.pc<=found.commands.Length;
        }
        bool NativeTitleKnownSlot(string path)
        {
            if(string.IsNullOrEmpty(path))return false;string absolute=Path.GetFullPath(path);
            // Original Q.SAVE uses slot139. 52860 does not update the latest
            // slot and 4ec60(2) scans only0..138, so quicksave is not CONTINUE.
            foreach(var known in NativeContinuePaths())if(string.Equals(absolute,Path.GetFullPath(known),StringComparison.OrdinalIgnoreCase))return true;
            return false;
        }
        void RememberNativeTitleSlot(string path)
        {
            if(!NativeTitleKnownSlot(path)||!NativeTitleSlotValid(path))return;
            Directory.CreateDirectory(SaveRoot);var record=new NativeTitleResumeData{file=Path.GetFileName(path)};
            File.WriteAllText(NativeTitleResumePath,JsonUtility.ToJson(record));nativeTitleContinuePath=path;nativeTitleContinueAvailable=true;
        }
        void RefreshNativeTitleContinue()
        {
            nativeTitleContinueAvailable=false;nativeTitleContinuePath=null;
            if(File.Exists(NativeTitleResumePath))
            {
                try{var data=JsonUtility.FromJson<NativeTitleResumeData>(File.ReadAllText(NativeTitleResumePath));if(data==null||data.format!=1||string.IsNullOrEmpty(data.file)||data.file!=Path.GetFileName(data.file))return;if(data.file==Path.GetFileName(SavePath)){SelectLatestNativeContinue();return;}var path=Path.Combine(saveSlotAuditRoot??SaveRoot,data.file);if(NativeTitleKnownSlot(path)&&NativeTitleSlotValid(path)){nativeTitleContinuePath=path;nativeTitleContinueAvailable=true;}}catch(Exception){/* Invalid latest-slot metadata disables CONTINUE, as original. */}
                return;
            }
            // Older PC builds have no latest-slot record. Migrate the newest
            // valid known save once; do not treat a live unsaved machine as a slot.
            var paths=NativeContinuePaths().Where(File.Exists).OrderByDescending(p=>File.GetLastWriteTimeUtc(p).Ticks/TimeSpan.TicksPerSecond);
            foreach(var path in paths)if(NativeTitleSlotValid(path)){RememberNativeTitleSlot(path);break;}
        }
        void ContinueNativeTitle(){if(nativeTitleContinueAvailable&&NativeTitleSlotValid(nativeTitleContinuePath))LoadFrom(nativeTitleContinuePath);else{RefreshNativeTitleContinue();BuildNativeTitleButtons();}}
    }
}
