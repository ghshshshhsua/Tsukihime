using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class NaturalHistoryLayer
  {
   public int slot,reference,animation,animationFrame;public string asset;public double alpha,x,y,scaleX,scaleY,rotation;
   public float cropX,cropY,cropWidth,cropHeight;
  }
  [Serializable] sealed class NaturalHistoryFrame
  {
   public int frame,scene,pc,line;public float elapsed,delta,progress;public bool busy,waiting,queued,transition,temporal,historyStart,historyEnd,covered;
   public int[] outputs,uncovered;public NaturalHistoryLayer[] layers;
  }
  [Serializable] sealed class NaturalHistoryText{public int pc,line,mode;public bool qualified,atlas;public string text,reason;}
  [Serializable] sealed class NaturalHistoryReport
  {
   public string method="Normal Run from isolated scene START, real LateUpdate and elapsed display clocks. Dialogue reveal is completed and advanced after three waiting frames and the transition ends. No skip, snapshot restore or forced transition settling. Records are production continuity evidence, not original hardware pixel identity.";
   public bool passed,isolatedSaveDataChecked,completeScene;public int entry,frames,windowFrames,dialogues,submissions,uncoveredFrames,finalScene,finalPc,returnFrames;public string completion;public int textPages,unqualifiedTextPages;public List<AuditCheck> checks=new List<AuditCheck>();
  }
  IEnumerator NaturalHistoryAudit()
  {
   if(Environment.GetCommandLineArgs().Contains("--moonlit-ascii-wrap-audit")){yield return AsciiWrapAudit();yield break;}
   if(Environment.GetCommandLineArgs().Contains("--moonlit-alternate-body-audit")){yield return AlternateBodyAudit();yield break;}
   string arg=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--moonlit-replay-entry="));int entry=arg==null?1018:int.Parse(arg.Substring("--moonlit-replay-entry=".Length));
   bool completeScene=Environment.GetCommandLineArgs().Contains("--moonlit-replay-complete-scene");
   bool qa=entry>=1000&&entry<=1024;
   int[] targets;int begin;
   if(qa){begin=0;targets=entry==1018?new[]{576,581}:Array.Empty<int>();if(!completeScene&&entry!=1018)throw new ArgumentException("QA corpus replay requires complete-scene mode");}
   else switch(entry){case 457:begin=5227;targets=new[]{5548,5560,5615,5621};break;case 733:begin=5906;targets=new[]{6389};break;default:throw new ArgumentOutOfRangeException(nameof(entry));}
   var report=new NaturalHistoryReport{entry=entry,completeScene=completeScene,isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")&&SaveRoot!=LegacyFullStorySaveRoot};
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("NATURAL HISTORY "+name+" "+detail);}
   Directory.CreateDirectory(SmokeRoot);Check("isolated saves",report.isolatedSaveDataChecked);
   pcInputAuditRunning=uiAuditManual=true;nativeTransitionManual=nativeGlobalFadeManual=false;
   smoke=nativeSkip=auto=sceneJumping=false;StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;
   var fields=new Dictionary<string,FieldInfo>();foreach(string name in new[]{"historyStartValid","historyEndValid","historyFrameCovered"})fields.Add(name,typeof(NativeCompositionRtRenderer).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic));
   bool Field(string name)=>(bool)fields[name].GetValue(stage.CompositionRt);
   var observed=new HashSet<int>();var submissions=new HashSet<int>();var runtimeDiagnostics=new HashSet<string>();var textPages=new HashSet<int>();var textFailures=new List<string>();int waitingFrames=0,lastLine=-1,tail=0;bool reached=false;float started=Time.realtimeSinceStartup;
   var scene=chapter.scenes.Single(s=>s.id==entry);
   using(var textStream=new StreamWriter(Path.Combine(SmokeRoot,"natural-history-text.jsonl")))
   using(var stream=new StreamWriter(Path.Combine(SmokeRoot,"natural-history-frames.jsonl")))
   {
    if(entry==1024)
    {
     if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("QA25 prerequisite fixture requires isolated saves");
     LoadGalleryProgress();for(int node=533;node<=556;node++)if(!galleryProgress.nodes.Contains(node))galleryProgress.nodes.Add(node);
     Check("QA25 original completion prerequisites in temporary progress",galleryProgress.nodes.Count>=24,"completed nodes 533..556; start at authored START and execute IFUR normally");
    }
    NewGame(entry);
    while(Time.realtimeSinceStartup-started<900)
    {
     yield return new WaitForEndOfFrame();
     // The VM marks RTM_ ended before the host finishes its return fade.
     // Keep observing that real host coroutine; it owns the unloaded stage.
     if(nativeSceneReturning||machine!=null&&machine.State.ended&&busy){report.returnFrames++;continue;}
     if(machine==null||machine.State.ended||machine.State.scene!=entry)
     {
      report.finalScene=machine?.State.scene??-1;report.finalPc=machine?.State.pc??-1;
      report.completion=machine==null?"title":machine.State.scene!=entry?"scene jump":"ended";
      reached=observed.Count==targets.Length;
      if(completeScene)Check("source scene reaches its authored destination",entry==457?report.finalScene==458:entry==733?report.finalScene==734:machine==null&&!busy&&!nativeSceneReturning&&menuOpen&&titleRoot.gameObject.activeSelf,"scene="+report.finalScene+" pc="+report.finalPc+" title="+titleRoot.gameObject.activeSelf);
      break;
     }
     var s=machine.State;report.frames++;foreach(string message in s.diagnostics)runtimeDiagnostics.Add(message);
     if(s.pc>=begin)
     {
      var accepted=stage.CompositionRt.Plans.SelectMany(p=>p.members).Select(l=>l.slot).ToHashSet();
      var missing=stage.CompositionPlan?.steps.Where(q=>q.count>0&&!accepted.Contains(q.slot)&&!NativeCompositionHistory.PreservesGroup(s,q,resources.Info,stage.CompositionPlan)).Select(q=>q.slot).ToArray()??Array.Empty<int>();
      if(missing.Length>0)report.uncoveredFrames++;
      var row=new NaturalHistoryFrame{frame=Time.frameCount,scene=s.scene,pc=s.pc,line=s.lineId,elapsed=Time.realtimeSinceStartup-started,delta=Time.unscaledDeltaTime,busy=busy,waiting=s.awaitingLine,queued=pendingNativeStageOwner!=null,transition=stage.IsTransitioning,progress=stage.TransitionProgress,temporal=stage.CompositionRt.HasTemporalFrame,historyStart=Field("historyStartValid"),historyEnd=Field("historyEndValid"),covered=Field("historyFrameCovered"),outputs=stage.CompositionRt.Plans.Where(p=>!p.independentOutput).Select(p=>p.lastSlot).ToArray(),uncovered=missing,layers=s.visibleLayers.Select(l=>{NativeCropTween.Rect(l,out float x,out float y,out float w,out float h);return new NaturalHistoryLayer{slot=l.slot,reference=l.cropReference,asset=l.asset,alpha=l.alpha,x=l.x,y=l.y,scaleX=l.scaleX,scaleY=l.scaleY,rotation=l.rotation,cropX=x,cropY=y,cropWidth=w,cropHeight=h,animation=l.animation,animationFrame=l.animationFrame};}).ToArray()};
      stream.WriteLine(JsonUtility.ToJson(row));report.windowFrames++;
      bool fads=s.pc>0&&s.pc<=scene.commands.Length&&scene.commands[s.pc-1].op=="FADS"&&pendingNativeStageOwner==null;
      if(fads&&submissions.Add(s.pc)){report.submissions++;File.WriteAllText(Path.Combine(SmokeRoot,"submission-"+entry+"-"+s.pc+".json"),JsonUtility.ToJson(s));stream.Flush();}
      if(fads&&targets.Contains(s.pc)&&observed.Add(s.pc))
      {
       int output=entry==457?4:entry==733?3:26;
       Check("target native output "+entry+":"+s.pc,row.temporal&&row.outputs.SequenceEqual(new[]{output}),"temporal="+row.temporal+" output="+string.Join(",",row.outputs)+" history="+row.historyStart+"/"+row.historyEnd+" uncovered="+string.Join(",",missing));
       Check("target normal playback "+entry+":"+s.pc,!Fast&&!smoke&&!sceneJumping&&!nativeTransitionManual,"frame="+row.frame+" elapsed="+row.elapsed);
       stage.SaveComposite(Path.Combine(SmokeRoot,"target-"+entry+"-"+s.pc+".png"));
       Debug.Log("NATURAL HISTORY target "+entry+":"+s.pc+" temporal="+row.temporal+" elapsed="+row.elapsed);
      }
      if(!completeScene&&observed.Count==targets.Length&&++tail>=4){reached=true;break;}
     }
     if(s.awaitingLine)
     {
      if(textPages.Add(s.pc))
      {
       Canvas.ForceUpdateCanvases();var native=(NativeBodyText)body;
       bool nonempty=!string.IsNullOrWhiteSpace(body.text),qualified=!nonempty||native.FlowQualified&&native.SourceAtlas!=null;
       report.textPages++;if(!qualified){report.unqualifiedTextPages++;textFailures.Add("pc="+s.pc+" mode="+native.WindowMode+" reason="+native.FlowUnsupportedReason);}
       var textRow=new NaturalHistoryText{pc=s.pc,line=s.lineId,mode=native.WindowMode,qualified=qualified,atlas=native.SourceAtlas!=null,reason=native.FlowUnsupportedReason,text=body.text};
       textStream.WriteLine(JsonUtility.ToJson(textRow));textStream.Flush();
       if(!qualified){var image=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"text-failure-"+s.pc+".png"),image.EncodeToPNG());Destroy(image);}
      }
     }
     if(!busy&&s.awaitingLine)
     {
      if(lastLine!=s.lineId){lastLine=s.lineId;waitingFrames=0;report.dialogues++;}
      CompleteTextReveal();waitingFrames++;
      if(waitingFrames>=3&&!stage.IsTransitioning&&pendingNativeStageOwner==null){Advance();waitingFrames=0;}
     }
     else if(!busy&&s.awaitingChoice)
     {
      if(NativeSystemChoiceOpen){if(nativeSystemChoicePhase==3){HandlePcInput(new PcInput{navRight=true});HandlePcInput(new PcInput{enter=true});}}
      else if(nativeChoice!=null&&nativeChoice.Ready)HandlePcInput(new PcInput{enter=true});
     }
    }
   }
   Check("normal source segment reaches all targets",reached,"scene="+machine?.State.scene+" pc="+machine?.State.pc+" frames="+report.frames);
   foreach(int pc in targets)Check("required target observed "+entry+":"+pc,observed.Contains(pc));
   Check("animation window sampled",report.windowFrames>targets.Length*2,"frames="+report.windowFrames+" uncovered="+report.uncoveredFrames);
   Check("all sampled composition layers are represented",report.uncoveredFrames==0,"uncovered="+report.uncoveredFrames);
   Check("live text uses native layout and atlas",report.unqualifiedTextPages==0,string.Join(";",textFailures));
   Check("normal dialogue pages observed",report.textPages>0,"pages="+report.textPages);
   Check("no source runtime diagnostics",runtimeDiagnostics.Count==0,string.Join(";",runtimeDiagnostics));
   if(completeScene)Check("full source scene completion observed",!string.IsNullOrEmpty(report.completion),"scene="+machine?.State.scene+" pc="+machine?.State.pc+" elapsed="+(Time.realtimeSinceStartup-started));
   StopExecution();StopAudio();report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"natural-history-report.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
