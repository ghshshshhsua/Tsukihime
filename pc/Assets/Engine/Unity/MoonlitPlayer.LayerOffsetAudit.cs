using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditNativeLayerOffset(Chapter source)
        {
            Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
            chapter=new Chapter{format=1,entryScene=1,media=source.media,animations=source.animations,filters=source.filters,
                lines=Enumerable.Range(1,5).Select(i=>new Line{id=i,ja="原版オフセット確認 "+i}).ToArray(),
                scenes=new[]{new Scene{id=1,name="SOXY production offset",sha256="SOXY isolated fixture",commands=new[]{
                    C("ZZ","START"),C("STCH","11","WHITE","240","136","500","255","110"),C("FADS","1","0"),C("ZM","$1"),
                    C("SOXY","11","999","-888","120","60"),C("ZM","$2"),C("FADS","1","0"),C("ZM","$3"),
                    C("STCH","11","WHITE","240","136","500","255","110"),C("FADS","1","0"),C("ZM","$4"),
                    C("SOXY","11","","","0","0"),C("FADS","1","0"),C("ZM","$5")}}}};
            smoke=false;NewGame(1);yield return MotionWaitLine(1);
            var position=stage.View(11).rectTransform.anchoredPosition;var before=stage.CompositePixel(500,540);
            Advance();yield return MotionWaitLine(2);
            var pending=machine.State.layers.Single();var visible=machine.State.visibleLayers.Single();
            MotionCheck("SOXY remains pending until FADS",pending.nativeOffsetX==120&&pending.nativeOffsetY==60&&visible.nativeOffsetX==0&&visible.nativeOffsetY==0&&stage.View(11).rectTransform.anchoredPosition==position);
            MotionCheck("SOXY pending write leaves actual GPU unchanged",MotionDifference(new[]{before},new[]{stage.CompositePixel(500,540)})<.001f&&before.r>.99f);
            Advance();yield return MotionWaitLine(3);
            var moved=stage.View(11).rectTransform.anchoredPosition-position;
            MotionCheck("SOXY commits physical offset without applying sprite scale",Vector2.Distance(moved,new Vector2(120,-60))<.001f,"delta="+moved);
            MotionCheck("SOXY commit moves real GPU edge",stage.CompositePixel(500,540).r<.01f);
            string path=Path.Combine(SaveRoot,"native-offset-slot.json");SaveTo(path);LoadFrom(path);while(busy)yield return null;
            MotionCheck("SOXY save and load restore committed drawing offset",machine.State.visibleLayers.Single().nativeOffsetX==120&&machine.State.visibleLayers.Single().nativeOffsetY==60&&Vector2.Distance(stage.View(11).rectTransform.anchoredPosition-position,new Vector2(120,-60))<.001f);
            Advance();yield return MotionWaitLine(4);
            MotionCheck("SOXY offset survives ordinary nonempty STCH replacement",machine.State.visibleLayers.Single().nativeOffsetX==120&&Vector2.Distance(stage.View(11).rectTransform.anchoredPosition-position,new Vector2(120,-60))<.001f);
            Advance();yield return MotionWaitLine(5);
            MotionCheck("SOXY explicit reset restores original GPU edge",stage.View(11).rectTransform.anchoredPosition==position&&stage.CompositePixel(500,540).r>.99f&&!machine.State.diagnostics.Any(d=>d.Contains("SOXY")));
        }
    }
}
