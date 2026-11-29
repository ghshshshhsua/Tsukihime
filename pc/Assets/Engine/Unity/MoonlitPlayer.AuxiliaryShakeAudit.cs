using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditNativeAuxiliaryShake(Chapter source)
  {
   Command C(string op,params string[] a)=>new Command{op=op,args=a};
   chapter=new Chapter{format=1,entryScene=1,media=source.media,animations=source.animations,filters=source.filters,lines=new[]{new Line{id=1,ja="正弦揺れ"},new Line{id=2,ja="可変揺れ"},new Line{id=3,ja="停止"}},scenes=new[]{new Scene{id=1,name="auxiliary shake run",sha256="auxiliary functional fixture",commands=new[]{C("ZZ","START"),C("STCH","11","IMG0007","240","136","500","255","110"),C("FADS","1","0"),C("SHK2","11","30","45","200","5000"),C("ZM","$1"),C("SSW2","11","7","15","100","200","1","-1"),C("ZM","$2"),C("SSS2","11"),C("ZM","$3")}}}};
   smoke=false;NewGame(1);yield return MotionWaitLine(1);
   float deadline=Time.realtimeSinceStartup+3;while(Mathf.Abs(machine.State.visibleLayers.First(l=>l.slot==11).shakeOther.x)<.01f&&Time.realtimeSinceStartup<deadline)yield return null;
   var state=machine.State.visibleLayers.First(l=>l.slot==11).shakeOther;MotionCheck("SHK2 drives actual display while dialogue waits",state.mode==2&&Mathf.Abs(state.x)>.01f&&Mathf.Abs(stage.View(11).rectTransform.anchoredPosition.x)>.01f);
   menuOpen=true;int elapsed=state.elapsed;yield return null;yield return null;MotionCheck("Auxiliary shake menu freezes clock",state.elapsed==elapsed);menuOpen=false;
   Advance();yield return MotionWaitLine(2);yield return null;menuOpen=true;
   state=machine.State.visibleLayers.First(l=>l.slot==11).shakeOther;MotionCheck("SSW2 drives variable wave channel",state.mode==3&&!float.IsNaN(state.x)&&!float.IsNaN(state.y));
   string path=Path.Combine(SaveRoot,"auxiliary-shake-slot.json");SaveTo(path);ulong random=machine.State.nativeSdkRandState;int phase=state.phase;LoadFrom(path);menuOpen=true;
   deadline=Time.realtimeSinceStartup+15;while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
   state=machine.State.visibleLayers.First(l=>l.slot==11).shakeOther;MotionCheck("Unity save restores 64-bit SDK state and wave phase",machine.State.nativeSdkRandState==random&&state.phase==phase);
   menuOpen=false;Advance();yield return MotionWaitLine(3);state=machine.State.visibleLayers.First(l=>l.slot==11).shakeOther;MotionCheck("SSS2 stops shared auxiliary display channel immediately",state.mode==0&&Mathf.Abs(stage.View(11).rectTransform.anchoredPosition.x)<.01f);
  }
 }
}
