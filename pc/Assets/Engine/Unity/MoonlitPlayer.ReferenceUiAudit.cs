using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class ReferenceUiReport{public bool passed,complete;public string reference="Downloaded TsukiREbuild: ui.js, uifx.js, main.js";public List<AuditCheck> checks=new List<AuditCheck>();}
  IEnumerator ReferenceUiAudit()
  {
   var report=new ReferenceUiReport();Directory.CreateDirectory(SmokeRoot);
   void Check(string name,bool ok){report.checks.Add(new AuditCheck{name=name,passed=ok});File.WriteAllText(Path.Combine(SmokeRoot,"reference-ui-audit.json"),JsonUtility.ToJson(report,true));Debug.Log("REFERENCE_UI "+name+" "+ok);if(!ok)throw new InvalidOperationException(name);}
   void Shot(string name){Canvas.ForceUpdateCanvases();var texture=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,name+".png"),texture.EncodeToPNG());Destroy(texture);}
   IEnumerator Settle(Func<bool> done){float deadline=Time.realtimeSinceStartup+20;while(!done()&&Time.realtimeSinceStartup<deadline)yield return null;yield return null;}
   Check("Temporary saves isolated",SaveRoot.Contains("temporary-save-data"));pcInputAuditRunning=true;nativeFirstLaunchBoot=false;StopTitleMovie();ShowTitle();
   float until=Time.realtimeSinceStartup+30;while(!TitlePresentationReady&&Time.realtimeSinceStartup<until)yield return null;
   Check("Movie first frame shown from zero, not eight seconds",titleVideo!=null&&titleVideo.isPrepared&&!titleMovieFailed&&titleVideo.time<3&&titleVideo.frame>=0);
   Check("Title video owns opening camera, no extra scale",titleBackground.localScale==Vector3.one);Shot("01-title-opening");
   yield return new WaitForSecondsRealtime(4);Shot("02-title-settled");
   OpenConfig();double held=titleVideo.time;yield return Settle(()=>configFade==1&&menuBackdropLevel==1);
   Check("Config keeps title frame paused and visible",titleRoot.gameObject.activeInHierarchy&&titleVideo.isPaused&&Math.Abs(titleVideo.time-held)<.1);
   Check("Shared backdrop above title and below pages: level="+menuBackdropLevel+", siblings="+titleRoot.GetSiblingIndex()+","+menuBackdrop.GetSiblingIndex()+","+auxiliaryRoot.GetSiblingIndex(),menuBackdrop.GetSiblingIndex()>titleRoot.GetSiblingIndex()&&menuBackdrop.GetSiblingIndex()<auxiliaryRoot.GetSiblingIndex()&&menuBackdropLevel>.99f);Shot("03-config");
   CloseConfig();yield return Settle(()=>auxiliaryPage==""&&menuBackdropLevel==0);
   Check("Config returns without resetting decoder",titleVideo.isPlaying&&titleVideo.time>=held&&auxiliaryPage==""&&menuBackdropLevel==0);Shot("04-config-return");
   OpenSlots(true);held=titleVideo.time;yield return Settle(()=>saveAlpha==1&&menuBackdropLevel==1);Shot("05-load");
   Check("Load keeps paused title composite",titleRoot.gameObject.activeInHierarchy&&titleVideo.isPaused&&Math.Abs(titleVideo.time-held)<.1&&auxiliaryRoot.Find("Original save page background")==null);
   CloseNativeSaveBrowser();yield return Settle(()=>auxiliaryPage==""&&menuBackdropLevel==0);
   Check("Load returns to same decoder timeline",titleVideo.isPlaying&&titleVideo.time>=held&&auxiliaryPage==""&&menuBackdropLevel==0);
   BeginTitleGallery();yield return Settle(()=>auxiliaryPage=="native-gallery"&&galleryAlpha==1&&menuBackdropLevel==1);Shot("06-gallery");Check("Gallery keeps the title beneath its backdrop without a black cover",titleRoot.gameObject.activeSelf&&titleCover.color.a==0&&menuBackdropLevel==1);CloseNativeGallery();yield return Settle(()=>auxiliaryPage==""&&menuBackdropLevel==0&&TitlePresentationReady);
   Check("Gallery panel and shared backdrop both leave",auxiliaryPage==""&&!auxiliaryRoot.gameObject.activeSelf&&menuBackdropLevel==0);Shot("07-gallery-return");
   nativeFirstLaunchBoot=true;ShowTitle();yield return Settle(()=>firstPromptTime>20&&titleLogo==1);Shot("08-first-launch-title");
   Check("First launch has static moon and prompt without menu",nativeFirstLaunchTitle&&titleFirstBackground.gameObject.activeInHierarchy&&titlePressStart.gameObject.activeInHierarchy&&!titleButtonsGroup.gameObject.activeInHierarchy&&!titleMovieImage.gameObject.activeInHierarchy&&firstPromptTime>3);
   PressFirstLaunch();yield return Settle(()=>nativeCautionsActive);yield return new WaitForSecondsRealtime(1);Shot("09-first-caution");Check("First launch enters original cautions",nativeCautionsActive&&auxiliaryPage=="caution");
   until=Time.realtimeSinceStartup+35;while((nativeCautionsActive||nativeFirstLaunchBoot||handoffWhite!=null&&handoffWhite.gameObject.activeSelf)&&Time.realtimeSinceStartup<until){cautionPressed=true;yield return null;}
   Check("Cautions hand off to complete story start",machine!=null&&!nativeFirstLaunchBoot&&!nativeCautionsActive&&!menuOpen&&machine.State.stageCommitted);Shot("10-story-start");
   StopExecution();busy=false;ShowPause();yield return new WaitForSecondsRealtime(1.5f);Shot("11-system-menu");Check("Story menu blurs the frozen scene under the common background",menuBlurImage.gameObject.activeInHierarchy&&menuBlurImage.color.a==1&&menuBlurTexture!=null);OpenConfig();yield return new WaitForSecondsRealtime(1);CloseConfig();yield return new WaitForSecondsRealtime(1.3f);
   Check("Child config returns with system parent already opaque",pauseRoot.gameObject.activeSelf&&systemAlpha==1&&menuBackdropLevel==1&&auxiliaryPage=="");
   ResumeGame();yield return new WaitForSecondsRealtime(1);Check("System close removes shared overlay",!menuOpen&&!menu.gameObject.activeSelf&&menuBackdropLevel==0);Shot("12-system-return");
   // Exercise the real scene-return coroutine, rather than calling ShowTitle alone.
   yield return ReturnFromNativeScene(2);yield return new WaitForSecondsRealtime(4);Shot("13-scene-return-title");Check("Scene end returns to dynamic title",titleRoot.gameObject.activeInHierarchy&&titleVideo.isPlaying&&!nativeFirstLaunchTitle);
   titleVideo.time=titleVideo.length-.2;until=Time.realtimeSinceStartup+12;while((titleVideo.time<7.9||titleVideo.time>10)&&Time.realtimeSinceStartup<until)yield return null;Check("Only subsequent title loops seek eight seconds",titleVideo.time>=7.9&&titleVideo.time<10);
   BeginTitleStoryAction(()=>NewGame(240));yield return Settle(()=>titleExitCover>=.8f);Shot("14-title-white");Check("Starting story draws both normal and additive white",titleExitWhite&&titleCover.color.r==1&&titleCover.color.a>.7f&&titleWhiteAdd.color.a>.35f);
   until=Time.realtimeSinceStartup+30;while((menuOpen||machine==null||!machine.State.stageCommitted||handoffWhite!=null&&handoffWhite.gameObject.activeSelf)&&Time.realtimeSinceStartup<until)yield return null;Check("Title white hands off after first committed story image",!menuOpen&&machine!=null&&machine.State.stageCommitted&&(handoffWhite==null||!handoffWhite.gameObject.activeSelf));Shot("15-title-new-game");
   report.complete=true;report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"reference-ui-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
