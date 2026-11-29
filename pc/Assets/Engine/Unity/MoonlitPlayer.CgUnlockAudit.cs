using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  void AuditNativeCgUnlocks()
  {
   var saved=galleryProgress;
   try
   {
    galleryProgress=new GalleryProgress();
    var composite=nativeUi.Data.cgEntries.First(e=>e.file=="IMG3864.MZP");
    UiCheck("CG composite stays locked without source seen bit",!NativeCgIsUnlocked(composite));
    MergeNativeCgRegistrations(galleryProgress,new[]{new NativeCgRegistration{asset="img2602",explicitCommand=true}});
    UiCheck("CG composite unlocks from original alias source",NativeCgIsUnlocked(composite)&&!galleryProgress.images.Contains("IMG3864"));
    var mirror=nativeUi.Data.cgEntries.First(e=>e.file=="IMG0854.MZP");
    MergeNativeCgRegistrations(galleryProgress,new[]{new NativeCgRegistration{asset="IMG0854",explicitCommand=true}});
    UiCheck("CG seen bit still requires route gate",!NativeCgIsUnlocked(mirror));galleryProgress.entered.Add(4);
    UiCheck("CG entered node4 opens mirror fixture",NativeCgIsUnlocked(mirror));
    var completionOnly=nativeUi.Data.cgEntries.First(e=>e.file=="IMG3499.MZP");galleryProgress.nodes.Add(557);
    UiCheck("CG completed557 does not bypass route gate",!NativeCgIsUnlocked(completionOnly));galleryProgress.entered.Add(3);
    UiCheck("CG completed557 opens gallery-only member",NativeCgIsUnlocked(completionOnly));
    var isolated=new GalleryProgress();
    UiCheck("CG STCG rejects character index above2700",!MergeNativeCgRegistrations(isolated,new[]{new NativeCgRegistration{asset="AOK_L_21_03_N01",explicitCommand=true}}));
    UiCheck("CG stage accepts character mapped seen bit",MergeNativeCgRegistrations(isolated,new[]{new NativeCgRegistration{asset="AOK_L_21_03_N01"}}));
   }
   finally{galleryProgress=saved;nativeCgSeenImageList=null;nativeCgSeenImageCount=-1;}
  }
 }
}
