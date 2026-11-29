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
  sealed class NativeAutoScanPlan
  {
   public StoryMachine candidate;public NativeMessageReadProgress progress;public NativeMessageReadCursor cursor;
   public NativeAutoSceneScanResult result;public string originalState;
  }
  readonly NativeAutoSceneSkipControl nativeAutoScanControl=new NativeAutoSceneSkipControl();
  readonly NativeNoticeDeviceState nativeNoticeDevice=new NativeNoticeDeviceState();
  readonly NativeScanNoticeState nativeAutoScanNotice=new NativeScanNoticeState();
  readonly NativeAutoScanCoverState nativeAutoScanCover=new NativeAutoScanCoverState();
  StoryMachine nativeAutoScanRequestOwner,nativeAutoScanResumeOwner;RuntimeState nativeAutoScanRequestState;Command nativeAutoScanRequestCommand;RuntimeEvent nativeAutoScanResumeEvent;
  NativeScanNoticeGraphic nativeAutoScanGraphics;Image nativeAutoScanBlack;RectTransform nativeAutoScanOverlay;
  Coroutine nativeAutoScanRoutine;bool nativeAutoScanLoading,nativeAutoScanDialogAccepted,nativeAutoScanAuditManual;
  int nativeAutoScanGeneration,nativeAutoScanFreezeThroughFrame=-2,nativeAutoScanOperationKind;float nativeAutoScanOperationAlpha;
  int nativeAutoScanStageBuilds,nativeAutoScanResumeConsumed,nativeAutoScanCommits,nativeAutoScanBookmarks;
  string nativeAutoScanLastBlocked;NativeAutoSceneScanResult nativeAutoScanLastResult;
  Func<Command,bool> nativeAutoScanSupports=NativeAutoSceneScanScope.SupportsCurrentPackage;
  bool NativeAutoScanPresentationFrozen=>nativeAutoScanLoading||Time.frameCount<=nativeAutoScanFreezeThroughFrame;
  bool NativeAutoScanRequestPending=>nativeAutoScanRequestOwner!=null||nativeAutoScanLoading;
  bool NativeAutoScanHasResumeEvent=>nativeAutoScanResumeEvent!=null&&machine==nativeAutoScanResumeOwner;
  static T NativeAutoScanCopy<T>(T source)=>JsonUtility.FromJson<T>(JsonUtility.ToJson(source));
  void BuildNativeAutomaticScanUi()
  {
   nativeAutoScanOverlay=Rect("Original automatic scan overlay",screen,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
   var rect=Rect("Original scan black cover",nativeAutoScanOverlay,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));nativeAutoScanBlack=rect.gameObject.AddComponent<Image>();nativeAutoScanBlack.color=Color.clear;nativeAutoScanBlack.raycastTarget=false;
   nativeAutoScanGraphics=nativeAutoScanOverlay.gameObject.AddComponent<NativeScanNoticeGraphic>();nativeAutoScanGraphics.Initialize(originalUi);
  }
  bool NativeAutoScanRequestEligible(Command command,out NativeAutoSceneSkipProbe probe,bool allowCurrentTransaction=false)
  {
   probe=default;if(machine==null||command?.op!="RDAS"||machine.State.ended||machine.State.awaitingChoice||NativeStoryMovieActive||sceneJumping||flowReplayActive||machine.State.nodeReplay||galleryProgress==null)return false;
   bool present=command.args!=null&&command.args.Length>0&&!string.IsNullOrEmpty(command.args[0]);int node=-1;
   if(present)try{node=(int)Expression.Evaluate(command.args[0],machine.Get);}catch{return false;}
   bool completed=galleryProgress.completed.Contains(node)||machine.State.globalCompletedNodeFlags.Contains(node);
   probe=NativeAutoSceneSkip.Probe(Setting(94)!=0,completed,node,present,false,nativeAutoScanLoading&&!allowCurrentTransaction,false,nativeAutoScanNotice.phase,nativeAutoScanNotice.progress);
   return probe.decision!=NativeAutoSceneSkipDecision.None;
  }
  bool TryBuildNativeAutoScanPlan(out NativeAutoScanPlan plan,out string blocked)
  {
   plan=null;blocked=null;if(machine==null||chapter==null||nativeAutoScanSupports==null){blocked="Missing source machine/chapter/explicit scan scope";return false;}
   var delayed=machine.State.nativeDelayedAudio;
   if(delayed?.tasks==null||delayed.tasks.Length!=20||delayed.tasks.Any(t=>t==null||t.kind!=0)){blocked="Missing or nonempty original068 audio task slots forbid scan";return false;}
   try
   {
    string fingerprint=StoryMachine.Fingerprint(chapter);var snapshot=NativeAutoScanCopy(machine.State);var candidate=new StoryMachine(chapter);candidate.Restore(snapshot);
    var progress=NativeAutoScanCopy(NativeMessageReadProgress.ValidateOrEmpty(galleryProgress?.nativeMessageRead,fingerprint));var cursor=snapshot.nativeReadCursor?.Copy()??new NativeMessageReadCursor();NativeScanAudioSession audio=null;bool restored=false;
    bool HasAsset(string key)=>chapter.media.Any(m=>m.kind=="audio"&&string.Equals(m.key,key,StringComparison.OrdinalIgnoreCase));
    var options=new NativeAutoSceneScanOptions
    {
     supports=nativeAutoScanSupports,readOnly=Setting(30)!=0,
     enterAudio=s=>audio=NativeScanAudioSession.Enter(s,candidate.Get,HasAsset,s.nativeScanAudioMetadata),
     beforeCommand=(m,c)=>audio.BeforeCommand(m.State,c),afterCommand=(m,c)=>audio.AfterCommand(m.State,c),
     restoreAudio=s=>{audio.Restore(s);restored=true;},
     finalizeAudio=(s,c)=>
     {
      if(!restored)audio.CompleteWithoutRestore(s);
      if(c.op=="END_"||c.op=="RTM_")audio.ClearForSceneEnd(s);else if(c.op=="RTMN")audio.ClearForSceneEnd(s,true);
      if(c.op=="END_"||c.op=="RTM_"||c.op=="RTMN")NativeDelayedAudio.Clear(audio.Metadata,s.nativeDelayedAudio);
      s.nativeScanAudioMetadata=audio.Metadata.Copy();
     },
     restorePresentation=m=>m.RestoreNativeAutoScanPresentation()
    };
    var result=NativeAutoSceneScan.ExecuteCandidate(chapter,candidate,progress,cursor,options);
    if(!result.success){blocked=result.blocked;return false;}
    plan=new NativeAutoScanPlan{candidate=candidate,progress=progress,cursor=cursor,result=result,originalState=JsonUtility.ToJson(machine.State)};return true;
   }
   catch(Exception ex){blocked=ex.GetType().Name+": "+ex.Message;return false;}
  }
  // Run calls this only for the actual, already consumed RDAS event. A failed
  // speculative plan returns false: Run continues normally, never via Fast.
  bool TryRequestNativeAutomaticScan(RuntimeEvent ev)
  {
   if(NativeAutoScanRequestPending||ev?.command?.op!="RDAS"||!NativeAutoScanRequestEligible(ev.command,out var probe))return false;
   if(!TryBuildNativeAutoScanPlan(out _,out string blocked)){nativeAutoScanLastBlocked=blocked;return false;}
   nativeAutoScanRequestOwner=machine;nativeAutoScanRequestState=machine.State;nativeAutoScanRequestCommand=ev.command;nativeAutoScanDialogAccepted=false;nativeAutoScanLastBlocked=null;
   if(probe.decision==NativeAutoSceneSkipDecision.RetryOverlay)NativeScanNotice.Expedite(nativeAutoScanNotice);else nativeAutoScanControl.Begin();return true;
  }
  void ResumeAfterNativeAutoScanRequest()
  {
   nativeAutoScanControl.Cancel();nativeAutoScanRequestOwner=null;nativeAutoScanRequestState=null;nativeAutoScanRequestCommand=null;nativeAutoScanDialogAccepted=false;nativeAutoScanOperationKind=0;nativeAutoScanCover.active=false;nativeAutoScanCover.alpha=0;if(nativeAutoScanBlack!=null)nativeAutoScanBlack.gameObject.SetActive(false);
   if(machine!=null&&!machine.State.ended)execution=StartCoroutine(Run());else busy=false;
  }
  // Once per actual host display callback, independent of elapsed native ticks.
  void TickNativeAutomaticScanRequest()
  {
   if(nativeAutoScanAuditManual||nativeAutoScanLoading||nativeAutoScanRequestOwner==null)return;
   if(machine!=nativeAutoScanRequestOwner||machine.State!=nativeAutoScanRequestState){ResetNativeAutomaticScan();return;}
   if(nativeAutoScanControl.phase==0)
   {
    if(!NativeAutoScanRequestEligible(nativeAutoScanRequestCommand,out var probe)){ResumeAfterNativeAutoScanRequest();return;}
    if(probe.decision==NativeAutoSceneSkipDecision.RetryOverlay){NativeScanNotice.Expedite(nativeAutoScanNotice);return;}
    nativeAutoScanControl.Begin();
   }
   var change=nativeAutoScanControl.Tick(settings.values[96]!=0,ConfirmationOpen,nativeAutoScanDialogAccepted);
   if(change.askConfirmation){ConfirmNativeAction(232,()=>nativeAutoScanDialogAccepted=true);return;}
   if(change.cancelled){ResumeAfterNativeAutoScanRequest();return;}
   if(change.closeMenu){menuOpen=false;menu.gameObject.SetActive(false);}
   if(change.hasCover){NativeAutoScanCover.Request(nativeAutoScanCover,change.coverAlpha);nativeAutoScanOperationKind=4;}
   if(!change.execute)return;
   // Confirmation/countdown may have changed variables, clocks, settings or
   // global read maxima: discard the first plan and calculate from live state.
   string blocked=null;NativeAutoScanPlan plan=null;
   if(!NativeAutoScanRequestEligible(nativeAutoScanRequestCommand,out var latest)||latest.decision!=NativeAutoSceneSkipDecision.Request||!TryBuildNativeAutoScanPlan(out plan,out blocked))
   {nativeAutoScanLastBlocked=blocked??"RDAS eligibility changed before execution";ResumeAfterNativeAutoScanRequest();return;}
   nativeAutoScanRoutine=StartCoroutine(ApplyNativeAutoScanPlan(plan));
  }
  bool TryTakeNativeAutoScanResume(out RuntimeEvent ev)
  {
   ev=null;if(!NativeAutoScanHasResumeEvent)return false;ev=nativeAutoScanResumeEvent;nativeAutoScanResumeEvent=null;nativeAutoScanResumeOwner=null;nativeAutoScanResumeConsumed++;return true;
  }
  void MergeNativeAutoScanGallery(GalleryProgress target,NativeAutoScanPlan plan)
  {
   target.nativeGlobalWorkFormat=1;target.nativeGlobalWork=NativeGlobalWork.Persistent(plan.candidate.ExportNativeGlobalWork());
   if(target.nativeChoiceHistory==null||target.nativeChoiceHistory.Length!=NativeChoiceHistory.Length)target.nativeChoiceHistory=new byte[NativeChoiceHistory.Length];
   NativeChoiceHistory.Merge(target.nativeChoiceHistory,plan.candidate.State.nativeChoiceHistory);
   MergeNativeCgRegistrations(target,plan.candidate.PendingNativeCgRegistrations());
   string fingerprint=StoryMachine.Fingerprint(chapter);target.nativeMessageRead=NativeMessageReadProgress.ValidateOrEmpty(target.nativeMessageRead,fingerprint);target.nativeMessageRead.Merge(plan.progress);
   foreach(var ev in plan.result.events)
   {
    var c=ev.command;if(c==null||c.args.Length==0||!int.TryParse(c.args[0],out int id))continue;
    if(c.op=="RDST"&&(uint)id<576&&!target.entered.Contains(id))target.entered.Add(id);
    if(c.op=="RDED"&&ev.nativeNodeCompleted){if(!target.nodes.Contains(id))target.nodes.Add(id);if(!target.completed.Contains(id))target.completed.Add(id);}
   }
   foreach(int id in plan.candidate.State.globalEnteredNodeFlags)if(!target.entered.Contains(id))target.entered.Add(id);
   foreach(int id in plan.candidate.State.globalCompletedNodeFlags){if(!target.nodes.Contains(id))target.nodes.Add(id);if(!target.completed.Contains(id))target.completed.Add(id);}
   foreach(int id in plan.candidate.State.globalSecondaryFlags)if(!target.secondaryNodes.Contains(id))target.secondaryNodes.Add(id);
  }
  void StoreNativeAutoScanGallery(GalleryProgress target)
  {
   Directory.CreateDirectory(SaveRoot);string temporary=GalleryPath+".native-scan-"+Guid.NewGuid().ToString("N")+".tmp";
   try{File.WriteAllText(temporary,JsonUtility.ToJson(target,true));if(File.Exists(GalleryPath))File.Replace(temporary,GalleryPath,null);else File.Move(temporary,GalleryPath);}finally{if(File.Exists(temporary))File.Delete(temporary);}
  }
  IEnumerator NativeAutoScanLoadAudio(StoryMachine candidate,Action<string> error)
  {
   foreach(string key in candidate.State.audio.Select(a=>a.asset).Where(k=>!string.IsNullOrEmpty(k)).Distinct().ToArray())
   {
    IEnumerator loader=null;string failure=null;try{if(!resources.Has(key))throw new FileNotFoundException("Scan audio asset absent: "+key);loader=resources.Audio(key,clip=>{if(clip==null)failure="Null scan audio asset: "+key;});}catch(Exception ex){failure=ex.Message;}
    if(failure!=null){error(failure);yield break;}
    try
    {
     while(true){bool more=false;object current=null;try{more=loader.MoveNext();if(more)current=loader.Current;}catch(Exception ex){failure=ex.Message;}if(!more||failure!=null)break;yield return current;}
    }
    finally{(loader as IDisposable)?.Dispose();}
    if(failure!=null){error(failure);yield break;}
   }
  }
  IEnumerator ApplyNativeAutoScanPlan(NativeAutoScanPlan plan)
  {
   var owner=machine;var ownerState=owner.State;int generation=++nativeAutoScanGeneration;nativeAutoScanLoading=true;busy=true;CaptureAudioPositions();string ownerSignature=JsonUtility.ToJson(ownerState);StopNativeAudioPlayback();string failure=null;bool applied=false,stageChanged=false;
   try
   {
    // These host loads can yield, but the source scan itself already completed
    // synchronously on clones. No stage/read/cursor change is committed yet.
    try{foreach(string key in plan.candidate.State.visibleLayers.Select(l=>l.asset).Where(k=>!string.IsNullOrEmpty(k)&&k!="BLACK"&&k!="WHITE").Distinct())resources.Image(key);}catch(Exception ex){failure=ex.Message;}
    if(failure==null)yield return NativeAutoScanLoadAudio(plan.candidate,error=>failure=error);
    if(generation!=nativeAutoScanGeneration||machine!=owner||machine.State!=ownerState)yield break;
    // Sample capture only updates playback positions; compare the remaining
    // live story state by recomputing eligibility and a fresh pure plan.
    if(failure==null&&(!NativeAutoScanRequestEligible(nativeAutoScanRequestCommand,out var eligible,true)||eligible.decision!=NativeAutoSceneSkipDecision.Request||JsonUtility.ToJson(ownerState)!=ownerSignature))failure="RDAS eligibility or story state changed during preload";
    if(failure==null)
    {
     var updated=NativeAutoScanCopy(galleryProgress);MergeNativeAutoScanGallery(updated,plan);
     try{stage.BeginTransition(plan.candidate.State,0);stageChanged=true;StoreNativeAutoScanGallery(updated);machine=plan.candidate;galleryProgress=updated;CommitNativeAutoScanGlobalWork(machine,updated);applied=true;nativeAutoScanStageBuilds++;nativeAutoScanCommits++;nativeAutoScanLastResult=plan.result;}
     catch(Exception ex){failure=ex.Message;if(stageChanged)stage.BeginTransition(ownerState,0);}
    }
    if(!applied)
    {
     nativeAutoScanLastBlocked=failure??"Scan was not committed";yield return SyncAudio(null);nativeAutoScanLoading=false;nativeAutoScanFreezeThroughFrame=Time.frameCount+1;ResumeAfterNativeAutoScanRequest();yield break;
    }
    // All final clips are cached, so restore restarts even the same BGM at0.
    // No-restore exits (TOMP) stay silent until their normal event is handled.
    if(plan.result.disposition.restoreAudio)yield return SyncAudio(null);
    RestoreNativeMessageReadSnapshot();
    if(plan.result.disposition.stop==NativeAutoScanStop.Bookmark){CaptureNativeBookmark(plan.result.stopEvent.command);nativeAutoScanBookmarks++;}
    nativeAutoScanResumeEvent=plan.result.stopEvent;nativeAutoScanResumeOwner=machine;
    nativeAutoScanControl.Cancel();nativeAutoScanRequestOwner=null;nativeAutoScanRequestState=null;nativeAutoScanRequestCommand=null;nativeAutoScanDialogAccepted=false;nativeAutoScanOperationKind=0;
    nativeAutoScanLoading=false;nativeAutoScanFreezeThroughFrame=Time.frameCount+1;execution=StartCoroutine(Run());
   }
   finally
   {
    if(generation==nativeAutoScanGeneration){nativeAutoScanLoading=false;nativeAutoScanRoutine=null;if(!applied){nativeAutoScanCover.active=false;nativeAutoScanCover.alpha=0;if(nativeAutoScanBlack!=null)nativeAutoScanBlack.gameObject.SetActive(false);}}
   }
  }
  // Host source input adapter: suppress is originalae05a0, modal isae0650,
  // accelerated isae05b8, skipRequest isae0610. Pass only explicitly mapped
  // normal-game values; mode4 does not imply opaque alpha.
  void TickNativeAutoScanNoticeAndMode(int nativeFrames,bool suppress,bool modal,bool accelerated,bool skipRequest,int displayRate=1,bool reverseActive=false,uint deviceFlags=0)
  {
   if(nativeAutoScanAuditManual||NativeAutoScanPresentationFrozen)return;NativeScanNotice.Tick(nativeAutoScanNotice,nativeFrames,displayRate);
   NativeNoticeDevice.Tick(nativeNoticeDevice,new NativeNoticeDeviceInput(suppress,modal,auto,accelerated,reverseActive,skipRequest,deviceFlags,displayRate,nativeFrames));
   nativeAutoScanOperationAlpha=nativeNoticeDevice.alpha;
   //40ed0 initializes from persistent skip bit1, then overrides for forward/
   //reverse operation. Ordinary auto(bit0) drives alpha but selects no sprite.
   if(nativeAutoScanOperationKind!=4)nativeAutoScanOperationKind=accelerated?2:skipRequest?3:nativeSkip?5:0;
  }
  void DrawNativeAutoScanOverlay()
  {
   if(nativeAutoScanAuditManual||NativeAutoScanPresentationFrozen||nativeAutoScanBlack==null)return;
   var frame=NativeAutoScanCover.DrawAndAdvance(nativeAutoScanCover);nativeAutoScanBlack.color=new Color32(0,0,0,(byte)Mathf.Clamp((int)(frame.alpha*255),0,255));nativeAutoScanBlack.gameObject.SetActive(frame.draw);
   nativeAutoScanGraphics.Present(nativeAutoScanNotice.phase!=0,nativeAutoScanNotice.type,nativeAutoScanNotice.progress,nativeAutoScanOperationKind,nativeAutoScanOperationAlpha);
  }
  void StartNativeAutoScanNotice(int kind)=>NativeScanNotice.Start(nativeAutoScanNotice,kind);
  void ResetNativeAutomaticScan()
  {
   nativeAutoScanGeneration++;if(nativeAutoScanRoutine!=null)StopCoroutine(nativeAutoScanRoutine);nativeAutoScanRoutine=null;nativeAutoScanLoading=false;nativeAutoScanControl.Cancel();nativeAutoScanRequestOwner=nativeAutoScanResumeOwner=null;nativeAutoScanRequestState=null;nativeAutoScanRequestCommand=null;nativeAutoScanResumeEvent=null;nativeAutoScanDialogAccepted=false;nativeAutoScanOperationKind=0;nativeAutoScanOperationAlpha=0;nativeNoticeDevice.alpha=0;nativeNoticeDevice.rotation=0;nativeAutoScanCover.active=false;nativeAutoScanCover.alpha=0;NativeScanNotice.Start(nativeAutoScanNotice,0);nativeAutoScanFreezeThroughFrame=-2;
   if(nativeAutoScanBlack!=null)nativeAutoScanBlack.gameObject.SetActive(false);if(nativeAutoScanGraphics!=null)nativeAutoScanGraphics.Present(false,0,0,0,0);
  }
 }
}

