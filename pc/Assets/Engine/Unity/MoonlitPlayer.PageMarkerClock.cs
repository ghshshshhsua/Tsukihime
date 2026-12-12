using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        readonly NativePageMarkerClock nativePageMarkerClock=new NativePageMarkerClock();
        NativePageMarkerFrame nativePageMarkerFrame;
        // Call once from Update, before pure UpdateNativeUi. Existing audit
        // callers of UpdateNativeUi must not contribute display callbacks.
        void TickNativePageMarkerDisplay(int nativeFrames)
        {
            bool callback=machine!=null&&!menuOpen&&!backlog;
            float windowVisibility=textHidden?0f:1f;
            bool ready=!TextRevealing,waiting=machine!=null&&!busy&&machine.State.awaitingLine;
            nativePageMarkerClock.TickVisibility(callback,windowVisibility,ready,waiting);
            if(machine==null||body==null){nativePageMarkerFrame=default;return;}
            var layout=NativePageMarkerPresentation.Measure(body,machine.State.pageEnds,(short)(int)machine.Get("F822"));
            bool allowed=callback&&!textHidden&&ready&&waiting&&(layout.logicalX>=0||layout.logicalY>0);
            nativePageMarkerFrame=nativePageMarkerClock.Draw(layout.type,nativeFrames,allowed,windowVisibility);
        }
        // Keep the existing waiting gate as the host UI eligibility adapter.
        // Source input mapping for menu/backlog is a documented PC boundary.
        void ApplyNativePageMarkerDisplay(bool waiting)
        {
            bool draw=waiting&&nativePageMarkerFrame.drawn;
            pageIndicator.gameObject.SetActive(draw);
            if(draw)NativePageMarkerPresentation.Apply(pageIndicator,body,originalUi,machine.State.pageEnds,(short)(int)machine.Get("F822"),nativePageMarkerFrame.frame,nativePageMarkerFrame.opacity);
            if(draw&&ParallelVisible)pageIndicator.rectTransform.anchoredPosition=parallelMarker+parallelRoot.anchoredPosition;
        }
    }
}
