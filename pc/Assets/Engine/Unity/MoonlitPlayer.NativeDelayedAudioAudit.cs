using System;
using System.Collections;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  // Root injects its real production clock/drain functions; no parallel timer.
  IEnumerator AuditNativeDelayedAudio(Action<bool> manualAudioClock,Action<bool> freezeAllRuntimeClocks)
  {
   Action<int,int> tickAudio=(frames,gate)=>machine.TickNativeAudioDisplay(frames,gate);
   Func<NativeDelayedAudioAction[]> drain=()=>machine.TakeNativeDelayedAudioActions();
   StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menuOpen=true;menu.gameObject.SetActive(false);smoke=false;nativeSkip=false;sceneJumping=false;pcInputAuditRunning=true;
   manualAudioClock(true);freezeAllRuntimeClocks(false);
   string key="MOON_SE03001";
   Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
   var fixture=new Chapter{format=1,entryScene=1,media=chapter.media,lines=Array.Empty<Line>(),scenes=new[]{new Scene{id=1,name="native delay fixture",sha256="native-delay-fixture",commands=new[]{C("ZZ","START"),C("SEPL","3","1",key,"`068:1000","`017:60"),C("SEVL","3","`017:30"),C("SEPL","3","1",key,"`068:500","`017:80"),C("SEFD","3","`001:0"),C("SEPL","3","1",key,"`068:1000","`017:60"),C("END_")}}}};
   machine=new StoryMachine(fixture);
   AuditCheckResult("Delayed audio fixture and persistence initialized",resources.Has(key)&&machine.State.nativeScanAudioMetadata?.format==1&&machine.State.nativeDelayedAudio?.tasks?.Length==20,"original SE resource and typed request+20-slot task state");
   NativeScanAudioMetadata Requests()=>machine.State.nativeScanAudioMetadata;
   NativeDelayedAudioState Tasks()=>machine.State.nativeDelayedAudio;
   var ev=machine.Step();var actions=drain();
   AuditCheckResult("Delayed registration returns Continue",ev.kind==EventKind.Continue,"avoid ordinary SEPL retrigger");
   AuditCheckResult("Delayed registration remains silent",actions.Length==0&&!machine.State.audio.Any(a=>a.channel==3)&&!playing.ContainsKey(3),"no device action before deadline");
   AuditCheckResult("Original1000ms registers60 native frames",Tasks().tasks[3].remaining==60&&Tasks().tasks[3].kind==1,"ceil3ms/50");
   tickAudio(59,0);actions=drain();
   AuditCheckResult("One frame before deadline still silent",Tasks().tasks[3].remaining==1&&actions.Length==0&&!machine.State.audio.Any(a=>a.channel==3),"59/60");
   tickAudio(1,0);actions=drain();yield return SyncNativeDelayedAudioActions(actions);
   AuditCheckResult("Deadline reaches actual looping AudioSource",channels.TryGetValue(3,out var source)&&source.isPlaying&&source.loop&&source.clip.name==key,"original due Play");
   if(source==null||source.clip==null){manualAudioClock(false);freezeAllRuntimeClocks(false);yield break;}
   AuditCheckResult("Due task clears and stores original target",Tasks().tasks[3].kind==0&&Requests().se[3].volume==60,"not a registration-time write");
   // Start a second long job on a new machine while retaining an existing same-key source.
   machine=new StoryMachine(fixture);machine.State.audio.Add(new AudioChannel{channel=3,asset=key,loop=true,volume=.6});Requests().se[3]=new NativeScanSeMetadata{requestedAsset=key,lastLoopAsset=key,loop=1,volume=60};
   int seed=Math.Min(source.clip.samples-1,Math.Max(source.clip.frequency/2,source.clip.samples/2));source.timeSamples=seed;
   machine.Step();actions=drain();
   AuditCheckResult("Same-key registration does not restart existing source",actions.Length==0&&source.timeSamples>=seed-source.clip.frequency/10,"old sample preserved before deadline");
   machine.Step();actions=drain();
   AuditCheckResult("SEVL edits queued volume without device gain",actions.Length==0&&Tasks().tasks[3].volume==30&&Requests().se[3].volume==60,"pending play target30");
   machine.Step();actions=drain();yield return SyncNativeDelayedAudioActions(actions);
   AuditCheckResult("Replacement flushes previous same-key play",actions.Any(a=>a.kind=="play")&&source.isPlaying&&source.timeSamples<Math.Max(source.clip.frequency/5,seed/2),"force restart at sample0");
   AuditCheckResult("Replacement registers new deadline after flush",Tasks().tasks[3].remaining==30&&Tasks().tasks[3].volume==80&&Requests().se[3].volume==30,"old request executes before new registration");
   ev=machine.Step();actions=drain();yield return SyncNativeDelayedAudioActions(actions);if(ev.kind==EventKind.Audio)yield return SyncAudio(ev);
   AuditCheckResult("Immediate SEFD cancels queued play",Tasks().tasks[3].kind==0&&Tasks().tasks[3].remaining==0&&!source.isPlaying,"kind1 positive counter cancelled");
   machine.Step();drain();tickAudio(10,0);drain();var saved=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State));
   tickAudio(20,0);drain();machine.Restore(saved);
   AuditCheckResult("JsonUtility save restores remaining deadline",Tasks().tasks[3].remaining==50&&Tasks().tasks[3].asset==key&&Requests().format==1,"both persistent request and queue");
   tickAudio(49,0);actions=drain();
   AuditCheckResult("Restored queue waits to its own deadline",Tasks().tasks[3].remaining==1&&actions.Length==0,"49 of saved50 frames");
   tickAudio(1,0);actions=drain();yield return SyncNativeDelayedAudioActions(actions);
   AuditCheckResult("Restored queue plays actual device at deadline",source.isPlaying&&Tasks().tasks[3].kind==0&&actions.Any(a=>a.kind=="play"),"restored rather than new60-frame timer");
   var gain=machine.State.audio.First(a=>a.channel==3);gain.nativeFade=true;gain.nativeVolume=0;gain.nativeTarget=100;gain.nativeStep=2;gain.volume=1;gain.stopAfterFade=false;ApplyNativeAudioSettings();
   menuOpen=true;manualAudioClock(false);for(int f=0;f<3;f++)yield return null;
   AuditCheckResult("Production display audio gain continues with menu open",gain.nativeVolume>0&&source.volume>0,"real Update path, visual pause independent");
   manualAudioClock(true);var task=Tasks().tasks[3];task.kind=3;task.remaining=20;task.volume=80;float before=gain.nativeVolume;
   tickAudio(2,1);drain();
   AuditCheckResult("Originalae05b8 gate pauses tasks but not gain",task.remaining==20&&gain.nativeVolume>before,"explicit original gate1, not menu flag");
   before=gain.nativeVolume;int remaining=task.remaining;manualAudioClock(false);freezeAllRuntimeClocks(true);for(int f=0;f<3;f++)yield return null;
   AuditCheckResult("Synchronous scan-loading freeze stops audio clocks",gain.nativeVolume==before&&task.remaining==remaining,"production shared clock freeze gate");
   freezeAllRuntimeClocks(false);for(int f=0;f<2;f++)yield return null;
   AuditCheckResult("Leaving scan-loading freeze resumes audio clock",gain.nativeVolume>before&&task.remaining<remaining,"real Update resumes");
   manualAudioClock(true);ev=machine.Step();actions=drain();yield return SyncNativeDelayedAudioActions(actions);tickAudio(100,0);var afterEnd=drain();
   AuditCheckResult("Original scene end stops actual source and cancels future jobs",ev.kind==EventKind.End&&actions.Any(a=>a.channel==3&&a.kind=="stop")&&!source.isPlaying&&machine.State.audio.Count==0&&Tasks().tasks.All(t=>t.kind==0)&&!afterEnd.Any(a=>a.kind=="play"),"END cleanup reaches device before event exit; queued task cannot revive");
   NativeDelayedAudio.Clear(Requests(),Tasks());StopAudio();freezeAllRuntimeClocks(false);manualAudioClock(false);
  }
 }
}
