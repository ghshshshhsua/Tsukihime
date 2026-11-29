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
  IEnumerator AuditNativeRetainedLayers(Chapter source)
  {
   StopExecution();StopAudio();smoke=false;nativeSkip=auto=sceneJumping=false;
   Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
   chapter=new Chapter{format=1,entryScene=1,media=source.media,animations=source.animations,filters=source.filters,lines=Enumerable.Range(1,4).Select(i=>new Line{id=i,ja="保持状態確認"+i}).ToArray(),scenes=new[]{new Scene{id=1,name="original retained-slot production audit",sha256="retained-slots",commands=new[]{C("ZZ","START"),C("FADS","0","0"),C("STCH","18","WHITE","240","136","1000","0","110"),C("STMA","18","22571"),C("WTTM","2000"),C("ZM","$1"),C("SGMA","18","22572"),C("STMA","18","22572"),C("FADS","0","0"),C("ZM","$2"),C("STCC","18"),C("FADS","0","0"),C("ZM","$3"),C("STCH","18","WHITE","240","136","1000","255","110"),C("ZM","$4")}}}};
   NewGame(1);yield return MotionWaitLine(1);menuOpen=true;bool priorManual=nativeTransitionManual;nativeTransitionManual=true;
   var retained=machine.State.nativeRetainedLayers.Single(l=>l.slot==18);
   MotionCheck("Unloaded native slot animates before any image commit",machine.State.visibleLayers.Count==0&&retained.alpha==1&&retained.animation==22571&&MotionPixels().All(c=>c.maxColorComponent<.01f),"real Run STCH→STMA22571→2000ms; renderer remains empty");
   int savedClock=retained.animationFrame;double savedAlpha=retained.alpha;
   var snapshot=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State));machine.Restore(snapshot);retained=machine.State.nativeRetainedLayers.Single(l=>l.slot==18);
   MotionCheck("Host snapshot preserves native unloaded record provenance and clock",machine.State.nativeRetainedLayerFormat==1&&retained.animationFrame==savedClock&&retained.alpha==savedAlpha&&string.IsNullOrEmpty(retained.asset),"format="+machine.State.nativeRetainedLayerFormat+" clock="+savedClock+"→"+retained.animationFrame+" alpha="+savedAlpha+"→"+retained.alpha+" emptyResource="+string.IsNullOrEmpty(retained.asset));
   menuOpen=false;Advance();yield return MotionWaitLine(2);menuOpen=true;
   var keys=machine.State.animationOverrides.Single(a=>a.id==22572).keys;
   MotionCheck("SGMA captures unloaded opaque state and following fade starts opaque on GPU",keys[0].values[5]==255&&machine.State.visibleLayers.Single().alpha==1&&MotionPixels().All(c=>Mathf.Abs(c.r-1)<.01f),"source22571/22572, actual Run and final FADS render");
   machine.Tick(30,false);stage.Sync(machine.State);yield return new WaitForEndOfFrame();
   MotionCheck("Captured unloaded-slot fade reaches original half opacity on GPU",Math.Abs(machine.State.visibleLayers.Single().alpha-.5)<.00001&&MotionPixels().All(c=>Mathf.Abs(c.r-.5f)<1.01f/255),"native1000ms fade after30 display frames");
   menuOpen=false;Advance();yield return MotionWaitLine(3);menuOpen=true;machine.Tick(15,false);stage.Sync(machine.State);retained=machine.State.nativeRetainedLayers.Single(l=>l.slot==18);
   MotionCheck("Removing image preserves advancing native animation without stale pixels",machine.State.visibleLayers.Count==0&&retained.asset==null&&retained.animationFrame==45&&Math.Abs(retained.alpha-.25)<.00001&&MotionPixels().All(c=>c.maxColorComponent<.01f),"resource removal retains raw frame and next15 ticks; original3eff0 lifetime");
   menuOpen=false;Advance();yield return MotionWaitLine(4);menuOpen=true;retained=machine.State.nativeRetainedLayers.Single(l=>l.slot==18);
   MotionCheck("Next image request resets retained animation but preserves raw base",retained.animation==0&&retained.animationFrame==0&&Math.Abs(retained.alpha-.25)<.00001&&machine.State.layers.Single().alpha==1&&machine.State.visibleLayers.Count==0,"original32930 clear differs from replacing raw pose with pending request");
   File.WriteAllText(Path.Combine(SmokeRoot,"native-retained-player-snapshot.json"),JsonUtility.ToJson(machine.State,true));
   StopExecution();menuOpen=false;nativeTransitionManual=priorManual;
  }
 }
}
