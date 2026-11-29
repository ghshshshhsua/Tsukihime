using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  Chapter nativeAutoScanAuditSource;
  Command ScanAuditCommand(string op,string source=null,params string[] args)=>new Command{op=op,source=source??op,args=args};
  void PrepareNativeAutoScanFixture(Command[] tail,bool complete=true)
  {
   ResetNativeAutomaticScan();StopExecution();StopAudio();StopTitleMovie();if(titleMusic!=null)titleMusic.Stop();CloseAuxiliary();if(ConfirmationOpen)CloseNativeConfirmation(false);menuOpen=false;menu.gameObject.SetActive(false);titleRoot.gameObject.SetActive(false);auto=nativeSkip=sceneJumping=backlog=false;busy=false;
   chapter=new Chapter{format=1,entryScene=1,media=nativeAutoScanAuditSource.media,animations=nativeAutoScanAuditSource.animations,filters=nativeAutoScanAuditSource.filters,lines=new[]{new Line{id=1,ja="既読の文章。"},new Line{id=2,ja="次の未読の文章。"}},scenes=new[]{new Scene{id=1,name="auto-scan-production-audit",sha256="auto-scan-production-audit-v1",commands=new[]{ScanAuditCommand("ZZ","ZZ00001","START"),ScanAuditCommand("WKST",null,"F055","eq","1"),ScanAuditCommand("RDAS",null,"1")}.Concat(tail).ToArray()}}};
   galleryProgress=new GalleryProgress{progressFormat=2,nativeMessageRead=NativeMessageReadProgress.Empty(StoryMachine.Fingerprint(chapter))};galleryProgress.nativeMessageRead.maxPart[1]=1;if(complete)galleryProgress.completed.Add(1);StoreGalleryProgress();
   machine=new StoryMachine(chapter);machine.State.nativeScanAudioMetadata=NativeScanAudioMetadata.Fresh();machine.State.nativeDelayedAudio=new NativeDelayedAudioState();machine.State.nativeReadCursor=new NativeMessageReadCursor{valid=true,group=10,part=1,sourceFingerprint=StoryMachine.Fingerprint(chapter)};machine.State.currentNode=1;ClearNativeHistory();history.Clear();sceneCheckpoints.Clear();nativeAutoScanStageBuilds=nativeAutoScanResumeConsumed=nativeAutoScanCommits=nativeAutoScanBookmarks=0;nativeAutoScanLastResult=null;nativeAutoScanLastBlocked=null;nativeAutoScanAuditManual=true;
   PutSetting(94,1);PutSetting(30,1);settings.values[96]=0;settings.values[90]=settings.values[91]=1;PutSetting(14,0);PutSetting(16,0);stage.BeginTransition(machine.State,0);ruby.SetText("");
  }
  void NativeAutoScanAuditCallback()
  {
   bool manual=nativeAutoScanAuditManual;nativeAutoScanAuditManual=false;
   try{TickNativeAutomaticScanRequest();DrawNativeAutoScanOverlay();}finally{nativeAutoScanAuditManual=manual;}
  }
  IEnumerator WaitNativeAutoScanFixtureLine(int id=2)
  {
   float deadline=Time.realtimeSinceStartup+15;
   while(busy||nativeAutoScanLoading||machine==null||!machine.State.awaitingLine||machine.State.lineId!=id){if(Time.realtimeSinceStartup>=deadline)throw new TimeoutException("Automatic scan production Run did not reach line"+id+" blocked="+nativeAutoScanLastBlocked);yield return null;}
  }
  IEnumerator NativeAutomaticScanAudit()
  {
   audit=new AuditReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};if(!audit.isolatedSaveDataChecked)throw new InvalidOperationException("Automatic scan audit requires isolated saves");
   pcInputAuditRunning=uiAuditManual=true;StopExecution();StopAudio();StopTitleMovie();if(titleMusic!=null)titleMusic.Stop();if(nativeAutoScanGraphics==null)BuildNativeAutomaticScanUi();nativeAutoScanAuditSource=chapter;var originalChapter=chapter;var originalMachine=machine;var originalResources=resources;string originalContentRoot=ContentRoot;LoadGalleryProgress();string originalGallery=JsonUtility.ToJson(galleryProgress);var originalSettings=(byte[])settings.values.Clone();ResourceStore temporaryResources=null;
   Command EndLine()=>ScanAuditCommand("ZM","ZM00201","$000002");
   try
   {
    // Pure candidate phase observes no production device, disk, cursor or PC.
    PrepareNativeAutoScanFixture(new[]{EndLine()});
    var cloneSource=new StoryMachine(chapter);cloneSource.State.layers.Add(new Layer{slot=11,asset="WHITE"});
    string beforeClone=JsonUtility.ToJson(cloneSource.State);var roundtrip=JsonUtility.FromJson<RuntimeState>(beforeClone);
    File.WriteAllText(Path.Combine(SmokeRoot,"native-crop-json-roundtrip.json"),"{\"before\":"+beforeClone+",\"after\":"+JsonUtility.ToJson(roundtrip)+"}");
    var cloneMachine=new StoryMachine(chapter);cloneMachine.Restore(roundtrip);bool emptyAccepted=cloneMachine.CanRestoreNativeAutoScanPresentation(out _);if(emptyAccepted)cloneMachine.BeginNativeAutoScanStage();
    bool normalized=cloneMachine.State.layers[0].cropTween==null;cloneMachine.State.layers[0].cropTween=new NativeCropTween{remaining=1,step=-.1f,deltaX=3};
    AuditCheckResult("Unity crop placeholder is normalized while active crop survives",emptyAccepted&&normalized&&cloneMachine.CanRestoreNativeAutoScanPresentation(out _),"actual JsonUtility roundtrip; seven-field empty only; live tween preserved");
    machine.Step();var rdas=machine.Step();string before=JsonUtility.ToJson(machine.State),readBefore=JsonUtility.ToJson(galleryProgress.nativeMessageRead);int generation=audioPlaybackGeneration,files=Directory.GetFiles(SaveRoot).Length;
    bool built=TryBuildNativeAutoScanPlan(out var pure,out string gap);
    AuditCheckResult("automatic scan preflight has no production side effects",built&&JsonUtility.ToJson(machine.State)==before&&JsonUtility.ToJson(galleryProgress.nativeMessageRead)==readBefore&&audioPlaybackGeneration==generation&&Directory.GetFiles(SaveRoot).Length==files,"clones only; "+gap);
    AuditCheckResult("automatic scan candidate owns separate read cursor and stop event",built&&pure.candidate!=machine&&pure.candidate.State!=machine.State&&pure.progress.maxPart[10]==1&&galleryProgress.nativeMessageRead.maxPart[10]==0&&pure.result.stopEvent.command.op=="ZM","native EnterZ writes stay speculative");
    AuditCheckResult("RDST never requests automatic scene scan",!TryRequestNativeAutomaticScan(RuntimeEvent.Of(EventKind.Continue,ScanAuditCommand("RDST",null,"1"))),"original request is RDAS only");

    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("STCH",null,"11","WHITE","240","136","1000","255","110"),ScanAuditCommand("FADS",null,"0","0"),ScanAuditCommand("MPLY",null,"2"),ScanAuditCommand("ZM","ZM00101","$000001"),EndLine()});
    machine.State.audio.Add(new AudioChannel{channel=-2,asset="BGM:2",loop=true});machine.State.nativeScanAudioMetadata.music=2;yield return SyncAudio(null);var music=channels[-2];if(music.clip.samples>2000)music.timeSamples=music.clip.samples/2;int oldGeneration=audioPlaybackGeneration;execution=StartCoroutine(Run());
    NativeAutoScanAuditCallback();bool four=nativeAutoScanControl.phase==3&&nativeAutoScanControl.countdown==4;for(int i=0;i<3;i++)NativeAutoScanAuditCallback();four&=nativeAutoScanControl.countdown==1&&nativeAutoScanCommits==0;machine.State.variables.Single(v=>v.name=="F055").value=2;NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();
    AuditCheckResult("automatic request waits four display callbacks before apply",four&&nativeAutoScanCommits==1,"original no-confirmation countdown4");
    AuditCheckResult("automatic apply recomputes latest state and builds final stage once",machine.Get("F055")==2&&nativeAutoScanStageBuilds==1&&machine.State.visibleLayers.Any(l=>l.slot==11&&l.asset=="WHITE")&&galleryProgress.nativeMessageRead.maxPart[10]==1,"no reused first preflight; final visible stage only");
    AuditCheckResult("automatic dialogue stop event is consumed exactly once",nativeAutoScanResumeConsumed==1&&!NativeAutoScanHasResumeEvent&&nativeAutoScanLastResult.stopEvent.command.source=="ZM00201"&&!sceneJumping,"Run consumes cached event without Step/EnterZ again");
    AuditCheckResult("automatic restore restarts the same BGM from sample zero",audioPlaybackGeneration>oldGeneration&&playing.TryGetValue(-2,out var restored)&&restored=="BGM:2"&&channels[-2].clip==music.clip&&channels[-2].timeSamples<Mathf.Min(10000,music.clip.samples/4)&&nativeAutoScanLastResult.disposition.restoreAudio,"generation invalidated, key cleared, source restore sample0; live playback advanced after Run");

    // Use a fresh audio cache to force real yielding host I/O. The live machine
    // must stay byte-identical while its clocks are frozen by shared hooks.
    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("MPLY",null,"2"),EndLine()});var fresh=new ResourceStore(nativeAutoScanAuditSource,originalContentRoot);resources=temporaryResources=fresh;execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();bool sawLoad=false,frozen=true;int loadFrames=0;
    float until=Time.realtimeSinceStartup+15;while(nativeAutoScanLoading)
    {sawLoad=true;loadFrames++;var loadingMachine=machine;string snapshot=JsonUtility.ToJson(machine.State);bool gate=NativeAutoScanPresentationFrozen;yield return null;if(nativeAutoScanLoading&&machine==loadingMachine)frozen&=gate&&JsonUtility.ToJson(machine.State)==snapshot;if(Time.realtimeSinceStartup>until)throw new TimeoutException("Scan fresh audio preload did not finish");}
    yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("scan host preload freezes live VM and display state",sawLoad&&loadFrames>0&&frozen&&nativeAutoScanCommits==1,"actual Unity audio request, loading frames="+loadFrames);
    StopAudio();foreach(var source in channels.Values)source.clip=null;resources=originalResources;fresh.Dispose();temporaryResources=null;

    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("UNKN"),EndLine()});execution=StartCoroutine(Run());yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("unsupported scan opcode falls back to normal Run",nativeAutoScanCommits==0&&!NativeAutoScanRequestPending&&!sceneJumping&&!Fast&&nativeAutoScanLastBlocked.Contains("UNKN"),"no Fast substitution or speculative apply");
    PrepareNativeAutoScanFixture(new[]{EndLine()});machine.State.nativeScanAudioMetadata=new NativeScanAudioMetadata();execution=StartCoroutine(Run());yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("legacy audio provenance conservatively rejects automatic scan",nativeAutoScanCommits==0&&nativeAutoScanLastBlocked.Contains("Legacy"),"format0 is not silently promoted");
    PrepareNativeAutoScanFixture(new[]{EndLine()});machine.State.nativeDelayedAudio=null;bool queueGate=!TryBuildNativeAutoScanPlan(out _,out _);machine.State.nativeDelayedAudio=new NativeDelayedAudioState();machine.State.nativeDelayedAudio.tasks[0].kind=1;queueGate&=!TryBuildNativeAutoScanPlan(out _,out _);machine.State.nativeDelayedAudio=new NativeDelayedAudioState();machine.State.nativeScanAudioMetadata.unresolvedDelayedAudio=true;execution=StartCoroutine(Run());yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("unresolved original068 queue rejects automatic scan",queueGate&&nativeAutoScanCommits==0&&nativeAutoScanLastBlocked.Contains("068"),"normal Run still reaches the line");

    PrepareNativeAutoScanFixture(new[]{EndLine()});settings.values[96]=1;execution=StartCoroutine(Run());NativeAutoScanAuditCallback();bool confirm=ConfirmationOpen&&nativeAutoScanControl.phase==2;CloseNativeConfirmation(false);NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("automatic confirmation cancel resumes original next command",confirm&&nativeAutoScanCommits==0&&!ConfirmationOpen&&!NativeAutoScanRequestPending&&!sceneJumping,"original message232/cancel no scan");
    PrepareNativeAutoScanFixture(new[]{EndLine()});settings.values[96]=1;execution=StartCoroutine(Run());NativeAutoScanAuditCallback();TickNativeConfirmation(25);CloseNativeConfirmation(true);NativeAutoScanAuditCallback();bool twenty=nativeAutoScanControl.phase==3&&nativeAutoScanControl.countdown==20;for(int i=0;i<19;i++)NativeAutoScanAuditCallback();twenty&=nativeAutoScanControl.countdown==1&&nativeAutoScanCommits==0;machine.State.variables.Single(v=>v.name=="F055").value=3;NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("accepted automatic confirmation waits twenty callbacks and replans",twenty&&nativeAutoScanCommits==1&&machine.Get("F055")==3,"latest state after confirmation, original countdown20");

    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("MPLY",null,"30000"),EndLine()});execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("failed host preload commits no scan state and clears cover",nativeAutoScanCommits==0&&nativeAutoScanStageBuilds==0&&!nativeAutoScanLoading&&!nativeAutoScanCover.active&&!nativeAutoScanBlack.gameObject.activeSelf&&!sceneJumping&&nativeAutoScanLastBlocked.Contains("asset"),"missing local BGM falls back normally; gallery/PC not half committed");

    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("ATSV",null,"0"),ScanAuditCommand("WKAD",null,"F056","1"),EndLine()});execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();
    AuditCheckResult("ATSV scan stop creates one dual-PC history entry",nativeAutoScanBookmarks==1&&nativeAutoScanResumeConsumed==1&&nativeHistory.count==2&&nativeHistory.count==2&&nativeHistory.FromNewest(1).sourcePc==3&&nativeHistory.FromNewest(1).nextPc==4&&nativeHistory.FromNewest(1).kind==6&&NativeHistoryStates().First().pc==4&&!NativeHistoryStates().First().awaitingLine&&history.Count==1&&machine.Get("F056")==1,"shared799-valid ring after restore; sourcePC3/nextPC4; cached event does not save twice");
    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("WKST",null,"F998","eq","1"),ScanAuditCommand("ZZ","ZZ00301","STOP_LABEL"),ScanAuditCommand("WKST",null,"F998","eq","0"),ScanAuditCommand("WKAD",null,"F056","1"),EndLine()});execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("forced ZZ stop resumes without losing or repeating source event",nativeAutoScanResumeConsumed==1&&nativeAutoScanLastResult.stopEvent.command.op=="ZZ"&&machine.Get("F056")==1,"Continue event handed back to Run once");
    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("TOMP",null,"7"),EndLine()});execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("scan TOMP7 is suppressed rather than played later",nativeAutoScanResumeConsumed==1&&nativeAutoScanLastResult.stopEvent.command.op=="ZM"&&!NativeStoryMovieActive,"original suppressMovie path remains inside synchronous scan");

    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("TOMP",null,"4"),EndLine()});execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();until=Time.realtimeSinceStartup+15;while(!NativeStoryMovieActive){if(Time.realtimeSinceStartup>until)throw new TimeoutException("Scan movie stop event was lost");yield return null;}
    AuditCheckResult("scan Movie stop reaches actual movie playback exactly once",nativeAutoScanResumeConsumed==1&&nativeAutoScanLastResult.stopEvent.kind==EventKind.Movie&&!nativeAutoScanLastResult.disposition.restoreAudio&&playing.Count==0,"no premature audio restore; actual movie owner active");
    int overlayOrder=nativeAutoScanOverlay.GetSiblingIndex();var priorMovieCover=movieFadeCover.color;var priorBlack=nativeAutoScanBlack.color;bool priorBlackActive=nativeAutoScanBlack.gameObject.activeSelf;
    movieFadeCover.color=Color.white;nativeAutoScanBlack.gameObject.SetActive(true);nativeAutoScanBlack.color=Color.black;
    var coveredMovie=AuditCanvasPixel(960,540);nativeAutoScanOverlay.SetSiblingIndex(movieImage.transform.GetSiblingIndex());var exposedMovie=AuditCanvasPixel(960,540);nativeAutoScanOverlay.SetSiblingIndex(overlayOrder);
    AuditCheckResult("scan black cover stays above active movie with order negative control",coveredMovie.r<.01f&&coveredMovie.g<.01f&&coveredMovie.b<.01f&&exposedMovie.r>.99f&&exposedMovie.g>.99f&&exposedMovie.b>.99f,"original callback60 movie below82 cover; deliberately old sibling order exposes white movie cover");
    movieFadeCover.color=priorMovieCover;nativeAutoScanBlack.color=priorBlack;nativeAutoScanBlack.gameObject.SetActive(priorBlackActive);
    StopNativeMovie();yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("movie completion resumes the following source once",nativeAutoScanResumeConsumed==1&&machine.State.lineId==2,"cached TOMP is not stepped twice");

    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("END_")});execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();until=Time.realtimeSinceStartup+15;while(busy||NativeAutoScanHasResumeEvent){if(Time.realtimeSinceStartup>until)throw new TimeoutException("End event was not consumed");yield return null;}
    AuditCheckResult("scan ended-state still consumes cached End event",machine==null&&!nativeSceneReturning&&titleRoot.gameObject.activeInHierarchy&&nativeAutoScanResumeConsumed==1&&!NativeAutoScanHasResumeEvent&&nativeAutoScanLastResult?.stopEvent?.kind==EventKind.End&&nativeAutoScanLastResult.stopEvent.nativeSceneExitCode==1,"cached END_ consumed once; production return releases machine and restores title");
    PrepareNativeAutoScanFixture(new[]{EndLine(),ScanAuditCommand("ATSV",null,"0"),EndLine()});PutSetting(30,0);execution=StartCoroutine(Run());for(int i=0;i<5;i++)NativeAutoScanAuditCallback();yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("automatic scan obeys original read-only setting30",nativeAutoScanLastResult.disposition.stop==NativeAutoScanStop.Bookmark&&nativeAutoScanBookmarks==1,"unread Z is skipped when setting30 is disabled");

    PrepareNativeAutoScanFixture(new[]{ScanAuditCommand("ZM","ZM00101","$000001"),ScanAuditCommand("WKST",null,"F110","eq","2"),ScanAuditCommand("RDST",null,"2"),EndLine()},false);PutSetting(94,0);execution=StartCoroutine(Run());yield return WaitNativeAutoScanFixtureLine(1);NextNativeScene();yield return WaitNativeAutoScanFixtureLine();AuditCheckResult("manual next-scene navigation remains independent",nativeAutoScanCommits==0&&!sceneJumping&&machine.State.currentNode==2,"existing manual sceneJumping behavior retained");

    // Actual packaged chapter, not a synthetic opcode fixture. All original
    // Z groups are read, so the original scene300 transaction reaches ATSV.
    ResetNativeAutomaticScan();StopExecution();StopAudio();chapter=nativeAutoScanAuditSource;resources=originalResources;LoadGalleryProgress();galleryProgress.nativeMessageRead=NativeMessageReadProgress.Empty(StoryMachine.Fingerprint(chapter));for(int i=0;i<galleryProgress.nativeMessageRead.maxPart.Length;i++)galleryProgress.nativeMessageRead.maxPart[i]=255;if(!galleryProgress.completed.Contains(1))galleryProgress.completed.Add(1);StoreGalleryProgress();PutSetting(94,1);PutSetting(30,1);settings.values[96]=0;nativeAutoScanStageBuilds=nativeAutoScanResumeConsumed=nativeAutoScanCommits=nativeAutoScanBookmarks=0;nativeAutoScanLastResult=null;nativeAutoScanLastBlocked=null;nativeAutoScanAuditManual=true;NewGame(300);
    until=Time.realtimeSinceStartup+30;while(!NativeAutoScanRequestPending){if(Time.realtimeSinceStartup>until)throw new TimeoutException("Actual scene300 RDAS request did not qualify: "+nativeAutoScanLastBlocked);yield return null;}
    for(int i=0;i<5;i++)NativeAutoScanAuditCallback();until=Time.realtimeSinceStartup+45;while(busy||nativeAutoScanLoading||!machine.State.awaitingChoice){if(Time.realtimeSinceStartup>until)throw new TimeoutException("Actual scene300 scan did not reach original SELD: "+nativeAutoScanLastBlocked+" pc="+machine.State.pc+" busy="+busy);yield return null;}
    bool originalStop=NativeHistoryStates().Any(s=>s.scene==300&&s.pc==2641&&!s.awaitingLine);
    AuditCheckResult("actual packaged scene300 restores original ATSV scan exit",nativeAutoScanLastResult!=null&&nativeAutoScanLastResult.commands==2580&&nativeAutoScanLastResult.disposition.stop==NativeAutoScanStop.Bookmark&&nativeAutoScanLastResult.stopEvent.command.op=="ATSV"&&originalStop&&nativeAutoScanCommits==1&&nativeAutoScanResumeConsumed==1&&nativeAutoScanStageBuilds==1&&machine.State.awaitingChoice&&machine.State.pc==2645&&machine.State.choices.Count==3&&machine.State.visibleLayers.Any(l=>!string.IsNullOrEmpty(l.asset)),"original scene300 ATSV pc2641 then three SELR and SELD pc2645;2580 scanned commands, actual resources and Run");

    yield return AuditNativeScanExtended();
    yield return AuditNativeHistoryProduction();

    // Controlled productionCanvas reference and negative controls, no devices.
    ResetNativeAutomaticScan();nativeAutoScanAuditManual=true;var plate=Rect("Scan audit white control",nativeAutoScanOverlay,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));plate.SetAsFirstSibling();var white=plate.gameObject.AddComponent<Image>();white.color=Color.white;white.raycastTarget=false;NativeAutoScanCover.Request(nativeAutoScanCover,.25f);nativeAutoScanAuditManual=false;DrawNativeAutoScanOverlay();nativeAutoScanAuditManual=true;var pixel=AuditCanvasPixel(960,540);
    AuditCheckResult("automatic black cover draws pre-decrement source alpha",((Color32)nativeAutoScanBlack.color).a==63&&Mathf.Abs(nativeAutoScanCover.alpha-.21f)<.00001f,"3ef20 draw .25 first, then subtract.04");
    AuditCheckResult("automatic black cover changes actual production pixels",Mathf.Abs(pixel.r-192f/255)<2f/255&&Mathf.Abs(pixel.g-192f/255)<2f/255&&Mathf.Abs(pixel.b-192f/255)<2f/255,"original packed black alpha63 over white; actual="+pixel);
    nativeAutoScanBlack.color=Color.black;nativeAutoScanGraphics.Present(true,2,1,4,1);Canvas.ForceUpdateCanvases();var noticePixel=AuditCanvasPixel(208,105);var modePixel=AuditCanvasPixel(1880,92);AuditCheckResult("native cover is below actual notice and operation icon",noticePixel.maxColorComponent>.1f&&modePixel.maxColorComponent>.1f&&nativeAutoScanBlack.transform.GetSiblingIndex()<nativeAutoScanGraphics.ModeImage.transform.GetSiblingIndex()&&nativeAutoScanGraphics.ModeImage.transform.GetSiblingIndex()<nativeAutoScanGraphics.NoticeImage.transform.GetSiblingIndex(),"queue golden proves backend12→13 despite source call13→12");plate.gameObject.SetActive(false);Destroy(plate.gameObject);
    yield return AuditNativeScanNoticeSprites(nativeAutoScanGraphics);
    yield return CaptureFrame(Path.Combine(SmokeRoot,"automatic-scan-final-"+Screen.width+"x"+Screen.height+".png"));
   }
   finally
   {
    ResetNativeAutomaticScan();StopExecution();StopAudio();chapter=originalChapter;machine=originalMachine;resources=originalResources;temporaryResources?.Dispose();galleryProgress=JsonUtility.FromJson<GalleryProgress>(originalGallery);settings.values=originalSettings;StoreGalleryProgress();nativeAutoScanAuditManual=false;pcInputAuditRunning=uiAuditManual=false;if(machine!=null)stage.BeginTransition(machine.State,0);
   }
   audit.passed=audit.isolatedSaveDataChecked&&audit.checks.All(c=>c.passed);Directory.CreateDirectory(SmokeRoot);File.WriteAllText(Path.Combine(SmokeRoot,"automatic-scan-audit-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(audit,true));Debug.Log("AUTOMATIC_SCAN_AUDIT "+audit.passed+" "+audit.checks.Count+" checks");Application.Quit(audit.passed?0:1);
  }
 }
}

