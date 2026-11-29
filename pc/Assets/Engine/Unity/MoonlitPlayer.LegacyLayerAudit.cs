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
  [Serializable] sealed class LegacyLayerReport
  {
   public bool passed,isolatedSaveDataChecked;
   public string method="LoadFrom reads isolated copies of two old-model naturally reached snapshots; ordinary Rebuild and Run, actual backlog UI and normal next input. Tests known invalid-layer recovery, not original pixels or whole-route playback.";
   public List<AuditCheck> checks=new List<AuditCheck>();
  }
  IEnumerator LegacyLayerReady()
  {
   float deadline=Time.realtimeSinceStartup+45;
   while(Time.realtimeSinceStartup<deadline)
   {
    yield return null;
    if(machine!=null&&!busy&&machine.State.awaitingLine&&!machine.State.nativeTextAutoContinue&&!machine.NativeScriptInputLocked&&!stage.IsTransitioning&&pendingNativeStageOwner==null)yield break;
   }
   throw new TimeoutException("Legacy layer fixture did not reach a normal input-ready dialogue");
  }
  IEnumerator LegacyLayerAudit()
  {
   var report=new LegacyLayerReport{isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")&&SaveRoot!=LegacyFullStorySaveRoot};
   if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("Legacy layer audit requires isolated saves");
   void Check(string name,bool ok,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=ok,detail=detail});if(!ok)Debug.LogError("LEGACY LAYER "+name+" "+detail);}
   Directory.CreateDirectory(SaveRoot);pcInputAuditRunning=true;uiAuditManual=false;smoke=nativeSkip=auto=false;
   foreach(int scene in new[]{714,770})
   {
    StopExecution();StopAudio();CloseAuxiliary();
    string fixture=Path.Combine(SmokeRoot,"legacy-"+scene+".json"),raw=File.ReadAllText(fixture);
    var old=JsonUtility.FromJson<RuntimeState>(raw);
    Check(scene+" old fixture contains invalid committed layer",old.scene==scene&&old.visibleLayers.Any(l=>l.slot>=40));
    string save=Path.Combine(SaveRoot,"legacy-layer-"+scene+".json");File.WriteAllText(save,raw);
    LoadFrom(save);yield return LegacyLayerReady();yield return new WaitForEndOfFrame();
    var layers=machine.State.layers.Concat(machine.State.visibleLayers).Concat(machine.State.nativeRetainedLayers??new List<Layer>());
    Check(scene+" restored layer collections stay in original range",layers.All(l=>l!=null&&(uint)l.slot<40));
    Check(scene+" restored stage uses complete composition plan",stage.CompositionPlanRequired&&stage.CompositionPlan!=null,"scene="+machine.State.scene+" pc="+machine.State.pc);
    Check(scene+" Load leaves source save bytes unchanged",File.ReadAllText(save)==raw&&File.ReadAllText(fixture)==raw);
    CompleteTextReveal();HandlePcInput(new PcInput{history=true});yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
    var scroll=backlogRoot.GetComponentInChildren<ScrollRect>();
    var labels=scroll==null?Array.Empty<Text>():scroll.content.GetComponentsInChildren<Text>().Where(t=>!string.IsNullOrEmpty(t.text)).ToArray();
    Check(scene+" backlog is readable after old save load",backlog&&history.Count>0&&labels.Length>0&&string.Concat(labels.Select(t=>t.text))==string.Join("\n\n",history)&&labels.All(t=>(t.canvasRenderer.GetMesh()?.vertexCount??0)>0));
    yield return CaptureFrame(Path.Combine(SmokeRoot,"legacy-"+scene+"-backlog.png"));
    HandlePcInput(new PcInput{right=true});yield return null;
    int beforeScene=machine.State.scene,beforePc=machine.State.pc;CompleteTextReveal();HandlePcInput(new PcInput{enter=true});
    yield return LegacyLayerReady();
    Check(scene+" normal input continues restored story",machine.State.scene!=beforeScene||machine.State.pc!=beforePc,"scene="+machine.State.scene+" pc="+machine.State.pc);
    yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"legacy-"+scene+"-continued.png"));
   }
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"legacy-layer-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
