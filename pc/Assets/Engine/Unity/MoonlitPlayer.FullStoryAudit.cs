using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class FullStoryHostReport
  {
   public bool passed,isolatedSaveDataChecked;public int scenes,lines,media;
   public string method="Full original external pack loaded by production player. Isolated original scene START entries exercise Run/UI/audio/stage; they do not prove route reachability or original-console pixel identity. Natural control routes are tested separately.";
   public List<AuditCheck> checks=new List<AuditCheck>();
  }
  IEnumerator FullStoryContentAudit()
  {
   Directory.CreateDirectory(SmokeRoot);var report=new FullStoryHostReport{isolatedSaveDataChecked=SaveRoot.Contains("temporary-save-data"),scenes=chapter.scenes.Length,lines=chapter.lines.Length,media=chapter.media.Length};
   audit=new AuditReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=report.isolatedSaveDataChecked};
   void Check(string name,bool ok,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=ok,detail=detail});Debug.Log("FULL_STORY_HOST "+name+" "+ok+" "+detail);}
   Check("external full pack",IsFullStoryContent&&chapter.scenes.Length==549&&chapter.lines.Length==43906,ContentRoot);
   Check("isolated saves",report.isolatedSaveDataChecked,SaveRoot);
   Check("later progress mapping",chapter.progress.sceneNodes.Length>8000&&chapter.progress.jumpNodes.Length>8000);
   if(GameFiles.IsPacked)Check("packed content has no loose chapter or media",!File.Exists(Path.Combine(ContentRoot,"chapter.json"))&&!Directory.Exists(Path.Combine(ContentRoot,"media")));
   Check("all declared media available",chapter.media.All(m=>m.kind=="image"?resources.CanLoadImage(m.key):GameFiles.Exists(Path.Combine(ContentRoot,m.path))));
   pcInputAuditRunning=true;yield return AuditNativeSystemChoices();
   // Each original day-start script is entered through normal Run. The first
   // dialogue gives a bounded GPU/audio smoke check without forging route flags.
   var entries=chapter.scenes.Where(s=>s.name.StartsWith("02_00_")||s.name.StartsWith("03_00_")||s.name.StartsWith("07_00_")||s.name.StartsWith("10_01_")||s.name.StartsWith("14_01_")).GroupBy(s=>s.name.Substring(0,6)).Select(g=>g.OrderBy(s=>s.id).First()).ToArray();
   foreach(var entry in entries)
   {
    StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;
    NewGame(entry.id);float deadline=Time.realtimeSinceStartup+180;int dialogues=0,lastLine=-1;bool captured=false;
    while(Time.realtimeSinceStartup<deadline&&machine!=null&&!machine.State.ended&&dialogues<10)
    {
     yield return null;
     if(!busy&&machine.State.awaitingChoice)
     {
      if(NativeSystemChoiceOpen){if(nativeSystemChoicePhase==3){HandlePcInput(new PcInput{navRight=true});HandlePcInput(new PcInput{enter=true});}}
      else if(nativeChoice!=null&&nativeChoice.Ready){HandlePcInput(new PcInput{down=true});HandlePcInput(new PcInput{enter=true});}
     }
     else if(!busy&&machine.State.awaitingLine&&machine.State.lineId!=lastLine)
     {
      lastLine=machine.State.lineId;dialogues++;CompleteTextReveal();
      for(int frame=0;frame<10;frame++)yield return null;
      if(!captured)
      {
       var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"full-story-"+entry.id+".png"),image.EncodeToPNG());Destroy(image);
       File.WriteAllText(Path.Combine(SmokeRoot,"full-story-"+entry.id+"-state.json"),JsonUtility.ToJson(machine.State,true));captured=true;
       Check("source dialogue renders "+entry.id,body.text.Length>0&&!string.IsNullOrEmpty(machine.PageText()),"line="+lastLine);
      }
      if(dialogues<10)Advance();
     }
    }
    Check("scene Run reaches ten lines "+entry.id,dialogues>=10,"scene="+machine?.State.scene+" pc="+machine?.State.pc+" lines="+dialogues);
    Check("no runtime diagnostics "+entry.id,machine!=null&&machine.State.diagnostics.Count==0,machine==null?"no machine":string.Join(";",machine.State.diagnostics));
   }
   // Exercise a newly imported compressed voice through the real Unity loader.
   StopExecution();StopAudio();var compressed=chapter.media.FirstOrDefault(m=>m.kind=="audio"&&m.path.EndsWith(".opus",StringComparison.OrdinalIgnoreCase));
   Check("compressed original voice is present",compressed!=null);
   if(compressed!=null)
   {
    AudioClip clip=null;yield return resources.Audio(compressed.key,c=>clip=c);Check("original stream decodes to Unity audio",clip!=null&&clip.samples>0&&clip.channels>0,compressed.key);
    bool previousManual=nativeAudioAuditManual;nativeAudioAuditManual=true;
    try
    {
     var missing=chapter.nativeUnmappedAudio.First();
     foreach(bool delayed in new[]{false,true})
     {
      StopAudio();var request=new Command{op="SEPL",source="SEPL",args=delayed?new[]{"3","0",missing,"`068:100"}:new[]{"3","0",missing}};
      var fixture=new Chapter{format=1,entryScene=1,lines=Array.Empty<Line>(),media=new[]{compressed},nativeUnmappedAudio=new[]{missing},scenes=new[]{new Scene{id=1,name="native-unmapped-host",commands=new[]{new Command{op="ZZ",args=new[]{"START"}},request,new Command{op="END_",args=Array.Empty<string>()}}}}};
      machine=new StoryMachine(fixture);machine.State.audio.Add(new AudioChannel{channel=3,asset=compressed.key,loop=true});
      yield return SyncNativeAudio(null);
      Check("prior real source starts "+delayed,playing.TryGetValue(3,out var prior)&&prior==compressed.key&&channels.TryGetValue(3,out var priorSource)&&priorSource.clip!=null);
      var requestEvent=machine.Step();
      if(delayed)
      {
       Check("deferred invalid resource retains previous source before deadline",playing.ContainsKey(3));
       machine.TickNativeAudioDisplay(6);yield return SyncNativeDelayedAudioActions(machine.TakeNativeDelayedAudioActions());
      }
      else yield return SyncAudio(requestEvent);
      Check("native invalid resource stops previous Unity source "+delayed,!playing.ContainsKey(3)&&channels.TryGetValue(3,out var stopped)&&!stopped.isPlaying);
     }
     var previousSettings=(byte[])settings.values.Clone();string previousPage=auxiliaryPage;
     try
     {
      settings.values[101]=0;PutSetting(8,41);PutSetting(6,100);PutSetting(54,7);PutSetting(36,65535);PutSetting(38,65535);
      machine.State.audio.Add(new AudioChannel{channel=0,nativeActorClassification=2,finished=true});
      Check("effect-volume regression fixture differs from actor channel",Mathf.Abs(NativeAudioVolume(0)-NativeEffectVolume)>.1f);
      auxiliaryPage="config";yield return PlayNativeConfigTest(85);
      Check("config effect preview ignores channel-zero actor",configTestSource!=null&&configTestSource.clip!=null&&Mathf.Abs(configTestSource.volume-.41f)<.00001f);
      yield return PlayNativeMovieCue(moviePlaybackGeneration);
      Check("movie cue ignores channel-zero actor",movieCueSource!=null&&movieCueSource.clip!=null&&Mathf.Abs(movieCueSource.volume-.41f)<.00001f);
     }
     finally{StopConfigTest();settings.values=previousSettings;auxiliaryPage=previousPage;}
    }
    finally{StopAudio();nativeAudioAuditManual=previousManual;}
   }
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"full-story-host-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
