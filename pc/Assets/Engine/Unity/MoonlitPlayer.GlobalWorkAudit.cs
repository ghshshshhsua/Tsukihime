using System;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        void AuditNativeGlobalWorkPersistence()
        {
            if(SaveRoot==Application.persistentDataPath)throw new InvalidOperationException("Global-work audit requires isolated saves");
            var savedMachine=machine;var savedGallery=galleryProgress;var savedBank=nativeGlobalWork;var savedOwner=nativeGlobalWorkOwner;
            var savedObserved=nativeGlobalWorkObservedMachine;long savedRevision=nativeGlobalWorkObservedRevision,savedChoiceRevision=nativeGlobalChoiceObservedRevision;
            byte[] savedFile=File.Exists(GalleryPath)?File.ReadAllBytes(GalleryPath):null;
            var pack=new Chapter{format=1,entryScene=1,media=Array.Empty<Media>(),lines=Array.Empty<Line>(),scenes=new[]{new Scene{id=1,name="global-work-player-audit",commands=new[]{new Command{op="ZZ",args=new[]{"START"}},new Command{op="WKST",args=new[]{"G012","eq","0"}},new Command{op="END_",args=Array.Empty<string>()}}}}};
            StoryMachine Seed(int global,int local)
            {
                var vm=new StoryMachine(pack);vm.State.variables.Add(new Variable{name="G012",value=global});vm.State.variables.Add(new Variable{name="G1999",value=14});vm.State.variables.Add(new Variable{name="F012",value=local});vm.Restore(vm.State);return vm;
            }
            try
            {
                galleryProgress=new GalleryProgress();nativeGlobalWork=null;nativeGlobalWorkOwner=null;
                machine=Seed(1,7);machine.State.globalEnteredNodeFlags.Add(100);machine.State.globalCompletedNodeFlags.Add(101);machine.State.globalSecondaryFlags.Add(102);PreserveNativeGlobalProgress();
                var disk=JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath));
                UiCheck("Global G legacy migration writes500 native words",disk.nativeGlobalWorkFormat==1&&disk.nativeGlobalWork.Length==500&&disk.nativeGlobalWork[12]==1);
                var old=Seed(0,3);old.State.readNodeFlags.Add(2);old.State.secondaryNodeFlags.Add(4);ApplyNativeGlobalProgress(old);
                UiCheck("Global G old slot keeps current lock and local F",old.Get("G012")==1&&old.Get("G1999")==14&&old.Get("F012")==3);
                UiCheck("Global read banks survive old slot without altering local flags",old.State.globalEnteredNodeFlags.Contains(100)&&old.State.globalCompletedNodeFlags.Contains(101)&&old.State.globalSecondaryFlags.Contains(102)&&old.State.readNodeFlags.SequenceEqual(new[]{2})&&old.State.secondaryNodeFlags.SequenceEqual(new[]{4}));
                var snapshot=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(old.State));machine=old;long revision=machine.NativeGlobalWorkRevision;var ev=machine.Step();ObserveNativeGalleryProgress(ev);
                UiCheck("Global G actual WK clear increments dirty revision",machine.NativeGlobalWorkRevision==revision+1&&galleryProgress.nativeGlobalWork[12]==0);
                machine.Restore(snapshot);ApplyNativeGlobalProgress(machine);
                UiCheck("Global G rollback cannot resurrect explicitly cleared lock",machine.Get("G012")==0&&machine.Get("F012")==3);
                var fresh=new StoryMachine(pack);ApplyNativeGlobalProgress(fresh);
                UiCheck("Global G new machine inherits session bank and no local F",fresh.Get("G1999")==14&&fresh.Get("F012")==0&&fresh.State.globalCompletedNodeFlags.Contains(101));
                galleryProgress=JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath));nativeGlobalWork=null;nativeGlobalWorkOwner=null;var restart=Seed(33,9);ApplyNativeGlobalProgress(restart);
                UiCheck("Global G restart loads persistent zero but excludes session-only words",restart.Get("G012")==0&&restart.Get("G1999")==0&&restart.Get("F012")==9);
            }
            finally
            {
                machine=savedMachine;galleryProgress=savedGallery;nativeGlobalWork=savedBank;nativeGlobalWorkOwner=savedOwner;nativeGlobalWorkObservedMachine=savedObserved;nativeGlobalWorkObservedRevision=savedRevision;nativeGlobalChoiceObservedRevision=savedChoiceRevision;
                if(savedFile==null){if(File.Exists(GalleryPath))File.Delete(GalleryPath);}else File.WriteAllBytes(GalleryPath,savedFile);
            }
        }
    }
}
