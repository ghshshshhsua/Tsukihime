using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        // Intentionally probes before yielding: Sync renders the GPU target itself, while
        // Unity's Destroy is deferred until after Update. Waiting first hides that defect.
        IEnumerator AuditNativeStageLifecycle(Chapter source)
        {
            StopExecution();menuOpen=true;
            string captures=Path.Combine(SmokeRoot,"stage-lifecycle-"+Screen.width+"x"+Screen.height);Directory.CreateDirectory(captures);
            Layer White(int slot=11,int priority=110,string asset="WHITE")
            {
                var info=resources.Info("WHITE");
                return new Layer{slot=slot,asset=asset,priority=priority,centerX=info.centerX,centerY=info.centerY};
            }
            RuntimeState Display(params Layer[] layers)=>new RuntimeState{stageCommitted=true,layers=layers.Select(l=>l.Copy()).ToList(),visibleLayers=layers.Select(l=>l.Copy()).ToList()};
            var points=new[]{new Vector2Int(200,100),new Vector2Int(500,300),new Vector2Int(960,540),new Vector2Int(1400,700),new Vector2Int(1700,950)};
            bool Solid(float expected,out string detail)
            {
                var colors=stage.CompositePixels(points);float error=colors.Max(c=>Mathf.Max(Mathf.Abs(c.r-expected),Mathf.Abs(c.g-expected),Mathf.Abs(c.b-expected)));
                detail="expected "+expected+", max RGB error "+error+", samples "+string.Join(";",colors.Select(c=>c.ToString()));return error<=1.01f/255;
            }
            void Pixel(string name,float expected){bool passed=Solid(expected,out var detail);MotionCheck("Stage lifecycle: "+name,passed,detail);}
            stage.BeginTransition(Display(),0);yield return null;stage.Render();

            var state=Display(White());stage.BeginTransition(state,0);Pixel("white baseline",1);stage.SaveComposite(Path.Combine(captures,"01-before-white.png"));
            var view=stage.View(11);state.visibleLayers[0].asset="";stage.Sync(state);
            Pixel("same-slot empty asset clears current GPU immediately",0);
            stage.SaveComposite(Path.Combine(captures,"02-after-empty-asset.png"));
            MotionCheck("Stage lifecycle: empty asset has no active drawable",stage.View(11)==null||!stage.View(11).gameObject.activeInHierarchy);
            stage.Sync(state);Pixel("repeated empty asset Sync cannot resurrect old texture",0);
            state.visibleLayers[0].asset="WHITE";stage.Sync(state);Pixel("white returns after empty asset",1);
            state.visibleLayers[0].asset=null;stage.Sync(state);Pixel("same-slot null asset clears current GPU immediately",0);
            state.visibleLayers[0].asset="WHITE";stage.Sync(state);Pixel("white returns after null asset",1);
            state.visibleLayers[0].asset="__STAGE_LIFECYCLE_MISSING__";stage.Sync(state);Pixel("unknown nonempty asset hides previous texture",0);
            state.visibleLayers[0].asset="WHITE";stage.Sync(state);Pixel("valid resource reactivates missing-resource slot",1);
            state.visibleLayers[0].priority=0;stage.Sync(state);Pixel("priority zero disables existing view",0);
            state.visibleLayers[0].priority=-1;stage.Sync(state);Pixel("negative priority disables existing view",0);
            state.visibleLayers[0].priority=110;stage.Sync(state);Pixel("positive priority reactivates existing view",1);
            state.visibleLayers[0].alpha=0;stage.Sync(state);Pixel("zero alpha removes visible contribution",0);
            state.visibleLayers[0].alpha=1;stage.Sync(state);Pixel("opaque alpha restores existing view",1);

            view=stage.View(11);state.visibleLayers.Clear();stage.Sync(state);
            Pixel("removed layer clears current GPU in the same Sync",0);
            stage.SaveComposite(Path.Combine(captures,"03-after-remove-same-sync.png"));
            MotionCheck("Stage lifecycle: removed view is disabled before deferred Destroy",view==null||!view.gameObject.activeInHierarchy);
            yield return null;
            // No Render call here: the target produced by Sync must already be correct.
            Pixel("static GPU target stays cleared after deferred Destroy",0);
            stage.Render();Pixel("explicit redraw after destruction stays cleared",0);stage.SaveComposite(Path.Combine(captures,"04-after-remove-redraw.png"));

            state=Display(White(11,200));stage.Sync(state);Pixel("high-priority white before slot replacement",1);
            state=Display(White(12,100,"BLACK"));stage.Sync(state);
            Pixel("removed high-priority slot cannot cover its replacement",0);
            yield return null;stage.Render();

            state=Display(White());stage.BeginTransition(state,0);Pixel("transition outgoing fixture is white",1);
            stage.BeginTransitionForAudit(Display());Pixel("transition starts with prior composite",1);
            stage.SetTransitionProgressForAudit(.5f);Pixel("removed incoming layer produces half-faded black",.5f);stage.SaveComposite(Path.Combine(captures,"05-removed-transition-half.png"));
            stage.SetTransitionProgressForAudit(1);Pixel("completed transition clears removed incoming layer",0);
            yield return null;stage.Render();

            // Exercise actual pending/visible Core buffers without async player timing.
            Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
            var fixture=new Chapter{format=1,entryScene=1,firstDayScene=1,media=source.media,animations=source.animations,filters=source.filters,lines=new[]{new Line{id=1,ja="表示"},new Line{id=2,ja="保留"},new Line{id=3,ja="確定"},new Line{id=4,ja="非表示保留"},new Line{id=5,ja="非表示確定"}},scenes=new[]{new Scene{id=1,name="stage lifecycle pending buffers",sha256="isolated lifecycle fixture",commands=new[]{C("ZZ","START"),C("STCH","11","WHITE","240","136","1000","255","110"),C("FADS","1","0"),C("ZM","$1"),C("STCC","11"),C("ZM","$2"),C("FADS","1","0"),C("ZM","$3"),C("STCH","11","WHITE","240","136","1000","255","110"),C("FADS","1","0"),C("STCP","11","0"),C("ZM","$4"),C("FADS","1","0"),C("ZM","$5")}}}};
            var vm=new StoryMachine(fixture);
            void NextLine(){if(vm.State.awaitingLine)vm.Advance();for(int steps=0;steps<100;steps++){var next=vm.Step();if(next.kind==EventKind.Dialogue)return;}throw new System.InvalidOperationException("Stage lifecycle fixture did not reach dialogue");}
            NextLine();stage.BeginTransition(vm.State,0);Pixel("Core committed fixture is white",1);
            NextLine();stage.Sync(vm.State);Pixel("pending STCC retains committed GPU",1);
            MotionCheck("Stage lifecycle: STCC changes pending buffer only",vm.State.layers.Count==0&&vm.State.visibleLayers.Count==1);
            NextLine();stage.Sync(vm.State);Pixel("FADS commits STCC removal in same GPU render",0);
            yield return null;stage.Render();
            NextLine();stage.Sync(vm.State);Pixel("pending STCP zero retains committed white",1);
            MotionCheck("Stage lifecycle: STCP zero changes pending priority only",vm.State.layers.Single().priority==0&&vm.State.visibleLayers.Single().priority==110);
            NextLine();stage.Sync(vm.State);Pixel("FADS commits priority zero without a stale view",0);
            stage.BeginTransition(Display(),0);yield return null;stage.Render();
            yield return AuditNativeStageEffectIntegration();
        }
    }
}
