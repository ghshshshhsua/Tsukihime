using System;
using System.Collections;
using System.IO;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  // Ten production Run/storage/bookmark checks. Run only in isolated SaveRoot.
  IEnumerator AuditNativeMessageReadProgress()
  {
   if(!audit.isolatedSaveDataChecked)throw new InvalidOperationException("Native read audit requires isolated saves");
   var priorChapter=chapter;var priorMachine=machine;LoadGalleryProgress();string priorProgress=JsonUtility.ToJson(galleryProgress);
   var priorSettings=(byte[])settings.values.Clone();bool priorBusy=busy,priorMenu=menuOpen,priorInput=pcInputAuditRunning;string path=Path.Combine(SaveRoot,"native-message-read-audit.json");
   StopExecution();StopTitleMovie();pcInputAuditRunning=true;menuOpen=false;busy=false;titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);SetTextHidden(false);
   try
   {
    chapter=new Chapter{format=1,nativeSceneIds=true,entryScene=300,media=Array.Empty<Media>(),lines=new[]{new Line{id=1,ja="同じ本文を異なる原ソースで確認する。"}},scenes=new[]{new Scene{id=300,name="native-read-audit",sha256="native-read-audit-v1",commands=new[]{
     new Command{op="ZZ",source="ZZ00101",args=new[]{"START"}},
     new Command{op="ZM",source="ZM02201",args=new[]{"$000001"}},
     new Command{op="ZM",source="ZM02301",args=new[]{"$000001"}},
     new Command{op="ZZ",source="ZZ02401",args=new[]{"READ_LABEL"}},
     new Command{op="ZY",source="ZY02500",args=new[]{"READ_SECONDARY"}},
     new Command{op="ZM",source="ZM02201",args=new[]{"$000001"}},
     new Command{op="END_",source="END_",args=Array.Empty<string>()}
    }}}};
    galleryProgress=new GalleryProgress{progressFormat=2};galleryProgress.lines.Add(1);StoreGalleryProgress();
    PutSetting(14,60);PutSetting(16,15);PutSetting(30,1);settings.values[90]=settings.values[91]=0;
    machine=new StoryMachine(chapter);currentLineWasRead=true;ObserveNativeMessageReadProgress(RuntimeEvent.Of(EventKind.Dialogue,new Command{op="ZM",source="ZM-invalid",args=new[]{"$000001"}}));bool malformedUnread=!currentLineWasRead;
    stage.BeginTransition(machine.State,0);execution=StartCoroutine(Run());yield return WaitNativeReadAuditLine(34);
    AuditCheckResult("Native source first entry ignores legacy resource read",malformedUnread&&!currentLineWasRead&&!CanSkipCurrentText&&Mathf.Approximately(textRate,1000f/60),"ZM02201 and malformed source, legacy resource1 already read");
    CompleteTextReveal();EnsureNativeMessageReadProgress();
    AuditCheckResult("Reveal completion does not promote native source",galleryProgress.nativeMessageRead.maxPart[34]==0,"native promotion waits for next Z dispatch");
    Advance();yield return WaitNativeReadAuditLine(35);
    AuditCheckResult("Next Z dispatch promotes previous maximum",galleryProgress.nativeMessageRead.maxPart[34]==1,"Run ZM02301 promotes022/01");
    AuditCheckResult("Same resource at another source remains unread",!currentLineWasRead&&!CanSkipCurrentText&&galleryProgress.nativeMessageRead.maxPart[35]==0,"resource1 reused at023/01");
    SaveTo(path);if(!File.Exists(path))throw new InvalidOperationException("Actual SaveTo did not write native read audit slot");
    CompleteTextReveal();Advance();yield return WaitNativeReadAuditLine(34);
    AuditCheckResult("ZZ and ZY dispatch both promote native cursor",galleryProgress.nativeMessageRead.maxPart[35]==1&&galleryProgress.nativeMessageRead.maxPart[36]==1&&currentLineWasRead,"Run crossesZZ02401 andZY02500 beforeZM02201");
    StoreGalleryProgress();galleryProgress=null;EnsureNativeMessageReadProgress();
    AuditCheckResult("Native read progress persists4020 bytes",galleryProgress.nativeMessageRead.maxPart.Length==4020&&galleryProgress.nativeMessageRead.maxPart[34]==1&&galleryProgress.nativeMessageRead.maxPart[35]==1&&galleryProgress.nativeMessageRead.maxPart[36]==1,"actual GalleryPath JSON reload");
    LoadFrom(path);yield return WaitNativeReadAuditLine(35);
    var cursor=machine.State.nativeReadCursor;
    AuditCheckResult("Actual SaveTo LoadFrom restores source cursor",cursor!=null&&cursor.valid&&cursor.group==35&&cursor.part==1&&cursor.sourceFingerprint==StoryMachine.Fingerprint(chapter),"saved RuntimeState source cursor");
    AuditCheckResult("Bookmark load preserves global read maxima",galleryProgress.nativeMessageRead.maxPart[34]==1&&galleryProgress.nativeMessageRead.maxPart[35]==1&&galleryProgress.nativeMessageRead.maxPart[36]==1,"older slot does not erase later reads");
    bool restoredRead=currentLineWasRead&&CanSkipCurrentText&&Mathf.Approximately(textRate,1000f/15);
    bool guarded=true;
    foreach(string identity in new string[]{null,"foreign-source"})
    {
     machine.State.nativeReadCursor=new NativeMessageReadCursor{valid=true,sourceFingerprint=identity,group=222,part=255};
     ObserveNativeMessageReadProgress(RuntimeEvent.Of(EventKind.Continue,new Command{op="ZZ",source="ZZ02601",args=new[]{"GUARD"}}));guarded&=galleryProgress.nativeMessageRead.maxPart[222]==0&&machine.State.nativeReadCursor.sourceFingerprint==StoryMachine.Fingerprint(chapter);
    }
    AuditCheckResult("Legacy and foreign bookmark cursor cannot grant reads",guarded,"missing/wrong cursor identity safely rebinds without promote");
    AuditCheckResult("Production restored read snapshot drives skip and speed",restoredRead,"LoadFrom Rebuild uses native global getter for read speed15 and read-only skip");
   }
   finally
   {
    StopExecution();chapter=priorChapter;machine=priorMachine;galleryProgress=JsonUtility.FromJson<GalleryProgress>(priorProgress);settings.values=priorSettings;StoreGalleryProgress();pcInputAuditRunning=priorInput;menuOpen=priorMenu;busy=priorBusy;
    if(machine!=null)stage.BeginTransition(machine.State,0);
   }
  }
  IEnumerator WaitNativeReadAuditLine(int group)
  {
   float deadline=Time.realtimeSinceStartup+15;
   while(busy||machine==null||!machine.State.awaitingLine||machine.State.nativeReadCursor==null||machine.State.nativeReadCursor.group!=group)
   {if(Time.realtimeSinceStartup>=deadline)throw new TimeoutException("Native read production Run/LoadFrom did not reach group"+group);yield return null;}
  }
 }
}
