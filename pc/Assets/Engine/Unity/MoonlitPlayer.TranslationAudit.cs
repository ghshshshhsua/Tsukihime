using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditNativeTranslation(Chapter source)
  {
   Command C(string op,params string[] a)=>new Command{op=op,args=a};
   chapter=new Chapter{format=1,entryScene=1,media=source.media,animations=source.animations,filters=source.filters,lines=new[]{new Line{id=1,ja="移動前"},new Line{id=2,ja="移動後"},new Line{id=3,ja="相対移動"}},scenes=new[]{new Scene{id=1,name="native translation functional run",sha256="STCL functional fixture",commands=new[]{C("ZZ","START"),C("STCH","11","IMG0007","240","136","500","255","110"),C("FADS","1","0"),C("ZM","$1"),C("STCL","0","11","","","320","160","500","0"),C("STCF","11","1"),C("ZM","$2"),C("STCL","1","11","-20","10","0","0"),C("ZM","$3")}}}};
   smoke=false;NewGame(1);yield return MotionWaitLine(1);Advance();yield return null;
   MotionCheck("STCL actual Run waits for independent position",busy&&machine.NativeEffectWaitActive);
   menuOpen=true;float before=(float)machine.State.visibleLayers.First(l=>l.slot==11).x;yield return null;yield return null;
   MotionCheck("STCL menu freezes position clock",(float)machine.State.visibleLayers.First(l=>l.slot==11).x==before);
   string path=Path.Combine(SaveRoot,"translation-wait.json");File.WriteAllText(path,JsonUtility.ToJson(machine.State));LoadFrom(path);yield return MotionWaitLine(2);
   var layer=machine.State.visibleLayers.First(l=>l.slot==11);MotionCheck("STCL saved wait resumes and reaches target",layer.x==320&&Mathf.Abs((float)(layer.y-160))<.0001f&&!machine.NativeEffectWaitActive,"original native y159.999996; actual="+layer.x.ToString("R")+","+layer.y.ToString("R")+" wait="+machine.NativeEffectWaitActive);
   MotionCheck("STCL redraws actual production layer",Mathf.Abs(stage.View(11).rectTransform.anchoredPosition.x-320)<.01f);
   Advance();yield return MotionWaitLine(3);layer=machine.State.visibleLayers.First(l=>l.slot==11);MotionCheck("STCL relative command updates display immediately",layer.x==300&&Mathf.Abs((float)(layer.y-170))<.0001f&&Mathf.Abs(stage.View(11).rectTransform.anchoredPosition.x-240)<.01f,"original native y169.999992; actual="+layer.x.ToString("R")+","+layer.y.ToString("R")+" view="+stage.View(11).rectTransform.anchoredPosition);
  }
 }
}
