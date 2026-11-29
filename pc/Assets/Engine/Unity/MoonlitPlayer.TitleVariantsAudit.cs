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
        IEnumerator AuditNativeTitleVariants(Action<string,bool> check)
        {
            if(SaveRoot==Application.persistentDataPath)throw new InvalidOperationException("Title audit requires isolated saves");
            StopExecution();StopTitleMovie();
            var savedMachine=machine;var savedGallery=galleryProgress;var savedBank=nativeGlobalWork;var savedOwner=nativeGlobalWorkOwner;
            var savedObserved=nativeGlobalWorkObservedMachine;long savedRevision=nativeGlobalWorkObservedRevision,savedChoiceRevision=nativeGlobalChoiceObservedRevision;
            bool savedInitialized=nativeTitleInitialized;var savedVariant=nativeTitleVariant;var savedFixture=titleSavedFixture;
            var files=new Dictionary<string,byte[]>();foreach(var path in new[]{GalleryPath,NativeTitleResumePath,SlotPath(1),SlotPath(1)+".preview.json",SavePath,SavePath+".preview.json"})files[path]=File.Exists(path)?File.ReadAllBytes(path):null;
            void Fixture(int stage,params int[] entered)
            {
                machine=null;galleryProgress=new GalleryProgress{progressFormat=2,nativeGlobalWorkFormat=1,nativeGlobalWork=new int[NativeGlobalWork.PersistentWords]};galleryProgress.nativeGlobalWork[2]=stage;galleryProgress.entered.AddRange(entered);nativeGlobalWork=null;nativeGlobalWorkOwner=null;ResetNativeTitleInitialization();
            }
            try
            {
                titleSavedFixture=null;
                foreach(int stage in new[]{0,1,3,5})
                {
                    StopTitleMovie();Fixture(stage);ShowTitle();
                    var expected=new NativeTitleVariant(stage);
                    check("Title stage "+stage+" selects original movie and music",nativeTitleVariant.movie==expected.movie&&nativeTitleVariant.bgm==expected.bgm&&GameFiles.Exists(NativeTitleMoviePath)&&resources.Has("BGM:"+expected.bgm));
                    float deadline=Time.realtimeSinceStartup+25;
                    while(!TitlePresentationReady&&Time.realtimeSinceStartup<deadline)yield return null;
                    check("Title stage "+stage+" decodes original8s first frame",titleVideo.isPrepared&&!titleMovieFailed&&titleVideo.url==GameFiles.ResolvedPathIfCached(NativeTitleMoviePath)&&titleVideo.time>=8&&titleVideo.time<10);
                    titleVideo.Pause();
                    check("Title stage "+stage+" actual selected AudioClip plays",NativeTitleMusicPlaying&&titleMusic.clip.name=="BGM:"+expected.bgm);
                    check("Title stage "+stage+" original static background matches resource312",titleBackground.Find("Original moon background").GetComponent<RawImage>().texture==originalUi.Texture("title/"+expected.background.ToString("00")));
                }
                StopTitleMovie();Fixture(0,560,383,562);EnsureNativeTitleVariant();check("All cleared routes advance only one title stage",nativeTitleVariant.stage==1&&galleryProgress.nativeGlobalWork[2]==1);
                EnsureNativeTitleVariant();EnsureNativeTitleVariant();check("Menu redraw and reentry do not advance persistent stage",nativeTitleVariant.stage==1&&galleryProgress.nativeGlobalWork[2]==1);
                ResetNativeTitleInitialization();EnsureNativeTitleVariant();check("Next true title initialization advances stage1 to3",nativeTitleVariant.stage==3);
                ResetNativeTitleInitialization();EnsureNativeTitleVariant();check("Following true title initialization advances stage3 to5",nativeTitleVariant.stage==5&&nativeTitleVariant.bgm==72);
                var disk=JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath));check("Title stage update persists in system G002",disk.nativeGlobalWork[2]==5);
                // Execute the actual pack commands at their original PCs. This
                // isolates title progression, without pretending to replay a route.
                Fixture(0);
                int[] titleNodes={560,383,562},titleStages={1,3,5};
                for(int i=0;i<titleNodes.Length;i++)
                {
                    int node=titleNodes[i];
                    var source=chapter.scenes.Single(s=>s.commands.Any(c=>c.op=="RDST"&&c.args.Length>0&&c.args[0]==node.ToString()));
                    int pc=Array.FindIndex(source.commands,c=>c.op=="RDST"&&c.args.Length>0&&c.args[0]==node.ToString());
                    machine=new StoryMachine(chapter,source.id);ApplyNativeGlobalProgress(machine);machine.State.pc=pc;
                    var enteredEvent=machine.Step();ObserveNativeGalleryProgress(enteredEvent);
                    disk=JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath));
                    check("Original RDST "+node+" persists entered state before title initialization",enteredEvent.command==source.commands[pc]&&machine.State.globalEnteredNodeFlags.Contains(node)&&disk.entered.Contains(node)&&disk.nativeGlobalWork[2]==(i==0?0:titleStages[i-1]));
                    machine=null;galleryProgress=null;nativeGlobalWork=null;nativeGlobalWorkOwner=null;ResetNativeTitleInitialization();
                    EnsureNativeTitleVariant();
                    check("Reloaded actual RDST "+node+" selects title stage "+titleStages[i],nativeTitleVariant.stage==titleStages[i]&&nativeTitleVariant.movie==i+1&&nativeTitleVariant.bgm==(i==2?72:2));
                    disk=JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath));
                    check("Reloaded actual RDST "+node+" writes selected stage back to disk",disk.entered.Contains(node)&&disk.nativeGlobalWork[2]==titleStages[i]);
                }
                var oldTitleSlot=new StoryMachine(chapter);
                oldTitleSlot.State.variables.Add(new Variable{name="G002",value=0});oldTitleSlot.Restore(oldTitleSlot.State);
                ApplyNativeGlobalProgress(oldTitleSlot);machine=oldTitleSlot;ResetNativeTitleInitialization();EnsureNativeTitleVariant();
                check("Old story slot cannot roll back persisted title stage or entered nodes",machine.Get("G002")==5&&nativeTitleVariant.stage==5&&titleNodes.All(machine.State.globalEnteredNodeFlags.Contains)&&JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath)).nativeGlobalWork[2]==5);
                foreach(var path in new[]{NativeTitleResumePath,SavePath,SlotPath(1)})if(File.Exists(path))File.Delete(path);
                machine=new StoryMachine(chapter);RefreshNativeTitleContinue();check("Unsaved live story is not native CONTINUE metadata",!NativeTitleHasSave);
                NativeSaveSlotStore.Write(SavePath,machine.State,null,"");RememberNativeTitleSlot(SavePath);RefreshNativeTitleContinue();check("Valid quick-only save cannot enable CONTINUE",!NativeTitleHasSave&&!File.Exists(NativeTitleResumePath)&&NativeTitleSlotValid(SavePath));
                NativeSaveSlotStore.Write(SlotPath(1),machine.State,null,"");RememberNativeTitleSlot(SlotPath(1));RefreshNativeTitleContinue();check("Numbered saved slot enables CONTINUE and its actual destination",NativeTitleHasSave&&nativeTitleContinuePath==SlotPath(1));
                string manualRecord=File.ReadAllText(NativeTitleResumePath);NativeSaveSlotStore.Write(SavePath,machine.State,null,"");RememberNativeTitleSlot(SavePath);RefreshNativeTitleContinue();check("Newer quicksave cannot replace manual CONTINUE destination",NativeTitleHasSave&&nativeTitleContinuePath==SlotPath(1)&&File.ReadAllText(NativeTitleResumePath)==manualRecord);
                File.WriteAllText(NativeTitleResumePath,"{\"format\":1,\"file\":\"../outside.json\"}");RefreshNativeTitleContinue();check("Invalid last-slot metadata cannot escape save root",!NativeTitleHasSave);
                RememberNativeTitleSlot(SlotPath(1));File.WriteAllText(SlotPath(1),"broken");RefreshNativeTitleContinue();check("Corrupt latest slot disables CONTINUE",!NativeTitleHasSave);
                File.Delete(NativeTitleResumePath);File.WriteAllText(SavePath,"broken");RefreshNativeTitleContinue();check("Legacy corrupt quicksave is not valid CONTINUE",!NativeTitleHasSave);
            }
            finally
            {
                StopTitleMovie();machine=savedMachine;galleryProgress=savedGallery;nativeGlobalWork=savedBank;nativeGlobalWorkOwner=savedOwner;nativeGlobalWorkObservedMachine=savedObserved;nativeGlobalWorkObservedRevision=savedRevision;nativeGlobalChoiceObservedRevision=savedChoiceRevision;
                nativeTitleInitialized=savedInitialized;nativeTitleVariant=savedVariant;titleSavedFixture=savedFixture;
                foreach(var file in files){if(file.Value==null){if(File.Exists(file.Key))File.Delete(file.Key);}else File.WriteAllBytes(file.Key,file.Value);}
                RefreshNativeTitleContinue();
            }
        }
    }
}
