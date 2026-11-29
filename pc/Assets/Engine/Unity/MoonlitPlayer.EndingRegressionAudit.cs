using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator EndingRegressionAudit()
  {
   Directory.CreateDirectory(SmokeRoot);
   var report=new FullStoryHostReport{isolatedSaveDataChecked=SaveRoot.Contains("temporary-save-data")};
   void Check(string name,bool ok,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=ok,detail=detail});Debug.Log("ENDING_REGRESSION "+name+" "+ok+" "+detail);File.WriteAllText(Path.Combine(SmokeRoot,"ending-regression.json"),JsonUtility.ToJson(report,true));}
   pcInputAuditRunning=true;
   Check("packed player and isolated saves",GameFiles.IsPacked&&report.isolatedSaveDataChecked);
   yield return DynamicCompositionRegression(Check);
   yield return ActualCompositionRegression(Check);
   // Localized host fixtures, not a claim of complete natural-route playback.
   var exits=chapter.scenes.SelectMany(s=>s.commands.Select((c,i)=>new{scene=s,command=c,pc=i})).Where(x=>x.command.op=="RTM_"||x.command.op=="RTMN"||x.command.op=="END_").GroupBy(x=>x.command.op).Select(g=>g.First()).ToArray();
   foreach(var exit in exits)
   {
    StopExecution();StopAudio();StopNativeMovie();StopTitleMovie();CloseAuxiliary();flowReplayActive=false;
    machine=new StoryMachine(chapter,exit.scene.id);machine.State.pc=exit.pc;
    menuOpen=backlog=false;menu.gameObject.SetActive(false);titleRoot.gameObject.SetActive(false);
    execution=StartCoroutine(Run());float until=Time.realtimeSinceStartup+12;
    while(machine!=null&&Time.realtimeSinceStartup<until)yield return null;
    Check("host exit "+exit.command.op,machine==null&&!busy&&!nativeSceneReturning&&titleRoot.gameObject.activeInHierarchy&&menuOpen,"scene="+machine?.State.scene+" pc="+machine?.State.pc+" ended="+machine?.State.ended+" returning="+nativeSceneReturning);
   }
   var qa=chapter.scenes.First(s=>s.id==3100);
   foreach(int number in Enumerable.Range(1,24))
   {
    int pc=Array.FindIndex(qa.commands,c=>(c.op=="ZZ"||c.op=="ZY")&&c.args.FirstOrDefault()=="QA_"+number.ToString("00"))+1;
    StopExecution();StopAudio();StopNativeMovie();StopTitleMovie();CloseAuxiliary();flowReplayActive=false;
    machine=new StoryMachine(chapter,qa.id);machine.State.pc=pc;
    menuOpen=backlog=false;menu.gameObject.SetActive(false);titleRoot.gameObject.SetActive(false);
    execution=StartCoroutine(Run());float until=Time.realtimeSinceStartup+20;bool firstWaitObserved=false;
    while(machine!=null&&Time.realtimeSinceStartup<until)
    {
     firstWaitObserved|=nativeTimedWait!=null&&!nativeTimedWait.CallbackClock&&nativeTimedWait.Remaining>10000;
     if(NativeSystemChoiceOpen&&nativeSystemChoicePhase==3)ConfirmNativeSystemChoice(0);
     else if(busy)HandlePcInput(new PcInput{enter=true});
     yield return null;
    }
    Check("QACALL decline returns to title "+number,firstWaitObserved&&machine==null&&!busy&&!nativeSceneReturning&&titleRoot.gameObject.activeInHierarchy,"firstWait="+firstWaitObserved+" pc="+machine?.State.pc+" ended="+machine?.State.ended+" busy="+busy+" choice="+nativeSystemChoicePhase+" return="+nativeSceneReturning);
    if(machine!=null)break;
   }
   if(Environment.GetCommandLineArgs().Contains("--moonlit-ending-extended"))yield return EndingExtendedRegression(Check);
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"ending-regression.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
