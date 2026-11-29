using System;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  void AuditNativeChoiceHistoryPersistence()
  {
   if(SaveRoot==Application.persistentDataPath)throw new InvalidOperationException("Choice-history audit requires isolated saves");
   var savedMachine=machine;var savedGallery=galleryProgress;var savedBank=nativeGlobalWork;var savedOwner=nativeGlobalWorkOwner;var savedObserved=nativeGlobalWorkObservedMachine;long savedRevision=nativeGlobalWorkObservedRevision,savedChoiceRevision=nativeGlobalChoiceObservedRevision;
   byte[] savedFile=File.Exists(GalleryPath)?File.ReadAllBytes(GalleryPath):null;
   var pack=new Chapter{format=1,entryScene=0,media=Array.Empty<Media>(),lines=Array.Empty<Line>(),scenes=new[]{new Scene{id=0,name="choice-history-player-audit",commands=new[]{new Command{op="ZZ",args=new[]{"START"}},new Command{op="SELR",args=new[]{"0","first"}},new Command{op="SELR",args=new[]{"1","second"}},new Command{op="SELD",args=new[]{"_D000","57"}}}}}};
   void Present(StoryMachine vm){vm.Step();vm.Step();vm.Step();}
   try
   {
    galleryProgress=new GalleryProgress();nativeGlobalWork=null;nativeGlobalWorkOwner=null;machine=new StoryMachine(pack);ApplyNativeGlobalProgress(machine);Present(machine);
    UiCheck("SELD records original special-node512 before a choice is selected",machine.State.globalEnteredNodeFlags.Contains(512)&&machine.State.globalCompletedNodeFlags.Contains(512)&&machine.ExportNativeChoiceHistory()[57]==0&&!machine.State.nativeChoiceWasRead);
    machine.Choose(1);PreserveNativeGlobalProgress();var disk=JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath));
    UiCheck("Choice result persists original 280-byte history separate from G",disk.nativeChoiceHistory.Length==280&&disk.nativeChoiceHistory[57]==2&&disk.nativeGlobalWork.Length==500);
    var oldSlot=new StoryMachine(pack);ApplyNativeGlobalProgress(oldSlot);Present(oldSlot);
    UiCheck("Old slot and NEW GAME both inherit chosen history and read-speed latch",oldSlot.State.nativeChoiceWasRead&&oldSlot.ExportNativeChoiceHistory()[57]==2&&oldSlot.State.globalSecondaryFlags.Contains(865));
    machine=oldSlot;long beforeChoice=machine.NativeChoiceHistoryRevision;machine.Choose(0);bool dirty=CaptureNativeGlobalProgress(machine,true);if(dirty)StoreGalleryProgress();disk=JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath));
    UiCheck("Choice history dirty revision reaches incremental profile capture",machine.NativeChoiceHistoryRevision==beforeChoice+1&&dirty);
    UiCheck("Later choice OR-merges both original result-slot bits",disk.nativeChoiceHistory[57]==3);
    galleryProgress=disk;nativeGlobalWork=null;nativeGlobalWorkOwner=null;var restart=new StoryMachine(pack);ApplyNativeGlobalProgress(restart);Present(restart);
    UiCheck("Fresh process profile restores original choice history",restart.State.nativeChoiceWasRead&&restart.ExportNativeChoiceHistory()[57]==3);
    var candidate=new StoryMachine(pack);candidate.Restore(NativeAutoScanCopy(restart.State));var extra=new byte[280];extra[82]=4;candidate.ImportNativeChoiceHistory(extra);
    UiCheck("Candidate history array is isolated from live machine and gallery",restart.ExportNativeChoiceHistory()[82]==0&&galleryProgress.nativeChoiceHistory[82]==0);
    var staged=NativeAutoScanCopy(galleryProgress);var plan=new NativeAutoScanPlan{candidate=candidate,progress=NativeMessageReadProgress.Empty(StoryMachine.Fingerprint(chapter)),result=new NativeAutoSceneScanResult()};MergeNativeAutoScanGallery(staged,plan);
    UiCheck("Scan history staging updates only the isolated gallery copy",staged.nativeChoiceHistory[57]==3&&staged.nativeChoiceHistory[82]==4&&galleryProgress.nativeChoiceHistory[82]==0);
    StoreNativeAutoScanGallery(staged);CommitNativeAutoScanGlobalWork(candidate,staged);var committed=JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath));
    UiCheck("Successful scan commit persists the staged choice-byte history",committed.nativeChoiceHistory[82]==4&&candidate.ExportNativeChoiceHistory()[82]==4);
    var blank=new GalleryProgress();galleryProgress=blank;nativeGlobalWork=null;nativeGlobalWorkOwner=null;var legacy=new StoryMachine(pack);ApplyNativeGlobalProgress(legacy);
    UiCheck("Legacy profile without choice bytes starts empty rather than inferring reads",legacy.ExportNativeChoiceHistory().All(x=>x==0)&&galleryProgress.nativeChoiceHistory.Length==280);
   }
   finally
   {
    machine=savedMachine;galleryProgress=savedGallery;nativeGlobalWork=savedBank;nativeGlobalWorkOwner=savedOwner;nativeGlobalWorkObservedMachine=savedObserved;nativeGlobalWorkObservedRevision=savedRevision;nativeGlobalChoiceObservedRevision=savedChoiceRevision;
    if(savedFile==null){if(File.Exists(GalleryPath))File.Delete(GalleryPath);}else File.WriteAllBytes(GalleryPath,savedFile);
   }
  }
 }
}
