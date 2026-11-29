using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class BacklogRegressionReport {public bool passed,isolatedSaveDataChecked;public int width,height,entries,characters,textControls,vertices;public List<AuditCheck> checks=new List<AuditCheck>();}
  IEnumerator BacklogRegressionAudit()
  {
   var report=new BacklogRegressionReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=Path.GetFullPath(SaveRoot)==Path.Combine(Path.GetFullPath(SmokeRoot),"temporary-save-data")};
   if(!report.isolatedSaveDataChecked)throw new InvalidOperationException("Backlog regression requires isolated saves");
   void Check(string name,bool ok,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=ok,detail=detail});}
   StopExecution();StopAudio();StopTitleMovie();CloseAuxiliary();pcInputAuditRunning=uiAuditManual=true;
   titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=busy=false;
   machine=new StoryMachine(chapter,300,language);machine.State.awaitingLine=true;history.Clear();
   string sample=GameFiles.ActiveModLanguage=="zh-Hans"?" 在食堂吃完早餐，走出大厅。远野家的宅邸里流淌着安静的时光。\n望着窗外的蓝天，我回想起昨天发生的事情。":" 食堂で朝食をいただいて、ロビーに出る。遠野の屋敷には静かな時間が流れている。\n窓から見える青い空を眺めながら、昨日の出来事を思い出した。";
   for(int i=0;i<1500;i++)history.Add(i.ToString("D4")+sample);
   string expected=string.Join("\n\n",history);report.entries=history.Count;report.characters=expected.Length;
   HandlePcInput(new PcInput{history=true});yield return null;Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
   Check("history opens through production input",backlog&&backlogRoot.gameObject.activeInHierarchy);
   var scroll=backlogRoot.GetComponentInChildren<ScrollRect>();
   var labels=scroll.content.GetComponentsInChildren<Text>().Where(t=>!string.IsNullOrEmpty(t.text)).ToArray();report.textControls=labels.Length;
   report.vertices=labels.Sum(t=>t.canvasRenderer.GetMesh()?.vertexCount??0);
   Check("every retained history character is represented",string.Concat(labels.Select(t=>t.text))==expected);
   Check("all history text controls have renderable meshes",labels.Length>0&&labels.All(t=>(t.canvasRenderer.GetMesh()?.vertexCount??0)>0),"controls="+labels.Length+" vertices="+report.vertices);
   Check("each text mesh stays within UGUI vertex limit",labels.All(t=>(t.canvasRenderer.GetMesh()?.vertexCount??0)<65000));
   Check("history opens at latest entry",scroll.verticalNormalizedPosition<.001f);
   yield return CaptureFrame(Path.Combine(SmokeRoot,"backlog-latest.png"));
   scroll.OnScroll(new PointerEventData(EventSystem.current){scrollDelta=new Vector2(0,20)});Canvas.ForceUpdateCanvases();yield return null;
   Check("wheel reaches older text",scroll.verticalNormalizedPosition>0);
   Check("visible scrollbar is interactive",scroll.verticalScrollbar!=null&&scroll.verticalScrollbar.gameObject.activeInHierarchy);
   if(scroll.verticalScrollbar!=null){
    var bar=scroll.verticalScrollbar;var handle=bar.handleRect;var corners=new Vector3[4];var trackCorners=new Vector3[4];handle.GetWorldCorners(corners);((RectTransform)bar.transform).GetWorldCorners(trackCorners);
    Check("scrollbar handle stays inside track",corners[0].y>=trackCorners[0].y-.1f&&corners[2].y<=trackCorners[2].y+.1f);
    Check("long history has a usable drag handle",handle.rect.height>=24);
    var drag=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=RectTransformUtility.WorldToScreenPoint(null,handle.TransformPoint(handle.rect.center))};
    bar.OnBeginDrag(drag);drag.position=RectTransformUtility.WorldToScreenPoint(null,trackCorners[2]);bar.OnDrag(drag);Canvas.ForceUpdateCanvases();yield return null;
    Check("drag scrollbar reaches oldest entry",scroll.verticalNormalizedPosition>.999f);
   }
   yield return CaptureFrame(Path.Combine(SmokeRoot,"backlog-oldest.png"));
   HandlePcInput(new PcInput{right=true});Check("back returns to current dialogue",!backlog&&!menuOpen&&body.gameObject.activeInHierarchy);
   var saved=new StoryMachine(chapter,300,language);bool found=false;
   for(int i=0;i<3000;i++){var ev=saved.Step();if(ev.kind==EventKind.Dialogue){if(!saved.State.nativeTextAutoContinue){found=true;break;}saved.Advance();}if(ev.kind==EventKind.Wait)saved.Tick(60);}
   Check("load fixture reaches actual source dialogue",found);
   if(found){
    string path=Path.Combine(SaveRoot,"backlog-load.json");Directory.CreateDirectory(SaveRoot);File.WriteAllText(path,JsonUtility.ToJson(saved.State));
    LoadFrom(path);float deadline=Time.realtimeSinceStartup+30;while(busy&&Time.realtimeSinceStartup<deadline)yield return null;
    yield return new WaitForEndOfFrame();
    var page=Enumerable.Range(0,machine.State.pageLines.Count).Select(i=>Plain(machine.MessageAt(i))).Where(t=>!string.IsNullOrEmpty(t)).ToArray();
    Check("load replaces unrelated backlog with restored page",!busy&&history.SequenceEqual(page),"entries="+history.Count+" page="+page.Length);
    HandlePcInput(new PcInput{history=true});yield return null;Check("loaded dialogue has usable backlog",backlog&&history.Count>0);
    yield return CaptureFrame(Path.Combine(SmokeRoot,"backlog-after-load.png"));CloseHistory();
   }
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"backlog-regression.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
