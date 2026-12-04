using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class PcInputReport
        {
            public bool passed,isolatedSaveDataChecked;
            public int width,height;
            public string verification="Input snapshots through the production handler in Windows Player";
            public List<UiAuditCheck> checks=new List<UiAuditCheck>();
        }
        PcInputReport pcReport;
        void PcCheck(string name,bool passed)
        {
            pcReport.checks.Add(new UiAuditCheck{name=name,passed=passed});
            if(!passed)Debug.LogError("PC INPUT AUDIT "+name);
        }
        IEnumerator PcIdle()
        {
            float deadline=Time.realtimeSinceStartup+30;
            while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
            PcCheck("Runtime finishes requested action "+pcReport.checks.Count,!busy);
        }
        IEnumerator BackgroundPlaybackAudit()
        {
            if(!Application.runInBackground)throw new InvalidOperationException("Windows build has background playback disabled");
            smoke=true;NewGame(300);
            float deadline=Time.realtimeSinceStartup+35;
            while((busy||!Application.isFocused)&&Time.realtimeSinceStartup<deadline)yield return null;
            smoke=false;
            if(busy||!Application.isFocused||!machine.State.awaitingLine)throw new InvalidOperationException("Could not prepare focused dialogue fixture");
            CompleteTextReveal();
            Directory.CreateDirectory(SmokeRoot);
            File.WriteAllText(Path.Combine(SmokeRoot,"background-ready.txt"),"Waiting for another window to take focus");
            deadline=Time.realtimeSinceStartup+30;
            while(Application.isFocused&&Time.realtimeSinceStartup<deadline)yield return null;
            if(Application.isFocused)throw new InvalidOperationException("Game window never lost focus");
            int first=machine.State.lineId;
            HandlePcInput(new PcInput{automatic=true});
            deadline=Time.realtimeSinceStartup+20;
            while(!Application.isFocused&&machine.State.lineId==first&&Time.realtimeSinceStartup<deadline)yield return null;
            if(Application.isFocused||machine.State.lineId==first)throw new InvalidOperationException("Automatic playback did not advance while unfocused");
            File.WriteAllText(Path.Combine(SmokeRoot,"background-result.txt"),$"Auto dialogue advanced from {first} to {machine.State.lineId} while focused={Application.isFocused}");
            Application.Quit(0);
        }
        IEnumerator PcInputAudit()
        {
            pcInputAuditRunning=true;
            pcReport=new PcInputReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
            if(Environment.GetCommandLineArgs().Contains("--moonlit-auto-voice-probe"))
            {
                yield return AutomaticVoiceAudit();
                yield break;
            }
            HandlePcInput(new PcInput{space=true});HandlePcInput(new PcInput{right=true});
            PcCheck("Title ignores story shortcuts",machine==null&&menuOpen&&titleRoot.gameObject.activeSelf);
            smoke=true;NewGame(300);yield return PcIdle();smoke=false;yield return null;
            PcCheck("New game shows story text and shade",machine.State.awaitingLine&&body.gameObject.activeInHierarchy&&pageShade.gameObject.activeInHierarchy);
            int first=machine.State.lineId,pc=machine.State.pc;
            auto=nativeSkip=true;HandlePcInput(new PcInput{space=true,control=true,left=true});yield return null;
            UpdateNativeUi();
            PcCheck("Space hides all story overlays without advancing",textHidden&&!body.gameObject.activeSelf&&!pageShade.gameObject.activeSelf&&!pageIndicator.gameObject.activeSelf&&!modeControlsRoot.gameObject.activeSelf&&!status.gameObject.activeSelf&&machine.State.lineId==first&&machine.State.pc==pc);
            PcCheck("Hiding stops auto and persistent skip",!auto&&!nativeSkip&&!Fast);
            PcCheck("Stage remains visible",stageRoot.gameObject.activeInHierarchy);
            for(int i=0;i<3;i++){HandlePcInput(new PcInput{control=true,automatic=true});yield return null;}
            PcCheck("Hidden story ignores Ctrl and auto shortcut",machine.State.lineId==first&&!busy&&!auto);
            HandlePcInput(new PcInput{left=true});yield return null;
            PcCheck("First left click restores only",!textHidden&&body.gameObject.activeInHierarchy&&machine.State.lineId==first&&!busy);
            HandlePcInput(new PcInput{space=true});HandlePcInput(new PcInput{enter=true});
            PcCheck("Enter restores only when hidden",!textHidden&&machine.State.lineId==first&&!busy);
            HandlePcInput(new PcInput{space=true});HandlePcInput(new PcInput{space=true});
            PcCheck("Second Space restores only",!textHidden&&machine.State.lineId==first&&!busy);
            HandlePcInput(new PcInput{middle=true});HandlePcInput(new PcInput{middle=true});
            PcCheck("Middle click toggles text only",!textHidden&&machine.State.lineId==first&&!busy);
            HandlePcInput(new PcInput{left=true,overUi=true});HandlePcInput(new PcInput{wheel=-1,overUi=true});
            PcCheck("UI click and UI wheel do not advance",machine.State.lineId==first&&!busy);
            HandlePcInput(new PcInput{save=true});PcCheck("F5 writes isolated quick save",File.Exists(SavePath)&&SaveRoot.Contains("temporary-save-data"));
            smoke=true;HandlePcInput(new PcInput{enter=true});yield return PcIdle();smoke=false;
            PcCheck("Visible Enter advances dialogue",machine.State.lineId!=first);
            HandlePcInput(new PcInput{load=true});yield return PcIdle();
            PcCheck("F9 restores dialogue and visible UI",machine.State.lineId==first&&!textHidden&&body.gameObject.activeInHierarchy);
            auto=nativeSkip=true;HandlePcInput(new PcInput{right=true,enter=true,control=true});
            PcCheck("Right click opens menu and consumes advance",menuOpen&&pauseRoot.gameObject.activeSelf&&machine.State.lineId==first&&!auto&&!nativeSkip);
            HandlePcInput(new PcInput{space=true,automatic=true,history=true,rollback=true,wheel=-1});
            PcCheck("Menu blocks story shortcuts",menuOpen&&!textHidden&&!backlog&&machine.State.lineId==first);
            for(int f=0;f<18;f++)TickSystemPresentation(1);
            OpenSlots(false);TickNativeSaveBrowser(42);HandlePcInput(new PcInput{right=true});TickNativeSaveBrowser(21);
            PcCheck("Right click returns save page to system menu",menuOpen&&pauseRoot.gameObject.activeSelf&&!auxiliaryRoot.gameObject.activeSelf);
            OpenConfig();for(int f=0;f<43;f++)TickConfigPresentation(1);
            HandlePcInput(new PcInput{right=true});for(int f=0;f<43;f++)TickConfigPresentation(1);
            PcCheck("Right click returns config to system menu",menuOpen&&pauseRoot.gameObject.activeSelf&&auxiliaryPage=="");
            for(int f=0;f<18;f++)TickSystemPresentation(1);
            HandlePcInput(new PcInput{right=true});for(int f=0;f<31;f++)TickSystemPresentation(1);
            PcCheck("Second right click resumes story",!menuOpen&&body.gameObject.activeInHierarchy&&machine.State.lineId==first);
            HandlePcInput(new PcInput{wheel=1});
            TickHistoryPresentation(7);
            PcCheck("Wheel up fades in history over the current dialogue",backlog&&backlogRoot.gameObject.activeInHierarchy&&body.gameObject.activeSelf&&historyOpacity.alpha>0&&historyOpacity.alpha<1);
            TickHistoryPresentation(16);
            PcCheck("History settles fully opaque",historyOpacity.alpha==1&&!body.gameObject.activeSelf);
            HandlePcInput(new PcInput{wheel=-1,enter=true,control=true});
            PcCheck("History scroll does not advance",backlog&&machine.State.lineId==first&&!busy);
            HandlePcInput(new PcInput{right=true});
            PcCheck("Right click closes history only",!backlog&&!menuOpen&&body.gameObject.activeInHierarchy&&machine.State.lineId==first);
            TickHistoryPresentation(7);
            PcCheck("History fades out over the restored dialogue",backlogRoot.gameObject.activeSelf&&historyOpacity.alpha>0&&historyOpacity.alpha<1&&!historyOpacity.blocksRaycasts);
            TickHistoryPresentation(16);
            PcCheck("Completed fade deactivates history",!backlogRoot.gameObject.activeSelf);
            HandlePcInput(new PcInput{space=true});HandlePcInput(new PcInput{right=true});
            PcCheck("Right click from hidden view opens menu",menuOpen&&!textHidden);
            CompleteResumeGame();HandlePcInput(new PcInput{automatic=true});
            PcCheck("A enables auto without immediate advance",auto&&machine.State.lineId==first&&!busy);
            HandlePcInput(new PcInput{space=true});HandlePcInput(new PcInput{space=true});
            smoke=true;HandlePcInput(new PcInput{wheel=-1});yield return PcIdle();smoke=false;
            PcCheck("Wheel down advances visible dialogue",machine.State.lineId!=first);
            HandlePcInput(new PcInput{rollback=true});yield return PcIdle();
            PcCheck("R rolls back to opening",machine.State.lineId==first);
            smoke=true;HandlePcInput(new PcInput{control=true});yield return PcIdle();smoke=false;
            PcCheck("Ctrl advances visible dialogue",machine.State.lineId!=first);
            smoke=true;
            for(int i=0;i<250&&!machine.State.awaitingChoice&&!machine.State.ended;i++){Advance();yield return PcIdle();}
            smoke=false;PcCheck("Actual choice reached",machine.State.awaitingChoice);
            int choicePc=machine.State.pc;
            HandlePcInput(new PcInput{space=true,enter=true,control=true,wheel=-1});yield return null;
            PcCheck("Space and story shortcuts cannot choose or hide options",machine.State.awaitingChoice&&machine.State.pc==choicePc&&!textHidden&&choiceRoot.gameObject.activeInHierarchy);
            HandlePcInput(new PcInput{right=true});CompleteResumeGame();
            PcCheck("Choice survives menu round trip",machine.State.awaitingChoice&&choiceRoot.gameObject.activeInHierarchy);
            yield return AuditNativeChoices();
            pcReport.passed=pcReport.isolatedSaveDataChecked&&pcReport.checks.All(c=>c.passed);
            Directory.CreateDirectory(SmokeRoot);
            File.WriteAllText(Path.Combine(SmokeRoot,"pc-input-audit-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(pcReport,true));
            Debug.Log("PC_INPUT_AUDIT "+pcReport.passed+" "+pcReport.checks.Count+" checks");
            Application.Quit(pcReport.passed?0:1);
        }

        IEnumerator AutomaticVoiceAudit()
        {
            const string voiceAsset="A00_01_00_0000_0";
            PutSetting(6,100);PutSetting(36,ushort.MaxValue);PutSetting(38,ushort.MaxValue);PutSetting(46,1);
            PutSetting(28,50);PutSetting(92,50);
            smoke=true;NewGame(300);yield return PcIdle();smoke=false;
            if(busy||!machine.State.awaitingLine)throw new InvalidOperationException("Could not prepare the dialogue fixture");
            CompleteTextReveal();

            IEnumerator StartVoice()
            {
                machine.State.audio.RemoveAll(channel=>channel.channel==-1);
                machine.State.audio.Add(new Moonlit.Core.AudioChannel{channel=-1,asset=voiceAsset});
                playing.Remove(-1);
                yield return SyncNativeAudio(null);
                if(!channels.TryGetValue(-1,out var source)||source.clip==null||!source.isPlaying)
                    throw new InvalidOperationException("The real story voice fixture did not play");
            }

            yield return StartVoice();
            var voice=channels[-1];
            PcCheck("Actual story voice is audible",voice.volume>0);
            int line=machine.State.lineId;
            HandlePcInput(new PcInput{automatic=true});
            revealedAt=Time.unscaledTime-1;
            float deadline=Time.realtimeSinceStartup+voice.clip.length+2;
            while(voice.isPlaying&&machine.State.lineId==line&&!busy&&Time.realtimeSinceStartup<deadline)
            {
                HandlePcInput(default);
                yield return null;
            }
            PcCheck("Auto holds the dialogue until the real voice ends",machine.State.lineId==line&&!busy&&!voice.isPlaying);
            HandlePcInput(default);
            yield return PcIdle();
            PcCheck("Auto advances after voice completion",machine.State.lineId!=line);

            auto=false;CompleteTextReveal();yield return StartVoice();
            line=machine.State.lineId;
            HandlePcInput(new PcInput{enter=true});
            yield return PcIdle();
            PcCheck("Manual advance still interrupts the voice when configured",machine.State.lineId!=line&&!voice.isPlaying);

            auto=false;CompleteTextReveal();PutSetting(6,0);yield return StartVoice();
            PcCheck("Voice is playing through a muted channel",voice.isPlaying&&voice.volume==0);
            line=machine.State.lineId;
            HandlePcInput(new PcInput{automatic=true});
            revealedAt=Time.unscaledTime-1;
            HandlePcInput(default);
            yield return PcIdle();
            PcCheck("Muted voice does not delay auto advance",machine.State.lineId!=line);

            pcReport.passed=pcReport.isolatedSaveDataChecked&&pcReport.checks.All(check=>check.passed);
            Directory.CreateDirectory(SmokeRoot);
            File.WriteAllText(Path.Combine(SmokeRoot,"auto-voice-audit.json"),JsonUtility.ToJson(pcReport,true));
            Application.Quit(pcReport.passed?0:1);
        }
    }
}
