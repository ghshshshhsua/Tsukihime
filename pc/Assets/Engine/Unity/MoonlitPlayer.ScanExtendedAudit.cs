using System;
using System.Collections;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditNativeScanExtended()
  {
   Command C(string op,params string[] args)=>ScanAuditCommand(op,null,args);
   var line=ScanAuditCommand("ZM","ZM00201","$000002");
   PrepareNativeAutoScanFixture(new[]{C("RTM2"),line,C("END_")});PutSetting(94,0);
   machine.State.audio.Add(new AudioChannel{channel=-2,asset="BGM:2",loop=true});machine.State.nativeScanAudioMetadata.music=2;
   yield return SyncAudio(null);var music=channels[-2];int generation=audioPlaybackGeneration;
   execution=StartCoroutine(Run());yield return WaitNativeAutoScanFixtureLine();
   AuditCheckResult("original RTM2 continues ordinary Run without menu or audio restart",machine.State.diagnostics.Count==0&&!menuOpen&&!machine.State.ended&&machine.State.nativeScanAudioMetadata.preserveMusicOnEnd&&music.isPlaying&&ReferenceEquals(channels[-2],music)&&audioPlaybackGeneration==generation,"full original dispatcher only sets carry; actual ordinary Run reaches following dialogue");
   var carriedOwner=machine;machine.Advance();execution=StartCoroutine(Run());float until=Time.realtimeSinceStartup+10;
   while(busy){if(Time.realtimeSinceStartup>until)throw new TimeoutException("RTM2 carried end did not complete");yield return null;}
   AuditCheckResult("RTM2 next scene end preserves actual music and consumes carry",carriedOwner.State.ended&&music.isPlaying&&carriedOwner.State.audio.Any(a=>a.channel==-2)&&!carriedOwner.State.nativeScanAudioMetadata.preserveMusicOnEnd&&machine==null&&titleRoot.gameObject.activeInHierarchy&&ReferenceEquals(titleMusic,music),"retained exit state proves one-shot carry consumed; same BGM2 source transfers to title without replay");
   // A completed production scene releases its VM. Start another fixture with
   // the consumed global request metadata, rather than resurrecting that VM.
   // BGM8 cannot be mistaken for the title's independent BGM2 playback.
   var consumedRequests=carriedOwner.State.nativeScanAudioMetadata.Copy();
   PrepareNativeAutoScanFixture(new[]{C("END_")});PutSetting(94,0);machine.State.nativeScanAudioMetadata=consumedRequests;machine.State.nativeScanAudioMetadata.music=8;
   machine.State.audio.Add(new AudioChannel{channel=-2,asset="BGM:8",loop=true});yield return SyncAudio(null);var nextMusic=channels[-2];var followingOwner=machine;
   execution=StartCoroutine(Run());until=Time.realtimeSinceStartup+10;
   while(busy){if(Time.realtimeSinceStartup>until)throw new TimeoutException("RTM2 second end did not complete");yield return null;}
   AuditCheckResult("following scene end has no extra RTM2 carry",followingOwner.State.ended&&!nextMusic.isPlaying&&followingOwner.State.audio.Count==0&&!followingOwner.State.nativeScanAudioMetadata.preserveMusicOnEnd&&machine==null&&titleRoot.gameObject.activeInHierarchy,"next scene inherits consumed carry; END stops its BGM8 source before title BGM2");

   PrepareNativeAutoScanFixture(new[]{C("RTM2"),C("ATSV","0"),line});execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();
   AuditCheckResult("RTM2 scan reaches original bookmark and resumes once",nativeAutoScanCommits==1&&nativeAutoScanResumeConsumed==1&&nativeAutoScanBookmarks==1&&nativeAutoScanLastResult.events.Any(e=>e.command.op=="RTM2"&&e.kind==EventKind.Continue)&&machine.State.nativeScanAudioMetadata.preserveMusicOnEnd&&machine.State.diagnostics.Count==0,"carry survives scan ATSV; no invented return event");

   PrepareNativeAutoScanFixture(new[]{C("MPLY","8","`069:502272"),C("ATSV","0"),line});execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();
   AuditCheckResult("scan restoration starts MPLY069 music at zero as original",nativeAutoScanCommits==1&&nativeAutoScanResumeConsumed==1&&channels.TryGetValue(-2,out var scanMusic)&&scanMusic.isPlaying&&scanMusic.clip.name=="BGM:8"&&scanMusic.timeSamples>=0&&scanMusic.timeSamples<9600,"scan metadata restore differs from ordinary original069 sample offset");

   PrepareNativeAutoScanFixture(new[]{C("STGS","2","64","191","1000","0"),C("SGMA","2","22551","0"),C("FADS","1","1000","13"),C("SGMA","2","22551","1"),C("ATSV","0"),line});
   machine.State.layers.Add(new Layer{slot=2,asset="IMG0008"});machine.State.visibleLayers.Add(new Layer{slot=2,asset="IMG0007"});machine.State.stageCommitted=true;
   string sharedAnimation=JsonUtility.ToJson(chapter.animations.First(a=>a.id==22551));
   execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();
   var captured=machine.State.animationOverrides.FirstOrDefault(a=>a.id==22551);
   AuditCheckResult("scan SGMA preserves original raw alpha residual across repeated captures",nativeAutoScanCommits==1&&nativeAutoScanResumeConsumed==1&&captured!=null&&captured.keys[0].values[5]==64&&captured.keys[1].values[5]==64&&machine.State.visibleLayers.Any(l=>l.slot==2&&l.asset=="IMG0008"&&Math.Abs(l.alpha-191/255d)<.000001),"actual Run skips FADS display, captures64 twice, final rebuild displays pending alpha191");
   var hostSnapshot=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State));var hostKeys=hostSnapshot.animationOverrides.FirstOrDefault(a=>a.id==22551);
   AuditCheckResult("scan SGMA override survives host snapshot without changing shared animation",hostKeys!=null&&captured!=null&&hostKeys.keys[0].values.SequenceEqual(captured.keys[0].values)&&hostKeys.keys[1].values.SequenceEqual(captured.keys[1].values)&&sharedAnimation==JsonUtility.ToJson(chapter.animations.First(a=>a.id==22551)),"actual JsonUtility and package animation table");
   PrepareNativeAutoScanFixture(new[]{C("SGMA","2","22551","0"),C("ATSV","0"),line});machine.State.layers.Add(new Layer{slot=2,asset="IMG0008"});machine.State.visibleLayers.Add(new Layer{slot=2,asset="IMG0007",alpha=191/255d});machine.State.stageCommitted=true;
   for(int i=0;i<10;i++){if(machine.Step().command?.op=="RDAS")break;}
   string beforeUnknown=JsonUtility.ToJson(machine.State);bool unknownBuilt=TryBuildNativeAutoScanPlan(out _,out string unknownReason);
   AuditCheckResult("scan SGMA refuses unknown residual provenance without applying candidate",!unknownBuilt&&unknownReason!=null&&unknownReason.Contains("alpha residual origin")&&beforeUnknown==JsonUtility.ToJson(machine.State)&&machine.State.animationOverrides.Count==0,"rejection="+unknownReason);

   ResetNativeAutomaticScan();StopExecution();StopAudio();chapter=nativeAutoScanAuditSource;LoadGalleryProgress();galleryProgress.nativeMessageRead=NativeMessageReadProgress.Empty(StoryMachine.Fingerprint(chapter));
   for(int i=0;i<galleryProgress.nativeMessageRead.maxPart.Length;i++)galleryProgress.nativeMessageRead.maxPart[i]=255;
   if(!galleryProgress.completed.Contains(66))galleryProgress.completed.Add(66);StoreGalleryProgress();PutSetting(94,1);PutSetting(30,1);settings.values[96]=0;
   nativeAutoScanStageBuilds=nativeAutoScanResumeConsumed=nativeAutoScanCommits=nativeAutoScanBookmarks=0;nativeAutoScanLastResult=null;nativeAutoScanLastBlocked=null;nativeAutoScanAuditManual=true;NewGame(306);
   until=Time.realtimeSinceStartup+30;while(!NativeAutoScanRequestPending){if(Time.realtimeSinceStartup>until)throw new TimeoutException("Actual scene306 RDAS failed: "+nativeAutoScanLastBlocked);yield return null;}
   for(int i=0;i<5;i++)NativeAutoScanAuditCallback();until=Time.realtimeSinceStartup+45;
   while(busy||nativeAutoScanLoading||!machine.State.awaitingChoice){if(Time.realtimeSinceStartup>until)throw new TimeoutException("Actual scene306 scan failed: "+nativeAutoScanLastBlocked+" pc="+machine.State.pc);yield return null;}
   // Original77790 IF__ is a failure edge. Fresh F026=0 makes pc15's
   // IF__(F026,ne,0,LV00000) jump beyond label46 to47:31 fewer commands
   // than the old inverted-IF fixture's782. Validate every executed PC too.
   var scanned=nativeAutoScanLastResult;var source306=chapter.scenes.First(s=>s.id==306);
   var scanPcs=scanned==null?Array.Empty<int>():scanned.events.Select(e=>Array.IndexOf(source306.commands,e.command)).ToArray();
   var expectedPcs=new[]{15}.Concat(Enumerable.Range(47,750)).ToArray();bool sourcePath=scanPcs.SequenceEqual(expectedPcs);
   bool bookmark=NativeHistoryStates().Any(s=>s.scene==306&&s.pc==797&&!s.awaitingLine);var choices=machine.State.choices;
   int historyByte=machine.ExportNativeChoiceHistory()[3];bool exactChoices=choices.Count==2&&choices[0].slot==0&&choices[0].lineId==42575&&!choices[0].disabled&&choices[1].slot==1&&choices[1].lineId==42576&&!choices[1].disabled;
   string detail="commits="+nativeAutoScanCommits+" builds="+nativeAutoScanStageBuilds+" resumed="+nativeAutoScanResumeConsumed+" bookmarks="+nativeAutoScanBookmarks+" commands="+(scanned?.commands??-1)+" eventCount="+scanPcs.Length+" exactOriginalPath="+sourcePath+" firstPCs="+string.Join(",",scanPcs.Take(5))+" STPVpcs="+string.Join(",",scanPcs.Where(p=>p>=0&&source306.commands[p].op=="STPV"))+" stop="+scanned?.stopEvent?.command?.op+" bookmark797="+bookmark+" state="+machine.State.scene+":"+machine.State.pc+" F026="+machine.Get("F026")+" F075="+machine.Get("F075")+" choices="+string.Join(",",choices.Select(c=>c.slot+":"+c.lineId+":"+c.disabled))+" history="+machine.State.nativeChoiceHistoryId+":"+historyByte+":"+machine.State.nativeChoiceWasRead+"; original IF false edge15->47 skips16..46; STPV724, ATSV796, SELD804";
   AuditCheckResult("actual scene306 scans original STPV and restores ATSV choice",nativeAutoScanCommits==1&&nativeAutoScanStageBuilds==1&&nativeAutoScanResumeConsumed==1&&scanned!=null&&scanned.commands==751&&sourcePath&&scanned.events.Count(e=>e.command.op=="STPV")==1&&scanned.stopEvent.command.op=="ATSV"&&bookmark&&machine.State.scene==306&&machine.State.pc==805&&exactChoices&&machine.State.nativeChoiceHistoryId==3&&machine.State.nativeChoiceWasRead==(historyByte!=0),detail);
  }
 }
}
