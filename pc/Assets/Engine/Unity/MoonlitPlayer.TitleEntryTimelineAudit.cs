using System;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class TitleEntryGolden { public bool passed;public string originalSha256;public TitleEntryFrame[] coldFrames; }
        [Serializable] sealed class TitleEntryFrame { public int frame,phase;public float progress,logo,blink; }
        void AuditTitleEntryTimeline(Action<string,bool> check)
        {
            var source=JsonUtility.FromJson<TitleEntryGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-title-entry-golden.json")));
            check("Original cold-title timeline has185 consecutive callbacks",source.passed&&source.coldFrames.Length==185&&source.coldFrames.Select((f,i)=>f.frame==i+1).All(v=>v)&&source.originalSha256=="dd24e36046b0080c23ec53a15569f30dcee3d2abb160cfd5b23bc1faca47bf34");
            titleProgress=titleLogo=titleBlink=titleExitCover=titleExitStep=titleExtra=0;titleBlinkSpeed=1f/120;titleExtraClosing=false;titlePendingAction=null;auxiliaryPage="";
            // Align at the first original case2 callback after playback is ready.
            // Decoder wall time is host-dependent; compare every subsequent draw.
            float worst=0;int observations=0;titleVideo.Pause();
            foreach(var frame in source.coldFrames.Where(f=>f.frame>=6))
            {
                TickTitlePresentation(1);float cover=1-frame.progress;bool entering=cover<.5f;
                float error=Mathf.Max(Mathf.Abs(titleProgress-frame.progress),Mathf.Abs(titleLogo-frame.logo),Mathf.Abs(titleBlink-frame.blink),Mathf.Abs(titleCover.color.a-cover),Mathf.Abs(titleBackground.localScale.x-(1+2*cover*cover)),Mathf.Abs(titleMonth.color.a-frame.logo),Mathf.Abs(titlePrincess.color.a-(entering?frame.logo*frame.logo:frame.logo)),Mathf.Abs(titleSubtitle.color.a-(entering?frame.logo*frame.logo*frame.logo:frame.logo)));
                worst=Mathf.Max(worst,error);observations+=8;
                if(frame.frame==6||frame.frame==47||frame.frame==89||frame.frame==167)
                {
                    Canvas.ForceUpdateCanvases();var capture=CaptureProductionCanvas();try{File.WriteAllBytes(Path.Combine(SmokeRoot,"title-entry-callback-"+frame.frame+".png"),capture.EncodeToPNG());}finally{Destroy(capture);}
                }
            }
            check("Original180-draw entry sequence matches1440 observations; max error="+worst,observations==1440&&worst<.00001f);
            titleParticles.Model.Reset();titleProgress=titleLogo=1;titleBlink=0;titleBlinkSpeed=1f/120;
        }
    }
}
