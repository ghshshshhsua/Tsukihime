using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        bool nativeTransitionManual;
        int ordinaryTickFrame=-1;
        int transitionTickFrame=-1;
        bool NativeTitleSurface=>menuOpen&&((titleRoot!=null&&titleRoot.gameObject.activeInHierarchy)||
            (auxiliaryRoot!=null&&auxiliaryRoot.gameObject.activeInHierarchy&&pageReturnsToTitle));
        void LateUpdate()
        {
            if(stage==null||mobileAuditActive)return;
            if(nativeBootActive||nativeSceneReturning||NativeAutoScanPresentationFrozen)return;
            int noticeFrames=NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0));
            // Original48ac0 executes the script40ed0 before ordinary3c970,
            // then its final49550 transition block. Coroutine commits have
            // completed here; elapsed fractions must not carry between draws.
            if(!nativeTransitionManual&&machine!=null&&stage!=null&&!menuOpen&&!backlog&&ordinaryTickFrame!=Time.frameCount)
            {
                ordinaryTickFrame=Time.frameCount;
                int ordinaryMultiplier=NativeTransitionClock.FrameMultiplier(Fast?NativeTransitionClock.ControllerMultiplier(64):1,true);
                if(machine.Tick(noticeFrames*ordinaryMultiplier,false)&&pendingNativeStageOwner==null)RequestStageRedraw();
            }
            // The old live state advances first; pending state is copied only
            // at original3c970's commit phase. Capture the already displayed
            // old framebuffer, never a resubmitted pending/new frame.
            if(pendingNativeStageOwner!=null)FlushNativeStageSubmission();
            else FlushStageRedraw();
            if(!nativeTransitionManual&&machine!=null&&stage!=null&&!menuOpen&&!backlog)stage.AdvanceCompositionFrame();
            if(body is NativeBodyText nativeBody)nativeBody.SetMessageShake(machine?.State.nativeMessageShake);
            TickParallelPage();
            // PC controls provide the normal-game auto/skip and modal inputs.
            // Unmapped Switch acceleration/device bits remain disabled.
            TickNativeAutoScanNoticeAndMode(noticeFrames,NativeTitleSurface,menuOpen||backlog||textHidden,false,Fast);
            DrawNativeAutoScanOverlay();
            if(!uiAuditManual)
            {
                // Draw clocks run after this frame's script/text changes. Pure
                // UI refreshes never advance the shared marker animation.
                TickNativePageMarkerDisplay(NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0)));
                ApplyNativePageMarkerDisplay(machine!=null&&!busy&&!TextRevealing&&!menuOpen&&!backlog&&!textHidden&&machine.State.awaitingLine);
            }
            if(nativeTransitionManual||machine==null||stage==null||NativeTitleSurface||transitionTickFrame==Time.frameCount)return;
            transitionTickFrame=Time.frameCount;
            // Original 48ac0: the stage callback commits before 49550 advances
            // the newly armed clock. Coroutine commits finish before LateUpdate.
            int frames=NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0));
            // Native persistent skip is flags bit1 -> input64 -> multiplier33.
            // PC Ctrl intentionally requests the same skip action. The Switch
            // held-button acceleration counter has no proven host equivalent.
            int multiplier=NativeTransitionClock.FrameMultiplier(Fast?NativeTransitionClock.ControllerMultiplier(64):1,!menuOpen&&!backlog);
            stage.TickDisplayFrames(frames,multiplier);
        }
    }
}
