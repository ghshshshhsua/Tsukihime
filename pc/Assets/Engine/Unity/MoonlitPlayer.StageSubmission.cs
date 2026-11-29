using System;
using Moonlit.Core;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        StoryMachine pendingNativeStageOwner;
        RuntimeState pendingNativeStageState;
        bool pendingNativeStagePreserveMask;
        void QueueNativeStageSubmission()
        {
            if(pendingNativeStageOwner!=null)throw new InvalidOperationException("FADS crossed its native display boundary");
            pendingNativeStageOwner=machine;pendingNativeStageState=machine.State;pendingNativeStagePreserveMask=Fast;
            ObserveNaturalRouteTargetQueued(machine,machine.State);
        }
        void ClearNativeStageSubmission(){pendingNativeStageOwner=null;pendingNativeStageState=null;}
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
