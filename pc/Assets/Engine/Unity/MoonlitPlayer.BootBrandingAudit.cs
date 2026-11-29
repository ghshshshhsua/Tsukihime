using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  [Serializable] sealed class BrandingReport
  {
   public bool passed;public string saveRoot;public int width,height,decodedFrames;public double duration,maxTime;
   public List<AuditCheck> checks=new List<AuditCheck>();
  }
  IEnumerator BrandingAudit()
  {
   var report=new BrandingReport{saveRoot=SaveRoot,width=Screen.width,height=Screen.height};Directory.CreateDirectory(SmokeRoot);pcInputAuditRunning=true;
   void Check(string name,bool passed,string detail="")=>report.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});
   Check("Isolated temporary progress",SaveRoot==Path.Combine(SmokeRoot,"temporary-save-data"));
   bool finished=false,captured=false,early=false;
   IEnumerator PortNotice(){yield return PlayPortStartupNotice();finished=true;}
   StartCoroutine(PortNotice());
   while(!finished)
   {
    if(portNoticeActive&&!captured){RequestOriginalBootSkip();Check("Personal notice guards accidental initial input",Time.realtimeSinceStartup-portNoticeStarted<1&&!portNoticeSkipped);yield return null;Canvas.ForceUpdateCanvases();var shot=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"personal-port-notice.png"),shot.EncodeToPNG());Check("Personal notice renders white background and black text",shot.GetPixels32().Count(p=>p.r>220&&p.g>220&&p.b>220)>shot.width*shot.height*.7&&shot.GetPixels32().Count(p=>p.r<50&&p.g<50&&p.b<50)>shot.width*shot.height*.01);Destroy(shot);captured=true;}
    yield return null;
   }
   Check("Personal notice displays and naturally ends after five seconds",captured&&!portNoticeSkipped&&!nativeBootActive&&Time.realtimeSinceStartup-portNoticeStarted>=5);
   finished=false;StartCoroutine(PortNotice());
   while(!finished){if(portNoticeActive&&Time.realtimeSinceStartup-portNoticeStarted>=1.1f)RequestOriginalBootSkip();yield return null;}
   Check("Personal notice supports click/key after first second",portNoticeSkipped&&!nativeBootActive&&Time.realtimeSinceStartup-portNoticeStarted<3);
   finished=false;captured=false;
   IEnumerator Natural(){yield return PlayOriginalBoot();finished=true;}
   StartCoroutine(Natural());
   while(!finished)
   {
    if(bootVideo!=null&&bootVideo.isPlaying)
    {
     if(!early&&bootVideo.time>.25){RequestOriginalBootSkip();Check("Original two-second skip lock",!bootSkipped);early=true;}
     if(!captured&&bootVideo.time>=3){Canvas.ForceUpdateCanvases();var shot=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"type-moon.png"),shot.EncodeToPNG());Destroy(shot);captured=true;}
    }
    yield return null;
   }
   report.duration=bootLength;report.maxTime=bootLastTime;report.decodedFrames=bootDecodedFrames;
   Check("Original six-second movie naturally finishes",bootNaturalEnd&&!bootSkipped&&bootError==null,bootError??bootLastTime.ToString());
   Check("Source movie duration and frame decode",bootLength>=6&&bootLength<6.1&&bootDecodedFrames>30);
   Check("Production canvas movie captured at 2K",captured&&Screen.width==2560&&Screen.height==1440);
   Check("Boot releases movie and input gate",!nativeBootActive&&bootVideo==null);
   finished=false;bool requested=false;
   StartCoroutine(Natural());
   while(!finished){if(!requested&&bootVideo!=null&&bootVideo.isPlaying&&bootVideo.time>=2.1){RequestOriginalBootSkip();requested=true;}yield return null;}
   Check("Skip after source two-second threshold",requested&&bootSkipped&&!bootNaturalEnd&&bootError==null&&bootLastTime<3);
   finished=false;captured=false;
   IEnumerator Notice(){yield return PlayOriginalBootNotice();finished=true;}
   StartCoroutine(Notice());
   while(!finished){if(bootNoticeHolding&&!captured){Canvas.ForceUpdateCanvases();var shot=CaptureProductionCanvas();File.WriteAllBytes(Path.Combine(SmokeRoot,"startup-notice.png"),shot.EncodeToPNG());Destroy(shot);captured=true;}yield return null;}
   Check("Original notice naturally holds480 source ticks",captured&&!bootNoticeSkipped&&bootNoticeHoldFrames>=480);
   Check("Original notice callback fade increments",bootNoticeFadeIn==41&&bootNoticeFadeOut==41,bootNoticeFadeIn+" / "+bootNoticeFadeOut);
   finished=false;StartCoroutine(Notice());
   while(!finished){if(bootNoticeHolding)RequestOriginalBootSkip();yield return null;}
   Check("Notice input ends hold but retains fadeout",bootNoticeSkipped&&bootNoticeHoldFrames<480&&bootNoticeFadeOut==41&&!nativeBootActive);
   // Use the same startup gate as production, with temporary profile state.
   galleryProgress=new GalleryProgress{progressFormat=2};StoreGalleryProgress();EnterNativeStartup();
   Check("Fresh profile enters original prologue scene260",machine!=null&&machine.State.scene==260);
   StopExecution();StopNativeMovie();StopAudio();machine=null;
   galleryProgress.entered.Add(485);StoreGalleryProgress();EnterNativeStartup();
   Check("Returning profile reaches title",menuOpen&&titleRoot.gameObject.activeInHierarchy);
   StopTitleMovie();StopAudio();report.passed=report.checks.All(c=>c.passed);
   File.WriteAllText(Path.Combine(SmokeRoot,"branding-audit.json"),JsonUtility.ToJson(report,true));Application.Quit(report.passed?0:1);
  }
 }
}
