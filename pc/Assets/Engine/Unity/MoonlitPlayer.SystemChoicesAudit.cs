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
        [Serializable] sealed class SystemChoiceCheck {public string name;public bool passed;}
        [Serializable] sealed class SystemChoiceReport {public bool passed;public List<SystemChoiceCheck> checks=new List<SystemChoiceCheck>();}
        IEnumerator AuditNativeSystemChoices()
        {
            if(!audit.isolatedSaveDataChecked)throw new InvalidOperationException("System choice audit requires isolated save data");
            var report=new SystemChoiceReport();void Check(string name,bool pass){report.checks.Add(new SystemChoiceCheck{name=name,passed=pass});Debug.Log("SYSTEM_CHOICE_CHECK "+name+" "+pass);}
            var oldChapter=chapter;var oldMachine=machine;bool oldManual=uiAuditManual,oldInput=pcInputAuditRunning,oldChoiceManual=choiceAuditManual;
            StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();menuOpen=false;busy=false;titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);
            uiAuditManual=pcInputAuditRunning=choiceAuditManual=true;
            try
            {
                var line=oldChapter.lines.First();
                chapter=new Chapter {
                    format=1,nativeSceneIds=true,entryScene=300,media=Array.Empty<Media>(),lines=new[]{line},
                    scenes=new[]{new Scene {
                        id=300,name="system-choice-host-audit",sha256="system-choice-host-audit",
                        commands=new[]{new Command{op="ZZ",source="ZZ",args=new[]{"START"}},new Command{op="ZM",source="ZM",args=new[]{"$"+line.id.ToString("D6")}}}
                    }}
                };
                foreach(int mode in new[]{2,3})
                {
                    machine=new StoryMachine(chapter);machine.State.variables.Add(new Variable{name="F000",value=77});machine.Restore(machine.State);machine.State.nativeChoiceMode=mode;machine.State.choiceVariable="F000";machine.State.awaitingChoice=true;
                    machine.State.choices.Add(new Choice{slot=0,lineId=-1,text=""});machine.State.choices.Add(new Choice{slot=1,lineId=-1,text=""});
                    BuildOriginalChoices();Check("Mode "+mode+" starts unselected and transparent",NativeSystemChoiceOpen&&nativeSystemChoiceSelection==-1&&choiceOpacity.alpha==0);
                    TickNativeChoices(5);Check("Mode "+mode+" native 5-frame alpha and entry scale",Mathf.Abs(choiceOpacity.alpha-.5f)<.00001f&&Mathf.Abs(nativeSystemChoicePanel.localScale.x-1.025f)<.00001f);
                    HandlePcInput(new PcInput{enter=true,escape=true,save=true,down=true});Check("Mode "+mode+" entry blocks user input",nativeSystemChoiceSelection==-1&&!menuOpen);
                    TickNativeChoices(5);HandlePcInput(new PcInput{enter=true});Check("Mode "+mode+" no implicit default",nativeSystemChoicePhase==3&&nativeSystemChoiceSelection==-1);
                    Check("Mode "+mode+" source message",nativeSystemChoiceMessage.text==nativeUi.Data.messages[mode==3?216:1445].Replace("^","\n"));
                    Check("Mode "+mode+" source panel and button positions",nativeSystemChoicePanel.anchoredPosition==new Vector2(963,-540)&&nativeSystemChoicePanel.sizeDelta==new Vector2(824,416)&&((RectTransform)nativeButtons[217].transform).anchoredPosition==new Vector2(723,-575)&&((RectTransform)nativeButtons[218].transform).anchoredPosition==new Vector2(981,-575));
                    yield return null;Canvas.ForceUpdateCanvases();
                    Check("Mode "+mode+" both original hit areas",RaycastNativeButton(217,false)==217&&RaycastNativeButton(218,false)==218);
                    HandlePcInput(new PcInput{navRight=true});Check("Mode "+mode+" keyboard selects first control",nativeSystemChoiceSelection==0);
                    HandlePcInput(new PcInput{escape=true,save=true,load=true});Check("Mode "+mode+" has no generic cancel or hotkey",nativeSystemChoicePhase==3&&machine.State.awaitingChoice&&!menuOpen);
                    if(mode==3)HandlePcInput(new PcInput{navRight=true});
                    HandlePcInput(new PcInput{enter=true});TickNativeChoices(5);Check("Mode "+mode+" exit phase and zoom",nativeSystemChoicePhase==(mode==3?5:4)&&Mathf.Abs(nativeSystemChoicePanel.localScale.x-(mode==3?1:.975f))<.00001f);
                    TickNativeChoices(5);
                    if(mode==3)
                    {
                        Check("SELA second button opens save without changing F000",nativeSystemChoiceSaving&&menuOpen&&auxiliaryPage=="save"&&machine.Get("F000")==77&&!machine.State.awaitingChoice&&!pauseRoot.gameObject.activeSelf);
                        ReturnFromNativeSaveBrowser();Check("SELA save return resumes story",!nativeSystemChoiceSaving&&!menuOpen&&!pauseRoot.gameObject.activeSelf);
                    }
                    else Check("SELS first button writes its result and closes",!NativeSystemChoiceOpen&&!machine.State.awaitingChoice&&machine.Get("F000")==0);
                    StopExecution();yield return null;
                }
            }
            finally
            {
                StopExecution();nativeSystemChoiceActive=nativeSystemChoiceSaving=false;choiceRoot.gameObject.SetActive(false);CloseAuxiliary();menu.gameObject.SetActive(false);menuOpen=false;
                chapter=oldChapter;machine=oldMachine;uiAuditManual=oldManual;pcInputAuditRunning=oldInput;choiceAuditManual=oldChoiceManual;
                report.passed=report.checks.Count>0&&report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"native-system-choice-ui-audit.json"),JsonUtility.ToJson(report,true));
            }
            if(!report.passed)throw new InvalidOperationException("Original system choice UI audit failed");
        }
    }
}
