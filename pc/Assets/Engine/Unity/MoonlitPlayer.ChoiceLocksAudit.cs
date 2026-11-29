using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  // Runs inside the ordinary-choice audit, before it commits the actual train choice.
  // Temporary rows only; no save/profile writes or script coroutine is started.
  IEnumerator AuditNativeChoiceLocks()
  {
   var saved=machine.State.choices;var presentation=nativeChoice;bool manual=choiceAuditManual,wasRead=machine.State.nativeChoiceWasRead;var savedSpeeds=settings.values.Skip(14).Take(4).ToArray();
   try
   {
    choiceAuditManual=true;
    machine.State.choices=new List<Choice>{new Choice{slot=0,lineId=-1,text="第一の選択肢"},new Choice{slot=1,lineId=-1,text="第二の選択肢",disabled=true},new Choice{slot=2,lineId=-1,text="第三の選択肢"}};
    CreateNativeChoices();nativeChoice.phase=3;nativeChoice.alpha=1;nativeChoice.visible=768;ApplyNativeChoices();
    yield return null;Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
    PcCheck("Disabled ordinary choices keep original row, font and normal color",choiceLabels.Count==3&&choiceLabels.All(t=>t.gameObject.activeInHierarchy&&t.color==Color.white)&&choiceLabels.Select(t=>t.SourceStyle).Distinct().Count()==1);
    settings.values[14]=20;settings.values[15]=0;settings.values[16]=100;settings.values[17]=0;
    machine.State.nativeChoiceWasRead=false;nativeChoice.visible=0;TickNativeChoices(1);PcCheck("Original unread SELD uses text-speed word14",Mathf.Abs(nativeChoice.visible-16.666668f/20)<.000001f);
    machine.State.nativeChoiceWasRead=true;nativeChoice.visible=0;TickNativeChoices(1);PcCheck("Original previously selected SELD uses read-speed word16",Mathf.Abs(nativeChoice.visible-16.666668f/100)<.000001f);
    machine.State.nativeChoiceWasRead=wasRead;nativeChoice.visible=768;ApplyNativeChoices();
    HandleNativeChoiceInput(new PcInput{up=true});PcCheck("Original initial Up leaves no active choice",nativeChoice.selection==-1&&nativeChoice.Ready);
    var rect=(RectTransform)choicePointers[1].transform;var screen=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
    var pointer=new PointerEventData(EventSystem.current){position=screen,button=PointerEventData.InputButton.Left};var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
    PcCheck("Disabled row has a real hit rectangle at the tested pointer coordinate",RectTransformUtility.RectangleContainsScreenPoint(rect,screen)&&hits.Count>0&&hits[0].gameObject==choicePointers[1].gameObject);
    choicePointers[1].OnPointerEnter(pointer);choicePointers[1].OnPointerClick(pointer);
    PcCheck("Original disabled pointer hit without active choice neither selects nor confirms",nativeChoice.selection==-1&&nativeChoice.Ready);
    HandleNativeChoiceInput(new PcInput{down=true});PcCheck("Down selects first enabled row",nativeChoice.selection==0);
    HandleNativeChoiceInput(new PcInput{down=true});PcCheck("Down skips disabled middle row",nativeChoice.selection==2);
    HandleNativeChoiceInput(new PcInput{down=true});PcCheck("Ordinary Down stops at last enabled row",nativeChoice.selection==2);
    HandleNativeChoiceInput(new PcInput{up=true});PcCheck("Up skips disabled middle row",nativeChoice.selection==0);
    HandleNativeChoiceInput(new PcInput{up=true});PcCheck("Ordinary Up stops at first enabled row",nativeChoice.selection==0);
    HandleNativeChoiceInput(new PcInput{wheel=1});PcCheck("Original wheel Up wraps across the first enabled row",nativeChoice.selection==2);
    HandleNativeChoiceInput(new PcInput{wheel=-1});PcCheck("Original wheel Down wraps across the last enabled row",nativeChoice.selection==0);
    choicePointers[1].OnPointerEnter(pointer);PcCheck("Disabled hover retains the current valid active row",nativeChoice.selection==0&&nativeChoice.Ready);
    choicePointers[1].OnPointerClick(pointer);PcCheck("Original disabled pointer press confirms the existing first active row",nativeChoice.selection==0&&nativeChoice.phase==4&&choiceLabels[0].gameObject.activeSelf&&!choiceLabels[1].gameObject.activeSelf);
    nativeChoice=new NativeChoicePresentation{phase=3,alpha=1,visible=768,selection=2};ApplyNativeChoices();choicePointers[1].OnPointerEnter(pointer);choicePointers[1].OnPointerClick(pointer);
    PcCheck("Original disabled pointer press also confirms an existing last active row",nativeChoice.selection==2&&nativeChoice.phase==4);
    nativeChoice=new NativeChoicePresentation{phase=3,alpha=1,visible=768,selection=1};ApplyNativeChoices();HandleNativeChoiceInput(new PcInput{enter=true});
    PcCheck("A forced invalid active lock cannot be confirmed by Enter",nativeChoice.selection==1&&nativeChoice.Ready);
    var clone=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(machine.State));var restored=new StoryMachine(chapter);restored.Restore(clone);double old=restored.Get(restored.State.choiceVariable);restored.Choose(1);
    PcCheck("Unity save roundtrip retains disabled flag and Core refuses the locked result",restored.State.choices[1].disabled&&restored.State.awaitingChoice&&restored.Get(restored.State.choiceVariable)==old);
   }
   finally
   {
    machine.State.choices=saved;machine.State.nativeChoiceWasRead=wasRead;for(int i=0;i<4;i++)settings.values[14+i]=savedSpeeds[i];CreateNativeChoices();nativeChoice=presentation;ApplyNativeChoices();choiceAuditManual=manual;
   }
   yield return null;
  }
 }
}
