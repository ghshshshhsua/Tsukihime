using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        void StoreGalleryProgress()=>WriteGalleryProgress(galleryProgress,GalleryPath);
        void WriteGalleryProgress(GalleryProgress progress,string path)=>MeasureMovieEnd("gallery.StoreGalleryProgress",()=>{Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,JsonUtility.ToJson(progress,true));});
        void ObserveNativeGalleryProgress(RuntimeEvent ev)
        {
            ObserveNativeCgRegistrations();
            LoadGalleryProgress();bool changed=CaptureNativeGlobalProgress(machine,true);var c=ev.command;
            if(c!=null&&c.args.Length>0&&int.TryParse(c.args[0],out int id))
            {
                if(c.op=="RDST"&&id>=0&&id<576&&!galleryProgress.entered.Contains(id)){galleryProgress.entered.Add(id);changed=true;}
                if(c.op=="RDED"&&ev.nativeNodeCompleted&&!galleryProgress.nodes.Contains(id)){galleryProgress.nodes.Add(id);if(!galleryProgress.completed.Contains(id))galleryProgress.completed.Add(id);changed=true;}
            }
            if(machine!=null)
            {
                foreach(int flag in machine.State.globalSecondaryFlags)if(!galleryProgress.secondaryNodes.Contains(flag)){galleryProgress.secondaryNodes.Add(flag);changed=true;}
                foreach(int enteredId in machine.State.globalEnteredNodeFlags)if(!galleryProgress.entered.Contains(enteredId)){galleryProgress.entered.Add(enteredId);changed=true;}
                foreach(int completedId in machine.State.globalCompletedNodeFlags)if(!galleryProgress.nodes.Contains(completedId)){galleryProgress.nodes.Add(completedId);changed=true;}
            }
            // Resource-id reveal history is retained separately for compatibility;
            // native read maxima are maintained by ObserveNativeMessageReadProgress.
            if(changed)StoreGalleryProgress();
        }
        bool GalleryEndingAvailable(NativeEndingEntry entry)=>entry.index==24?Enumerable.Range(533,24).All(galleryProgress.nodes.Contains):galleryProgress.entered.Contains(entry.node);
        void BuildNativeEndingPage()
        {
            GallerySprite(0x337498,galleryPage);
            foreach(var entry in nativeUi.Data.endingEntries)
            {
                var e=entry;bool unlocked=GalleryEndingAvailable(e);int i=e.index;
                if(i==24){if(unlocked){var reward=NativeButton(418,galleryPage,1700,892,()=>ReplayNativeEnding(e));reward.Interactable=chapter.scenes.Any(s=>s.id==e.scene);reward.Refresh();}continue;}
                if(i<3)
                {
                    Art("Original ending card "+i,galleryPage,"gallery/"+(unlocked?20+i:23).ToString("00"),new Vector2(416+480*i,-120),new Vector2(432,544));
                    if(unlocked){var button=NativeButton(394+i,galleryPage,720+480*i,128,()=>ReplayNativeEnding(e));button.Interactable=chapter.scenes.Any(s=>s.id==e.scene);button.Refresh();}
                }
                else
                {
                    int cell=i-3;float x=384+180*(cell%8),y=680+96*(cell/8);var art=Art("Original bad ending "+cell,galleryPage,"gallery/17",new Vector2(x,-y),new Vector2(180,88));art.uvRect=new Rect((8+180*(cell%8))/1472f,1-(8+96*(cell/8)+(unlocked?288:0)+88)/584f,180/1472f,88/584f);
                    if(unlocked){var button=NativeButton(397+cell,galleryPage,x,y,()=>ReplayNativeEnding(e));button.Interactable=chapter.scenes.Any(s=>s.id==e.scene);button.Refresh();}
                }
            }
        }
        void ReplayNativeEnding(NativeEndingEntry entry)
        {
            if(!GalleryEndingAvailable(entry)||!chapter.scenes.Any(s=>s.id==entry.scene))return;
            // Original ea4c uses the source confirmation mapped through 9a860,
            // then 5040 launches the table's script entry with runtime replay set.
            ConfirmNativeAction(entry.message,()=>StartNativeEndingReplay(entry));
        }
        void StartNativeEndingReplay(NativeEndingEntry entry)
        {
            PreserveNativeGlobalProgress();
            var candidate=new StoryMachine(chapter,entry.scene,language);
            if(machine!=null)
            {
                candidate.State.variables=machine.State.variables.Select(v=>new Variable{name=v.name,value=v.value}).ToList();
                candidate.State.readNodeFlags=machine.State.readNodeFlags.ToList();candidate.State.secondaryNodeFlags=machine.State.secondaryNodeFlags.ToList();
            }
            candidate.State.globalEnteredNodeFlags=galleryProgress.entered.ToList();candidate.State.globalCompletedNodeFlags=galleryProgress.nodes.ToList();candidate.State.globalSecondaryFlags=galleryProgress.secondaryNodes.ToList();candidate.State.nodeReplay=true;candidate.Restore(candidate.State);ApplyNativeGlobalProgress(candidate);
            flowReplayReturn=machine==null?null:JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State));
            flowReplayNativeHistory=CopyNativeHistoryWithAutoSave();flowReplayHistory=history.ToList();flowReplayCheckpoints=sceneCheckpoints.ToList();
            flowReplayTitle=galleryReturnToTitle;flowReplayActive=true;flowReplayReturning=false;flowReplayReturnTab=4;flowReplayNode=entry.node;
            StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();StopGalleryMusic();machine=candidate;
            auto=nativeSkip=sceneJumping=false;sceneCheckpoints.Clear();ClearNativeHistory();history.Clear();
            menuOpen=false;menu.gameObject.SetActive(false);titleRoot.gameObject.SetActive(false);choiceRoot.gameObject.SetActive(false);ruby.SetText("");SetTextHidden(false);stage.BeginTransition(machine.State,0);execution=StartCoroutine(Run());
        }
    }
}

