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
  [Serializable] sealed class NaturalRouteEvent
  {
   public int format=2;
   public string kind,name,text,reason;public int frame,scene,pc,line,mode,selected;public float elapsed;
   public bool qualified,atlas,busy,transition;public int[] missing;public Choice[] choices;
  }
  [Serializable] sealed class NaturalRouteReport
  {
   public string method="One normal NewGame(entry), then continuous Run across scene jumps, real presentation clocks and normal input. Explicit choices or first enabled story choice. No state restore, scene-PC injection, skip or forced transition settling. Stops at the requested day dialogue or an interactive title after ending; very long input-accepting holds receive normal Enter input. Not original-console pixel identity.";
   public bool passed,isolatedSaveDataChecked;public int entry,frames,textPages,submissions,uncoveredFrames,unqualifiedTextPages,choiceCount,finalScene,finalPc;
   public string stopPrefix,completion;public float seconds;public List<int> scenes=new List<int>();public List<AuditCheck> checks=new List<AuditCheck>();
   public int unsupportedCompositionFrames;
   public string startMode="new-game",checkpointFile,checkpointMetadataFile,checkpointSha256,checkpointSavedUtc,checkpointLoadedUtc,checkpointSourceRunRoot,checkpointSourceRuntimeSha256,checkpointProgressSha256;
   public bool resumedFromCheckpoint,checkpointSaved,checkpointLoaded;
   public int choiceOffset,checkpointScene,checkpointPc,checkpointChoiceCount,checkpointSourceEntry,checkpointProgressClearValue;
   public int longInputWaits,requiredGlobalIndex=-1,observedGlobalValue;public int[] requiredScenes;public bool interactiveTitle;
  }
  [Serializable] sealed class NaturalRouteCheckpoint
  {
   public int format=1,sourceEntry,scene,pc,line,choiceCount,frame;
   public float elapsed;
   public string method="actual-player-SaveTo",savedUtc,saveFileName,saveSha256,previewSha256,sourceRunRoot,runtimeSha256;
  }
  static string NaturalRouteFileHash(string path)
  {
   using(var hash=System.Security.Cryptography.SHA256.Create())
    return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();
  }
  string NaturalRouteCheckpointPath(string name,bool existing)
  {
   if(string.IsNullOrWhiteSpace(name)||Path.IsPathRooted(name)||name!=Path.GetFileName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name=="."||name=="..")
    throw new ArgumentException("Checkpoint must be a plain filename inside isolated SaveRoot");
   string root=Path.GetFullPath(SaveRoot),path=Path.GetFullPath(Path.Combine(root,name));
   if(!string.Equals(Path.GetDirectoryName(path),root,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Checkpoint outside isolated SaveRoot");
   for(var parent=new DirectoryInfo(root);parent!=null;parent=parent.Parent)
    if(parent.Exists&&(parent.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Checkpoint directory must not traverse a reparse point");
   foreach(string file in new[]{path,path+".preview.json",path+".audit.json"})
   {
    if(existing&&!File.Exists(file))throw new FileNotFoundException("Checkpoint evidence missing",file);
    if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Checkpoint evidence must not be a reparse point");
    if(!existing&&File.Exists(file))throw new InvalidOperationException("Checkpoint destination already exists: "+file);
   }
   return path;
  }
  bool NaturalRouteCheckpointReady()=>machine!=null&&!busy&&machine.State.awaitingLine&&!machine.State.awaitingChoice&&!machine.State.ended
   &&!machine.State.nativeTextAutoContinue&&!machine.NativeScriptInputLocked&&!TextRevealing&&!stage.IsTransitioning&&pendingNativeStageOwner==null
   &&!NativeStoryMovieActive&&!NativeAutoScanRequestPending&&!NativeAutoScanPresentationFrozen&&!nativeSceneReturning;
  IEnumerator NaturalRouteAudit()
  {
   string Option(string key,string fallback)=>Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith(key))?.Substring(key.Length)??fallback;
   int entry=int.Parse(Option("--moonlit-route-entry=","300"));string stopPrefix=Option("--moonlit-route-stop=","02_");
   int[] choices=Option("--moonlit-route-choices=","").Split(new[]{','},StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
   string saveAt=Option("--moonlit-route-save-at=",""),loadCheckpoint=Option("--moonlit-route-load-checkpoint=","");
   bool savingCheckpoint=saveAt.Length>0,resumingCheckpoint=loadCheckpoint.Length>0;
   if(savingCheckpoint&&resumingCheckpoint)throw new ArgumentException("Checkpoint save and load are separate audit scopes");
   int saveScene=-1,savePc=-1;
   if(savingCheckpoint)
   {
    var point=saveAt.Split(':');
    if(point.Length!=2||!int.TryParse(point[0],out saveScene)||!int.TryParse(point[1],out savePc)||saveScene<0||savePc<0)throw new ArgumentException("Invalid checkpoint scene:pc");
    if(entry!=110||saveScene!=788||savePc!=5239)throw new ArgumentException("Actual checkpoint capture requires the proven input-ready Ciel boundary 788:5239 from entry 110");
   }
   
   bool captureControlText=Environment.GetCommandLineArgs().Contains("--moonlit-control-text-capture");
   var capturedControlText=new HashSet<string>();
   bool stopAtTitle=stopPrefix=="title";
   bool localTarget=ConfigureNaturalRouteTarget(Option("--moonlit-route-target=",""),entry);
   if(localTarget&&stopAtTitle)throw new ArgumentException("Local target and title stop are separate audit scopes");
   int[] requiredScenes=Option("--moonlit-route-require-scenes=","").Split(new[]{','},StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
   int requiredGlobal=int.Parse(Option("--moonlit-route-require-clear=","-1"));
   if(requiredGlobal>=NativeGlobalWork.SessionWords)throw new ArgumentOutOfRangeException("--moonlit-route-require-clear");
   float limit=float.Parse(Option("--moonlit-route-seconds=","1800"),System.Globalization.CultureInfo.InvariantCulture);
   var report=new NaturalRouteReport{entry=entry,stopPrefix=stopPrefix,isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")&&SaveRoot!=LegacyFullStorySaveRoot};
   report.requiredScenes=requiredScenes;report.requiredGlobalIndex=requiredGlobal;
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("NATURAL ROUTE "+name+" "+detail);}
   Directory.CreateDirectory(SmokeRoot);if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("Natural route requires isolated saves");
   Check("isolated temporary saves",true);
   string checkpointPath=null;NaturalRouteCheckpoint checkpoint=null;
   if(savingCheckpoint)checkpointPath=NaturalRouteCheckpointPath("natural-route-checkpoint.json",false);
   if(resumingCheckpoint)
   {
    if(localTarget)throw new ArgumentException("Checkpoint resume cannot claim a normal-entry local target");
    checkpointPath=NaturalRouteCheckpointPath(loadCheckpoint,true);
    checkpoint=JsonUtility.FromJson<NaturalRouteCheckpoint>(File.ReadAllText(checkpointPath+".audit.json"));
    if(checkpoint==null||checkpoint.format!=1||checkpoint.method!="actual-player-SaveTo"||checkpoint.saveFileName!=loadCheckpoint
     ||checkpoint.sourceEntry!=110||checkpoint.scene!=788||checkpoint.pc!=5239||checkpoint.choiceCount!=51||choices.Length!=55
     ||checkpoint.saveSha256!=NaturalRouteFileHash(checkpointPath)||checkpoint.previewSha256!=NaturalRouteFileHash(checkpointPath+".preview.json"))
     throw new InvalidDataException("Checkpoint source, boundary, choice plan or evidence hash does not match the proven Ciel branch");
    var saved=NativeSaveSlotStore.Read(checkpointPath,-1);
    if(saved.state==null||saved.preview==null||saved.state.scene!=checkpoint.scene||saved.state.pc!=checkpoint.pc||saved.state.lineId!=checkpoint.line
     ||!saved.state.awaitingLine||saved.state.awaitingChoice||saved.state.ended||saved.state.nativeTextAutoContinue)
     throw new InvalidDataException("Checkpoint is not a valid stable dialogue save: "+saved.error);
    report.resumedFromCheckpoint=true;report.startMode="checkpoint-load";report.entry=-1;report.choiceOffset=checkpoint.choiceCount;
    report.method="Actual player LoadFrom of an isolated, byte-verified SaveTo checkpoint captured during the completed normal-route audit; continues the proven extra-route suffix with real presentation clocks and input. This is a resumed run, not NewGame(entry) or a replay of the common prefix. No PC injection, fabricated unlocks, skip or forced settling. Not original-console pixel identity.";
    report.checkpointSourceEntry=checkpoint.sourceEntry;report.checkpointScene=checkpoint.scene;report.checkpointPc=checkpoint.pc;report.checkpointChoiceCount=checkpoint.choiceCount;
    report.checkpointFile=checkpointPath;report.checkpointMetadataFile=checkpointPath+".audit.json";report.checkpointSha256=checkpoint.saveSha256;
    report.checkpointSavedUtc=checkpoint.savedUtc;report.checkpointSourceRunRoot=checkpoint.sourceRunRoot;report.checkpointSourceRuntimeSha256=checkpoint.runtimeSha256;
   }
   pcInputAuditRunning=true;uiAuditManual=choiceAuditManual=nativeTransitionManual=nativeGlobalFadeManual=false;
   smoke=nativeSkip=auto=sceneJumping=false;StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();
   titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;
   var sceneMap=chapter.scenes.ToDictionary(s=>s.id);var diagnosticsFound=new HashSet<string>();var capturedScenes=new HashSet<int>();
   string lastText=null,lastSubmission=null,lastChoice=null,lastFailure=null,lastUnsupported=null;int priorScene=-1,waitingFrames=0,failureCaptures=0,longWaitFrames=0;
   float started=Time.realtimeSinceStartup;bool reached=false;
   using(var events=new StreamWriter(Path.Combine(SmokeRoot,"natural-route-events.jsonl"))){events.AutoFlush=true;
    void Event(string kind,string reason="",int selected=-1,int[] missing=null)
    {
     var s=machine?.State;var native=(NativeBodyText)body;
     events.WriteLine(JsonUtility.ToJson(new NaturalRouteEvent{kind=kind,frame=Time.frameCount,elapsed=Time.realtimeSinceStartup-started,scene=s?.scene??-1,pc=s?.pc??-1,line=s?.lineId??-1,name=s!=null&&sceneMap.ContainsKey(s.scene)?sceneMap[s.scene].name:"",text=kind=="text"?body.text:"",mode=kind=="choice"||kind=="system choice"?(s?.nativeChoiceMode??0):native.WindowMode,qualified=native.FlowQualified,atlas=native.SourceAtlas!=null,busy=busy,transition=stage.IsTransitioning,reason=reason,selected=selected,missing=missing,choices=kind=="choice"?s?.choices.ToArray():null}));
    }
    void Capture(string name){var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,name+".png"),image.EncodeToPNG());Destroy(image);}
    if(resumingCheckpoint)
    {
     if(!File.Exists(GalleryPath)||(File.GetAttributes(GalleryPath)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Missing isolated completed normal-route progress");
     report.checkpointProgressSha256=NaturalRouteFileHash(GalleryPath);
     var inherited=JsonUtility.FromJson<GalleryProgress>(File.ReadAllText(GalleryPath));
     report.checkpointProgressClearValue=inherited?.nativeGlobalWork!=null&&inherited.nativeGlobalWork.Length>4?inherited.nativeGlobalWork[4]:-1;
     if(report.checkpointProgressClearValue!=1||nativeGlobalWork==null||nativeGlobalWork[4]!=1)throw new InvalidDataException("Checkpoint resume requires actual completed normal-route G004 progress");
     var previous=machine;LoadFrom(checkpointPath);
     if(machine==null||ReferenceEquals(previous,machine))throw new InvalidOperationException("Actual LoadFrom did not replace the runtime");
     float loadDeadline=Time.realtimeSinceStartup+60;
     while(!NaturalRouteCheckpointReady())
     {
      if(Time.realtimeSinceStartup>loadDeadline)throw new TimeoutException("Actual checkpoint LoadFrom did not reach input-ready presentation");
      yield return new WaitForEndOfFrame();
     }
     if(machine.State.scene!=checkpoint.scene||machine.State.pc!=checkpoint.pc||machine.State.lineId!=checkpoint.line)
      throw new InvalidDataException("Actual LoadFrom changed the checkpoint dialogue boundary");
     report.checkpointLoaded=true;report.checkpointLoadedUtc=DateTime.UtcNow.ToString("o");
     Event("checkpoint loaded",checkpoint.saveSha256);
    }
    else NewGame(entry);
    while(Time.realtimeSinceStartup-started<limit)
    {
     yield return new WaitForEndOfFrame();report.frames++;
     if(nativeSceneReturning||machine!=null&&machine.State.ended&&busy)continue;
     if(machine==null||machine.State.ended)
     {
      report.completion=machine==null?"title":"ended";
      report.interactiveTitle=false;
      if(machine==null&&stopAtTitle)
      {
       Event("title interaction start","last observed scene="+priorScene);
       int firstTitleCheck=report.checks.Count;
       yield return EndingTitleInteractionRegression(Check,priorScene);
       yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
       report.interactiveTitle=report.checks.Skip(firstTitleCheck).All(c=>c.passed)
        &&EndingTitleInteractionReady()&&RaycastNativeButton(235,false)==235;
       Event("title interaction complete","interactive="+report.interactiveTitle);
      }
      reached=stopAtTitle&&report.interactiveTitle;
      if(report.interactiveTitle)Capture("route-title");
      Event("stop",report.completion);break;
     }
     var s=machine.State;var scene=sceneMap[s.scene];
     if(priorScene!=s.scene)
     {
      priorScene=s.scene;report.scenes.Add(s.scene);Event("scene");lastText=lastSubmission=lastChoice=null;waitingFrames=0;
      Debug.Log("NATURAL ROUTE entered "+s.scene+" "+scene.name+" elapsed="+(Time.realtimeSinceStartup-started));
     }
     foreach(string d in s.diagnostics)diagnosticsFound.Add(d);
     // A missing plan cannot be counted as zero missing members. Only
     // require a plan when the renderer itself selected the supported path;
     // deliberately excluded transitions retain their existing semantics.
     if(stage.CompositionPlanRequired&&stage.CompositionPlan==null)
     {
      report.unsupportedCompositionFrames++;string failure=s.scene+":"+s.pc;
      if(lastUnsupported!=failure)
      {
       lastUnsupported=failure;Event("unsupported composition","required stable composition plan is null");
       if(failureCaptures++<8){File.WriteAllText(Path.Combine(SmokeRoot,"unsupported-"+s.scene+"-"+s.pc+".json"),JsonUtility.ToJson(s));Capture("unsupported-"+s.scene+"-"+s.pc);}
      }
     }
     var accepted=stage.CompositionRt.Plans.SelectMany(p=>p.members).Select(l=>l.slot).ToHashSet();
     var missing=stage.CompositionPlan?.steps.Where(q=>q.count>0&&!accepted.Contains(q.slot)&&!NativeCompositionHistory.PreservesGroup(s,q,resources.Info,stage.CompositionPlan)).Select(q=>q.slot).ToArray()??Array.Empty<int>();
     if(missing.Length>0)
     {
      report.uncoveredFrames++;string failure=s.scene+":"+s.pc+":"+string.Join(",",missing);
      if(lastFailure!=failure){lastFailure=failure;Event("uncovered",missing:missing);File.WriteAllText(Path.Combine(SmokeRoot,"uncovered-"+s.scene+"-"+s.pc+".json"),JsonUtility.ToJson(s));if(failureCaptures++<8)Capture("uncovered-"+s.scene+"-"+s.pc);}
     }
     if(localTarget&&TrySampleNaturalRouteTarget())
     {
      reached=true;report.completion="local target post-FADS presentation";
      Capture("route-target-"+naturalRouteTarget.targetScene+"-"+naturalRouteTarget.targetCommandPc);
      Event("target sample",JsonUtility.ToJson(naturalRouteTarget));break;
     }
     string location=s.scene+":"+s.pc;
     if(s.pc>0&&s.pc<=scene.commands.Length&&scene.commands[s.pc-1].op=="FADS"&&pendingNativeStageOwner==null&&lastSubmission!=location)
     {lastSubmission=location;report.submissions++;Event("submission");}
     // Five-minute title-card/ending holds are normal input waits. Confirm
     // through the same input handler; do not fast-forward cinematic waits.
     if(busy&&nativeTimedWait!=null&&!nativeTimedWait.CallbackClock&&nativeTimedWait.Remaining>10000)
     {
      if(++longWaitFrames>=3){Event("long input wait confirm");report.longInputWaits++;HandlePcInput(new PcInput{enter=true});longWaitFrames=0;}
     }
     else longWaitFrames=0;
     if(s.awaitingLine)
     {
      string key=location+":"+s.lineId+":"+body.text;
      if(key!=lastText)
      {
       lastText=key;waitingFrames=0;Canvas.ForceUpdateCanvases();var native=(NativeBodyText)body;
       bool qualified=string.IsNullOrWhiteSpace(body.text)||native.FlowQualified&&native.SourceAtlas!=null;
       report.textPages++;Event("text",native.FlowUnsupportedReason);
       if(!qualified){report.unqualifiedTextPages++;if(failureCaptures++<8)Capture("text-failure-"+s.scene+"-"+s.pc);}
      }
      if(!busy&&!stage.IsTransitioning&&pendingNativeStageOwner==null)
      {
       if(savingCheckpoint&&!report.checkpointSaved&&s.scene==saveScene&&s.pc==savePc&&NaturalRouteCheckpointReady())
       {
        // SaveTo is the same actual player writer used by the normal save UI.
        // Refuse stale evidence; do not synthesize RuntimeState or a preview.
        NaturalRouteCheckpointPath("natural-route-checkpoint.json",false);
        SaveTo(checkpointPath);
        var saved=NativeSaveSlotStore.Read(checkpointPath,-1);
        if(saved.state==null||saved.preview==null||string.IsNullOrEmpty(saved.preview.thumbnail)||saved.state.scene!=s.scene||saved.state.pc!=s.pc
         ||saved.state.lineId!=s.lineId||!saved.state.awaitingLine||saved.state.awaitingChoice||saved.state.ended||saved.state.nativeTextAutoContinue)
         throw new InvalidDataException("Actual SaveTo did not create the requested stable dialogue and preview: "+saved.error);
        checkpoint=new NaturalRouteCheckpoint{sourceEntry=entry,scene=s.scene,pc=s.pc,line=s.lineId,choiceCount=report.choiceCount,frame=Time.frameCount,
         elapsed=Time.realtimeSinceStartup-started,savedUtc=DateTime.UtcNow.ToString("o"),saveFileName=Path.GetFileName(checkpointPath),saveSha256=NaturalRouteFileHash(checkpointPath),
         previewSha256=NaturalRouteFileHash(checkpointPath+".preview.json"),sourceRunRoot=Path.GetFullPath(SmokeRoot),runtimeSha256=NaturalRouteFileHash(typeof(MoonlitPlayer).Assembly.Location)};
        File.WriteAllText(checkpointPath+".audit.json",JsonUtility.ToJson(checkpoint,true));
        report.checkpointSaved=true;report.checkpointSourceEntry=entry;report.checkpointScene=s.scene;report.checkpointPc=s.pc;report.checkpointChoiceCount=report.choiceCount;
        report.checkpointFile=checkpointPath;report.checkpointMetadataFile=checkpointPath+".audit.json";report.checkpointSha256=checkpoint.saveSha256;
        report.checkpointSavedUtc=checkpoint.savedUtc;report.checkpointSourceRunRoot=checkpoint.sourceRunRoot;report.checkpointSourceRuntimeSha256=checkpoint.runtimeSha256;
        Event("checkpoint saved",checkpoint.saveSha256);
       }
       if(!TextRevealing&&captureControlText&&((s.scene==440&&s.pc==492)||(s.scene==610&&s.pc==2197)||(s.scene==748&&s.pc==1246))&&capturedControlText.Add(location))
       {Capture("control-text-"+s.scene+"-"+s.pc);Event("control text visible capture");}
       
       if(!TextRevealing&&capturedScenes.Add(s.scene)){Capture("route-"+s.scene+"-"+s.pc);Event("visible page capture");}
       if(!localTarget&&!stopAtTitle&&scene.name.StartsWith(stopPrefix)&&!TextRevealing){reached=true;report.completion="next-day dialogue";Event("stop",report.completion);break;}
       if(++waitingFrames>=3){HandlePcInput(new PcInput{enter=true});waitingFrames=0;}
      }
     }
     else if(!busy&&s.awaitingChoice)
     {
      if(NativeSystemChoiceOpen)
      {
       if(nativeSystemChoicePhase==3&&lastChoice!=location)
       {
        // SELA: decline the optional save browser. SELS: accept the ending
        // explanation. Initial selection is -1; one Right selects row0.
        int selected=s.nativeChoiceMode==3?0:1;
        if(nativeSystemChoiceSelection!=selected)HandlePcInput(new PcInput{navRight=true});
        else{Event("system choice",selected:selected);lastChoice=location;HandlePcInput(new PcInput{enter=true});}
       }
      }
      else if(nativeChoice!=null&&nativeChoice.Ready)
      {
       int choiceIndex=report.choiceOffset+report.choiceCount;
       int selected=choiceIndex<choices.Length?choices[choiceIndex]:s.choices.FindIndex(c=>!c.disabled);
       if(!NativeChoiceEnabled(selected))throw new InvalidOperationException("Requested unavailable choice at "+location);
       if(nativeChoice.selection!=selected)HandlePcInput(new PcInput{down=true});
       else if(lastChoice!=location){Event("choice",selected:selected);lastChoice=location;report.choiceCount++;HandlePcInput(new PcInput{enter=true});}
      }
     }
    }
    report.seconds=Time.realtimeSinceStartup-started;report.finalScene=machine?.State.scene??-1;report.finalPc=machine?.State.pc??-1;
    if(!reached&&report.completion==null){report.completion="timeout";Event("stop","timeout");if(machine!=null)File.WriteAllText(Path.Combine(SmokeRoot,"timeout-state.json"),JsonUtility.ToJson(machine.State,true));Capture("timeout");}
   }
   if(localTarget)FinishNaturalRouteTarget(Check);
   Check(localTarget?"normal scene entry reaches target presentation":stopAtTitle?"continuous route returns to interactive title":"continuous route reaches next-day dialogue",reached,"scene="+report.finalScene+" pc="+report.finalPc+" completion="+report.completion);
   if(requiredScenes.Length>0)Check("all required ending scenes observed",requiredScenes.All(report.scenes.Contains),string.Join(",",requiredScenes));
   if(requiredGlobal>=0)
   {
    report.observedGlobalValue=nativeGlobalWork!=null?nativeGlobalWork[requiredGlobal]:-1;
    Check("natural route clear flag persisted",report.observedGlobalValue==1,"G"+requiredGlobal.ToString("D3")+"="+report.observedGlobalValue);
   }
   if(!localTarget)Check("route traverses multiple source scenes",report.scenes.Count>1,string.Join(",",report.scenes));
   Check("all required composition plans constructed",report.unsupportedCompositionFrames==0,"frames="+report.unsupportedCompositionFrames);
   Check("all sampled composition members represented",report.uncoveredFrames==0,"frames="+report.uncoveredFrames);
   Check("all live text uses source layout and atlas",report.unqualifiedTextPages==0,"pages="+report.unqualifiedTextPages);
   Check("no runtime diagnostics",diagnosticsFound.Count==0,string.Join(";",diagnosticsFound));
   if(!localTarget)Check("normal dialogue and composition observed",report.textPages>10&&report.submissions>0,"text="+report.textPages+" submissions="+report.submissions);
   Check("all requested branch choices consumed",report.choiceOffset+report.choiceCount>=choices.Length,"actual choices="+report.choiceCount+" inherited="+report.choiceOffset+" requested="+choices.Length);
   if(savingCheckpoint)Check("actual player checkpoint saved at input-ready dialogue",report.checkpointSaved,report.checkpointSha256??"requested boundary was not reached");
   if(resumingCheckpoint)Check("actual player checkpoint loaded and four extra choices consumed",report.checkpointLoaded&&report.choiceOffset==51&&report.choiceCount==4,report.checkpointSha256);
   Check("normal clocks and no forced skip",!smoke&&!nativeSkip&&!sceneJumping&&!uiAuditManual&&!choiceAuditManual&&!nativeTransitionManual&&!nativeGlobalFadeManual);
   StopExecution();StopAudio();report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"natural-route-report.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}

