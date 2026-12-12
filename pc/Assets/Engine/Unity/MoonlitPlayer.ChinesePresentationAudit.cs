using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator ChinesePresentationAudit()
        {
            pcInputAuditRunning=true;
            Directory.CreateDirectory(SmokeRoot);
            void Check(string description,bool pass)
            {
                if(!pass)throw new InvalidOperationException(description);
                Debug.Log("ZH_UI_CHECK "+description);
            }
            bool UsesAtlas(Transform root,string key,bool translated)
            {
                string prefix=(translated?"Translated ":"")+"ja/"+key+" / ";
                return root.GetComponentsInChildren<RawImage>(true).Any(image=>image.texture!=null&&image.texture.name.StartsWith(prefix,StringComparison.Ordinal))||
                    root.GetComponentsInChildren<Image>(true).Any(image=>image.sprite!=null&&image.sprite.texture.name.StartsWith(prefix,StringComparison.Ordinal));
            }
            ShowTitle();
            if(GameFiles.ActiveModLanguage!="zh-Hans")
            {
                Check("Japanese UI keeps original strings and artwork",!ChinesePresentation&&nativeUi.Data.messages[3]!="调整背景音乐音量"&&UsesAtlas(titleRoot,"title/09",false)&&BuildPrologueSubtitle(titleRoot,"MOVIE:4",false)==null);
                File.WriteAllText(Path.Combine(SmokeRoot,"result.txt"),"Japanese presentation passed");
                Application.Quit(0);
                yield break;
            }
            Check("Chinese presentation opens with the existing official dialogue mod",ChinesePresentation&&SaveRoot.Contains("temporary-save-data"));
            Check("Title displays the new Chinese lettering",UsesAtlas(titleRoot,"title/09",true));
            Check("Official settings and save prompt strings loaded by ID",nativeUi.Data.messages[3]=="调整背景音乐音量"&&nativeUi.Data.messages[237]=="是否保存？");
            float deadline=Time.realtimeSinceStartup+20;
            while((!TitlePresentationReady||nativeButtons[233].Opacity.alpha<.999f)&&Time.realtimeSinceStartup<deadline)yield return null;
            yield return new WaitForSecondsRealtime(1);
            yield return CaptureFrame(Path.Combine(SmokeRoot,"title.png"));
            nativeButtons[233].OnPointerEnter(null);
            Check("The Chinese title uses native hover states",nativeButtons[233].States[1].activeSelf);
            yield return new WaitForSecondsRealtime(.25f);
            yield return CaptureFrame(Path.Combine(SmokeRoot,"title-hover.png"));
            nativeButtons[233].OnPointerExit(null);
            OpenConfig();
            yield return new WaitForSecondsRealtime(1.15f);
            Check("Settings use the translated labels on the native tabs, sliders and back button",UsesAtlas(auxiliaryRoot,"conf/01",true)&&
                UsesAtlas(auxiliaryRoot,"conf/10",true)&&auxiliaryRoot.Find("Original mouse back")!=null&&UsesAtlas(auxiliaryRoot,"display/26",true));
            yield return CaptureFrame(Path.Combine(SmokeRoot,"settings.png"));
            SwitchConfigPage(1);yield return new WaitForSecondsRealtime(.8f);
            Check("Sound settings retain native tracks with translated lettering",UsesAtlas(auxiliaryRoot,"conf/15",true));
            yield return CaptureFrame(Path.Combine(SmokeRoot,"audio.png"));
            CloseConfig();yield return new WaitForSecondsRealtime(1);

            yield return PlayNativeMovie("MOVIE:4");
            deadline=Time.realtimeSinceStartup+20;
            while(video.isPrepared&&video.time<1.5&&Time.realtimeSinceStartup<deadline)yield return null;
            Check("Story prologue plays with the official script text",video.isPlaying&&storyPrologueSubtitle!=null&&storyPrologueSubtitle.gameObject.activeInHierarchy&&storyPrologueSubtitle.text==prologueCues[0].text);
            yield return CaptureFrame(Path.Combine(SmokeRoot,"prologue.png"));
            StopNativeMovie();

            OpenNativeGallery(3);TickGalleryPresentation(31);
            nativeButtons[391].Click();
            deadline=Time.realtimeSinceStartup+20;
            while(GalleryMovieOpen&&(galleryMoviePresentation.phase!=2||galleryVideo.time<1.4)&&Time.realtimeSinceStartup<deadline)yield return null;
            var subtitle=galleryMovieImage?.transform.Find("Official Chinese prologue subtitle")?.GetComponent<Text>();
            Check("The actual gallery card plays the prologue with official Chinese text",GalleryMovieOpen&&galleryVideo.isPlaying&&
                subtitle!=null&&subtitle.gameObject.activeInHierarchy&&subtitle.text==prologueCues[0].text);
            yield return CaptureFrame(Path.Combine(SmokeRoot,"gallery-prologue.png"));
            UpdatePrologueSubtitle(subtitle,7);
            Check("A subtitle gap clears the displayed text",!subtitle.gameObject.activeInHierarchy);
            Check("A Chinese movie supplies its own text",BuildPrologueSubtitle(galleryMovieImage.transform,"MOVIE:4",true)==null);
            StopGalleryMovie();

            var cg=nativeUi.Data.cgEntries.First(e=>e.group==9&&e.member==0);
            var secondCg=nativeUi.Data.cgEntries.First(e=>e.group==10&&e.member==0);
            var nonCg=nativeUi.Data.cgEntries.Where(e=>e.member==0&&(e.group==0||e.group==250||e.group==441)).ToArray();
            galleryProgress.images=new System.Collections.Generic.List<string>(nonCg.Concat(new[]{cg,secondCg}).Select(e=>CgAsset(e.file)));
            OpenNativeGallery(0);TickGalleryPresentation(31);
            Check("Backgrounds and effects remain unlocked in saved progress",nonCg.All(NativeCgIsUnlocked));
            Check("The CG grid contains the two unlocked story illustrations",galleryCgGridEntries.SequenceEqual(new[]{cg,secondCg}));
            Check("The filter removes stand-alone poses and keeps complete scene art",!GalleryCgCatalogue().Any(e=>e.group==205)&&GalleryCgCatalogue().Any(e=>e.group==215));
            yield return CaptureFrame(Path.Combine(SmokeRoot,"gallery-cg.png"));
            OpenNativeCgEntry(cg);
            yield return WaitNativeCgAuditTransition();
            Check("Left and right navigation share the same filtered catalogue",nativeCgEntries.SequenceEqual(new[]{cg,secondCg}));
            CycleNativeCg(1);yield return WaitNativeCgAuditTransition();
            Check("CG viewer moves directly to the next story illustration",nativeCgEntries[nativeCgVariant]==secondCg);
            CloseNativeCg();
            File.WriteAllText(Path.Combine(SmokeRoot,"result.txt"),"Official prologue captions and curated CG gallery passed");
            Application.Quit(0);
        }
    }
}
