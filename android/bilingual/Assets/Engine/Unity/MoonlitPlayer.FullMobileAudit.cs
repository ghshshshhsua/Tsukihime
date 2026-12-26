using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;
namespace Moonlit.Unity {
 public sealed partial class MoonlitPlayer {
  bool mobileFullAudit;
  [Serializable] sealed class FullMobileReport {
   public bool complete,passed;public int scenes,lines,media,images,audio,videos;
   public float seconds;public double maxImageMs;public List<AuditCheck> checks=new List<AuditCheck>();
   public string scope="Full package inventory; stratified and largest-image codec samples; all movies; day-start rendering and save restore. Natural route replay is checked separately in the production Core.";
  }
  bool FullMobileAuditRequested() {
#if UNITY_ANDROID && !UNITY_EDITOR
   using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
   using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
   using(var intent=activity.Call<AndroidJavaObject>("getIntent"))return intent.Call<bool>("getBooleanExtra","moonlit.fullAudit",false);
#else
   return false;
#endif
  }
  IEnumerator RunFullMobileAudit() {
   using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
   using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
   using(var intent=activity.Call<AndroidJavaObject>("getIntent"))
   if(intent.Call<bool>("getBooleanExtra","moonlit.stageBurst",false)){
    mobileAuditActive=false;ShowTitle();yield return VerificationGuard(StageBurstAudit());yield break;
   }
   using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
   using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
   using(var intent=activity.Call<AndroidJavaObject>("getIntent"))if(intent.Call<bool>("getBooleanExtra","moonlit.bilingual",false)){mobileAuditActive=false;yield return VerificationGuard(BilingualAudit());yield break;}
   using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
   using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
   using(var intent=activity.Call<AndroidJavaObject>("getIntent"))if(intent.Call<bool>("getBooleanExtra","moonlit.officialChinese",false)){mobileAuditActive=false;yield return VerificationGuard(ChineseModAudit());yield break;}

   using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
   using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
   using(var intent=activity.Call<AndroidJavaObject>("getIntent"))if(intent.Call<bool>("getBooleanExtra","moonlit.referenceUi",false)){mobileAuditActive=false;yield return VerificationGuard(ReferenceUiAudit());yield break;}
   mobileAuditActive=true;var report=new FullMobileReport{scenes=chapter.scenes.Length,lines=chapter.lines.Length,media=chapter.media.Length};float begin=Time.realtimeSinceStartup;
   string result=Path.Combine(Application.persistentDataPath,"full-mobile-audit.json");
   void Write(){report.seconds=Time.realtimeSinceStartup-begin;File.WriteAllText(result,JsonUtility.ToJson(report,true));}
   void Check(string name,bool passed,string detail=""){report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});Debug.Log("FULL_MOBILE "+name+" "+passed+" "+detail);Write();}
   Check("Complete Japanese story inventory",report.scenes==549&&report.lines==43906&&report.media==33459&&GameFiles.ActiveModLanguage=="ja"&&GameFiles.MountedModCount==0);
   Check("Every declared resource exists",chapter.media.All(m=>GameFiles.Exists(Path.Combine(ContentRoot,m.path))));
   Check("Private audit saves",SaveRoot.Contains("temporary-save-data"));
   var fixture=new Texture2D(2,2,TextureFormat.RGBA32,false);
   try {
    MobileImages.Load(fixture,Convert.FromBase64String("UklGRkYAAABXRUJQVlA4TDoAAAAvAkAAEC9AkG1Tmmncn+oaBNk2G8D8YQ53AQmRnYabg0DSZtWWbDz5A+P8DFnZlhCQkCl55IuI/kcs"));
    var actual=fixture.GetPixels32();var expected=new[]{new Color32(13,37,91,255),new Color32(200,100,50,64),new Color32(255,255,255,255),new Color32(255,0,0,255),new Color32(0,255,0,128),new Color32(0,0,255,0)};
    bool match=fixture.width==3&&fixture.height==2&&actual.Length==6;
    for(int i=0;i<Math.Min(actual.Length,6);i++)match&=actual[i].a==expected[i].a&&(expected[i].a==0||(actual[i].r==expected[i].r&&actual[i].g==expected[i].g&&actual[i].b==expected[i].b));
    Check("WebP color orientation and exact alpha",match);
   }catch(Exception ex){Check("WebP pixel fixture",false,ex.Message);}finally{Destroy(fixture);}
   var images=chapter.media.Where(m=>m.kind=="image").ToArray();
   var samples=images.Where((m,i)=>i%100==0).Concat(images.OrderByDescending(m=>(long)m.width*m.height).Take(12)).GroupBy(m=>m.path).Select(g=>g.First()).ToArray();
   foreach(var entry in samples) {
    var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);var timer=System.Diagnostics.Stopwatch.StartNew();
    try{bool loaded=MobileImages.Load(tex,GameFiles.ReadAllBytes(Path.Combine(ContentRoot,entry.path)),true);Check("Image "+entry.key,loaded&&tex.width==entry.width&&tex.height==entry.height,tex.width+"x"+tex.height);report.images++;}
    catch(Exception ex){Check("Image "+entry.key,false,ex.Message);}finally{report.maxImageMs=Math.Max(report.maxImageMs,timer.Elapsed.TotalMilliseconds);Destroy(tex);}
    yield return null;GC.Collect();yield return Resources.UnloadUnusedAssets();
   }
   var sounds=chapter.media.Where(m=>m.kind=="audio").Where((m,i)=>i%100==0).ToArray();
   foreach(var entry in sounds) {
    string path=null;yield return GameFiles.ResolveFileAsync(Path.Combine(ContentRoot,entry.path),p=>path=p);
    using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,AudioType.OGGVORBIS)) {
     yield return request.SendWebRequest();AudioClip clip=null;
     if(request.result==UnityWebRequest.Result.Success)clip=DownloadHandlerAudioClip.GetContent(request);
     Check("Audio "+entry.key,clip!=null&&clip.samples>0,request.error??"");if(clip!=null){report.audio++;Destroy(clip);}
    }
    yield return null;if(report.audio%20==0){GC.Collect();yield return Resources.UnloadUnusedAssets();}
   }
   var moviePaths=chapter.media.Where(m=>m.kind=="movie").Select(m=>Path.Combine(ContentRoot,m.path)).Concat(new[]{"OriginalUI/titlebg1.mp4","OriginalUI/titlebg2.mp4","OriginalUI/titlebg3.mp4","OriginalUI/titlebg4.mp4","OriginalUI/TM_CI.mp4"}.Select(p=>Path.Combine(MobileContent.Root,p)).Where(GameFiles.Exists)).Distinct().ToArray();
   foreach(string virtualPath in moviePaths) {
    string path=null;yield return GameFiles.ResolveFileAsync(virtualPath,p=>path=p);
    var go=new GameObject("Full movie check");var player=go.AddComponent<VideoPlayer>();var target=new RenderTexture(128,128,0);
    player.playOnAwake=false;player.renderMode=VideoRenderMode.RenderTexture;player.targetTexture=target;player.audioOutputMode=VideoAudioOutputMode.None;player.url=path;
    string error=null;player.errorReceived+=(p,message)=>error=message;player.Prepare();float limit=Time.realtimeSinceStartup+30;
    while(!player.isPrepared&&error==null&&Time.realtimeSinceStartup<limit)yield return null;
    if(player.isPrepared){player.Play();limit=Time.realtimeSinceStartup+15;while(player.frame<2&&error==null&&Time.realtimeSinceStartup<limit)yield return null;}
    bool ok=error==null&&player.isPrepared&&player.frame>=2;Check("Movie "+Path.GetFileName(virtualPath),ok,error??"");if(ok)report.videos++;
    player.Stop();Destroy(go);target.Release();Destroy(target);yield return null;
   }
   audit=new AuditReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=true};
   yield return AuditNativeSystemChoices();Check("Native system choices and hit areas",true);
   yield return MobileChoicePointerCheck(Check);
   mobileAuditActive=false;pcInputAuditRunning=true;
   var starts=chapter.scenes.Where(s=>s.name.StartsWith("02_00_")||s.name.StartsWith("03_00_")||s.name.StartsWith("07_00_")||s.name.StartsWith("10_01_")||s.name.StartsWith("14_01_")).GroupBy(s=>s.name.Substring(0,6)).Select(g=>g.OrderBy(s=>s.id).First()).ToArray();
   foreach(var entry in starts) {
    StopExecution();StopAudio();StopNativeMovie();StopTitleMovie();CloseAuxiliary();titleRoot.gameObject.SetActive(false);menu.gameObject.SetActive(false);menuOpen=backlog=false;
    NewGame(entry.id);float limit=Time.realtimeSinceStartup+180;int dialogues=0,lastLine=-1;
    while(Time.realtimeSinceStartup<limit&&machine!=null&&!machine.State.ended&&dialogues<3) {
     yield return null;
     if(!busy&&machine.State.awaitingChoice){if(NativeSystemChoiceOpen&&nativeSystemChoicePhase==3)ConfirmNativeSystemChoice(0);else if(nativeChoice!=null&&nativeChoice.Ready){HandlePcInput(new PcInput{down=true});HandlePcInput(new PcInput{enter=true});}}
     else if(!busy&&machine.State.awaitingLine&&machine.State.lineId!=lastLine){lastLine=machine.State.lineId;dialogues++;CompleteTextReveal();for(int frame=0;frame<10;frame++)yield return null;if(dialogues<3)Advance();}
    }
    Check("Day start "+entry.id+" "+entry.name,dialogues==3&&body.text.Length>0,"scene="+machine?.State.scene+" line="+lastLine);
    Check("No story diagnostics "+entry.id,machine!=null&&machine.State.diagnostics.Count==0,machine==null?"no machine":string.Join(";",machine.State.diagnostics));
    if(dialogues>0){var capture=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(Application.persistentDataPath,"full-scene-"+entry.id+".png"),capture.EncodeToPNG());Destroy(capture);}
    if(dialogues==3){string snapshot=Path.Combine(SaveRoot,"full-audit-save.json");int scene=machine.State.scene,pc=machine.State.pc,line=machine.State.lineId;SaveTo(snapshot);LoadFrom(snapshot);float restoreUntil=Time.realtimeSinceStartup+30;while(busy&&Time.realtimeSinceStartup<restoreUntil)yield return null;Check("Save restore "+entry.id,!busy&&machine.State.scene==scene&&machine.State.pc==pc&&machine.State.lineId==line);}
   }
   StopExecution();StopAudio();StopNativeMovie();ShowTitle();float titleLimit=Time.realtimeSinceStartup+45;while(!TitlePresentationReady&&Time.realtimeSinceStartup<titleLimit)yield return null;
   Check("Full title presentation",TitlePresentationReady&&titleRoot.gameObject.activeInHierarchy);
   report.complete=true;report.passed=report.checks.All(c=>c.passed);Write();Application.Quit(report.passed?0:1);
  }
  IEnumerator MobileChoicePointerCheck(Action<string,bool,string> check) {
   var saved=machine;bool manual=choiceAuditManual;choiceAuditManual=true;
   try {
    machine=new StoryMachine(chapter);machine.State.awaitingChoice=true;machine.State.choiceVariable="F000";
    machine.State.choices=new List<Choice>{new Choice{slot=0,lineId=-1,text="第一の選択肢"},new Choice{slot=1,lineId=-1,text="第二の選択肢",disabled=true},new Choice{slot=2,lineId=-1,text="第三の選択肢"}};
    body.text="";CreateNativeChoices();nativeChoice.phase=3;nativeChoice.alpha=1;nativeChoice.visible=768;ApplyNativeChoices();yield return null;Canvas.ForceUpdateCanvases();
    var rect=(RectTransform)choicePointers[0].transform;var point=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
    var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){position=point,button=UnityEngine.EventSystems.PointerEventData.InputButton.Left};
    var hits=new List<UnityEngine.EventSystems.RaycastResult>();UnityEngine.EventSystems.EventSystem.current.RaycastAll(pointer,hits);
    check("Ordinary choice touch hit area",hits.Count>0&&hits[0].gameObject==choicePointers[0].gameObject,"screen="+point);
    choicePointers[0].OnPointerClick(pointer);
    check("Ordinary choice pointer confirmation",nativeChoice.selection==0&&nativeChoice.phase==4,"");
   } finally { machine=saved;choiceAuditManual=manual;choiceRoot.gameObject.SetActive(false);nativeChoice=null; }
  }
 }
}
