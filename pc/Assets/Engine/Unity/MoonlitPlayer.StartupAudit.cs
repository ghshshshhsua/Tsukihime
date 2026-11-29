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
  [Serializable] sealed class StartupReport
  {
   public bool passed,isolatedSaveDataChecked,naturalMovieEnd;
   public int width,height,decodedFrames,returnCoverCallbacks;
   public double movieDuration,maxMovieTime,firstMovieTime;
   public float maxCoverStepError;
   public string verification="Fresh temporary profile; real MOVIE4 natural playback, original entered485 gate, title return and NEW GAME110";
   public List<AuditCheck> checks=new List<AuditCheck>();
  }
  IEnumerator StartupAudit()
  {
   var report=new StartupReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
   string output=Path.Combine(SmokeRoot,"startup-audit-"+Screen.width+"x"+Screen.height+".json");
   void Write()=>File.WriteAllText(output,JsonUtility.ToJson(report,true));
   void Check(string name,bool ok){report.checks.Add(new AuditCheck{name=name,passed=ok});Write();if(!ok)throw new InvalidOperationException("STARTUP AUDIT: "+name);}
   void Capture(string name){Canvas.ForceUpdateCanvases();var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,name+".png"),image.EncodeToPNG());Destroy(image);}
   Check("Uses isolated temporary profile",report.isolatedSaveDataChecked);
   pcInputAuditRunning=true;smoke=false;uiAuditManual=false;
   StopExecution();StopAudio();StopTitleMovie();menuOpen=false;menu.gameObject.SetActive(false);
   machine=new StoryMachine(chapter,110);machine.State.stageCommitted=true;
   var outgoingLayer=new Layer{slot=11,asset="WHITE",priority=110,nativeStra=new NativeStraState{mode=1}};
   machine.State.visibleLayers.Add(outgoingLayer);stage.BeginTransition(machine.State,0);
   Check("Return regression submits an active animated image",stage.View(11)!=null&&stage.View(11).gameObject.activeSelf&&stage.View(11).texture!=null);
   var controlledReturn=ReturnFromNativeScene(2);controlledReturn.MoveNext();
   TickNativeGlobalFadePresentation();LateUpdate();
   Check("RTMN unload survives both ordinary and global display callbacks",nativeSceneReturning&&outgoingLayer.nativeStra.clock==0&&stage.View(11)==null&&stage.CompositePixel(960,540).r<.01f);
   while(controlledReturn.MoveNext())yield return controlledReturn.Current;
   StopExecution();StopAudio();StopTitleMovie();machine=null;galleryProgress=new GalleryProgress{progressFormat=2};StoreGalleryProgress();
   Check("Fresh profile has neither entered485 nor completed movie4",!NativePrologueEntered&&!galleryProgress.movies.Contains(4));
   EnterNativeStartup();
   Check("Fresh startup enters original script260 without displaying title",machine!=null&&machine.State.scene==260&&!titleRoot.gameObject.activeInHierarchy&&!menuOpen);
   float deadline=Time.realtimeSinceStartup+35;
   while((!NativeStoryMovieActive||video==null||!video.isPrepared||!moviePlaybackStarted)&&Time.realtimeSinceStartup<deadline)yield return null;
   Check("Original movie4 decoder started",NativeStoryMovieActive&&storyMovieKey=="MOVIE:4"&&video.isPrepared&&moviePlaybackStarted);
   report.movieDuration=video.length;report.firstMovieTime=video.time;
   Check("First-install source is original prologue.mp4 from its beginning",video.url.EndsWith("prologue.mp4",StringComparison.OrdinalIgnoreCase)&&video.time<3&&video.length>300);
   Check("Fresh movie cannot skip before completion",moviePresentation!=null&&!moviePresentation.canSkip&&!smoke&&!nativeSkip&&!sceneJumping);
   Check("RDST entered485 persists before movie completion",NativePrologueEntered&&JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath)).entered.Contains(485)&&!galleryProgress.movies.Contains(4));
   bool natural=false;UnityEngine.Video.VideoPlayer.EventHandler onEnd=v=>natural=true;video.loopPointReached+=onEnd;
   double[] captureTimes={5,120,240,360};int captureIndex=0;float lastAlpha=0;bool observedCover=false,inputChecked=false;int previousFrame=-1;
   AudioSource endingMusic=null;int endingMusicSample=-1;
   deadline=Time.realtimeSinceStartup+(float)video.length+90;
   try
   {
    while((machine!=null||nativeSceneReturning)&&Time.realtimeSinceStartup<deadline)
    {
     if(NativeStoryMovieActive&&video.isPrepared)
     {
      report.maxMovieTime=Math.Max(report.maxMovieTime,video.time);
      if(video.frame!=previousFrame){report.decodedFrames++;previousFrame=(int)video.frame;}
      if(captureIndex<captureTimes.Length&&video.time>=captureTimes[captureIndex]){Capture("startup-movie-"+captureTimes[captureIndex].ToString("000"));captureIndex++;Write();}
     }
     if(nativeSceneReturning&&nativeSceneReturnCover!=null)
     {
      float alpha=nativeSceneReturnCover.color.a;
      if(!observedCover){observedCover=true;lastAlpha=alpha;report.returnCoverCallbacks=alpha>0?1:0;}
      else if(alpha!=lastAlpha){report.maxCoverStepError=Math.Max(report.maxCoverStepError,Math.Abs(alpha-Math.Min(1,lastAlpha+.02f)));report.returnCoverCallbacks++;lastAlpha=alpha;}
      if(!inputChecked)
      {
       if(channels.TryGetValue(-2,out endingMusic))endingMusicSample=endingMusic.timeSamples;
       int scene=machine.State.scene,pc=machine.State.pc;bool hidden=textHidden;
       HandlePcInput(new PcInput{escape=true,enter=true,space=true,automatic=true,save=true,load=true});BackOrMenu();
       Check("Return cover blocks story/menu/save/load input",nativeSceneReturning&&machine.State.scene==scene&&machine.State.pc==pc&&!menuOpen&&textHidden==hidden&&!auto&&!nativeSkip);
       inputChecked=true;
      }
     }
     yield return null;
    }
   }
   finally{video.loopPointReached-=onEnd;}
   report.naturalMovieEnd=natural;
   Check("Movie reached natural decoder end without seeking or skipping",natural&&report.maxMovieTime>=report.movieDuration-2&&captureIndex==captureTimes.Length);
   Check("Natural movie completion persists original movie4 unlock",galleryProgress.movies.Contains(4));
   Check("RTMN returns to title and releases finished machine",machine==null&&!nativeSceneReturning&&titleRoot.gameObject.activeInHierarchy&&menuOpen);
   Check("Original return cover advances .02 per callback",observedCover&&inputChecked&&report.returnCoverCallbacks>=50&&report.returnCoverCallbacks<=51&&report.maxCoverStepError<.00001f);
   Check("Return cover no longer intercepts title",nativeSceneReturnCover!=null&&!nativeSceneReturnCover.gameObject.activeSelf);
   Check("Movie ending BGM2 continues on the same title audio device",endingMusic!=null&&ReferenceEquals(titleMusic,endingMusic)&&titleMusic.isPlaying&&endingMusicSample>0&&titleMusic.timeSamples>=endingMusicSample&&!channels.ContainsKey(-2));
   deadline=Time.realtimeSinceStartup+30;while((!TitlePresentationReady||titleLogo<1)&&Time.realtimeSinceStartup<deadline)yield return null;
   Check("Accessible title finishes original movie/logo entry",TitlePresentationReady&&titleLogo==1&&titleVideo.time>=8);
   Capture("startup-returned-title");
   galleryProgress=null;LoadGalleryProgress();Check("Reloaded progress preserves entered485 and natural movie completion",NativePrologueEntered&&galleryProgress.movies.Contains(4));
   EnterNativeStartup();yield return null;Check("Subsequent launch stays on title",machine==null&&titleRoot.gameObject.activeInHierarchy&&menuOpen);
   StartNativeNewGame();Check("NEW GAME starts source initialization110",machine!=null&&machine.State.scene==110&&!menuOpen);
   deadline=Time.realtimeSinceStartup+90;while(machine!=null&&!machine.State.awaitingLine&&Time.realtimeSinceStartup<deadline)yield return null;
   Check("NEW GAME reaches first story paragraph through110 to240",machine!=null&&machine.State.scene==240&&machine.State.awaitingLine);
   Capture("startup-new-game-first-paragraph");
   report.passed=report.checks.All(c=>c.passed);Write();Application.Quit(report.passed?0:1);
  }
 }
}
