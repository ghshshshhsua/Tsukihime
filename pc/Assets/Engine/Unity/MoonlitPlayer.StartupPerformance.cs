using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class MovieEndStep {public string operation;public double milliseconds,realtime,movieTime;public long videoFrame;public int unityFrame;}
  System.Collections.Generic.List<MovieEndStep> movieEndMeasurements;
  void MeasureMovieEnd(string operation,Action action)
  {
   if(movieEndMeasurements==null){action();return;}
   double realtime=Time.realtimeSinceStartupAsDouble,movieTime=video==null?-1:video.time;long videoFrame=video==null?-1:video.frame;
   long start=System.Diagnostics.Stopwatch.GetTimestamp();action();
   movieEndMeasurements.Add(new MovieEndStep{operation=operation,milliseconds=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000d/System.Diagnostics.Stopwatch.Frequency,realtime=realtime,movieTime=movieTime,videoFrame=videoFrame,unityFrame=Time.frameCount});
  }
  [Serializable] struct MoviePerfFrame {public double ms,movieTime;public long frame,allocated,mainThreadNs;public int collections;public bool playing;}
  [Serializable] sealed class MoviePerfReport
  {
   public string graphics,surface,device;public bool movieAdvanced,naturalMovieEnd,returnedToTitle,allocationCounterAvailable,mainThreadCounterAvailable;
   public double movieLength,seekSeconds,titleMusicFirstPlayedTime=-1;public bool titleAudioPreparedBeforeMovie;
   public double refreshHz;public int syncInterval,finalSyncInterval;public bool focusedAtMeasurement,focusedAtEnd;
   public int samples,over34,over50,over100,collections,clockResyncs;public double seconds,medianMs,p95Ms,p99Ms,maxMs,firstMovieTime,lastMovieTime,maximumVideoHoldMs;public long allocatedBytes;
   public MoviePerfFrame[] frames;public MovieEndStep[] endingSteps;
   public string[] originalStartupCgKeys,galleryLiveImages,galleryDiskImages;public bool startupCgInMemory,startupCgOnDisk,galleryDiskMatchesLive;
  }
  IEnumerator StartupPerformanceAudit()
  {
   Directory.CreateDirectory(SmokeRoot);pcInputAuditRunning=true;
   string Option(string prefix)=>Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith(prefix))?.Substring(prefix.Length);
   bool title=Option("--moonlit-perf-surface=")=="title";
   int duration=int.TryParse(Option("--moonlit-perf-seconds="),out int requested)?Mathf.Clamp(requested,10,420):75;
   var report=new MoviePerfReport{graphics=SystemInfo.graphicsDeviceType.ToString(),device=SystemInfo.graphicsDeviceName,surface=title?"title":"startup-movie4",refreshHz=Screen.mainWindowDisplayInfo.refreshRate.value,syncInterval=QualitySettings.vSyncCount};
   StopExecution();StopAudio();StopTitleMovie();
   if(title){machine=null;ShowTitle();}
   else
   {
    galleryProgress=new GalleryProgress{progressFormat=2};StoreGalleryProgress();menuOpen=false;menu.gameObject.SetActive(false);EnterNativeStartup();
   }
   var player=title?titleVideo:video;float deadline=Time.realtimeSinceStartup+40;
   while((player==null||!player.isPrepared||!player.isPlaying)&&Time.realtimeSinceStartup<deadline){yield return null;player=title?titleVideo:video;}
   if(player==null||!player.isPlaying)throw new InvalidOperationException("Performance fixture video did not start");
   report.titleAudioPreparedBeforeMovie=movieTitleAudioPrepared;
   if(!title&&double.TryParse(Option("--moonlit-perf-seek="),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double seek)&&seek>0)
   {
    report.seekSeconds=Math.Min(seek,Math.Max(0,player.length-10));bool sought=false;
    UnityEngine.Video.VideoPlayer.EventHandler seeked=v=>sought=true;player.seekCompleted+=seeked;
    try{player.time=report.seekSeconds;deadline=Time.realtimeSinceStartup+20;while(!sought&&Time.realtimeSinceStartup<deadline)yield return null;}
    finally{player.seekCompleted-=seeked;}
    if(!sought)throw new InvalidOperationException("Performance fixture seek did not complete");
   }
   movieEndMeasurements=new System.Collections.Generic.List<MovieEndStep>();
   yield return new WaitForSecondsRealtime(5);
   report.syncInterval=QualitySettings.vSyncCount;report.focusedAtMeasurement=Application.isFocused;
   // Preallocate the observer; no file writes or per-frame record objects.
   var records=new MoviePerfFrame[duration*180+1024];int count=0;long lastVideoFrame=player.frame;double hold=0;
   var allocated=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);
   var main=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",1);
   UnityEngine.Video.VideoPlayer.TimeEventHandler resync=(v,t)=>report.clockResyncs++;
   UnityEngine.Video.VideoPlayer.EventHandler ended=v=>report.naturalMovieEnd=true;
   player.clockResyncOccurred+=resync;player.loopPointReached+=ended;report.movieLength=player.length;
   double start=Time.realtimeSinceStartupAsDouble,prior=start;int gc0=GC.CollectionCount(0);report.firstMovieTime=player.time;
   try
   {
    while(Time.realtimeSinceStartupAsDouble-start<duration&&count<records.Length)
    {
     yield return null;double now=Time.realtimeSinceStartupAsDouble,ms=(now-prior)*1000;prior=now;
     var row=new MoviePerfFrame{ms=ms,movieTime=player.time,frame=player.frame,playing=player.isPlaying,allocated=allocated.Valid?allocated.LastValue:0,mainThreadNs=main.Valid?main.LastValue:0,collections=GC.CollectionCount(0)-gc0};records[count++]=row;report.lastMovieTime=Math.Max(report.lastMovieTime,row.movieTime);
     if(report.titleMusicFirstPlayedTime<0&&row.playing&&playing.TryGetValue(-2,out string music)&&music=="BGM:2")report.titleMusicFirstPlayedTime=row.movieTime;
     report.allocatedBytes+=row.allocated;if(ms>34)report.over34++;if(ms>50)report.over50++;if(ms>100)report.over100++;
     if(!row.playing||row.frame<0){hold=0;lastVideoFrame=row.frame;}
     else if(row.frame==lastVideoFrame)hold+=ms;
     else{report.maximumVideoHoldMs=Math.Max(report.maximumVideoHoldMs,hold+ms);hold=0;lastVideoFrame=row.frame;}
    }
    report.seconds=prior-start;report.collections=GC.CollectionCount(0)-gc0;
    report.allocationCounterAvailable=allocated.Valid;report.mainThreadCounterAvailable=main.Valid;report.finalSyncInterval=QualitySettings.vSyncCount;report.focusedAtEnd=Application.isFocused;report.returnedToTitle=titleRoot!=null&&titleRoot.gameObject.activeInHierarchy;
    report.movieAdvanced=report.lastMovieTime>report.firstMovieTime+duration*.8||title||report.naturalMovieEnd&&report.returnedToTitle;
   }
   finally{player.clockResyncOccurred-=resync;player.loopPointReached-=ended;allocated.Dispose();main.Dispose();}
   report.endingSteps=movieEndMeasurements.ToArray();movieEndMeasurements=null;
   // Read back only after timing has ended. Performance must not improve by
   // dropping the original39 post-movie STCG registrations or their disk save.
   report.originalStartupCgKeys=chapter.scenes.First(s=>s.id==260).commands.Where(c=>c.op=="STCG").Select(c=>Moonlit.Core.NativeCgUnlockRules.ResourceKey(c.args[0])).ToArray();
   report.galleryLiveImages=galleryProgress.images.ToArray();
   var galleryDisk=File.Exists(GalleryPath)?JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath)):null;
   report.galleryDiskImages=galleryDisk?.images?.ToArray()??Array.Empty<string>();
   report.startupCgInMemory=report.originalStartupCgKeys.All(k=>report.galleryLiveImages.Contains(k));report.startupCgOnDisk=report.originalStartupCgKeys.All(k=>report.galleryDiskImages.Contains(k));
   report.galleryDiskMatchesLive=report.galleryLiveImages.OrderBy(k=>k).SequenceEqual(report.galleryDiskImages.OrderBy(k=>k));
   report.samples=count;report.frames=records.Take(count).ToArray();var times=report.frames.Select(f=>f.ms).OrderBy(t=>t).ToArray();
   if(times.Length>0){report.medianMs=times[times.Length/2];report.p95Ms=times[(int)((times.Length-1)*.95)];report.p99Ms=times[(int)((times.Length-1)*.99)];report.maxMs=times[times.Length-1];}
   StopExecution();StopAudio();StopTitleMovie();File.WriteAllText(Path.Combine(SmokeRoot,"startup-performance.json"),JsonUtility.ToJson(report,true));
   Debug.Log("MOVIE_PERF "+report.graphics+" "+report.surface+" p99="+report.p99Ms+" max="+report.maxMs+" over50="+report.over50+" GC="+report.collections);
   Application.Quit(report.movieAdvanced&&(!report.naturalMovieEnd||title||report.startupCgInMemory&&report.startupCgOnDisk&&report.galleryDiskMatchesLive)?0:1);
  }
 }
}
