using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    [Serializable] public sealed class MotionAuditCheck {public string name,detail;public bool passed;}
    [Serializable] public sealed class MotionAuditReport {public bool passed,isolatedSaveDataChecked;public string source;public int prologueDialogueSteps,prologueCaptures;public List<MotionAuditCheck> checks=new List<MotionAuditCheck>();}
    public sealed partial class MoonlitPlayer
    {
        // These native handlers write the display record directly, alongside the saved stage.
        // STCH/STCP/STBR/STEC remain pending until FADS commits the new display.
        static bool ImmediateDisplayUpdate(string op)=>op=="FADE"||op=="STRA"||op=="STCH"||op=="SCH2"||op=="STRC"||op=="SHOK"||op=="SHAF"||op=="SHK2"||op=="SSW2"||op=="STCL"||op=="STPV"||op=="STMA"||op=="STGS"||op=="STZ4"||op=="STRT"||op=="SNX2"||op=="SNX3"||op=="SQK2"||op=="SQS2"||op=="SHS2"||op=="SSS2"||op=="STTR"||op=="STNS"||op=="FCLN"||op=="FCSP";
        MotionAuditReport motionAudit;
        void MotionCheck(string name,bool passed,string detail=""){motionAudit.checks.Add(new MotionAuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("MOTION AUDIT "+name+": "+detail);}
        IEnumerator MotionWaitLine(int line)
        {
            float deadline=Time.realtimeSinceStartup+20;while((busy||machine==null||!machine.State.awaitingLine||machine.State.lineId!=line)&&Time.realtimeSinceStartup<deadline)yield return null;
            MotionCheck("Real Run reaches dialogue "+line,machine!=null&&!busy&&machine.State.awaitingLine&&machine.State.lineId==line);
            yield return new WaitForEndOfFrame();
        }
        Color[] MotionPixels()=>stage.CompositePixels(new[]{new Vector2Int(400,200),new Vector2Int(600,400),new Vector2Int(800,600),new Vector2Int(1000,300),new Vector2Int(1200,500),new Vector2Int(1450,750)});
        static float MotionDifference(Color[] a,Color[] b)=>a.Zip(b,(x,y)=>Mathf.Max(Mathf.Abs(x.r-y.r),Mathf.Abs(x.g-y.g),Mathf.Abs(x.b-y.b))).Max();
        IEnumerator MotionAudit()
        {
            uiAuditManual=true;Directory.CreateDirectory(SmokeRoot);motionAudit=new MotionAuditReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath,source="Actual player Run and StageRenderer; original handler references 0x4030/0x4120, 0x639a0, 0x637a0, SGMA 0x9a270. Controlled subfixtures also use explicit Tick/Sync/GPU samples; prologue flow uses fast-forward, no original timing identity claimed"};
            Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
            var source=chapter;chapter=new Chapter{format=1,entryScene=1,firstDayScene=1,title="motion audit",media=source.media,animations=source.animations,filters=source.filters,lines=Enumerable.Range(1,9).Select(i=>new Line{id=i,ja="画面確認 "+i}).ToArray(),scenes=new[]{new Scene{id=1,name="native immediate display regression",sha256="motion audit isolated",commands=new[]{C("ZZ","START"),C("STCH","11","IMG0007","240","136","500","255","110"),C("FADS","1","0"),C("ZM","$1"),C("SNX2","11","-80"),C("ZM","$2"),C("SNX3","11","35"),C("ZM","$3"),C("STPV","11","400","160"),C("ZM","$4"),C("STCH","11","WHITE","240","136","1000","255","110"),C("FANX","1","0","0"),C("ZM","$5"),C("FADS","1","0"),C("ZM","$6"),C("STGS","11","255","0","0","0"),C("ZM","$7"),C("STGS","11","0","128","0","0"),C("ZM","$8"),C("SGMA","11","22551"),C("STMA","11","22551"),C("ZM","$9")}}}};
            NewGame(1);yield return MotionWaitLine(1);var first=MotionPixels();MotionCheck("Fixture has no active animation or tween",machine.State.visibleLayers.All(l=>l.animation==0&&l.tweens.Count==0));yield return CaptureFrame(Path.Combine(SmokeRoot,"motion-01-before.png"));
            Advance();yield return MotionWaitLine(2);var brightness=MotionPixels();float delta=MotionDifference(first,brightness);MotionCheck("SNX2 redraws actual GPU without animation",delta>2f/255,"RGB delta "+delta);yield return CaptureFrame(Path.Combine(SmokeRoot,"motion-02-brightness.png"));
            Advance();yield return MotionWaitLine(3);var contrast=MotionPixels();delta=MotionDifference(brightness,contrast);MotionCheck("SNX3 redraws actual GPU without animation",delta>2f/255,"RGB delta "+delta);
            Advance();yield return MotionWaitLine(4);var pivot=MotionPixels();delta=MotionDifference(contrast,pivot);MotionCheck("STPV moves actual GPU without animation",delta>2f/255,"RGB delta "+delta);yield return CaptureFrame(Path.Combine(SmokeRoot,"motion-04-pivot.png"));
            // Original32930 resets the old live brightness/contrast immediately,
            // while60840 leaves its resource and pivot pending until FADS.
            var neutralState=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State));var neutralLayer=neutralState.visibleLayers.Single();neutralLayer.brightness=neutralLayer.contrast=1;neutralLayer.filter=0;stage.Sync(neutralState);var neutralOldPixels=MotionPixels();stage.Sync(machine.State);
            Advance();yield return MotionWaitLine(5);var pending=MotionPixels();delta=MotionDifference(neutralOldPixels,pending);var oldDisplayed=machine.State.visibleLayers.Single();
            MotionCheck("STCH resets old live effects while resource and pivot await FADS",delta<=1f/255&&machine.State.layers.Single().asset=="WHITE"&&oldDisplayed.asset=="IMG0007"&&oldDisplayed.centerX==neutralLayer.centerX&&oldDisplayed.centerY==neutralLayer.centerY&&oldDisplayed.brightness==1&&oldDisplayed.contrast==1,"neutral-old GPU delta="+delta+" prior-filtered delta="+MotionDifference(pivot,pending)+" asset="+oldDisplayed.asset+" pivot="+oldDisplayed.centerX+","+oldDisplayed.centerY+" brightness="+oldDisplayed.brightness+" contrast="+oldDisplayed.contrast);
            Advance();yield return MotionWaitLine(6);var committed=MotionPixels();MotionCheck("FADS displays the requested new scene",committed.All(c=>Mathf.Min(c.r,c.g,c.b)>.99f));
            Advance();yield return MotionWaitLine(7);var hidden=MotionPixels();MotionCheck("Zero duration STGS updates GPU immediately",hidden.All(c=>Mathf.Max(c.r,c.g,c.b)<.01f));
            Advance();yield return MotionWaitLine(8);var half=MotionPixels();MotionCheck("Zero duration STGS restores exact native alpha",half.All(c=>Mathf.Abs(c.r-128f/255)<1.01f/255&&Mathf.Abs(c.g-128f/255)<1.01f/255&&Mathf.Abs(c.b-128f/255)<1.01f/255));
            Advance();menuOpen=true;yield return MotionWaitLine(9);var captured=MotionPixels();var captureKey=machine.State.animationOverrides.Single(a=>a.id==22551).keys[0].values;
            MotionCheck("SGMA captures displayed alpha and script position",captureKey[3]==240&&captureKey[4]==136&&captureKey[5]==128&&machine.State.visibleLayers.Single().animationFrame==0,"x="+captureKey[3]+" y="+captureKey[4]+" alpha="+captureKey[5]+" clock="+machine.State.visibleLayers.Single().animationFrame);
            MotionCheck("STMA following SGMA has no opaque first-frame flash",MotionDifference(half,captured)<=1.01f/255,"RGB delta "+MotionDifference(half,captured));
            MotionCheck("SGMA leaves original chapter animation untouched",source.animations.Single(a=>a.id==22551).keys[0].values[5]==255);
            string captureSlot=Path.Combine(SaveRoot,"motion-sgma-slot.json");SaveTo(captureSlot);var capturedSave=JsonUtility.FromJson<RuntimeState>(File.ReadAllText(captureSlot));LoadFrom(captureSlot);while(busy)yield return null;
            MotionCheck("Unity slot restores captured keys and native animation time",restoredSignature==StateSignature(capturedSave)&&machine.State.animationOverrides.Single(a=>a.id==22551).keys[0].values[5]==128);
            yield return new WaitForSecondsRealtime(.2f);yield return new WaitForEndOfFrame();var fade=machine.State.visibleLayers.Single();var fadePixels=MotionPixels();
            MotionCheck("Captured animation continues on actual GPU",fade.alpha<128.0/255&&fadePixels.All(c=>Mathf.Abs(c.r-(float)fade.alpha)<1.01f/255&&Mathf.Abs(c.g-(float)fade.alpha)<1.01f/255&&Mathf.Abs(c.b-(float)fade.alpha)<1.01f/255));
            yield return AuditNativeLayerCommands(source);
            yield return AuditNativeRestoredContent(source);
            yield return AuditNativeTranslation(source);
            yield return AuditNativeLayerOffset(source);
            yield return AuditNativeGlobalFade(source);
            yield return AuditNativeTransitionClock(source);
            AuditNativeStraGpu();
            yield return AuditNativeStraProduction(source);
            yield return AuditNativeAuxiliaryShake(source);
            yield return AuditNativeGlobalShake(source);
            yield return AuditNativeStageLifecycle(source);
            yield return AuditNativeCompositionPlan();
            yield return AuditNativeRetainedLayers(source);
            yield return AuditOrdinaryRawState(source);
            chapter=source;smoke=true;NewGame(chapter.nativeSceneIds?270:242);var sourcePrologue=machine;float deadline=Time.realtimeSinceStartup+150;
            while(machine!=null&&!machine.State.ended&&machine.State.scene<300&&motionAudit.prologueDialogueSteps<1000&&Time.realtimeSinceStartup<deadline)
            {
                while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
                if(machine==null||machine.State.scene>=300||machine.State.ended||Time.realtimeSinceStartup>=deadline)break;
                if(machine.State.awaitingLine){motionAudit.prologueDialogueSteps++;Advance();}
                else if(machine.State.awaitingChoice){machine.Choose(0);execution=StartCoroutine(Run());}
                else break;
                yield return null;
            }
            while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
            motionAudit.prologueCaptures=sourcePrologue.State.animationOverrides.Count(a=>new[]{22551,22554,22572,22575}.Contains(a.id));
            MotionCheck("Source270 ends at title without implicit story jump",sourcePrologue.State.ended&&machine==null&&menuOpen&&titleRoot.gameObject.activeInHierarchy&&motionAudit.prologueDialogueSteps==96,"user-input dialogue advances "+motionAudit.prologueDialogueSteps);
            MotionCheck("All four original SGMA calls run in the player",motionAudit.prologueCaptures==4&&!sourcePrologue.State.diagnostics.Any(d=>d.Contains("SGMA")),"captures "+motionAudit.prologueCaptures);
            var actualFirst=sourcePrologue.State.animationOverrides.Single(a=>a.id==22551).keys[0].values;var actualSecond=sourcePrologue.State.animationOverrides.Single(a=>a.id==22554).keys[0].values;
            MotionCheck("Real prologue SGMA preserves original source coordinates on unloaded slots",actualFirst[3]==145&&actualFirst[4]==88&&actualSecond[3]==198&&actualSecond[4]==210,"actual fast-forward Run; opacity timing is separately controlled in retained-slot fixture");
            NewGame(chapter.nativeSceneIds?110:239);deadline=Time.realtimeSinceStartup+150;int storyInputs=0;
            while(machine!=null&&!machine.State.ended&&machine.State.scene<300&&storyInputs<1000&&Time.realtimeSinceStartup<deadline)
            {
                while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
                if(machine==null||machine.State.scene>=300||machine.State.ended||Time.realtimeSinceStartup>=deadline)break;
                if(machine.State.awaitingLine){storyInputs++;Advance();}
                else if(machine.State.awaitingChoice){machine.Choose(0);execution=StartCoroutine(Run());}else break;
                yield return null;
            }
            while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
            MotionCheck("Native NEW GAME110 reaches Day01 independently of270",machine!=null&&machine.State.scene==300&&machine.State.awaitingLine&&storyInputs==386,"user-input dialogue advances "+storyInputs);
            yield return CaptureFrame(Path.Combine(SmokeRoot,"motion-prologue-to-firstday.png"));
            NewGame(300);while(busy)yield return null;MotionCheck("NewGame discards captured keys from previous story",machine.State.animationOverrides.Count==0);
            MotionCheck("Audit remains isolated from user saves",motionAudit.isolatedSaveDataChecked);FinishMotionAudit();
        }
        void FinishMotionAudit(){motionAudit.passed=motionAudit.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"motion-audit-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(motionAudit,true));Debug.Log("MOONLIT_MOTION_AUDIT "+JsonUtility.ToJson(motionAudit));Application.Quit(motionAudit.passed?0:1);}
    }
}
