using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditNativeGlobalShake(Chapter source)
        {
            Command C(string op,params string[] a)=>new Command{op=op,args=a};
            chapter=new Chapter{format=1,entryScene=1,media=source.media,animations=source.animations,filters=source.filters,lines=Enumerable.Range(1,4).Select(i=>new Line{id=i,ja="全体振動 "+i}).ToArray(),scenes=new[]{new Scene{id=1,name="native global shake lifecycle",sha256="global shake functional fixture",commands=new[]{C("ZZ","START"),C("STCH","11","IMG0007","240","136","1000","255","110"),C("FADS","1","0"),C("ZM","$1"),C("SHOK","40","60","300","8"),C("ZM","$2"),C("SHAF"),C("ZM","$3"),C("SHOK","10","20","300","3","1000"),C("ZM","$4")}}}};
            smoke=false;NewGame(1);yield return MotionWaitLine(1);Vector2 baseline=stage.View(11).rectTransform.anchoredPosition;
            Advance();yield return MotionWaitLine(2);
            // Run can reach the next dialogue in the same rendered frame. Wait
            // for the first real logic tick before asserting a nonzero offset.
            while(machine.State.globalShake.phase==0&&machine.State.globalShake.remaining>0)yield return null;
            yield return new WaitForEndOfFrame();var shake=machine.State.globalShake;
            MotionCheck("SHOK production Run starts a saved global channel",shake!=null&&shake.mode==1&&shake.remaining>0&&!machine.State.diagnostics.Any(x=>x.Contains("SHOK")));
            NativeGlobalShake.ImageOffset(shake,resources.Info("IMG0007"),out float x,out float y);
            MotionCheck("SHOK actual Run updates production image",Vector2.Distance(stage.View(11).rectTransform.anchoredPosition,baseline+new Vector2(x,-y))<.001f&&(Mathf.Abs(x)+Mathf.Abs(y))>.1f,"actual "+stage.View(11).rectTransform.anchoredPosition+" expected "+(baseline+new Vector2(x,-y))+" phase "+shake.phase);
            menuOpen=true;int remaining=shake.remaining;float phase=shake.phase;yield return null;yield return null;
            MotionCheck("SHOK menu pauses the global logic clock",shake.remaining==remaining&&shake.phase==phase);
            string path=Path.Combine(SaveRoot,"global-shake.json");SaveTo(path);var saved=JsonUtility.FromJson<RuntimeState>(File.ReadAllText(path));
            MotionCheck("SHOK normal save contains complete phase",saved.globalShake!=null&&saved.globalShake.phase==phase&&saved.globalShake.remaining==remaining);
            menuOpen=false;Advance();yield return MotionWaitLine(3);
            while(machine.State.globalShake.x!=0||machine.State.globalShake.y!=0)yield return null;
            yield return new WaitForEndOfFrame();
            MotionCheck("SHAF empty stops and redraws production image",machine.State.globalShake.remaining==0&&Vector2.Distance(stage.View(11).rectTransform.anchoredPosition,baseline)<.001f);
            Advance();yield return MotionWaitLine(4);menuOpen=true;
            MotionCheck("SHOK delayed start remains queued before activation",machine.State.globalShake.delay>0&&machine.State.globalShake.remaining==0);
        }
    }
}
