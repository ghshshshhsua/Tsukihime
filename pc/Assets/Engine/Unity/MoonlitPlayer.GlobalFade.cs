using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        bool nativeGlobalFadeManual;
        void TickNativeGlobalFadePresentation()
        {
            if(nativeGlobalFadeManual||nativeSceneReturning)return;
            // 48ac0 game case2 -> 40ed0 (system/movie task) -> 3c970 -> 2f910.
            // System menus and story movies do not pause this display clock.
            bool titleSurface=menuOpen&&((titleRoot!=null&&titleRoot.gameObject.activeInHierarchy)||
                (auxiliaryRoot!=null&&auxiliaryRoot.gameObject.activeInHierarchy&&pageReturnsToTitle));
            if(machine==null||stage==null||titleSurface)return;
            // 3eb28 calls 2f910 once per display callback; only the separate
            // 2ef30 clock receives elapsed frames. A slow frame must not add ticks.
            bool fadeChanged=NativeGlobalFade.Tick(machine.State.globalFade);
            // Host adaptation: Unity elapsed time replaces the native profiler.
            // Preserve its integer conversion and cap, without fractional carry.
            int frames=NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0));
            if(machine.TickNativeStraDisplay(frames))stage.Sync(machine.State);
            else if(fadeChanged)stage.RefreshPresentation();
        }
    }
}
