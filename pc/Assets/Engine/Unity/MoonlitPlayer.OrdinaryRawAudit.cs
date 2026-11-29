using System;
using System.Collections;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator AuditOrdinaryRawState(Chapter source)
  {
   bool priorManual=nativeTransitionManual;nativeTransitionManual=true;StopExecution();StopAudio();smoke=false;nativeSkip=auto=sceneJumping=false;
   Command C(string op,params string[] a)=>new Command{op=op,args=a,source=op};
   Chapter Pack(Command[] commands)=>new Chapter{format=1,entryScene=1,media=source.media,animations=source.animations,filters=source.filters,lines=Enumerable.Range(1,3).Select(i=>new Line{id=i,ja="原状態確認"+i}).ToArray(),scenes=new[]{new Scene{id=1,sha256="ordinary raw audit",commands=commands}}};
   chapter=Pack(new[]{C("ZZ","START"),C("STCH","0","WHITE","240","136","1000","255","110"),C("FADS","0","0"),C("STZ4","0","1000","1000","1900","2100","1000","0","0"),C("STRT","0","0","9000","1000","0"),C("STGS","0","255","0","1000","0"),C("ZM","$1"),C("SGMA","0","22551","0"),C("ZM","$2"),C("STMA","0","89"),C("SGMA","0","22554","0"),C("ZM","$3")});
   NewGame(1);yield return MotionWaitLine(1);menuOpen=true;
   var live=machine.State.visibleLayers.Single();
   MotionCheck("Ordinary raw: timed targets are separate from current display",live.nativeCapture.rotationCenti==9000&&live.nativeCapture.scaleMilliX==1900&&live.rotation<90&&live.scaleX<1.9,"original62b20/62d20 raw destination; effective pose interpolates");
   var state=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State));machine.Restore(state);
   MotionCheck("Ordinary raw: Unity snapshot retains integer targets and alpha capture residual",machine.State.visibleLayers.Single().nativeCapture.rotationCenti==9000&&machine.State.visibleLayers.Single().nativeCapture.alphaResidual==1,"JsonUtility actual snapshot");
   machine.Tick(30,false);stage.Sync(machine.State);yield return new WaitForEndOfFrame();live=machine.State.visibleLayers.Single();
   Color center=stage.CompositePixels(new[]{new Vector2Int(960,540)})[0];
   MotionCheck("Ordinary raw: actual GPU keeps intermediate opacity while raw alpha target is zero",live.alpha>.45&&live.alpha<.55&&Mathf.Abs(center.r-(float)live.alpha)<1.01f/255&&live.nativeCapture.alpha==0,"center="+center.r+" display="+live.alpha);
   menuOpen=false;Advance();yield return MotionWaitLine(2);menuOpen=true;
   var capture=machine.State.animationOverrides.Single(a=>a.id==22551).keys[0].values;
   MotionCheck("Ordinary raw: real SGMA captures destinations and draw-updated alpha residual",capture[8]==9000&&capture[9]==1900&&capture[10]==2100&&capture[5]==127,"original draw then SGMA: alpha residual .501953125 at frame30 produces127; rotation and scale retain destinations");
   menuOpen=false;Advance();yield return MotionWaitLine(3);menuOpen=true;
   MotionCheck("Ordinary raw: original STMA89 capture preserves6584 centidegrees",machine.State.animationOverrides.Single(a=>a.id==22554).keys[0].values[8]==6584,"legacy float roundtrip returned6583");
   StopExecution();menuOpen=false;
   chapter=Pack(new[]{C("ZZ","START"),C("STCH","2","WHITE","240","136","1000","255","110","","","","","","15","23","400","200"),C("FADS","0","0"),C("ZM","$1"),C("STCH","2","WHITE","240","136","1000","255","110","","","","","","45","63","800","600"),C("ZM","$2"),C("STMA","2","74"),C("ZM","$3")});
   var cropPoints=Enumerable.Range(0,48).SelectMany(x=>Enumerable.Range(0,27).Select(y=>new Vector2Int(x*40+20,y*40+20))).ToArray();
   Color[] CropPixels()=>stage.CompositePixels(cropPoints);
   NewGame(1);yield return MotionWaitLine(1);menuOpen=true;var before=CropPixels();
   menuOpen=false;Advance();yield return MotionWaitLine(2);menuOpen=true;
   MotionCheck("Ordinary crop: pending crop edit keeps the old GPU image until STMA",MotionDifference(before,CropPixels())<=1.01f/255&&machine.State.visibleLayers.Single().cropX==15&&machine.State.layers.Single().cropX==45,"actualSTCH pending buffer;1296px grid");
   menuOpen=false;Advance();yield return MotionWaitLine(3);menuOpen=true;live=machine.State.visibleLayers.Single();
   MotionCheck("Ordinary crop: original hold-only tracks synchronize both rectangles",live.cropX==45&&live.cropY==63&&live.cropWidth==800&&live.cropHeight==600&&machine.State.layers.Single().cropX==45,"original97b80 mask-driven hold crop");
   MotionCheck("Ordinary crop: synchronized rectangle redraws on actual GPU",MotionDifference(before,CropPixels())>1f/255,"RGB delta="+MotionDifference(before,CropPixels())+" before lit="+before.Count(c=>c.r>.01f)+" after lit="+CropPixels().Count(c=>c.r>.01f));
   StopExecution();menuOpen=false;nativeTransitionManual=priorManual;
  }
 }
}
