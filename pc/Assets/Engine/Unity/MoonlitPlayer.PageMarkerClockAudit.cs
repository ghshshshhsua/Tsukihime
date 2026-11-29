using System;
using System.IO;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class MarkerClockGolden {public bool passed;public MarkerClockSequence[] sequences;}
        [Serializable] sealed class MarkerClockSequence {public string name;public int initialTicks;public float initialFade;public MarkerClockStep[] steps;}
        [Serializable] sealed class MarkerClockStep {public string label;public int deviceFrames,windowType,ticks,frame,alpha;public bool ready,waiting,suppressed,callback,drawRoute,pageEnds,alternateWindow,drawn;public float bodyVisibility,entryVisibility,fade;public int[] pen;}
        // Adds exactly8 Body audit checks. Ordinary types0/1 are used by the
        // production fixture; original type2 is only a shared-clock golden.
        void AuditNativePageMarkerClock()
        {
            var golden=JsonUtility.FromJson<MarkerClockGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-marker-clock-golden.json")));
            bool phase=golden.passed,fade=golden.passed;int steps=0;
            foreach(var sequence in golden.sequences)
            {
                var clock=new NativePageMarkerClock(sequence.initialTicks,sequence.initialFade);
                foreach(var s in sequence.steps)
                {
                    clock.TickVisibility(s.callback,s.bodyVisibility,s.ready,s.waiting);
                    int type=s.alternateWindow?2:s.windowType==1?(s.pageEnds?1:0):1;
                    var frame=clock.Draw(type,s.deviceFrames,s.callback&&s.bodyVisibility>0&&s.drawRoute&&!s.suppressed&&(s.pen[0]>=0||s.pen[1]>0),s.bodyVisibility,s.entryVisibility);
                    phase&=clock.ticks==s.ticks&&frame.drawn==s.drawn&&(!frame.drawn||frame.frame==s.frame);
                    fade&=BitConverter.SingleToInt32Bits(clock.entryFade)==BitConverter.SingleToInt32Bits(s.fade)&&(!frame.drawn||frame.alphaByte==s.alpha);steps++;
                }
            }
            AuditCheckResult("marker display clock matches582 original callbacks",phase&&steps==582,"includes types0/1 cycles, shared type2 modulo and draw gates; steps="+steps);
            AuditCheckResult("marker fade and packed alpha match original float steps",fade,"one float0.1 per callback; visibility products, zero opacity and type1 half alpha");
            int priorTicks=nativePageMarkerClock.ticks;float priorFade=nativePageMarkerClock.entryFade;var priorFrame=nativePageMarkerFrame;
            bool priorMenu=menuOpen,priorBacklog=backlog,priorHidden=textHidden,priorBusy=busy,priorPage=machine.State.pageEnds;
            try
            {
                menuOpen=backlog=textHidden=busy=false;CompleteTextReveal();nativePageMarkerClock.ticks=0;nativePageMarkerClock.entryFade=0;
                TickNativePageMarkerDisplay(1);UpdateNativeUi();int alpha=((Color32)pageIndicator.color).a;
                AuditCheckResult("production marker starts with original entry fade",pageIndicator.gameObject.activeSelf&&nativePageMarkerClock.ticks==1&&nativePageMarkerClock.entryFade==.1f&&alpha==nativePageMarkerFrame.alphaByte,"ticks="+nativePageMarkerClock.ticks+" fade="+nativePageMarkerClock.entryFade+" alpha="+alpha);
                var uv=pageIndicator.uvRect;for(int i=0;i<4;i++)UpdateNativeUi();
                AuditCheckResult("pure UI refresh preserves marker phase and fade",nativePageMarkerClock.ticks==1&&nativePageMarkerClock.entryFade==.1f&&pageIndicator.uvRect==uv,"four UI refreshes without display callback");
                TickNativePageMarkerDisplay(1);UpdateNativeUi();var texture=pageIndicator.texture;
                AuditCheckResult("production marker advances one UV cell after2nativeTicks",nativePageMarkerClock.ticks==2&&Mathf.Abs(pageIndicator.uvRect.x-texture.height/(float)texture.width)<.00001f,"uv="+pageIndicator.uvRect);
                busy=true;TickNativePageMarkerDisplay(2);UpdateNativeUi();bool cleared=nativePageMarkerClock.entryFade==0&&nativePageMarkerClock.ticks==2&&!pageIndicator.gameObject.activeSelf;
                busy=false;TickNativePageMarkerDisplay(2);UpdateNativeUi();
                AuditCheckResult("busy text resets fade while preserving animation phase",cleared&&nativePageMarkerClock.entryFade==.1f&&nativePageMarkerClock.ticks==4,"waiting restart ticks="+nativePageMarkerClock.ticks+" fade="+nativePageMarkerClock.entryFade);
                textHidden=true;TickNativePageMarkerDisplay(2);UpdateNativeUi();bool hidden=nativePageMarkerClock.ticks==4&&nativePageMarkerClock.entryFade==.1f&&!pageIndicator.gameObject.activeSelf;
                textHidden=false;menuOpen=true;TickNativePageMarkerDisplay(2);UpdateNativeUi();
                AuditCheckResult("PC hidden and menu gates freeze marker state",hidden&&nativePageMarkerClock.ticks==4&&nativePageMarkerClock.entryFade==.1f&&!pageIndicator.gameObject.activeSelf,"PC callback/visibility adapter; original branch inputs independently golden tested");
                menuOpen=false;machine.State.pageEnds=true;nativePageMarkerClock.ticks=207;nativePageMarkerClock.entryFade=1;TickNativePageMarkerDisplay(1);UpdateNativeUi();texture=pageIndicator.texture;
                AuditCheckResult("production page marker holds original repeated terminal cell",nativePageMarkerClock.ticks==208&&nativePageMarkerFrame.type==1&&nativePageMarkerFrame.frame==103&&Mathf.Abs(pageIndicator.uvRect.x-103f*texture.height/texture.width)<.00001f,"source page frame table entry104 repeats entry103; uv="+pageIndicator.uvRect);
            }
            finally
            {
                menuOpen=priorMenu;backlog=priorBacklog;textHidden=priorHidden;busy=priorBusy;machine.State.pageEnds=priorPage;
                nativePageMarkerClock.ticks=priorTicks;nativePageMarkerClock.entryFade=priorFade;nativePageMarkerFrame=priorFrame;UpdateNativeUi();
            }
        }
    }
}
