using System;
using System.Collections;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator EndingExtendedRegression(Action<string,bool,string> check)
  {
   // Enter through each real story JUMP, with the repeat-ending flag that
   // selects WTTM(3000,0). First endings use WTTM(300000,0) in the base audit.
   // These are localized host fixtures, not full routes.
   foreach(int number in Enumerable.Range(1,24))
   {
    string label="QA_"+number.ToString("00");
    var source=chapter.scenes.SelectMany(s=>s.commands.Select((c,i)=>new{scene=s,command=c,pc=i})).Single(x=>x.command.op=="JUMP"&&x.command.args.ElementAtOrDefault(0)=="3100"&&x.command.args.ElementAtOrDefault(1)==label);
    StopExecution();StopAudio();StopNativeMovie();StopTitleMovie();CloseAuxiliary();flowReplayActive=false;
    machine=new StoryMachine(chapter,source.scene.id);machine.State.pc=source.pc;machine.State.variables.Add(new Variable{name="G009",value=1});machine.Restore(machine.State);
    menuOpen=backlog=false;menu.gameObject.SetActive(false);titleRoot.gameObject.SetActive(false);
    execution=StartCoroutine(Run());float until=Time.realtimeSinceStartup+20;bool waited=false,selected=false;
    while(machine!=null&&machine.State.scene!=999+number&&Time.realtimeSinceStartup<until)
    {
     waited|=nativeTimedWait!=null&&!nativeTimedWait.CallbackClock&&nativeTimedWait.Remaining>120&&nativeTimedWait.Remaining<=180;
     if(NativeSystemChoiceOpen&&nativeSystemChoicePhase==3){ConfirmNativeSystemChoice(1);selected=true;}
     else if(busy)HandlePcInput(new PcInput{enter=true});
     yield return null;
    }
    check("repeat ending accepts explanation "+number,waited&&selected&&machine!=null&&machine.State.scene==999+number,"source="+source.scene.id+" repeatWait="+waited+" selected="+selected+" target="+machine?.State.scene+" pc="+machine?.State.pc);
   }
   // Run the actual closing commands of all 25 catalogue scenes, including
   // their wait/fade and RTM_. Earlier dialogue/animation is outside this check.
   foreach(var entry in nativeUi.Data.endingEntries)
   {
    var scene=chapter.scenes.Single(s=>s.id==entry.scene);
    int complete=Array.FindLastIndex(scene.commands,c=>c.op=="RDED"&&c.args.FirstOrDefault()==entry.node.ToString());
    int pc=Math.Max(0,complete-6);
    StopExecution();StopAudio();StopNativeMovie();StopTitleMovie();CloseAuxiliary();flowReplayActive=false;
    machine=new StoryMachine(chapter,scene.id);machine.State.pc=pc;
    menuOpen=backlog=false;menu.gameObject.SetActive(false);titleRoot.gameObject.SetActive(false);
    execution=StartCoroutine(Run());float until=Time.realtimeSinceStartup+25;
    while(machine!=null&&Time.realtimeSinceStartup<until){if(busy)HandlePcInput(new PcInput{enter=true});yield return null;}
    check("catalogue ending closing returns to title "+entry.scene,complete>=0&&machine==null&&!busy&&!nativeSceneReturning&&titleRoot.gameObject.activeInHierarchy&&menuOpen,"startPc="+pc+" remainingScene="+machine?.State.scene+" pc="+machine?.State.pc);
    if(Environment.GetCommandLineArgs().Contains("--moonlit-ending-title-interaction")&&new[]{1011,1022,1023,1000}.Contains(entry.scene))
     yield return EndingTitleInteractionRegression(check,entry.scene);
   }
  }

  // Localized ending-tail fixtures only: this verifies actual title/configuration
  // interaction after Run returns, not prior route reachability or full playback.
  // Use ordinary Update clocks; do not assign title progress or manually Tick UI.
  bool EndingTitleInteractionReady()
  {
   return !uiAuditManual&&machine==null&&!busy&&!nativeSceneReturning&&menuOpen
    &&titleRoot.gameObject.activeInHierarchy&&!auxiliaryRoot.gameObject.activeInHierarchy
    &&auxiliaryPage==""&&TitlePresentationReady&&titleProgress>=.999f&&titleLogo>=.999f
    &&titlePendingAction==null&&nativeButtons.TryGetValue(235,out var button)&&button!=null
    &&button.gameObject.activeInHierarchy&&button.Opacity.alpha>=.999f&&button.Opacity.blocksRaycasts;
  }
  IEnumerator EndingTitleInteractionRegression(Action<string,bool,string> check,int scene)
  {
   string prefix="ending title interaction "+scene+" ";
   float until=Time.realtimeSinceStartup+30;
   while(!EndingTitleInteractionReady()&&Time.realtimeSinceStartup<until)yield return null;
   bool ready=EndingTitleInteractionReady();
   check(prefix+"visible configuration button",ready,"titleProgress="+titleProgress+" logo="+titleLogo+" ready="+TitlePresentationReady+" manual="+uiAuditManual);
   if(!ready)yield break;
   yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   // 232+3 is CONFIG, for titles both with and without a Continue entry.
   bool clicked=RaycastNativeButton(235,true)==235;
   check(prefix+"configuration mouse hit",clicked,"page="+auxiliaryPage);
   if(!clicked)yield break;
   until=Time.realtimeSinceStartup+10;
   while((auxiliaryPage!="config"||configFade<.999f||configPageFade<.999f)&&Time.realtimeSinceStartup<until)yield return null;
   yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   bool opened=auxiliaryPage=="config"&&auxiliaryRoot.gameObject.activeInHierarchy&&configOpacity.blocksRaycasts
    &&configFade>=.999f&&configPageFade>=.999f&&nativeButtons.ContainsKey(51)&&RaycastNativeButton(51,false)==51;
   check(prefix+"configuration interactive",opened,"page="+auxiliaryPage+" fade="+configFade+" content="+configPageFade);
   if(!opened)yield break;
   HandlePcInput(new PcInput{escape=true});
   until=Time.realtimeSinceStartup+30;
   while(!EndingTitleInteractionReady()&&Time.realtimeSinceStartup<until)yield return null;
   yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
   bool returned=EndingTitleInteractionReady()&&RaycastNativeButton(235,false)==235;
   check(prefix+"escape returns to usable title",returned,"page="+auxiliaryPage+" titleProgress="+titleProgress+" logo="+titleLogo);
  }
 }
}
