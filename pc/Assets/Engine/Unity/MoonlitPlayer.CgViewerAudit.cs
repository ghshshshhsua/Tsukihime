using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator WaitNativeCgAuditTransition()
  {
   float deadline=Time.realtimeSinceStartup+5;
   while(CgTransitionActive&&Time.realtimeSinceStartup<deadline)yield return null;
   if(CgTransitionActive)throw new System.InvalidOperationException("CG transition did not finish within five seconds");
  }
  IEnumerator AuditNativeCgViewerControls()
  {
   var saved=galleryProgress.images;var savedEntered=galleryProgress.entered.ToList();
   var first=GalleryCgCatalogue().First(e=>resources.Has(CgAsset(e.file)));
   var cropped=GalleryCgCatalogue().First(e=>(e.left!=0||e.top!=0)&&resources.Has(CgAsset(e.file)));
   try
   {
    galleryProgress.images=new System.Collections.Generic.List<string>{CgAsset(first.file),CgAsset(cropped.file)};
    if(cropped.group==112&&!galleryProgress.entered.Contains(226))galleryProgress.entered.Add(226);
    OpenNativeGallery(0);TickGalleryPresentation(31);OpenNativeCgEntry(first);
    while(CgTransitionActive&&nativeCgTransition.Progress<.3f)yield return null;
    yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-cg-enter-mid.png"));
    yield return WaitNativeCgAuditTransition();
    UiCheck("CG full source image stays inside UV bounds",nativeCgImage.uvRect.x>=-.00001f&&nativeCgImage.uvRect.y>=-.00001f&&nativeCgImage.uvRect.xMax<=1.00001f&&nativeCgImage.uvRect.yMax<=1.00001f);
    var pan=nativeCgOverlay.Find("Original CG pan surface").GetComponent<Button>();pan.onClick.Invoke();
    UiCheck("CG pan surface tap does not change picture",nativeCgEntries[nativeCgVariant]==first);
    HandlePcInput(new PcInput{navRight=true});
    while(CgTransitionActive&&nativeCgTransition.Progress<.35f)yield return null;
    yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-cg-change-mid.png"));yield return WaitNativeCgAuditTransition();
    UiCheck("CG next key crosses group boundary",nativeCgEntries[nativeCgVariant]==cropped);
    var texture=nativeCgImage.texture;var uv=nativeCgImage.uvRect;
    // The Windows catalogue uses IMG1888 for this fixture. The full native
    // catalogue reaches IMG2303 first. Both require logical, not stored, dimensions.
    float sourceWidth=cropped.group==112?2106:2880,sourceHeight=cropped.group==112?1792:1830;
    UiCheck("CG actual image uses original logical crop coordinates",(CgAsset(cropped.file)=="IMG1888"||CgAsset(cropped.file)=="IMG2303")&&
     Mathf.Abs(uv.x-cropped.left/sourceWidth)<.00001f&&Mathf.Abs(uv.y-(1-(cropped.top+cropped.height)/sourceHeight))<.00001f&&
     Mathf.Abs(uv.width-cropped.width/sourceWidth)<.00001f&&Mathf.Abs(uv.height-cropped.height/sourceHeight)<.00001f);
    UiCheck("CG actual image geometry uses crop dimensions",nativeCgImage.rectTransform.sizeDelta==new Vector2(cropped.width,cropped.height));
    HandlePcInput(new PcInput{wheel=100});UiCheck("CG wheel stops at original maximum",Mathf.Abs(nativeCgZoom-nativeCgGeometry.Maximum)<.00001f);
    HandlePcInput(new PcInput{rollback=true});UiCheck("CG reset restores fit and center",Mathf.Abs(nativeCgZoom-nativeCgGeometry.Minimum)<.00001f&&nativeCgImage.rectTransform.anchoredPosition.sqrMagnitude<.00001f);
    HandlePcInput(new PcInput{enter=true});UiCheck("CG enter adjusts fit without cycling",nativeCgEntries[nativeCgVariant]==cropped&&nativeCgZoom>=nativeCgGeometry.Minimum&&nativeCgZoom<=nativeCgGeometry.Maximum);
    ResetNativeCg();yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-cg-cropped.png"));
    HandlePcInput(new PcInput{navRight=true});yield return WaitNativeCgAuditTransition();UiCheck("CG next wraps global unlocked list",nativeCgEntries[nativeCgVariant]==first);
    HandlePcInput(new PcInput{navLeft=true});yield return WaitNativeCgAuditTransition();UiCheck("CG previous wraps global unlocked list",nativeCgEntries[nativeCgVariant]==cropped);
    HandlePcInput(new PcInput{escape=true});yield return WaitNativeCgAuditTransition();UiCheck("CG escape returns to gallery",!CgViewerOpen&&auxiliaryPage=="native-gallery");
    UiCheck("CG cross-group return selects current picture",galleryCgGroup==-1&&galleryCgGridEntries[galleryCgSelection]==cropped);
    var pair=GalleryCgCatalogue().Where(e=>resources.Has(CgAsset(e.file))&&CgUnlockRules.SeenBit(CgAsset(e.file))>=0).GroupBy(e=>e.group).First(g=>g.Count()>=2).Take(2).ToArray();
    galleryProgress.images=pair.Select(e=>CgAsset(e.file)).ToList();OpenNativeGallery(0);TickGalleryPresentation(31);
    HandlePcInput(new PcInput{enter=true});UiCheck("CG multiple unlocked members open subgrid",galleryCgGroup==pair[0].group&&!CgViewerOpen&&galleryCgGridEntries.SequenceEqual(pair));
    yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-cg-variants.png"));
    HandlePcInput(new PcInput{navRight=true});HandlePcInput(new PcInput{enter=true});yield return WaitNativeCgAuditTransition();
    UiCheck("CG subgrid selection opens chosen member",CgViewerOpen&&nativeCgEntries[nativeCgVariant]==pair[1]);
    HandlePcInput(new PcInput{escape=true});yield return WaitNativeCgAuditTransition();UiCheck("CG viewer returns to its subgrid",!CgViewerOpen&&galleryCgGroup==pair[0].group);
    HandlePcInput(new PcInput{escape=true});UiCheck("CG subgrid back returns to main grid",galleryCgGroup==-1&&auxiliaryPage=="native-gallery"&&galleryCgGridEntries.Length==1);
    galleryProgress.images=new System.Collections.Generic.List<string>{CgAsset(first.file)};OpenNativeGallery(0);TickGalleryPresentation(31);HandlePcInput(new PcInput{enter=true});yield return WaitNativeCgAuditTransition();
    UiCheck("CG single unlocked member bypasses subgrid",CgViewerOpen&&galleryCgGroup==-1);
    CloseNativeCg();var mirrored=GalleryCgCatalogue().First(e=>e.flags!=0&&resources.Has(CgAsset(e.file)));
    if(!galleryProgress.entered.Contains(4))galleryProgress.entered.Add(4);
    galleryProgress.images=new System.Collections.Generic.List<string>{CgAsset(mirrored.file)};OpenNativeGallery(0);TickGalleryPresentation(31);
    var thumb=galleryPage.GetComponentsInChildren<RawImage>().First(x=>x.name=="Original thumbnail "+mirrored.thumbnail);
    UiCheck("CG flagged thumbnail mirrors inside atlas cell",thumb.uvRect.width<0&&Mathf.Abs(thumb.uvRect.x-((mirrored.thumbnail%36)+1)*154f/thumb.texture.width)<.00001f);
    OpenNativeCgEntry(mirrored);yield return WaitNativeCgAuditTransition();UiCheck("CG flagged full image mirrors horizontally only",nativeCgImage.rectTransform.localScale.x<0&&nativeCgImage.rectTransform.localScale.y>0&&Mathf.Abs(nativeCgImage.rectTransform.localScale.x+nativeCgZoom)<.00001f);
    yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-cg-mirrored.png"));
   }
   finally {CloseNativeCg();galleryProgress.images=saved;galleryProgress.entered=savedEntered;}
  }
 }
}
