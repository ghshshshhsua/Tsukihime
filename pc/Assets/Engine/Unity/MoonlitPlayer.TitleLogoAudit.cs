using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class TitleLogoGolden{public bool passed;public TitleLogoSample[] logoSamples;}
        [Serializable] sealed class TitleLogoSample{public bool videoReady,leaving;public float cover,startLogo,logo,month,princess,subtitle;}
        IEnumerator AuditTitleLogoCurves(Action<string,bool> check)
        {
            var golden=JsonUtility.FromJson<TitleLogoGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-title-particle-golden.json")));
            check("Original logo draw-call oracle covers readiness cover and departure",golden.passed&&golden.logoSamples!=null&&golden.logoSamples.Length==16);
            foreach(var sample in golden.logoSamples)
            {
                if(!sample.videoReady)titleVideo.Stop();titleMovieFailed=false;
                titleExtra=0;titleExtraClosing=false;auxiliaryPage="";titleExitStep=titleExitCover=0;titlePendingAction=sample.leaving?()=>{}:(Action)null;
                titleLogo=sample.startLogo;titleProgress=Mathf.Clamp01(1-sample.cover-(sample.videoReady?.012f:0));
                bool ready=TitlePresentationReady;TickTitlePresentation(1);
                float error=Mathf.Max(Mathf.Abs(titleLogo-sample.logo),Mathf.Abs(titleMonth.color.a-sample.month),Mathf.Abs(titlePrincess.color.a-sample.princess),Mathf.Abs(titleSubtitle.color.a-sample.subtitle),Mathf.Abs(titleCover.color.a-sample.cover));
                check("Original logo branch ready="+sample.videoReady+" leaving="+sample.leaving+" cover="+sample.cover,ready==sample.videoReady&&error<.0001f);
            }
            titlePendingAction=null;ShowTitle();float deadline=Time.realtimeSinceStartup+20;while(!TitlePresentationReady&&Time.realtimeSinceStartup<deadline)yield return null;
            check("Logo branch audit restores prepared production title movie",titleVideo.isPrepared&&TitlePresentationReady);titleVideo.Pause();titleProgress=titleLogo=1;TickTitlePresentation(0);
        }
    }
}
