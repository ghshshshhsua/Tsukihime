namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        // A host owning the original transition/mask device accepts the FADS
        // request before copying pending state. Offline script consumers have
        // no device gate and retain immediate Step commit semantics.
        public bool DeferNativeStageCommit {get;set;}
        public void CommitPendingNativeStage()
        {RegisterNativeCgStage();State.visibleLayers=CommitNativeStraLayers();State.stageCommitted=true;}
    }
}
