using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class NaturalRouteTargetSubmission {public int scene,commandPc,frame;public bool accepted;}
  [Serializable] sealed class NaturalRouteTargetEvidence
  {
   public string scope="Normal scene-entry Run; exact source command reference observed; real post-FADS renderer sample; no PC injection or state restore",targetOp;
   public int entry,targetScene,targetCommandPc,targetFrame,firstFadsScene,firstFadsCommandPc,lastFadsScene,lastFadsCommandPc,acceptedScene,acceptedCommandPc,acceptedFrame,sampleScene,samplePcAfter,sampleFrame,layerCount,validSlotCount;
   public bool targetObserved,postTargetFadsObserved,postTargetAccepted,sampled,planRequired,planPresent,transition,normalClocks,passed;
   public int[] invalidSlots=Array.Empty<int>();
   public List<NaturalRouteTargetSubmission> submissions=new List<NaturalRouteTargetSubmission>();
  }
  NaturalRouteTargetEvidence naturalRouteTarget;
  Command naturalRouteTargetCommand;
  StoryMachine naturalRouteTargetQueuedOwner;RuntimeState naturalRouteTargetQueuedState;int naturalRouteTargetQueuedScene,naturalRouteTargetQueuedPc;
  bool ConfigureNaturalRouteTarget(string spec,int entry)
  {
   naturalRouteTarget=null;naturalRouteTargetCommand=null;naturalRouteTargetQueuedOwner=null;naturalRouteTargetQueuedState=null;if(string.IsNullOrEmpty(spec))return false;
   var parts=spec.Split(':');if(parts.Length!=2)throw new ArgumentException("Expected --moonlit-route-target=scene:zero-based-command-PC");
   int scene=int.Parse(parts[0]),pc=int.Parse(parts[1]);var source=chapter.scenes.Single(s=>s.id==scene);
   if(scene!=entry||(uint)pc>=(uint)source.commands.Length)throw new ArgumentException("Local target must be in the requested scene entry");
   naturalRouteTargetCommand=source.commands[pc];
   naturalRouteTarget=new NaturalRouteTargetEvidence{entry=entry,targetScene=scene,targetCommandPc=pc,targetOp=naturalRouteTargetCommand.op};return true;
  }
  void ObserveNaturalRouteTarget(RuntimeEvent ev)
  {
   if(naturalRouteTarget==null||naturalRouteTarget.sampled||ev==null)return;
   if(ReferenceEquals(ev.command,naturalRouteTargetCommand)){naturalRouteTarget.targetObserved=true;naturalRouteTarget.targetFrame=Time.frameCount;}
   if(naturalRouteTarget.targetObserved&&ev.command?.op=="FADS")
   {
    if(!naturalRouteTarget.postTargetFadsObserved){naturalRouteTarget.firstFadsScene=machine.State.scene;naturalRouteTarget.firstFadsCommandPc=machine.State.pc-1;}
    naturalRouteTarget.postTargetFadsObserved=true;naturalRouteTarget.lastFadsScene=machine.State.scene;naturalRouteTarget.lastFadsCommandPc=machine.State.pc-1;
   }
  }
  void ObserveNaturalRouteTargetQueued(StoryMachine owner,RuntimeState state)
  {
   if(naturalRouteTarget==null||!naturalRouteTarget.targetObserved||naturalRouteTarget.sampled)return;
   naturalRouteTargetQueuedOwner=owner;naturalRouteTargetQueuedState=state;
   naturalRouteTargetQueuedScene=state.scene;naturalRouteTargetQueuedPc=state.pc-1;
  }
  void ObserveNaturalRouteTargetSubmission(StoryMachine owner,RuntimeState state,bool accepted)
  {
   var r=naturalRouteTarget;
   if(r==null||r.sampled||!r.targetObserved||owner!=naturalRouteTargetQueuedOwner||state!=naturalRouteTargetQueuedState)return;
   r.submissions.Add(new NaturalRouteTargetSubmission{scene=naturalRouteTargetQueuedScene,commandPc=naturalRouteTargetQueuedPc,frame=Time.frameCount,accepted=accepted});
   if(accepted){r.postTargetAccepted=true;r.acceptedScene=naturalRouteTargetQueuedScene;r.acceptedCommandPc=naturalRouteTargetQueuedPc;r.acceptedFrame=Time.frameCount;}
   naturalRouteTargetQueuedOwner=null;naturalRouteTargetQueuedState=null;
  }
  bool TrySampleNaturalRouteTarget()
  {
   // Called after WaitForEndOfFrame: LateUpdate has flushed the actual FADS
   // queue. Required includes the renderer's proven plain-transition path.
   var r=naturalRouteTarget;
   if(r==null||!r.targetObserved||!r.postTargetFadsObserved||!r.postTargetAccepted||machine==null||pendingNativeStageOwner!=null||!stage.CompositionPlanRequired)return false;
   var state=machine.State;var layers=state.stageCommitted?state.visibleLayers:state.layers;
   r.sampled=true;r.sampleScene=state.scene;r.samplePcAfter=state.pc;r.sampleFrame=Time.frameCount;
   r.planRequired=stage.CompositionPlanRequired;r.planPresent=stage.CompositionPlan!=null;r.transition=stage.IsTransitioning;
   r.layerCount=layers.Count;r.validSlotCount=layers.Count(l=>l!=null&&(uint)l.slot<40);
   r.invalidSlots=layers.Where(l=>l==null||(uint)l.slot>=40).Select(l=>l==null?int.MinValue:l.slot).ToArray();
   r.normalClocks=!smoke&&!nativeSkip&&!sceneJumping&&!uiAuditManual&&!choiceAuditManual&&!nativeTransitionManual&&!nativeGlobalFadeManual;
   r.passed=r.targetObserved&&r.postTargetFadsObserved&&r.postTargetAccepted&&r.planRequired&&r.planPresent&&r.invalidSlots.Length==0&&r.normalClocks;
   return true;
  }
  void FinishNaturalRouteTarget(Action<string,bool,string> check)
  {
   var r=naturalRouteTarget;if(r==null)return;
   check("local target source command executed",r.targetObserved,r.targetScene+":"+r.targetCommandPc+" "+r.targetOp);
   check("local target FADS accepted by renderer",r.postTargetAccepted,"accepted="+r.acceptedScene+":"+r.acceptedCommandPc+" frame="+r.acceptedFrame+" rejected="+r.submissions.Count(s=>!s.accepted));
   check("local target post-FADS required renderer sampled",r.sampled&&r.postTargetFadsObserved&&r.planRequired,"firstFads="+r.firstFadsScene+":"+r.firstFadsCommandPc+" sample="+r.sampleScene+":"+r.samplePcAfter);
   check("local target required plan exists",r.sampled&&r.planRequired&&r.planPresent,"required="+r.planRequired+" present="+r.planPresent);
   check("local target visible slots valid",r.sampled&&r.layerCount==r.validSlotCount&&r.invalidSlots.Length==0,"valid="+r.validSlotCount+" total="+r.layerCount+" invalid="+string.Join(",",r.invalidSlots));
   check("local target retains normal clocks",r.sampled&&r.normalClocks,"");
   File.WriteAllText(Path.Combine(SmokeRoot,"route-target-evidence.json"),JsonUtility.ToJson(r,true));
   naturalRouteTarget=null;naturalRouteTargetCommand=null;naturalRouteTargetQueuedOwner=null;naturalRouteTargetQueuedState=null;
  }
 }
}
