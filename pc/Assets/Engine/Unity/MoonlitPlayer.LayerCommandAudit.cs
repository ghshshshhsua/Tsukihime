using System.Collections;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditNativeLayerCommands(Chapter source)
        {
            Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
            chapter=new Chapter{format=1,entryScene=1,firstDayScene=1,media=source.media,animations=source.animations,filters=source.filters,lines=Enumerable.Range(1,3).Select(i=>new Line{id=i,ja="演出待機確認 "+i}).ToArray(),scenes=new[]{new Scene{id=1,name="isolated native effect wait",sha256="native layer commands",commands=new[]{C("ZZ","START"),C("STCH","11","WHITE","240","136","1000","255","110"),C("FADS","1","0"),C("STGS","11","255","0","200","0"),C("STCF","11","8"),C("ZM","$1"),C("STCH","11","WHITE","240","136","1000","255","110"),C("FADS","1","0"),C("STMA","11","22551"),C("SPMA","1"),C("ZM","$2"),C("SPMA","0"),C("STCF","11","32"),C("ZM","$3")}}}};
            smoke=false;NewGame(1);yield return new WaitForSecondsRealtime(.04f);
            MotionCheck("Real Run STCF blocks script while alpha effect active",busy&&machine.NativeEffectWaitActive&&!machine.State.awaitingLine);
            menuOpen=true;var paused=machine.State.visibleLayers.Single().alpha;int pc=machine.State.pc;yield return new WaitForSecondsRealtime(.12f);
            MotionCheck("Menu pauses real STCF effect and script clock",machine.State.pc==pc&&machine.State.visibleLayers.Single().alpha==paused&&busy);
            menuOpen=false;yield return MotionWaitLine(1);MotionCheck("STCF resumes dialogue after alpha completion",!machine.NativeEffectWaitActive&&machine.State.visibleLayers.Single().alpha==0);
            Advance();yield return MotionWaitLine(2);int frame=machine.State.visibleLayers.Single().animationFrame;yield return new WaitForSecondsRealtime(.12f);
            MotionCheck("SPMA freezes actual displayed animation",machine.State.visibleLayers.Single().animationPaused&&machine.State.visibleLayers.Single().animationFrame==frame);
            Advance();yield return MotionWaitLine(3);MotionCheck("Resume plus STCF waits for non-loop animation end",!machine.State.visibleLayers.Single().animationPaused&&machine.State.visibleLayers.Single().animationFrame>=60&&!machine.NativeEffectWaitActive);
        }
    }
}
