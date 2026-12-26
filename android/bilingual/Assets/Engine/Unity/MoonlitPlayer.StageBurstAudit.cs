using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class StageBurstReport {public string version;public int peak,lastLine;public bool passed;}
        // Android intent extras: moonlit.fullAudit and moonlit.stageBurst
        IEnumerator StageBurstAudit()
        {
            void Require(bool ok,string message)
            {
                if(!ok)throw new InvalidOperationException(message);
                Debug.Log("Stage burst: "+message);
            }
            Require(IsVerification&&SaveRoot!=LegacyFullStorySaveRoot,"isolated saves");
            pcInputAuditRunning=uiAuditManual=true;
            StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();
            titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);
            menuOpen=backlog=auto=nativeSkip=sceneJumping=smoke=false;
            // Reconstruct the checkpoint from the shipped script. Only setup
            // skips waits. From 32955 on use LoadFrom, Advance and real clocks.
            var trace=new StoryMachine(chapter,717);
            for(int i=0;i<20000&&!trace.State.ended;i++)
            {
                var ev=trace.Step();
                if(ev.kind==EventKind.Wait){trace.SkipNativeEffectWait();trace.Tick(3,false);}
                if(ev.kind==EventKind.Choices)trace.Choose(0);
                if(ev.kind!=EventKind.Dialogue)continue;
                if(trace.State.lineId==32955)break;
                trace.Advance();
            }
            Require(trace.State.scene==717&&trace.State.lineId==32955&&trace.State.pc==4166,"717 / 32955 / 4166");
            string slot=Path.Combine(SaveRoot,"stage-burst.json");
            string saved=JsonUtility.ToJson(trace.State);
            File.WriteAllText(slot,saved);
            LoadFrom(slot);
            float deadline=Time.realtimeSinceStartup+240;
            int peak=0;
            for(int step=0;step<7;step++)
            {
                do
                {
                    yield return new WaitForEndOfFrame();
                    peak=Math.Max(peak,stage.FrameSyncCount);
                    if(Time.realtimeSinceStartup>deadline||machine==null||machine.State.ended)
                        throw new InvalidOperationException("Playback stopped at "+machine?.State.pc);
                }while(busy||!machine.State.awaitingLine||stage.IsTransitioning);
                var state=machine.State;
                Require(state.lineId==32955+step,"line "+state.lineId+" pc="+state.pc+" peak="+peak);
                if(step==1)
                {
                    Require(state.pc==4490&&state.visibleLayers.Any(l=>l.animation==12450),"loop present at 32956");
                    int before=state.visibleLayers.First(l=>l.animation==12450).animationFrame;
                    yield return new WaitForSecondsRealtime(.25f);
                    Require(state.visibleLayers.First(l=>l.animation==12450).animationFrame>before,"loop advances");
                }
                if(step==6)break;
                CompleteTextReveal();
                yield return null;
                Advance();
                if(step==1)Require(state.pc==4644&&pendingNativeStageOwner==machine&&stage.FrameSyncCount==1,
                    "56 immediate commands rendered one outgoing frame, pc="+state.pc+" syncs="+stage.FrameSyncCount);
            }
            Require(peak<=3,"bounded submissions including timed transition and completion: "+peak);
            Require(File.ReadAllText(slot)==saved,"checkpoint unchanged");
            StopExecution();StopAudio();
            var sample=new StoryMachine(chapter,717);
            var layer=new Layer{slot=2,animation=12449,asset="WHITE"};
            sample.State.layers.Add(layer.Copy());sample.State.visibleLayers.Add(layer);
            Require(sample.Tick(300,false)&&!sample.Tick(1,false),"one-shot finishes and idles");
            Require(layer.animationFrame==sample.State.layers[0].animationFrame&&layer.animationFrame>0,"saved and live clocks agree");
            layer.animation=int.MaxValue;
            Require(!sample.Tick(1,false),"missing track does not redraw");
            File.WriteAllText(Path.Combine(SmokeRoot,"stage-burst.json"),JsonUtility.ToJson(new StageBurstReport{
                version=Application.version,peak=peak,lastLine=machine.State.lineId,passed=true
            }));
            Application.Quit(0);
        }
    }
}
