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
  [Serializable] sealed class TitleLifecycleReport{public bool passed,isolatedSaveDataChecked;public int cursorLegacyDarkenedPixels,cursorAdditiveDarkenedPixels,cursorAdditiveChangedPixels,particleGpuSamples;public float particleGpuMaxError,particleWrongBlendError;public List<AuditCheck> checks=new List<AuditCheck>();}
  IEnumerator TitleLifecycleAudit()
  {
   if(Environment.GetCommandLineArgs().Contains("--moonlit-reference-ui")){yield return ReferenceUiAudit();yield break;}
   var report=new TitleLifecycleReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};void Check(string name,bool ok){report.checks.Add(new AuditCheck{name=name,passed=ok});if(!ok)throw new InvalidOperationException(name);}
   Check("Isolated temporary saves",report.isolatedSaveDataChecked);pcInputAuditRunning=uiAuditManual=true;ShowTitle();float deadline=Time.realtimeSinceStartup+20;while(!TitlePresentationReady&&Time.realtimeSinceStartup<deadline)yield return null;Check("Production title movie prepared",titleVideo.isPrepared&&TitlePresentationReady);titleVideo.Pause();titleProgress=titleLogo=1;titleParticles.Model.Reset();
   Check("Cold title seeks original frame240 before becoming visible (time="+titleVideo.time+", frame="+titleVideo.frame+")",titleVideo.time>=8&&titleVideo.time<10&&!titleMoviePreparing);
   AuditTitleEntryTimeline(Check);
   for(int i=0;i<180;i++)TickTitlePresentation(1);Canvas.ForceUpdateCanvases();
   Check("Original atlas and two particle families active",titleParticles.mainTexture.name.Contains("logoparticle_all")&&titleParticles.Model.Quads.Any(q=>q.sparkle)&&titleParticles.Model.Quads.Any(q=>!q.sparkle));
   Check("Particle mesh uses bounded production geometry",titleParticles.Model.ActiveCount<=320&&titleParticles.canvasRenderer.GetMesh().vertexCount==titleParticles.Model.Quads.Count*4);
   Check("Particles precede original title logo",titleParticles.transform.GetSiblingIndex()<titleMonth.transform.GetSiblingIndex());
   var capture=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"title-particles.png"),capture.EncodeToPNG());Destroy(capture);titleParticles.enabled=false;Canvas.ForceUpdateCanvases();capture=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"title-particles-hidden-control.png"),capture.EncodeToPNG());Destroy(capture);titleParticles.enabled=true;
   AuditTitleCursorBlend(report,Check);
   AuditTitleParticleGpu(report,Check);
   yield return AuditTitleLogoCurves(Check);
   double galleryMovieTime=titleVideo.time;
   BeginTitleGallery();TickMenuBackdrop(7);TickTitlePresentation(7);TickGalleryPresentation(7);
   Check("Gallery blends over the title without a black cover",galleryAlpha>0&&galleryAlpha<1&&titleCover.color.a==0&&titleBackground.localScale==Vector3.one&&titleRoot.gameObject.activeSelf);
   var openedGallery=galleryPage;BeginTitleGallery();
   Check("Repeated title clicks preserve the open gallery",galleryPage==openedGallery&&titlePendingAction==null&&!nativeButtons[233].Opacity.blocksRaycasts);
   TickMenuBackdrop(16);TickGalleryPresentation(16);
   OpenNativeGallery(1);Check("Gallery tab switch keeps the shared menu visible",galleryAlpha==1&&galleryOpacity.alpha==1&&menuBackdropLevel==1);
   CloseNativeGallery();TickMenuBackdrop(7);TickGalleryPresentation(7);
   Check("Gallery exit reveals the existing title gradually",galleryAlpha>0&&galleryAlpha<1&&menuBackdropLevel>0&&menuBackdropLevel<1&&titleRoot.gameObject.activeSelf);
   TickMenuBackdrop(16);TickGalleryPresentation(16);
   Check("Gallery returns to the same title movie",auxiliaryPage==""&&titleVideo.isPlaying&&titleVideo.time>=galleryMovieTime);
   ShowTitle();titleVideo.Pause();titleProgress=titleLogo=1;
   titleLogo=0;titleProgress=0;titleVideo.Stop();TickTitlePresentation(1);Canvas.ForceUpdateCanvases();Check("Hidden title clears particle drawing",titleParticles.canvasRenderer.GetMesh().vertexCount==0);
   var stalePreparation=StartTitleMovie();stalePreparation.MoveNext();int previousGeneration=titleMovieGeneration;var staleError=titleMovieErrorHandler;CancelTitleMoviePreparation();
   Check("Cancelled movie preparation cannot reclaim title",!TitleMoviePreparationCurrent(previousGeneration)&&!titleMoviePreparing&&!stalePreparation.MoveNext());
   staleError?.Invoke(titleVideo,"Controlled stale decoder callback");Check("Cancelled decoder callback is ignored",!titleMovieFailed);
   titleVideo.Stop();titleProgress=titleLogo=0;TitleMovieUnavailable("Controlled codec failure for lifecycle audit");for(int i=0;i<220;i++)TickTitlePresentation(1);
   Check("Codec failure retains usable original static title",titleMovieFailed&&TitlePresentationReady&&titleProgress==1&&titleLogo==1&&!titleMovieImage.gameObject.activeSelf&&nativeButtons[233].Opacity.blocksRaycasts&&nativeButtons[233].Opacity.alpha>=.999f);
   CancelTitleMoviePreparation();Check("New title entry clears prior decoder failure",!titleMovieFailed&&!TitlePresentationReady);
   ShowTitle();Check("Title entry resets particle state",titleParticles.Model.ActiveCount==0);titleVideo.Pause();titleProgress=titleLogo=1;for(int i=0;i<30;i++)TickTitlePresentation(1);int active=titleParticles.Model.ActiveCount;
   smoke=true;NewGame(300);yield return null;Check("Story hides title particle canvas",!titleParticles.gameObject.activeInHierarchy);float hiddenBlink=titleBlink,hiddenLogo=titleLogo;TickTitlePresentation(30);yield return null;Check("Story leaves title simulation frozen",titleParticles.Model.ActiveCount==active&&titleBlink==hiddenBlink&&titleLogo==hiddenLogo);
   ShowTitle();Check("Returning title starts clean lifecycle",titleParticles.Model.ActiveCount==0);
   yield return AuditNativeTitleVariants(Check);
   report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"title-lifecycle-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
