using System;
using Moonlit.Core;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        StoryMachine pendingNativeStageOwner;
        RuntimeState pendingNativeStageState;
        bool pendingNativeStagePreserveMask;
        RuntimeState dirtyStage;
        bool settleStage;
        void RequestStageRedraw(bool settle=false)
        {
            var state=machine.State;
            // Later commands (notably SGMA) can read the live pose in this
            // same script slice. Only defer the expensive GPU submission.
            NativeStagePresentation.Apply(state);
            settleStage=settle||(dirtyStage==state&&settleStage);
            dirtyStage=state;
        }
        void FlushStageRedraw()
        {
            var state=dirtyStage;bool settle=settleStage;
            dirtyStage=null;settleStage=false;
            if(state==null||state!=machine?.State)return;
            if(settle)stage.BeginTransition(state,0);
            else stage.Sync(state);
        }
        void QueueNativeStageSubmission()
        {
            if(pendingNativeStageOwner!=null)throw new InvalidOperationException("FADS crossed its native display boundary");
            // A timed dissolve needs the last live pose BEFORE the ordinary
            // tick and commit. An instant cut replaces it in LateUpdate.
            if(machine.State.nativeTransitionDurationMs>0)FlushStageRedraw();
            pendingNativeStageOwner=machine;pendingNativeStageState=machine.State;pendingNativeStagePreserveMask=Fast;
            ObserveNaturalRouteTargetQueued(machine,machine.State);
        }
        void ClearNativeStageSubmission(){pendingNativeStageOwner=null;pendingNativeStageState=null;dirtyStage=null;settleStage=false;}
        bool FlushNativeStageSubmission()
        {
            var owner=pendingNativeStageOwner;var state=pendingNativeStageState;bool preserve=pendingNativeStagePreserveMask;
            ClearNativeStageSubmission();
            if(owner==null||owner!=machine||state!=machine.State)return false;
            bool accepted=stage.BeginNativeTransition(state,preserve,owner.CommitPendingNativeStage);
            ObserveNaturalRouteTargetSubmission(owner,state,accepted);
            if(accepted)ObserveNativeCgRegistrations();
            if(!accepted)stage.Sync(state);
            return accepted;
        }
    }
}
