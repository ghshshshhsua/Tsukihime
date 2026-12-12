using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;

namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator BilingualAudit()
        {
            pcInputAuditRunning=uiAuditManual=nativeGlobalFadeManual=nativeTransitionManual=true;
            smoke=true;StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();
            titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=false;
            void Require(bool passed,string name)
            {
                if(!passed)throw new InvalidOperationException("Bilingual audit: "+name);
                Debug.Log("Bilingual OK "+name);
            }
            Require(SaveRoot.StartsWith(SmokeRoot)&&parallelEnabled&&originalLines?.Count==43906,"isolated saves and script IDs");
            var trace=new StoryMachine(chapter,chapter.nativeSceneIds?110:239);
            int count=0,shots=0;
            void Tick(int frames){trace.Tick(frames);for(int f=0;f<frames;f++){trace.TickNativeStraDisplay(1);NativeGlobalFade.Tick(trace.State.globalFade);}}
            for(int budget=0;budget<40000&&trace.State.scene<300&&!trace.State.ended;budget++)
            {
                var ev=trace.Step();
                if(ev.kind==EventKind.Dialogue)
                {
                    int id=trace.State.lineId;
                    if(id==109||id==157||id==279||id==332||count==20||count==110)
                    {
                        machine=new StoryMachine(chapter,chapter.nativeSceneIds?110:239);
                        machine.Restore(JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(trace.State)));
                        stage.BeginTransition(machine.State,0);RenderText();CompleteTextReveal();TickParallelPage();
                        yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
                        Require(ParallelVisible&&parallelCount==machine.State.pageLines.Count&&parallelBottom<=921,"page "+id);
                        var row=parallelRows[parallelCount-1];
                        Require(row.ja.source.Contains(originalLines[id])&&row.zh.source.Contains(machine.Text(id)),"matching ID "+id);
                        Require(row.ja.scale<row.zh.scale,"smaller Japanese "+id);
                        Require(row.ja.label.canvasRenderer.GetMesh().vertexCount>0&&row.zh.label.canvasRenderer.GetMesh().vertexCount>0,"glyph meshes "+id);
                        SeedNativeHistory();
                        Require(TranscriptDisplay(history.Last()).Contains(Plain(originalLines[id])),"history "+id);
                        if(id==332)
                        {
                            ShowHistory();TickHistoryPresentation(16);TickParallelPage();
                            Require(backlog&&!ParallelVisible,"history shown alone");
                            yield return null;yield return new WaitForEndOfFrame();
                            var fallback=backlogRoot.GetComponentsInChildren<UnityEngine.UI.Text>().Where(t=>t.text=="線").ToArray();
                            Require(fallback.All(t=>t.fontSize==27),"history glyph sizes");
                            yield return CaptureFrame(Path.Combine(SmokeRoot,"history.png"));
                            CloseHistory();TickHistoryPresentation(16);TickParallelPage();
                            Require(!backlog&&ParallelVisible,"return from history");
                            smoke=false;float end=textRevealEnd;
                            textRevealEnd=parallelStart+row.zh.length+1;textVisible=parallelStart+row.zh.length*.5f;
                            TickParallelPage();
                            Require(row.ja.ruby.CharacterAlpha(0)>0&&row.zh.ruby.CharacterAlpha(0)>0
                                &&row.ja.ruby.CharacterAlpha(row.ja.label.text.Length-1)==0
                                &&row.zh.ruby.CharacterAlpha(row.zh.label.text.Length-1)==0,"parallel reveal");
                            smoke=true;textRevealEnd=end;CompleteTextReveal();TickParallelPage();
                        }
                        if(id==279)
                        {
                            Require(ParallelVisible&&singleLanguage.alpha==0,"fixed bilingual presentation");
                            SetTextHidden(true);TickParallelPage();Require(!ParallelVisible,"hide both");
                            SetTextHidden(false);TickParallelPage();Require(ParallelVisible,"show both");
                            toastUntil=0;status.gameObject.SetActive(false);
                        }
                        if(id==157||id==332)
                        {
                            for(int j=0;j<60;j++)TickNativePageMarkerDisplay(1);
                            ApplyNativePageMarkerDisplay(true);
                        }
                        yield return CaptureFrame(Path.Combine(SmokeRoot,"pair-"+id+".png"));shots++;
                        pageIndicator.gameObject.SetActive(false);
                    }
                    count++;Tick(60);trace.Advance();
                }
                else if(ev.kind==EventKind.Choices)trace.Choose(0);
                else if(ev.kind==EventKind.Wait||ev.kind==EventKind.Stage&&ev.seconds>0)Tick(Math.Max(1,(int)Math.Ceiling(ev.seconds*60)));
            }
            Require(count==394&&shots>=4,"prologue "+count+" captures "+shots);
            var s=machine.State;
            s.pageLines.Clear();s.pageMessageSources.Clear();
            foreach(int id in new[]{0,1,2,3,4,34821,35103,38530})
            {
                s.pageLines.Add(id);s.pageMessageSources.Add(new NativeMessageSource{known=true,tokens="$"+id.ToString("D6")});
            }
            RenderText();CompleteTextReveal();TickParallelPage();
            Require(parallelBottom<=921&&parallelRows.Last(r=>r.ja.host.gameObject.activeSelf).ja.source==originalLines[38530],"long page");
            yield return CaptureFrame(Path.Combine(SmokeRoot,"long.png"));
            s.pageLines.Clear();s.pageMessageSources.Clear();
            s.pageLines.Add(107);s.pageMessageSources.Add(new NativeMessageSource{known=true,tokens="$000107"});
            RenderText();CompleteTextReveal();
            s.nativeChoiceMode=1;s.awaitingLine=false;s.awaitingChoice=true;s.choices.Clear();
            foreach(int id in new[]{42569,42570,42571})s.choices.Add(new Choice{slot=s.choices.Count,lineId=id,text=machine.Text(id)});
            RenderChoices();for(int n=0;n<140&&!nativeChoice.Ready;n++)TickNativeChoices(1);
            Require(choiceJapanese.Count==3&&choiceJapanese[2].source==originalLines[42571]&&nativeChoice.Ready,"story choices");
            yield return CaptureFrame(Path.Combine(SmokeRoot,"choices.png"));
            FinishSmoke(true,"Bilingual PC checks passed");
        }
    }
}
