using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  // Native numerical expectations come from the original CPU probes. The
  // callback checks also exercise this build's Mono rounding and GPU mix.
  IEnumerator AuditNativeTransitionClock(Chapter source)
  {
   bool priorManual=nativeTransitionManual,priorInput=pcInputAuditRunning,priorRead=currentLineWasRead;
   bool priorGlobal=nativeGlobalFadeManual;
   nativeTransitionManual=nativeGlobalFadeManual=pcInputAuditRunning=true;
   int Bits(float x)=>BitConverter.SingleToInt32Bits(x);
   bool Same(float a,float b)=>Bits(a)==Bits(b);
   void Check(string label,bool ok,string detail="")=>MotionCheck("Native FADS clock: "+label,ok,detail);
   var info=resources.Info("WHITE");
   RuntimeState Image(double red,double blue,int mode=0,int ms=1000,int mask=0)=>new RuntimeState{
    stageCommitted=true,nativeTransitionMode=mode,nativeTransitionDurationMs=ms,nativeTransitionMask=mask,nativeTransitionTypes=new int[40],
    visibleLayers=new List<Layer>{new Layer{slot=0,asset="WHITE",priority=1,centerX=info.centerX,centerY=info.centerY,red=red,green=0,blue=blue}}};
   void Seed()=>stage.BeginTransition(Image(1,0),0);
   float PixelError(float progress){var c=stage.CompositePixel(960,540);return Mathf.Max(Mathf.Abs(c.r-(1-progress)),Mathf.Abs(c.g),Mathf.Abs(c.b-progress));}
   try
   {
    StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=false;smoke=sceneJumping=auto=nativeSkip=backlog=false;
    Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
    chapter=new Chapter{format=1,entryScene=1,media=source.media,animations=source.animations,filters=source.filters,
     lines=Enumerable.Range(1,5).Select(i=>new Line{id=i,ja="原版遷移時刻確認 "+i}).ToArray(),scenes=new[]{new Scene{id=1,name="Native FADS clock fixture",commands=new[]{C("ZZ","START"),C("STCH","0","WHITE","240","136","1000","255","1"),C("FADS","1","0"),C("ZM","$1"),C("FADS","1","1000"),C("ZM","$2"),C("FADS","2","1000","13"),C("ZM","$3"),C("STCH","0","BLACK","240","136","1000","255","1"),C("FADS","1","1000","13"),C("ZM","$4"),C("FADS","0","0"),C("ZM","$5")}}}};
    NewGame(1);yield return MotionWaitLine(1);
    Advance();yield return MotionWaitLine(2);Check("actual Run retains positive mode1 integer duration",machine.State.nativeTransitionMode==1&&machine.State.nativeTransitionDurationMs==1000&&stage.IsTransitioning&&Same(stage.NativeClockRemaining,1));
    Advance();yield return MotionWaitLine(3);Check("actual Run selects mode2 RULE clock",machine.State.nativeTransitionMode==2&&machine.State.nativeTransitionDurationMs==1000&&machine.State.nativeTransitionMask==13&&stage.NativeClockMaskIndex==12&&Same(stage.NativeClockRemaining,1));
    Advance();yield return MotionWaitLine(4);Check("mode1 masked rejection leaves pending resource separate from live",machine.State.layers.Single(l=>l.slot==0).asset=="BLACK"&&machine.State.visibleLayers.Single(l=>l.slot==0).asset=="WHITE"&&stage.View(0).texture.name==resources.Image("WHITE").name);
    Advance();yield return MotionWaitLine(5);Check("next accepted FADS commits the waiting resource exactly once",machine.State.visibleLayers.Single(l=>l.slot==0).asset=="BLACK"&&!stage.IsTransitioning);StopExecution();
    foreach(int mode in new[]{0,1})
    {
     Seed();var state=Image(0,1,mode);stage.BeginNativeTransition(state);
     Check("mode"+mode+" initializer keeps full remaining",Same(stage.NativeClockRemaining,1)&&Same(stage.NativeClockStep,-.016666000708937645f)&&stage.NativeClockMaskIndex==-1&&PixelError(0)<2.1f/255);
     stage.TickDisplayFrames(1,1);
     Check("mode"+mode+" first original display update",Same(stage.NativeClockRemaining,.9833340048789978f)&&PixelError(1-stage.NativeClockRemaining)<2.1f/255);
     for(int i=1;i<60;i++)stage.TickDisplayFrames(1,1);
     Check("mode"+mode+" retains original frame60 residual",Same(stage.NativeClockRemaining,.000040236860513687134f)&&stage.IsTransitioning);
     stage.TickDisplayFrames(1,1);
     Check("mode"+mode+" completes on original update61",Same(stage.NativeClockRemaining,0)&&Same(stage.NativeClockStep,0)&&!stage.IsTransitioning&&PixelError(1)<2.1f/255);
    }
    Seed();var masked=Image(0,1,2,1000,13);stage.BeginNativeTransition(masked);
    Check("positive RULE request selects native zero-based index",stage.NativeClockMaskIndex==12&&Same(stage.NativeClockRemaining,1));
    stage.TickDisplayFrames(1,33);
    Check("skip33 advances instead of settling immediately",Same(stage.NativeClockRemaining,.45002198219299316f)&&stage.IsTransitioning&&stage.NativeClockMaskIndex==12);
    stage.TickDisplayFrames(1,33);
    Check("skip33 completes and releases current RULE",Same(stage.NativeClockRemaining,0)&&Same(stage.NativeClockStep,0)&&stage.NativeClockMaskIndex==-1&&PixelError(1)<2.1f/255);
    Check("completion preserves raw command mask",masked.nativeTransitionMask==13&&masked.nativeTransitionDurationMs==1000);
    stage.TickDisplayFrames(1,33);Check("inactive update cannot resurrect prior mask",stage.NativeClockMaskIndex==-1&&Same(stage.NativeClockRemaining,0));
    Seed();stage.BeginNativeTransition(Image(0,1,2,1000,13));stage.TickDisplayFrames(1,1);
    float prior=stage.NativeClockRemaining;stage.BeginNativeTransition(Image(1,0,1,1000,19),true);
    Check("mode1 preserved positive mask does not arm new clock",stage.NativeClockMaskIndex==12&&Same(stage.NativeClockRemaining,prior));
    stage.BeginNativeTransition(Image(0,1,0,1000,0),true);
    Check("raw zero mask clears even with preserve flag",stage.NativeClockMaskIndex==-1&&Same(stage.NativeClockRemaining,1));
    foreach(int mode in new[]{0,1,2}){Seed();stage.BeginNativeTransition(Image(0,1,mode,0));Check("mode"+mode+" zero duration is immediate copy",!stage.IsTransitioning&&Same(stage.NativeClockStep,0)&&PixelError(1)<2.1f/255);}
    Seed();var sync=Image(0,1);stage.BeginNativeTransition(sync);stage.TickDisplayFrames(2,1);prior=stage.NativeClockRemaining;stage.Sync(sync);
    Check("presentation Sync retains existing display clock",Same(stage.NativeClockRemaining,prior)&&Same(stage.NativeClockStep,-.016666000708937645f));

    // Run the actual production callback, rather than a test-only timer. This
    // also catches a duplicate automatic callback later in the same frame.
    currentLineWasRead=true;SetTextHidden(false);menuOpen=false;nativeSkip=false;
    // Earlier fixture may resume at EndOfFrame. Move to the coroutine slot
    // before LateUpdate so the automatic callback belongs to this same frame.
    yield return null;
    Seed();stage.BeginNativeTransition(Image(0,1));nativeTransitionManual=false;transitionTickFrame=-1;
    int frames=NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0));
    var expected=new NativeTransitionClockState();NativeTransitionClock.StartTimed(expected,0,1000);NativeTransitionClock.Tick(expected,frames,1);
    LateUpdate();Check("commit then actual callback advances once",Same(stage.NativeClockRemaining,expected.remaining)&&PixelError(1-expected.remaining)<2.1f/255);
    prior=stage.NativeClockRemaining;LateUpdate();Check("same display frame cannot advance twice",Same(stage.NativeClockRemaining,prior));
    yield return new WaitForEndOfFrame();Check("scheduled callback does not duplicate explicit same-frame update",Same(stage.NativeClockRemaining,prior));

    nativeTransitionManual=true;Seed();stage.BeginNativeTransition(Image(0,1));ShowPause();nativeTransitionManual=false;transitionTickFrame=-1;
    frames=NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0));expected=new NativeTransitionClockState();NativeTransitionClock.StartTimed(expected,0,1000);NativeTransitionClock.Tick(expected,frames,1);
    LateUpdate();Check("actual system menu callback continues at multiplier1",menuOpen&&Same(stage.NativeClockRemaining,expected.remaining));
    prior=stage.NativeClockRemaining;yield return null;yield return new WaitForEndOfFrame();Check("scheduled menu frame also advances clock",stage.NativeClockRemaining<prior);
    CompleteResumeGame();nativeTransitionManual=true;Seed();stage.BeginNativeTransition(Image(0,1));nativeSkip=true;currentLineWasRead=true;nativeTransitionManual=false;transitionTickFrame=-1;
    frames=NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0));expected=new NativeTransitionClockState();NativeTransitionClock.StartTimed(expected,0,1000);NativeTransitionClock.Tick(expected,frames,33);
    LateUpdate();Check("persistent skip reaches actual callback multiplier33",Fast&&Same(stage.NativeClockRemaining,expected.remaining)&&PixelError(1-expected.remaining)<2.1f/255,"remaining="+stage.NativeClockRemaining+" frames="+frames);
    nativeSkip=false;ShowTitle();prior=stage.NativeClockRemaining;transitionTickFrame=-1;LateUpdate();Check("title surface does not advance display clock",Same(stage.NativeClockRemaining,prior));
   }
   finally
   {
    nativeTransitionManual=true;stage.BeginTransition(new RuntimeState(),0);StopExecution();CloseAuxiliary();StopTitleMovie();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=false;nativeSkip=auto=smoke=sceneJumping=false;
    currentLineWasRead=priorRead;pcInputAuditRunning=priorInput;nativeGlobalFadeManual=priorGlobal;nativeTransitionManual=priorManual;
   }
  }
 }
}
