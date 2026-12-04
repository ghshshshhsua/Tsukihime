using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        float systemAlpha;CanvasGroup systemOpacity;bool systemClosing;int systemSelection=-1;RawImage systemCursorLine,systemCursorLight;float systemCursorScale,systemCursorAlpha,systemCursorPulse,systemPulseStep=1f/60;RectTransform nativeModePanel;bool modePanelVisible;
        void BuildNativeSystemArt()
        {
            systemOpacity=pauseRoot.gameObject.AddComponent<CanvasGroup>();
            // Original system draw callback 0x4c370, viewport 640x448, pixel atlas scale 1.
            Art("Original left system window",pauseRoot,"menu/01",new Vector2(56,-1080f/448),new Vector2(312,1080));
            Art("Original system title background",pauseRoot,"menu/02",Vector2.zero,new Vector2(1920,392));
            Art("Original system scene title panel",pauseRoot,"menu/03",new Vector2(752,0),new Vector2(1168,80));
            Art("Original system title underline",pauseRoot,"menu/07",new Vector2(0,-72),new Vector2(1920,16));
            var phase=nativeUi.Data.phaseRects[0];var phaseImage=SpriteArt("Original phase title",pauseRoot,"menu/04",phase.Rect,new Vector2(8,0),new Vector2(phase.width,phase.height));
            if(ChinesePresentation){phaseImage.color=Color.clear;ChineseHeading(pauseRoot,"系统菜单",22,0,37);}
            Action[] actions={()=>OpenSlots(false),()=>OpenSlots(true),OpenConfig,OpenNativeSystemFourth,RequestNativeReturnToTitle};
            for(int i=0;i<5;i++){int item=i;NativeButton(197+i,pauseRoot,80,105+75*i,()=>actions[item]());}
            systemCursorLine=Art("Original system cursor line",pauseRoot,"menu/06",Vector2.zero,new Vector2(224,56));
            systemCursorLight=Art("Original system cursor light",pauseRoot,"menu/05",Vector2.zero,new Vector2(528,240));systemCursorLine.gameObject.SetActive(false);systemCursorLight.gameObject.SetActive(false);
            OriginalBackButton(pauseRoot,ResumeGame);
        }
        void TickSystemPresentation(int frames)
        {
            if(machine!=null)
            {
                // 0x4cba0 snapshots F023; 0x4c370 selects phaseRects, invalid values use 0.
                int phase=unchecked((short)(int)machine.Get("F023"));if((uint)phase>=38)phase=0;
                var r=nativeUi.Data.phaseRects[phase];var image=pauseRoot.Find("Original phase title").GetComponent<Image>();
                image.sprite=originalUi.Slice("menu/04",r.Rect);image.rectTransform.sizeDelta=new Vector2(r.width,r.height);
            }
            systemAlpha=Mathf.Clamp01(systemAlpha+frames*(systemClosing?-1f/30:1f/18));systemOpacity.alpha=systemAlpha;systemOpacity.blocksRaycasts=systemAlpha>=1&&!systemClosing;
            for(int i=0;i<5;i++)PositionNativeButton(197+i,80,105+75*i,1);
            int selected=-1;for(int i=0;i<5;i++)if(nativeButtons.TryGetValue(197+i,out var b)&&(b.Hovered||b.Marked))selected=i;
            if(selected!=systemSelection){systemSelection=selected;systemCursorScale=systemCursorAlpha=systemCursorPulse=0;systemPulseStep=1f/60;}
            if(selected>=0)
            {
                systemCursorScale=Mathf.Min(1,systemCursorScale+frames*.1f);systemCursorAlpha=Mathf.Min(1,systemCursorAlpha+frames*.1f);
                for(int f=0;f<frames;f++){systemCursorPulse+=systemPulseStep;if(systemCursorPulse>1){systemCursorPulse=1;systemPulseStep=-1f/120;}else if(systemCursorPulse<.5f&&systemPulseStep<0){systemCursorPulse=.5f;systemPulseStep=1f/120;}}
                var p=nativeUi.Data.systemCursor[selected];systemCursorLine.rectTransform.anchoredPosition=new Vector2(p.x,-p.y);systemCursorLine.rectTransform.sizeDelta=new Vector2(328*systemCursorScale,24);systemCursorLine.uvRect=new Rect(16/224f,1-32/56f,328/224f,24/56f);systemCursorLine.color=new Color(1,1,1,systemCursorAlpha);
                systemCursorLight.rectTransform.anchoredPosition=new Vector2(p.lightX,-p.lightY);systemCursorLight.color=new Color(1,1,1,systemCursorPulse);
            }
            systemCursorLine.gameObject.SetActive(selected>=0);systemCursorLight.gameObject.SetActive(selected>=0);
            if(systemClosing&&systemAlpha<=0){systemClosing=false;CompleteResumeGame();}
        }
        void BuildNativeModePanel()
        {
            nativeModePanel=Rect("Original mode panel",modeControlsRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,96));Art("Original mode panel background",nativeModePanel,"mode/00",Vector2.zero,new Vector2(1920,96));
            Action[] actions={PreviousNativeScene,Rollback,()=>{auto=!auto;if(auto)StartNativeAutoScanNotice(3);nativeSkip=false;},()=>{nativeSkip=!nativeSkip;auto=false;},NextNativeScene,Save,Load,ReplayVoice};
            float[] x={76,297,518,739,960,1181,1402,1623};for(int i=0;i<8;i++){int item=i;NativeButton(207+i,nativeModePanel,x[i],16,()=>{if(machine!=null&&!machine.NativeScriptInputLocked&&!busy&&!NativeAutoScanRequestPending&&!NativeAutoScanPresentationFrozen)actions[item]();});}
            nativeModePanel.gameObject.SetActive(false);
        }
        void ReplayVoice(){if(channels.TryGetValue(-1,out var source)&&source.clip!=null)source.Play();}
        void UpdateNativeModePanel()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            modePanelVisible=false;nativeModePanel.gameObject.SetActive(false);return;
#else
            if(uiAuditManual)return;
            var point=Input.mousePosition;RectTransformUtility.ScreenPointToLocalPointInRectangle(screen,point,null,out var p);bool top=p.y>=440;
            modePanelVisible=top&&!menuOpen&&!backlog&&!textHidden&&!machine.State.awaitingChoice&&!machine.NativeScriptInputLocked;nativeModePanel.gameObject.SetActive(modePanelVisible);
            foreach(int id in new[]{209,210,211})if(nativeButtons.TryGetValue(id,out var b)){b.Marked=id==209?auto:id==210?nativeSkip:sceneJumping;b.Refresh();}
#endif
        }
        void OpenMusicPlayer(){OpenNativeGallery(1);}
        IEnumerator PlayGalleryMusic(string key){int generation=++galleryMusicGeneration;AudioClip clip=null;yield return resources.Audio(key,c=>clip=c);if(clip==null||generation!=galleryMusicGeneration||auxiliaryPage!="native-gallery"||galleryTab!=1)yield break;if(galleryMusic==null){galleryMusic=gameObject.AddComponent<AudioSource>();galleryMusic.playOnAwake=false;galleryMusic.loop=false;}galleryMusicKey=key;galleryMusic.clip=clip;galleryMusic.volume=galleryVolume;galleryMusic.Play();}
        void StopGalleryMusic(){galleryMusicGeneration++;gallerySongPaused=false;if(galleryMusic!=null){galleryMusic.Stop();galleryMusic.time=0;}}
        AudioSource galleryMusic;int galleryMusicGeneration;string galleryMusicKey;
    }
}
