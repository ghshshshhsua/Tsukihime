using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    [System.Serializable] public sealed class NativeHierarchySceneSet{public NativeHierarchySceneCase[] cases;}
    [System.Serializable] public sealed class NativeHierarchySceneCase{public int scene,tick;public RuntimeState state;public NativeHierarchySceneLayer[] expected;}
    [System.Serializable] public sealed class NativeHierarchySceneLayer{public int slot;public float x,y,scaleX,scaleY,rotation;}
    public sealed partial class MoonlitPlayer
    {
        void AuditNativeRandomRecovery()
        {
            StoryMachine Restored(string payload,uint legacy)
            {
                var state=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State));
                state.nativeShakeTinyMt=JsonUtility.FromJson<RuntimeState>(payload).nativeShakeTinyMt;state.nativeShakeRandomState=legacy;
                foreach(var layer in state.visibleLayers){if(layer.shakePosition!=null){layer.shakePosition.phase=0;layer.shakePosition.elapsed=0;}}
                var vm=new StoryMachine(chapter);vm.Restore(state);vm.Tick(3);return vm;
            }
            var reference=Restored("{}",0);
            foreach(string payload in new[]{"{}","{\"nativeShakeTinyMt\":null}","{\"nativeShakeTinyMt\":{}}"})
            {
                var vm=Restored(payload,0);
                MotionCheck("Unity JsonUtility missing/null/empty TinyMt recovers "+payload,vm.State.nativeShakeTinyMt!=null&&vm.State.nativeShakeTinyMt.initialized&&JsonUtility.ToJson(vm.State.nativeShakeTinyMt)==JsonUtility.ToJson(reference.State.nativeShakeTinyMt));
                vm=Restored(payload,0x12345678);
                MotionCheck("Unity JsonUtility recovery preserves legacy stream "+payload,vm.State.nativeShakeRandomState==0x155b24a3&&(vm.State.nativeShakeTinyMt==null||!vm.State.nativeShakeTinyMt.initialized));
            }
            var expected=JsonUtility.FromJson<NativeTinyMtState>(JsonUtility.ToJson(machine.State.nativeShakeTinyMt));NativeTinyMtRandom.NextUInt(expected);NativeTinyMtRandom.NextUInt(expected);
            var valid=Restored("{\"nativeShakeTinyMt\":"+JsonUtility.ToJson(machine.State.nativeShakeTinyMt)+"}",0);
            MotionCheck("Unity JsonUtility keeps initialized TinyMt continuation",JsonUtility.ToJson(valid.State.nativeShakeTinyMt)==JsonUtility.ToJson(expected));
        }
        IEnumerator AuditNativeRestoredContent(Chapter source)
        {
            Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
            Chapter Fixture(Line[] lines,params Command[] commands)=>new Chapter{format=1,entryScene=1,firstDayScene=1,media=source.media,animations=source.animations,filters=source.filters,lines=lines,scenes=new[]{new Scene{id=1,name="native restored content",sha256="isolated native content",commands=new[]{C("ZZ","START")}.Concat(commands).ToArray()}}};
            chapter=Fixture(new[]{new Line{id=1,ja="追加前<志|し><貴|き>"},new Line{id=2,ja="、"},new Line{id=3,ja="追加後"},new Line{id=4,ja="次の文章"}},C("ZM","$1@n"),C("MSAD","$2@n"),C("WTTM","100","1"),C("MSAD","$3"),C("ZM","$4"));
            smoke=false;NewGame(1);yield return MotionWaitLine(3);
            string full="追加前<志|し><貴|き>、追加後";
            MotionCheck("ZM and MSAD @n automatically continue through real Run",machine.State.lineId==3&&machine.State.pageLines.Count==1&&machine.PageText()==full);
            CompleteTextReveal(false);MotionCheck("MSAD preserves current message opacity and ruby",Mathf.Abs(ruby.CharacterAlpha(0)-1)<.0001f&&body.text==Plain(full));
            MotionCheck("MSAD replaces its current backlog entry",history.Count==1&&history[0]==Plain(full));
            string path=Path.Combine(SaveRoot,"motion-msad-slot.json");SaveTo(path);LoadFrom(path);yield return MotionWaitLine(3);
            MotionCheck("Actual slot restores the complete appended message",machine.PageText()==full&&machine.State.pageReadLineIds.SequenceEqual(new[]{1,2,3})&&body.text==Plain(full));
            Advance();yield return MotionWaitLine(4);int dimSpeed=Setting(currentLineWasRead?16:14);
            // This synthetic source is conservatively unread. Its native fade
            // lasts speed*1.2 display frames, not the old fixed .5s read-speed assumption.
            yield return new WaitForSecondsRealtime((dimSpeed*1.2f+2)/60);
            MotionCheck("Following message dims the full appended prefix",Mathf.Abs(ruby.CharacterAlpha(0)-100f/255)<.0001f&&body.text==Plain(full)+"\n次の文章","read="+currentLineWasRead+" speed="+dimSpeed+" native durationFrames="+(dimSpeed*1.2f)+" alpha="+ruby.CharacterAlpha(0));
            MotionCheck("Backlog retains appended message when a new message starts",history.Count==2&&history[0]==Plain(full)&&history[1]=="次の文章");
            chapter=Fixture(new[]{new Line{id=1,ja="振動前"},new Line{id=2,ja="振動中"},new Line{id=3,ja="振動停止"}},C("STCH","0","WHITE","240","136","1000","255","110","","CC","","","","400","200","800","600","0","0"),C("FADS","1","0"),C("ZM","$1"),C("SQK2","0","9","12","0","-1","0","0","0"),C("ZM","$2"),C("SQS2","0"),C("ZM","$3"));
            NewGame(1);yield return MotionWaitLine(1);Advance();yield return MotionWaitLine(2);yield return new WaitForSecondsRealtime(.12f);menuOpen=true;
            string randomState=JsonUtility.ToJson(machine.State.nativeShakeTinyMt);string randomSlot=Path.Combine(SaveRoot,"motion-native-random-slot.json");SaveTo(randomSlot);LoadFrom(randomSlot);menuOpen=true;yield return MotionWaitLine(2);
            MotionCheck("Actual slot preserves native TinyMt four-word state",machine.State.nativeShakeTinyMt!=null&&JsonUtility.ToJson(machine.State.nativeShakeTinyMt)==randomState);
            AuditNativeRandomRecovery();
            menuOpen=false;NewGame(1);yield return MotionWaitLine(1);machine.NativeShakeRandomSource=()=>.5f;Advance();yield return MotionWaitLine(2);
            float deadline=Time.realtimeSinceStartup+2;while(machine.State.visibleLayers[0].shakePosition.elapsed<8&&Time.realtimeSinceStartup<deadline)yield return null;
            menuOpen=true;yield return new WaitForEndOfFrame();var shake=machine.State.visibleLayers[0].shakePosition;var view=stage.View(0);
            MotionCheck("Real Run shake uses original image viewport units",Mathf.Abs(view.rectTransform.anchoredPosition.x-3)<.0001f&&Mathf.Abs(view.rectTransform.anchoredPosition.y+6f*1080/1632)<.0001f,"position "+view.rectTransform.anchoredPosition);
            var crop=view.material.GetVector("_Crop");MotionCheck("Shake crop uses its different original pixel units",Mathf.Abs(crop.x-404.5f)<.0001f&&Mathf.Abs(crop.y-(200+6*2.4107144f/3))<.0001f,"crop "+crop);
            var pixels=stage.CompositePixels(new[]{new Vector2Int(403,540),new Vector2Int(406,540)});
            MotionCheck("Actual GPU follows shaken crop boundary",pixels[0].r<.01f&&pixels[1].r>.99f,"pixels "+string.Join(",",pixels.Select(p=>p.ToString())));
            int elapsed=shake.elapsed;yield return new WaitForSecondsRealtime(.12f);MotionCheck("Menu pauses shake clock",machine.State.visibleLayers[0].shakePosition.elapsed==elapsed);
            menuOpen=false;Advance();yield return MotionWaitLine(3);
            MotionCheck("Stopping shake redraws an otherwise static stage",view.rectTransform.anchoredPosition==Vector2.zero&&machine.State.visibleLayers[0].shakePosition.mode==0);
            menuOpen=true;StopExecution();
            var hierarchy=JsonUtility.FromJson<NativeHierarchySceneSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-hierarchy-scenes-golden.json")));
            foreach(var sample in hierarchy.cases)
            {
                stage.BeginTransition(sample.state,0);yield return new WaitForEndOfFrame();
                foreach(var expected in sample.expected)
                {
                    var actual=stage.View(expected.slot).rectTransform;var saved=sample.state.visibleLayers.Single(l=>l.slot==expected.slot);
                    var position=new Vector2(expected.x*4-960,540-expected.y*1080/272);
                    var scale=new Vector2((float)saved.uniformScale*expected.scaleX,(float)saved.uniformScale*expected.scaleY);
                    bool match=Vector2.Distance(actual.anchoredPosition,position)<.01f&&Vector2.Distance(actual.localScale,scale)<.0002f&&Mathf.Abs(Mathf.DeltaAngle(actual.localEulerAngles.z,-expected.rotation))<.001f;
                    MotionCheck("Actual scene native parent transform "+sample.scene+" tick "+sample.tick+" slot "+expected.slot,match,"position "+actual.anchoredPosition+" expected "+position);
                }
            }
        }
    }
}
