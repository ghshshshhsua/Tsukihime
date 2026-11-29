using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        // Plumbing audit only: scheduler/metadata and production sibling ordering.
        // Reference-group pixels still use the existing renderer pending RT routing.
        IEnumerator AuditNativeCompositionPlan()
        {
            var info=resources.Info("WHITE");
            Layer L(int slot,int priority)=>new Layer{slot=slot,asset="WHITE",priority=priority,centerX=info.centerX,centerY=info.centerY};
            var first=L(7,20);var second=L(2,20);first.cropReference=second.cropReference=9;
            var basis=L(9,0);basis.cropX=400;basis.cropY=200;basis.cropWidth=800;basis.cropHeight=600;
            var state=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{first,second,basis}};
            stage.BeginTransition(state,0);yield return new WaitForEndOfFrame();
            var plan=stage.CompositionPlan;
            MotionCheck("Composition plan: stable native metadata reaches original scheduler",plan!=null&&plan.steps.Count==2);
            MotionCheck("Composition plan: equal priority sorts native slots",plan!=null&&plan.steps.Select(s=>s.slot).SequenceEqual(new[]{2,7})&&stage.View(2).transform.GetSiblingIndex()<stage.View(7).transform.GetSiblingIndex());
            MotionCheck("Composition plan: missing-priority reference basis promotes one group",plan!=null&&plan.steps[0].count==1&&plan.steps[1].count==2&&plan.effectiveReferences[9]==9);
            first.alpha=0;first.filter=1;stage.Sync(state);
            MotionCheck("Composition plan: presence does not infer alpha or filters",stage.CompositionPlan!=null&&stage.CompositionPlan.steps.Single(s=>s.slot==7).draw);
            stage.BeginTransitionForAudit(state);
            MotionCheck("Composition plan: transition suppression remains outside stable adapter",stage.CompositionPlan==null);
            stage.SetTransitionProgressForAudit(1);stage.Sync(state);
            MotionCheck("Composition plan: stable adapter resumes after transition completes",stage.CompositionPlan!=null);
            first.asset="UNKNOWN_NATIVE_COMPOSITION_FIXTURE";stage.Sync(state);
            MotionCheck("Composition plan: unknown native metadata retains prior renderer path",stage.CompositionPlan==null&&!stage.View(7).gameObject.activeSelf);
            // Counterexample to inferring count0 from cropReference<0: another live
            // layer promotes this otherwise eligible ordinary basis into count1.
            basis=L(9,10);basis.cropX=400;basis.cropY=200;basis.cropWidth=800;basis.cropHeight=600;basis.cropMode=2;basis.cropMargin=30;basis.scaleX=basis.scaleY=.1;
            var follower=L(10,20);follower.cropReference=9;follower.alpha=0;
            state=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{basis,follower}};
            stage.BeginTransition(state,0);yield return new WaitForEndOfFrame();
            var basisView=stage.View(9);
            MotionCheck("Composition plan: promoted basis disables ordinary alpha and coverage",basis.cropReference<0&&NativeLayerMaterial.CanUseNativeCropAlpha(basis,resources.Filter(0))&&stage.CompositionPlan!=null&&stage.CompositionPlan.steps.Single(s=>s.slot==9).count==1&&basisView.material.GetFloat("_NativeCropAlphaEnabled")==0&&basisView.uvRect==new Rect(0,0,1,1));
            follower.asset="UNKNOWN_NATIVE_COMPOSITION_FIXTURE";stage.Sync(state);
            MotionCheck("Composition plan: incoming reference guards basis when metadata plan is unavailable",stage.CompositionPlan==null&&basisView.material.GetFloat("_NativeCropAlphaEnabled")==0&&basisView.uvRect==new Rect(0,0,1,1));
            stage.BeginTransition(new RuntimeState(),0);yield return null;
        }
    }
}
