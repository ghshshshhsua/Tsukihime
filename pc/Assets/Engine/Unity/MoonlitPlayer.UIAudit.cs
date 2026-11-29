using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace Moonlit.Unity
{
    [Serializable] public sealed class UiGoldenSet {public UiGoldenFrame[] samples;}
    [Serializable] public sealed class UiGoldenFrame {public bool saved;public int frame;public string mode;public float logo,princess,subtitle;public UiGoldenButton[] buttons;}
    [Serializable] public sealed class UiGoldenButton {public int id;public float x,y,alpha;}
    [Serializable] public sealed class FlowGoldenSet {public FlowGoldenCase[] samples;}
    [Serializable] public sealed class FlowGoldenCase {public string name;public int[] completed,secondary,indices;}
    [Serializable] public sealed class UiAuditCheck {public string name,detail;public bool passed;}
    [Serializable] public sealed class UiAuditReport {public bool passed,isolatedSaveDataChecked;public int textures,controls,referenceFrames;public string sourceSha256;public List<UiAuditCheck> checks=new List<UiAuditCheck>();}
    public sealed partial class MoonlitPlayer
    {
        bool? titleSavedFixture;bool NativeTitleHasSave=>titleSavedFixture??nativeTitleContinueAvailable;UiAuditReport uiAudit;
        void UiCheck(string name,bool passed,string detail=""){uiAudit.checks.Add(new UiAuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("UI AUDIT "+name+": "+detail);}
        void CheckTitleReference(UiGoldenFrame frame)
        {
            string worst="logo/label";float max=Mathf.Max(Mathf.Abs(titleMonth.color.a-frame.logo),Mathf.Abs(titlePrincess.color.a-frame.princess),Mathf.Abs(titleSubtitle.color.a-frame.subtitle));
            foreach(var value in frame.buttons)
            {
                if(!nativeButtons.TryGetValue(value.id,out var button)||button==null||!button.gameObject.activeInHierarchy)continue;
                if(value.id>=241&&frame.mode=="entry")continue;
                var p=((RectTransform)button.transform).anchoredPosition;float error=Mathf.Max(Mathf.Abs(p.x-value.x),Mathf.Abs(p.y+value.y),Mathf.Abs(button.Opacity.alpha-value.alpha));if(error>max){max=error;worst="id "+value.id+" actual "+p+" alpha "+button.Opacity.alpha+" expected ("+value.x+","+-value.y+") alpha "+value.alpha;}
            }
            UiCheck("Original title frame "+frame.saved+" "+frame.mode+" "+frame.frame,max<.003f,"max error "+max+" "+worst);uiAudit.referenceFrames++;
        }
        int RaycastNativeButton(int id,bool click)
        {
            var button=nativeButtons[id];var hit=button.transform.Find("Original hit rectangle") as RectTransform;var point=RectTransformUtility.WorldToScreenPoint(null,hit.TransformPoint(hit.rect.center));var e=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(e,hits);
            var match=hits.FirstOrDefault();var actual=match.gameObject==null?null:match.gameObject.GetComponentInParent<NativeUiButton>();
            if(click&&match.gameObject!=null)ExecuteEvents.ExecuteHierarchy(match.gameObject,e,ExecuteEvents.pointerClickHandler);if(actual==null||actual.NativeId!=id)Debug.Log("UI HIT "+id+" point "+point+" actual "+(match.gameObject==null?"none":match.gameObject.name)+" alpha "+button.Opacity.alpha+" blocking "+button.Opacity.blocksRaycasts+" page "+auxiliaryPage+" pending "+(titlePendingAction!=null)+" groups "+string.Join("/",button.GetComponentsInParent<CanvasGroup>().Select(g=>g.name+":"+g.alpha+":"+g.blocksRaycasts))+" hits "+string.Join(",",hits.Take(8).Select(h=>h.gameObject.name)));return actual==null?-1:actual.NativeId;
        }
        IEnumerator UiFoundationAudit()
        {
            uiAuditManual=true;Directory.CreateDirectory(SmokeRoot);uiAudit=new UiAuditReport{textures=originalUi.TextureCount,controls=nativeUi.Data.controls.Length,sourceSha256=nativeUi.Data.sourceSha256,isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
            AuditNativeGlobalWorkPersistence();
            AuditNativeChoiceHistoryPersistence();
            float deadline=Time.realtimeSinceStartup+15;while(!TitlePresentationReady&&Time.realtimeSinceStartup<deadline)yield return null;
            UiCheck("Original title movie prepared",titleVideo.isPrepared);if(!titleVideo.isPrepared){FinishUiAudit();yield break;}
            var golden=JsonUtility.FromJson<UiGoldenSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-ui-golden.json")));
            foreach(bool saved in new[]{false,true})
            {
                titleSavedFixture=saved;ShowTitle();yield return null;titleProgress=titleLogo=titleBlink=0;titleExtra=0;
                for(int f=1;f<=180;f++)
                {
                    TickTitlePresentation(1);var expected=golden.samples.FirstOrDefault(s=>s.saved==saved&&s.mode=="entry"&&s.frame==f);if(expected!=null)CheckTitleReference(expected);
                    if(!saved&&new[]{30,60,84,120,180}.Contains(f)){yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-title-frame-"+f+".png"));}
                }
                yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();UiCheck("Original GALLERY entry mouse hit "+saved,RaycastNativeButton(237,true)==237);
                for(int f=1;f<=61;f++){TickTitlePresentation(1);if(f==25)UiCheck("Original gallery departure cover "+saved,Mathf.Abs(titleCover.color.a-.5f)<.001f);}
                UiCheck("Original GALLERY opens unified CG page "+saved,auxiliaryPage=="native-gallery"&&galleryTab==0);for(int f=0;f<31;f++)TickGalleryPresentation(1);yield return null;Canvas.ForceUpdateCanvases();UiCheck("Original gallery menu coordinates "+saved,Enumerable.Range(379,6).All(id=>((RectTransform)nativeButtons[id].transform).anchoredPosition==new Vector2(80,-160-80*(id-379))));
                yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();if(!saved)yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-gallery.png"));
                UiCheck("Original music entry mouse hit "+saved,RaycastNativeButton(380,true)==380);for(int f=0;f<31;f++)TickGalleryPresentation(1);yield return null;UiCheck("Original music catalogue "+saved,galleryTab==1&&nativeUi.Data.musicTracks.Length==95&&galleryPage.GetComponentsInChildren<Text>().Count(t=>t.name=="Original track name")==95);
                yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();if(!saved)yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-music.png"));
                if(!saved)yield return AuditOriginalGalleryPages();
                UiCheck("Original gallery title return mouse hit "+saved,RaycastNativeButton(384,true)==384);yield return null;
            }
            titleSavedFixture=null;ShowTitle();titleProgress=titleLogo=1;TickTitlePresentation(0);OpenConfig();for(int f=0;f<43;f++){TickConfigPresentation(1);TickTitlePresentation(1);}yield return null;Canvas.ForceUpdateCanvases();
            UiCheck("Config original tabs",new[]{51,52,53}.All(id=>nativeButtons[id].gameObject.activeInHierarchy)&&nativeButtons[51].Marked);
            UiCheck("Config original viewport",configViewport.anchoredPosition==new Vector2(407,-165)&&configViewport.sizeDelta==new Vector2(1402,858));
            UiCheck("Config state uses selected atlas",nativeButtons[51].States[2].activeSelf);
            yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-config-system.png"));
            configScroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();yield return null;UiCheck("System last option visible and clickable",RaycastNativeButton(77,false)==77);yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-config-system-bottom.png"));
            UiCheck("Sound tab mouse hit",RaycastNativeButton(52,true)==52);for(int f=0;f<41;f++)TickConfigPresentation(1);yield return null;Canvas.ForceUpdateCanvases();UiCheck("Sound tab active",configPage==1&&nativeButtons[52].Marked);
            yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-config-sound.png"));
            var values=(byte[])settings.values.Clone();SetConfigNumber(1,81,68);UpdateConfigControls(1);StoreNativeSettings();LoadNativeSettings();UiCheck("Original settings persist",Setting(4)==68);settings.values=values;StoreNativeSettings();
            configScroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-config-sound-bottom.png"));
            UiCheck("Manual tab mouse hit",RaycastNativeButton(53,true)==53);for(int f=0;f<41;f++)TickConfigPresentation(1);yield return null;UiCheck("Original manual tab",configPage==2&&configContent.Find("Original configuration coordinate origin/Original manual")!=null);yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-config-manual.png"));
            CloseConfig();for(int f=0;f<43;f++)TickConfigPresentation(1);UiCheck("Config returns to title",titleRoot.gameObject.activeSelf&&!auxiliaryRoot.gameObject.activeSelf);
            NewGame(300);float time=Time.realtimeSinceStartup+20;while(busy&&Time.realtimeSinceStartup<time)yield return null;UiCheck("Game opens after native UI",machine!=null&&machine.State.awaitingLine);
            AuditOriginalProgressFlags();
            ShowPause();for(int f=0;f<18;f++)TickSystemPresentation(1);yield return null;Canvas.ForceUpdateCanvases();UiCheck("Original left system buttons",new[]{197,198,199,200,201}.Select((id,i)=>((RectTransform)nativeButtons[id].transform).anchoredPosition==new Vector2(80,-105-75*i)).All(v=>v));UiCheck("System config mouse hit",RaycastNativeButton(199,false)==199);yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-system-menu.png"));
            CompleteResumeGame();nativeModePanel.gameObject.SetActive(true);yield return null;UiCheck("Original mode panel has eight buttons",Enumerable.Range(207,8).All(id=>nativeButtons[id].gameObject.activeInHierarchy));yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-mode-panel.png"));
            yield return AuditNativeAutoSaves((name,passed)=>UiCheck(name,passed));
            FinishUiAudit();
        }
        IEnumerator AuditOriginalGalleryPages()
        {
            AuditNativeCgGeometry();
            AuditNativeCgCatalogue();
            AuditNativeCgUnlocks();
            yield return AuditNativeCgTransitionShader();
            AuditGallerySongUnlocks();
            var track=nativeUi.Data.musicTracks.FirstOrDefault(GallerySongAvailable);
            UiCheck("Original music aliases unlock tracks",track!=null&&nativeUi.Data.musicTracks.Any(t=>t.id==1&&(t.aliases??new int[0]).Contains(2)));
            if(track!=null)
            {
                SelectGallerySong(track.index);float deadline=Time.realtimeSinceStartup+15;
                while((galleryMusic==null||!galleryMusic.isPlaying)&&Time.realtimeSinceStartup<deadline)yield return null;
                UpdateNativeGalleryMusic();UiCheck("Original music plays at default volume",galleryMusic!=null&&galleryMusic.isPlaying&&Mathf.Abs(galleryMusic.volume-.6f)<.001f&&!galleryMusic.loop);
                UiCheck("Original music title and credits",gallerySongLabel.text==nativeUi.Data.messages[track.text]&&Enumerable.Range(0,4).All(i=>galleryCreditLabels[i].text==(track.credits[i]<0?"":nativeUi.Data.messages[track.credits[i]])));
                yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();UiCheck("Original pause mouse hit",RaycastNativeButton(386,true)==386);UpdateNativeGalleryMusic();
                UiCheck("Original pause state",gallerySongPaused&&!galleryMusic.isPlaying&&nativeButtons[386].Marked);
                UiCheck("Original resume mouse hit",RaycastNativeButton(385,true)==385);yield return null;UpdateNativeGalleryMusic();UiCheck("Original resume state",galleryMusic.isPlaying&&!gallerySongPaused);
                UiCheck("Original loop mouse hit",RaycastNativeButton(388,true)==388);UpdateNativeGalleryMusic();UiCheck("Original loop state",galleryMusic.loop&&nativeButtons[388].Marked);
                UiCheck("Original stop mouse hit",RaycastNativeButton(387,true)==387);UpdateNativeGalleryMusic();UiCheck("Original stop resets playback",!galleryMusic.isPlaying&&!gallerySongPaused&&galleryMusic.time<.001f);
                yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-music-selected.png"));
                UiCheck("Original next mouse hit",RaycastNativeButton(390,true)==390);deadline=Time.realtimeSinceStartup+15;while((!galleryMusic.isPlaying||galleryMusicKey!="BGM:"+nativeUi.Data.musicTracks[gallerySong].id)&&Time.realtimeSinceStartup<deadline)yield return null;UiCheck("Original next chooses available song",GallerySongAvailable(nativeUi.Data.musicTracks[gallerySong])&&galleryMusic.isPlaying&&galleryMusicKey=="BGM:"+nativeUi.Data.musicTracks[gallerySong].id);
                UiCheck("Original previous mouse hit",RaycastNativeButton(389,true)==389);StopGalleryMusic();yield return null;UiCheck("Stopping music cancels pending selection",!galleryMusic.isPlaying);
                // Exercise the actual tab lifecycle: native Music exit stops the audition,
                // and an unfinished request must not revive after returning to Music.
                galleryMusic.loop=false;SelectGallerySong(track.index);deadline=Time.realtimeSinceStartup+15;
                while(!galleryMusic.isPlaying&&Time.realtimeSinceStartup<deadline)yield return null;
                UiCheck("Music tab exit fixture is playing",galleryMusic.isPlaying);
                int previousGeneration=galleryMusicGeneration;bool restoreTitle=galleryReturnToTitle&&titleMusic!=null&&titleMusic.clip!=null;
                OpenNativeGallery(0);yield return null;
                UiCheck("Leaving Music stops audition and invalidates its request",!galleryMusic.isPlaying&&galleryMusicGeneration>previousGeneration&&!gallerySongPaused);
                UiCheck("Leaving Music restores title background audio",!restoreTitle||titleMusic.isPlaying);
                OpenNativeGallery(1);SelectGallerySong(track.index);previousGeneration=galleryMusicGeneration;
                OpenNativeGallery(0);OpenNativeGallery(1);yield return null;yield return null;
                UiCheck("Returning to Music cannot revive its previous request",!galleryMusic.isPlaying&&galleryMusicGeneration>previousGeneration);
            }
            var cg=nativeUi.Data.cgEntries.FirstOrDefault(e=>resources.Has(CgAsset(e.file)));
            UiCheck("Original CG key resolves source filename",cg!=null&&CgAsset(cg.file)==Path.GetFileNameWithoutExtension(cg.file));
            if(cg!=null)
            {
                string key=CgAsset(cg.file);bool added=!galleryProgress.images.Contains(key);if(added)galleryProgress.images.Add(key);OpenNativeGallery(0);for(int f=0;f<31;f++)TickGalleryPresentation(1);yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
                var art=galleryPage.GetComponentsInChildren<RawImage>().FirstOrDefault(i=>i.name=="Original thumbnail "+cg.thumbnail);UiCheck("Original CG thumbnail atlas rectangle",art!=null&&Mathf.Abs(art.uvRect.x-(cg.thumbnail%36)*154f/5544)<.00001f&&Mathf.Abs(art.uvRect.y-(1-((cg.thumbnail/36)*88+87f)/4840))<.00001f&&Mathf.Abs(art.uvRect.width-154f/5544)<.00001f&&Mathf.Abs(art.uvRect.height-87f/4840)<.00001f);
                if(art!=null){art.GetComponentInParent<NativeGalleryHover>().Enter();UiCheck("Original CG cursor position",galleryCgCursor.anchoredPosition==new Vector2(384,-103));}
                yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-cg-unlocked.png"));OpenNativeCgImage(key);yield return WaitNativeCgAuditTransition();yield return new WaitForEndOfFrame();UiCheck("Original CG opens full image",auxiliaryRoot.Find("Original CG viewer")!=null);yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-cg-viewer.png"));if(added)galleryProgress.images.Remove(key);
            }
            OpenNativeGallery(3);for(int f=0;f<31;f++)TickGalleryPresentation(1);yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();UiCheck("Original movie catalogue and default card",nativeUi.Data.movieEntries.Length==3&&nativeButtons[391].gameObject.activeInHierarchy&&((RectTransform)nativeButtons[391].transform).anchoredPosition==new Vector2(384,-104));yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-movie.png"));
            UiCheck("Original movie mouse hit",RaycastNativeButton(391,true)==391);float movieDeadline=Time.realtimeSinceStartup+15;while((galleryVideo==null||!galleryVideo.isPlaying)&&Time.realtimeSinceStartup<movieDeadline)yield return null;UiCheck("Original movie playback",galleryVideo!=null&&galleryVideo.isPrepared&&galleryVideo.isPlaying&&galleryMovieOverlay!=null);StopGalleryMovie();UiCheck("Original movie returns to catalogue",galleryMovieOverlay==null&&galleryTab==3);
            yield return AuditGalleryMovieLifecycle();
            OpenNativeGallery(4);for(int f=0;f<31;f++)TickGalleryPresentation(1);yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();UiCheck("Original ending catalogue",nativeUi.Data.endingEntries.Length==25&&galleryPage.GetComponentsInChildren<RawImage>().Count(i=>i.name.StartsWith("Original ending card "))==3&&galleryPage.GetComponentsInChildren<RawImage>().Count(i=>i.name.StartsWith("Original bad ending "))==21);UiCheck("Original locked ending card coordinates",((RectTransform)galleryPage.Find("Original ending card 2")).anchoredPosition==new Vector2(1376,-120)&&((RectTransform)galleryPage.Find("Original bad ending 20")).anchoredPosition==new Vector2(1104,-872));yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-ending.png"));
            yield return AuditNativeCgViewerControls();
            yield return AuditNativeEndingEntries();
            var flowGolden=JsonUtility.FromJson<FlowGoldenSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-flow-selection-golden.json")));foreach(var sample in flowGolden.samples)UiCheck("Original flow selection "+sample.name,SelectNativeFlowGroups(sample.completed,sample.secondary).Select(g=>g.index).SequenceEqual(sample.indices));
            UiCheck("Original flow source catalogue",nativeUi.Data.flowGroups.Length==277&&nativeUi.Data.flowGroups.Any(g=>g.nodes.Any(n=>n.values[0]==1&&n.values[3]==300)));
            var flowFixture=galleryProgress.nodes.ToList();var transitionFixture=galleryProgress.secondaryNodes.ToList();galleryProgress.nodes.Clear();galleryProgress.secondaryNodes.Clear();galleryProgress.nodes.Add(1);OpenNativeGallery(2);for(int f=0;f<31;f++)TickGalleryPresentation(1);yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
            var flowTile=galleryPage.GetComponentsInChildren<RawImage>().FirstOrDefault(i=>i.name=="Original flow tile 1");UiCheck("Original flow resource mapping",FlowTexture(519)=="menu/18"&&FlowTexture(520)=="menu/19");UiCheck("Original flow first-day tile position",flowTile!=null&&flowTile.rectTransform.anchoredPosition==new Vector2(438,-17)&&flowTile.rectTransform.sizeDelta==new Vector2(104,64));UiCheck("Original flow tile UV",flowTile!=null&&Mathf.Abs(flowTile.uvRect.x-1f/2080)<.00001f&&Mathf.Abs(flowTile.uvRect.width-104f/2080)<.00001f);yield return CaptureFrame(Path.Combine(SmokeRoot,"ui-native-flow.png"));galleryProgress.nodes=flowFixture;galleryProgress.secondaryNodes=transitionFixture;yield return AuditNativeFlowConnections();

        }
        void AuditOriginalProgressFlags()
        {
            var originalMachine=machine;var originalProgress=JsonUtility.ToJson(galleryProgress);
            try
            {
                galleryProgress=new GalleryProgress{progressFormat=2};
                var ops=new[]{"RDST","RDED","RTST","RDED","RDED","RDST"};var ids=new[]{1,1,1,2,1,576};
                var fixture=new Chapter{format=1,entryScene=300,scenes=new[]{new Scene{id=300,name="Progress audit",commands=new[]{new Command{op="ZZ",args=new[]{"START"}}}.Concat(ops.Select((op,i)=>new Command{op=op,args=new[]{ids[i].ToString()}})).ToArray()}},lines=chapter.lines,media=chapter.media,animations=chapter.animations,filters=chapter.filters,progress=chapter.progress};
                machine=new StoryMachine(fixture,300);
                ObserveNativeGalleryProgress(machine.Step());UiCheck("RDST enters without completing node",galleryProgress.entered.SequenceEqual(new[]{1})&&galleryProgress.nodes.Count==0);
                ObserveNativeGalleryProgress(machine.Step());UiCheck("RDED requires runtime read flag",galleryProgress.nodes.Count==0);
                ObserveNativeGalleryProgress(machine.Step());UiCheck("RTST stays in runtime save state",machine.State.readNodeFlags.Contains(1)&&galleryProgress.readNodes.Count==0);
                ObserveNativeGalleryProgress(machine.Step());UiCheck("RDED rejects a different current node",galleryProgress.nodes.Count==0);
                ObserveNativeGalleryProgress(machine.Step());UiCheck("RDED completes only qualified node",galleryProgress.nodes.SequenceEqual(new[]{1}));
                ObserveNativeGalleryProgress(machine.Step());UiCheck("Original node range excludes 576",!galleryProgress.entered.Contains(576));
                var ending=nativeUi.Data.endingEntries[0];galleryProgress.entered.Add(ending.node);UiCheck("Ending unlock uses entered flag",GalleryEndingAvailable(ending)&&!galleryProgress.nodes.Contains(ending.node));
                StoreGalleryProgress();galleryProgress=null;LoadGalleryProgress();UiCheck("Separated progress flags persist",galleryProgress.progressFormat==2&&galleryProgress.nodes.SequenceEqual(new[]{1})&&galleryProgress.entered.Contains(ending.node));
                string backup=GalleryPath+".legacy.json";string existingBackup=File.Exists(backup)?File.ReadAllText(backup):null;
                string legacy=JsonUtility.ToJson(new GalleryProgress{nodes=new List<int>{1,68},readNodes=new List<int>{1,68},completed=new List<int>{1,67,68}});File.WriteAllText(GalleryPath,legacy);galleryProgress=null;LoadGalleryProgress();
                UiCheck("Legacy entered flags migrate without guessed completions",galleryProgress.progressFormat==2&&galleryProgress.entered.SequenceEqual(new[]{1,68})&&galleryProgress.nodes.Count==0);
                UiCheck("Legacy source backup retained",File.Exists(backup)&&File.ReadAllText(backup)==(existingBackup??legacy));
            }
            finally{machine=originalMachine;galleryProgress=JsonUtility.FromJson<GalleryProgress>(originalProgress);StoreGalleryProgress();}
        }
        void FinishUiAudit(){uiAudit.passed=uiAudit.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"native-ui-audit-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(uiAudit,true));Debug.Log("MOONLIT_UI_AUDIT "+JsonUtility.ToJson(uiAudit));Application.Quit(uiAudit.passed?0:1);}
    }
}
