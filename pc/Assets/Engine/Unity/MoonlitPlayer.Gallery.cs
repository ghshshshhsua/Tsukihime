using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    [Serializable] public sealed class GalleryProgress {public byte[] nativeChoiceHistory;public int nativeGlobalWorkFormat;public int[] nativeGlobalWork;public NativeMessageReadProgress nativeMessageRead;public System.Collections.Generic.List<NativeVoiceSample> voices=new System.Collections.Generic.List<NativeVoiceSample>();public List<string> images=new List<string>();public List<int> songs=new List<int>();public int progressFormat;public List<int> entered=new List<int>(),secondaryNodes=new List<int>(),nodes=new List<int>(),readNodes=new List<int>(),completed=new List<int>(),lines=new List<int>(),movies=new List<int>();}
    public sealed partial class MoonlitPlayer
    {
        AudioSource titleMusic;bool titleMusicLoading;
        IEnumerator PlayOriginalTitleMusic()
        {
            int id=nativeTitleVariant.bgm;if(titleMusicLoading&&nativeTitleMusicRequested==id)yield break;
            nativeTitleMusicRequested=id;int keyGeneration=++nativeTitleMusicGeneration;titleMusicLoading=true;
            try
            {
                while(resources==null){yield return null;if(keyGeneration!=nativeTitleMusicGeneration)yield break;}
                if(!titleRoot.gameObject.activeSelf)yield break;
                AudioClip clip=null;yield return resources.Audio("BGM:"+id,c=>clip=c);
                if(keyGeneration!=nativeTitleMusicGeneration||clip==null||!titleRoot.gameObject.activeSelf||id!=nativeTitleVariant.bgm)yield break;
                if(titleMusic==null){titleMusic=gameObject.AddComponent<AudioSource>();titleMusic.loop=true;}
                bool continuing=titleMusic.clip==clip&&titleMusic.isPlaying;
                titleMusic.clip=clip;titleMusic.volume=NativeAudioVolume(-2);if(!continuing)titleMusic.Play();
                LoadGalleryProgress();if(!galleryProgress.songs.Contains(id)){galleryProgress.songs.Add(id);StoreGalleryProgress();}
            }
            finally{if(keyGeneration==nativeTitleMusicGeneration)titleMusicLoading=false;}
        }

        GalleryProgress galleryProgress;int galleryTab,gallerySong=-1;float galleryAlpha,galleryVolume=.6f;bool galleryVolumeLoaded,gallerySongPaused;RectTransform galleryPage,galleryCursor,galleryCgCursor;CanvasGroup galleryOpacity;ScrollRect galleryScroll;RawImage galleryTimeKnob,galleryVolumeKnob;Text galleryTimeLabel,galleryVolumeLabel,gallerySongLabel;Text[] galleryCreditLabels=new Text[4];bool galleryReturnToTitle;
        string GalleryPath=>Path.Combine(SaveRoot,"original-gallery-progress.json");
        void LoadGalleryProgress(){if(galleryProgress!=null)return;string legacy=null;try{legacy=File.Exists(GalleryPath)?File.ReadAllText(GalleryPath):null;galleryProgress=legacy==null?new GalleryProgress():JsonUtility.FromJson<GalleryProgress>(legacy);}catch{galleryProgress=new GalleryProgress();}galleryProgress=galleryProgress??new GalleryProgress();galleryProgress.voices=galleryProgress.voices??new System.Collections.Generic.List<NativeVoiceSample>();galleryProgress.songs=galleryProgress.songs??new List<int>();galleryProgress.images=galleryProgress.images??new List<string>();galleryProgress.nodes=galleryProgress.nodes??new List<int>();galleryProgress.readNodes=galleryProgress.readNodes??new List<int>();galleryProgress.completed=galleryProgress.completed??new List<int>();galleryProgress.lines=galleryProgress.lines??new List<int>();galleryProgress.movies=galleryProgress.movies??new List<int>();galleryProgress.entered=galleryProgress.entered??new List<int>();galleryProgress.secondaryNodes=galleryProgress.secondaryNodes??new List<int>();if(galleryProgress.progressFormat<2){if(legacy!=null&&!File.Exists(GalleryPath+".legacy.json"))File.WriteAllText(GalleryPath+".legacy.json",legacy);galleryProgress.entered=galleryProgress.nodes.Distinct().ToList();galleryProgress.nodes=new List<int>();galleryProgress.progressFormat=2;StoreGalleryProgress();}if(!galleryVolumeLoaded){galleryVolume=nativeUi.Data.galleryVolume;galleryVolumeLoaded=true;}}
        void ObserveGalleryMedia()
        {
            LoadGalleryProgress();if(machine==null)return;bool changed=CaptureNativeGlobalProgress(machine);
            foreach(var a in machine.State.audio)if(a.asset!=null&&a.asset.StartsWith("BGM:")&&int.TryParse(a.asset.Substring(4),out int id)&&!galleryProgress.songs.Contains(id)){galleryProgress.songs.Add(id);changed=true;}
            ObserveNativeCgRegistrations();
            if(changed){Directory.CreateDirectory(SaveRoot);File.WriteAllText(GalleryPath,JsonUtility.ToJson(galleryProgress,true));}
        }
        RawImage GallerySprite(int address,Transform parent)
        {
            var d=nativeUi.Data.gallerySprites.First(s=>s.address==address);var art=Art("Original gallery sprite "+address.ToString("x"),parent,d.key,new Vector2(d.x,-d.y),new Vector2(d.width*d.scaleX,d.height*d.scaleY));art.uvRect=new Rect(d.left/art.texture.width,1-(d.top+d.height)/art.texture.height,d.width/art.texture.width,d.height/art.texture.height);art.rectTransform.localRotation=Quaternion.Euler(0,0,-d.rotation);
            if(ChinesePresentation)
            {
                string heading=address switch { 0x337330=>"CG 欣赏", 0x34bce8=>"影片欣赏", 0x337498=>"结局列表", _=>null };
                if(heading!=null){art.color=Color.clear;ChineseHeading(parent,heading,d.x,d.y,40);}
            }
            return art;
        }
        void OpenNativeGallery(int tab)
        {
            // cGallery replaces its Music child on a tab change (0x7f38); its exit
            // callback stops audition audio and restores the title track (0x19838).
            bool switchingTab=auxiliaryPage=="native-gallery";
            bool leavingMusic=switchingTab&&galleryTab==1&&tab!=1;
            if(leavingMusic)StopGalleryMusic();
            flowFullscreen=false;galleryClosing=false;CloseNativeCg();StopGalleryMovie();ObserveGalleryMedia();if(auxiliaryPage!="native-gallery")galleryReturnToTitle=titleRoot.gameObject.activeSelf||machine==null;
            RaiseMenuBackdrop(1/MenuFadeFrames);titleExitCover=titleExitStep=0;if(titleVideo!=null)titleVideo.Pause();body.gameObject.SetActive(false);pageShade.gameObject.SetActive(false);menuOpen=true;menu.gameObject.SetActive(true);titleRoot.gameObject.SetActive(galleryReturnToTitle);pauseRoot.gameObject.SetActive(false);auxiliaryRoot.gameObject.SetActive(true);auxiliaryPage="native-gallery";ClearChildren(auxiliaryRoot);galleryTab=tab;
            if(!switchingTab)galleryAlpha=0;
            galleryOpacity=auxiliaryRoot.GetComponent<CanvasGroup>()??auxiliaryRoot.gameObject.AddComponent<CanvasGroup>();galleryOpacity.alpha=galleryAlpha;galleryOpacity.blocksRaycasts=galleryAlpha>=1;
            // The scene/movie stays behind the UI, as in cGallery. No generic page widgets are added.

            foreach(int address in new[]{0x44e2f8,0x44e320,0x44e348}){var art=GallerySprite(address,auxiliaryRoot);if(art.texture.name.Contains("menuBG"))art.gameObject.SetActive(false);}
            galleryPage=Rect("Original gallery page",auxiliaryRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
            galleryCursor=GallerySprite(0x44e398,auxiliaryRoot).rectTransform;var light=GallerySprite(0x44e3c0,auxiliaryRoot);light.rectTransform.anchoredPosition=new Vector2(0,-96-80*tab);galleryCursor.anchoredPosition=new Vector2(80,-192-80*tab);
            Action[] actions={ ()=>OpenNativeGallery(0),()=>OpenNativeGallery(1),()=>OpenNativeGallery(2),()=>OpenNativeGallery(3),()=>OpenNativeGallery(4),CloseNativeGallery};
            for(int i=0;i<6;i++){int choice=i;var definition=nativeUi.Control(379+i);var button=NativeButton(379+i,auxiliaryRoot,definition.x,definition.y,()=>actions[choice]());button.Marked=i==tab;button.Refresh();}
            galleryCgGroup=-1;galleryCgSelection=galleryCgMainSelection=0;galleryCgMainScroll=1;
            if(tab==0)BuildNativeCgPage();else if(tab==1)BuildNativeMusicPage();else BuildNativeGalleryReservedPage(tab);
            if(leavingMusic&&galleryReturnToTitle&&titleMusic!=null&&titleMusic.clip!=null&&!titleMusic.isPlaying)titleMusic.Play();
        }
        bool galleryClosing;
        void TickGalleryPresentation(int frames){galleryAlpha=Mathf.MoveTowards(galleryAlpha,galleryClosing?0:1,frames/MenuFadeFrames);galleryOpacity.alpha=galleryAlpha;galleryOpacity.blocksRaycasts=!galleryClosing&&galleryAlpha>=1;if(galleryClosing&&galleryAlpha<=0){galleryClosing=false;if(galleryReturnToTitle)ResumeTitleFromPage();else ResumeSystemFromPage();}}
        void CloseNativeGallery()
        {
            if(flowFullscreen){LeaveNativeFlow();return;}
            if(galleryClosing)return;
            CloseNativeCg();StopGalleryMovie();StopGalleryMusic();galleryClosing=true;galleryOpacity.blocksRaycasts=false;
            if(galleryReturnToTitle){LowerMenuBackdrop(1/MenuFadeFrames);if(titleVideo!=null&&titleVideo.isPrepared)titleVideo.Play();}
        }
        RectTransform GalleryViewport(float scroll)
        {
            var viewport=Rect("Original gallery clipping region",galleryPage,new Vector2(0,1),new Vector2(0,-109),new Vector2(1920,905));viewport.gameObject.AddComponent<RectMask2D>();var ray=viewport.gameObject.AddComponent<Image>();ray.color=Color.clear;ray.canvasRenderer.cullTransparentMesh=false;
            galleryScroll=viewport.gameObject.AddComponent<ScrollRect>();galleryScroll.horizontal=false;galleryScroll.inertia=false;galleryScroll.movementType=ScrollRect.MovementType.Clamped;galleryScroll.scrollSensitivity=139;galleryScroll.viewport=viewport;
            var content=Rect("Original gallery scroll content",viewport,new Vector2(0,1),Vector2.zero,new Vector2(1920,905+Mathf.Max(0,scroll)));galleryScroll.content=content;galleryScroll.verticalNormalizedPosition=1;return Rect("Original physical coordinate origin",content,new Vector2(0,1),new Vector2(0,109),Vector2.zero);
        }
        string CgAsset(string file){string key=Path.GetFileNameWithoutExtension(file);return resources.Info(key)?.key??key;}
        void BuildNativeCgPage()
        {
            GallerySprite(0x337330,galleryPage);var entries=galleryCgGroup<0?NativeCgPageEntries():NativeCgGroupEntries(galleryCgGroup);galleryCgGridEntries=entries;var content=GalleryViewport(((entries.Length+5)/6-6)*139-69.5f);
            for(int i=0;i<entries.Length;i++)
            {
                int index=i;var e=entries[i];float x=392+240*(i%6),y=109+139*(i/6);var b=Hit("Original CG "+e.thumbnail,content,new Vector2(x,-y),new Vector2(230,130),()=>ActivateNativeCgGridEntry(e));var art=Art("Original thumbnail "+e.thumbnail,b.transform,"thumb/00",Vector2.zero,new Vector2(231,130.5f));art.uvRect=new Rect((e.thumbnail%36)*154f/art.texture.width,1-((e.thumbnail/36)*88+87f)/art.texture.height,154f/art.texture.width,87f/art.texture.height);if((e.flags&255)!=0){art.uvRect=new Rect(art.uvRect.xMax,art.uvRect.y,-art.uvRect.width,art.uvRect.height);}var hover=b.gameObject.AddComponent<NativeGalleryHover>();hover.Enter=()=>SelectNativeCgGridEntry(index);
            }
            if(entries.Length>0){galleryCgCursor=GallerySprite(0x44eb88,content).rectTransform;SelectNativeCgGridEntry(Mathf.Clamp(galleryCgSelection,0,entries.Length-1));}else galleryCgCursor=null;
        }
        NativeCgEntry[] NativeCgPageEntries()=>CgMainEntries(nativeUi.Data.cgEntries.Where(NativeCgIsUnlocked));
        void OpenNativeCgImage(string key)=>OpenGroupedCg(key);
        void BuildNativeMusicPage()
        {
            RegisterNativeGallerySongs();
            GallerySprite(0x34bd40,galleryPage);var content=GalleryViewport(4727);
            GallerySprite(0x34d238,content);
            foreach(var track in nativeUi.Data.musicTracks)
            {
                var t=track;float y=131+t.index*59;bool available=GallerySongAvailable(t);var button=Hit("Original music track "+t.index,content,new Vector2(408,-(y-7)),new Vector2(926,59),()=>{if(available)SelectGallerySong(t.index);});
                var label=Label("Original track name",content,new Vector2(438,-y),new Vector2(926/1.333333f,59/1.2f),32,nativeUi.Data.messages[available?t.text:244],new Color(1,1,1,.5f));label.rectTransform.localScale=new Vector3(1.333333f,1.2f,1);
                var hover=button.gameObject.AddComponent<OriginalUiHover>();hover.texts=new[]{label};hover.normal=new Color(1,1,1,.5f);hover.highlight=Color.white;
                Art("Original music row line",content,"gallery/08",new Vector2(408,-173-59*t.index),new Vector2(926,16));
            }
            foreach(int address in new[]{0x4697c8,0x469840,0x469868,0x469890,0x4698b8,0x469908,0x469930,0x469980})if(nativeUi.Data.gallerySprites.Any(s=>s.address==address)){var art=GallerySprite(address,galleryPage);if(address==0x469840||address==0x469868||address==0x469890){art.color=new Color(1,1,1,.8f);art.gameObject.SetActive(false);}}
            galleryTimeKnob=galleryPage.Find("Original gallery sprite 469908")?.GetComponent<RawImage>();galleryVolumeKnob=galleryPage.Find("Original gallery sprite 469980")?.GetComponent<RawImage>();
            var seek=Hit("Original music seek",galleryPage,new Vector2(1376,-400),new Vector2(400,72),()=>{}).gameObject.AddComponent<NativeUiDrag>();seek.Space=galleryPage;seek.Start=1376;seek.Range=364;seek.Changed=v=>{if(galleryMusic!=null&&galleryMusic.clip!=null)galleryMusic.time=v*galleryMusic.clip.length;};
            var volume=Hit("Original music volume",galleryPage,new Vector2(1376,-768),new Vector2(400,72),()=>{}).gameObject.AddComponent<NativeUiDrag>();volume.Space=galleryPage;volume.Start=1376;volume.Range=364;volume.Changed=v=>{galleryVolume=v;if(galleryMusic!=null)galleryMusic.volume=v;};
            Action[] playback={ ()=>{if(galleryMusic!=null&&galleryMusic.clip!=null){if(gallerySongPaused)galleryMusic.UnPause();else galleryMusic.Play();gallerySongPaused=false;}},()=>{if(galleryMusic!=null){galleryMusic.Pause();gallerySongPaused=true;}},StopGalleryMusic,()=>{if(galleryMusic!=null)galleryMusic.loop=!galleryMusic.loop;},()=>StepGallerySong(-1),()=>StepGallerySong(1)};
            for(int i=0;i<6;i++){int item=i;var d=nativeUi.Control(385+i);NativeButton(385+i,galleryPage,d.x,d.y,()=>playback[item]());}
            galleryTimeLabel=GalleryText(0x4699a8," 0:00");galleryVolumeLabel=GalleryText(0x4699d0,"60");gallerySongLabel=GalleryText(0x4699f8,"");
            for(int i=0;i<4;i++){galleryCreditLabels[i]=GalleryText(0x469a20+40*i,"");var kind=Label("Original credit category "+i,galleryPage,new Vector2(1392,-184-64*i),new Vector2(120,64),32,nativeUi.Data.messages[245+i],Color.white);kind.rectTransform.localScale=new Vector3(.8f,1,1);kind.gameObject.SetActive(false);}
            UpdateGallerySongCredits();
        }
        Text GalleryText(int address,string value){var d=nativeUi.Data.galleryTexts.First(t=>t.address==address);var label=Label("Original gallery text "+address.ToString("x"),galleryPage,new Vector2(d.x,-d.y),new Vector2(420,64),32,value,Color.white);label.rectTransform.localScale=new Vector3(d.scaleX,d.scaleY,1);return label;}
        bool GallerySongAvailable(NativeMusicTrack track)=>resources.Has("BGM:"+track.id)&&NativeGallerySongUnlocked(track);
        void UpdateGallerySongCredits(){if(gallerySongLabel==null)return;var track=gallerySong<0?null:nativeUi.Data.musicTracks[gallerySong];gallerySongLabel.text=track==null?"":nativeUi.Data.messages[track.text];for(int i=0;i<4;i++){int message=track==null?-1:track.credits[i];galleryCreditLabels[i].text=message<0?"":nativeUi.Data.messages[message];galleryPage.Find("Original credit category "+i).gameObject.SetActive(message>=0);}}
        void SelectGallerySong(int index){var track=nativeUi.Data.musicTracks[index];if(!GallerySongAvailable(track))return;gallerySong=index;gallerySongPaused=false;if(titleMusic!=null)titleMusic.Stop();UpdateGallerySongCredits();StartCoroutine(PlayGalleryMusic("BGM:"+track.id));}
        void StepGallerySong(int direction){for(int n=1;n<=95;n++){int i=(gallerySong+direction*n+190)%95;var t=nativeUi.Data.musicTracks[i];if(GallerySongAvailable(t)){SelectGallerySong(i);break;}}}
        void UpdateNativeGalleryMusic(){if(auxiliaryPage!="native-gallery"||galleryTab!=1)return;float seconds=galleryMusic!=null&&galleryMusic.clip!=null?galleryMusic.time:0,progress=galleryMusic!=null&&galleryMusic.clip!=null?seconds/galleryMusic.clip.length:0;if(galleryTimeKnob!=null)galleryTimeKnob.rectTransform.anchoredPosition=new Vector2(1376+364*progress,-400);if(galleryVolumeKnob!=null)galleryVolumeKnob.rectTransform.anchoredPosition=new Vector2(1376+364*galleryVolume,-768);if(galleryTimeLabel!=null)galleryTimeLabel.text=((int)seconds/60).ToString().PadLeft(2)+":"+((int)seconds%60).ToString("00");if(galleryVolumeLabel!=null)galleryVolumeLabel.text=Mathf.RoundToInt(galleryVolume*100).ToString();foreach(int address in new[]{0x469840,0x469868,0x469890}){var art=galleryPage.Find("Original gallery sprite "+address.ToString("x"));if(art!=null)art.gameObject.SetActive(galleryMusic!=null&&(address==0x469840?galleryMusic.isPlaying:address==0x469868?gallerySongPaused:galleryMusic.loop));}foreach(int id in new[]{385,386,388})if(nativeButtons.TryGetValue(id,out var button)&&button!=null){button.Marked=galleryMusic!=null&&(id==385?galleryMusic.isPlaying:id==386?gallerySongPaused:galleryMusic.loop);button.Refresh();}}
        void BuildNativeGalleryReservedPage(int tab)
        {
            if(tab==2)BuildNativeFlowPage();else if(tab==3)BuildNativeMoviePage();else if(tab==4)BuildNativeEndingPage();
        }
    }
}
