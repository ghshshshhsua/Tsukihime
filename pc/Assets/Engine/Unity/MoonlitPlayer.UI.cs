using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        OriginalUiAssets originalUi;RectTransform titleRoot,pauseRoot,auxiliaryRoot,modeControlsRoot;
        Shadow bodyShadow;RawImage pageShade,pageIndicator,titleMovieImage;VideoPlayer titleVideo;RenderTexture titleTexture;
        bool nativeSkip;float toastUntil;string auxiliaryPage;readonly List<Text> originalLabels=new List<Text>();
        RectTransform Rect(string name,Transform parent,Vector2 anchor,Vector2 position,Vector2 size)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=position;r.sizeDelta=size;return r;
        }
        Text Label(string name,Transform parent,Vector2 pos,Vector2 size,int fontSize,string text,Color color)
        {
            var r=Rect(name,parent,new Vector2(0,1),pos,size);var t=r.gameObject.AddComponent<Text>();t.font=originalUi.Font(name=="NVL"||name=="Choice text"||ChinesePresentation?"story":name=="Toast"?"caption":"system");t.fontSize=fontSize;t.text=text;t.color=color;t.raycastTarget=false;t.supportRichText=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;t.lineSpacing=1.65f;if(name=="NVL"||name=="Choice text"){var fallback=r.gameObject.AddComponent<OriginalFontFallback>();fallback.Initialize(t,originalUi);t.text=fallback.Prepare(text);}originalLabels.Add(t);return t;
        }
        RawImage Art(string name,Transform parent,string key,Vector2 pos,Vector2 size,float alpha=1)
        {
            var r=Rect(name,parent,new Vector2(0,1),pos,size);var image=r.gameObject.AddComponent<RawImage>();image.texture=originalUi.Texture(key);image.color=new Color(1,1,1,alpha);image.raycastTarget=false;return image;
        }
        Image SpriteArt(string name,Transform parent,string key,Rect crop,Vector2 pos,Vector2 size)
        {
            var r=Rect(name,parent,new Vector2(0,1),pos,size);var image=r.gameObject.AddComponent<Image>();image.sprite=originalUi.Slice(key,crop);image.raycastTarget=false;return image;
        }
        Button Hit(string name,Transform parent,Vector2 pos,Vector2 size,Action action)
        {
            var r=Rect(name,parent,new Vector2(0,1),pos,size);var image=r.gameObject.AddComponent<Image>();image.color=Color.clear;image.canvasRenderer.cullTransparentMesh=false;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;b.transition=Selectable.Transition.None;b.onClick.AddListener(()=>{PlaySystemSound(1);action();});r.gameObject.AddComponent<NativeUiSound>().Play=PlaySystemSound;return b;
        }
        Button AtlasButton(string name,Transform parent,string key,Rect normal,float stateStep,Vector2 pos,Vector2 size,Action action)
        {
            var r=Rect(name,parent,new Vector2(0,1),pos,size);var image=r.gameObject.AddComponent<Image>();image.sprite=originalUi.Slice(key,normal);var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;b.transition=Selectable.Transition.SpriteSwap;
            var states=b.spriteState;var highlight=normal;highlight.x+=stateStep;var press=highlight;press.x+=stateStep;states.highlightedSprite=originalUi.Slice(key,highlight);states.selectedSprite=states.highlightedSprite;states.pressedSprite=states.highlightedSprite;states.disabledSprite=originalUi.Slice(key,press);b.spriteState=states;b.onClick.AddListener(()=>{PlaySystemSound(1);action();});r.gameObject.AddComponent<NativeUiSound>().Play=PlaySystemSound;return b;
        }
        Button VerticalButton(string name,Transform parent,string key,Rect normal,float step,Vector2 pos,Vector2 size,Action action)
        {
            var b=AtlasButton(name,parent,key,normal,0,pos,size,action);var highlight=normal;highlight.y+=step;var states=b.spriteState;states.highlightedSprite=originalUi.Slice(key,highlight);states.pressedSprite=states.highlightedSprite;states.selectedSprite=states.highlightedSprite;b.spriteState=states;return b;
        }
        Button Button(string text,Transform parent,Vector2 pos,Vector2 size,Action action)
        {
            var b=Hit(text,parent,pos,size,action);var label=Label("Label",b.transform,new Vector2(24,-8),size-new Vector2(48,12),28,text,Color.white);label.alignment=TextAnchor.MiddleCenter;
            var line=Art("Original underline",b.transform,"menu/06",new Vector2(0,-size.y+18),new Vector2(size.x,20));var light=Art("Original cursor light",b.transform,"menu/05",new Vector2(0,-size.y+84),new Vector2(size.x,100));light.gameObject.SetActive(false);var hover=b.gameObject.AddComponent<OriginalUiHover>();hover.highlights=new[]{light.gameObject};return b;
        }
                void BuildUI()
        {
            canvas=new GameObject("Moonlit Canvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster)).GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var bars=Rect("Letterbox",canvas.transform,new Vector2(.5f,.5f),Vector2.zero,Vector2.zero);bars.anchorMin=Vector2.zero;bars.anchorMax=Vector2.one;bars.offsetMin=bars.offsetMax=Vector2.zero;var barImage=bars.gameObject.AddComponent<Image>();barImage.color=Color.black;barImage.raycastTarget=false;
            screen=Rect("Screen",canvas.transform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));var black=screen.gameObject.AddComponent<Image>();black.color=Color.black;black.raycastTarget=false;
            stageRoot=Rect("Stage",screen,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));
            pageShade=Art("Original NVL window",screen,"display/08",Vector2.zero,new Vector2(1920,1080));
            var originalPage=Rect("Single language",screen,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
            singleLanguage=originalPage.gameObject.AddComponent<CanvasGroup>();
            var bodyRect=Rect("NVL",originalPage,new Vector2(0,1),NativeBodyText.OrdinaryOrigin,NativeBodyText.OrdinarySize);body=bodyRect.gameObject.AddComponent<NativeBodyText>();body.font=originalUi.Font("story");body.color=Color.white;body.raycastTarget=false;body.supportRichText=false;body.alignment=TextAnchor.UpperLeft;((NativeBodyText)body).ApplySourceMetrics();body.gameObject.AddComponent<OriginalFontFallback>().Initialize(body,originalUi);originalLabels.Add(body);bodyShadow=body.gameObject.AddComponent<Shadow>();bodyShadow.effectColor=new Color32(0,0,0,192);bodyShadow.effectDistance=new Vector2(4.5f,-4.5f);bodyShadow.useGraphicAlpha=true;bodyShadow.enabled=Setting(20)==0;ruby=body.gameObject.AddComponent<RubyText>();ruby.Initialize(body);bodyShadow=body.GetComponents<Shadow>().Last();
            status=Label("Toast",screen,new Vector2(110,-1010),new Vector2(1300,45),24,"",new Color(.75f,.88f,1));status.gameObject.SetActive(false);
            pageIndicator=Art("Original page indicator",screen,"display/03",new Vector2(1760,-940),new Vector2(39,39));pageIndicator.gameObject.SetActive(false);
            modeControlsRoot=Rect("Mode controls",screen,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
            BuildNativeModePanel();
            Hit("Original system menu edge",modeControlsRoot,new Vector2(0,-105),new Vector2(50,880),ToggleMenu);
            choiceRoot=Rect("Choices",screen,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));choiceRoot.gameObject.SetActive(false);
            menu=Rect("Menus",screen,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));var blocker=menu.gameObject.AddComponent<Image>();blocker.color=Color.clear;
            titleRoot=Rect("Title",menu,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));pauseRoot=Rect("System",menu,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));auxiliaryRoot=Rect("Page",menu,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));
            backlogRoot=Rect("Original backlog",screen,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));var historyBlocker=backlogRoot.gameObject.AddComponent<Image>();historyBlocker.color=Color.clear;historyOpacity=backlogRoot.gameObject.AddComponent<CanvasGroup>();backlogRoot.gameObject.SetActive(false);
            debugText=Label("Diagnostics",screen,new Vector2(32,-25),new Vector2(1850,330),22,"",new Color(1,.72f,.2f));debugText.gameObject.SetActive(false);
            if(FindFirstObjectByType<EventSystem>()==null)new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
            var vr=Rect("Movie",screen,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080));movieImage=vr.gameObject.AddComponent<RawImage>();movieImage.raycastTarget=false;movieImage.gameObject.SetActive(false);vr.SetSiblingIndex(stageRoot.GetSiblingIndex()+1);
            video=gameObject.AddComponent<VideoPlayer>();video.playOnAwake=false;video.renderMode=VideoRenderMode.RenderTexture;video.audioOutputMode=VideoAudioOutputMode.Direct;video.errorReceived+=(v,message)=>{Record("影片播放失败: "+message);video.Stop();movieImage.gameObject.SetActive(false);};
            BuildNativeAutomaticScanUi();BuildMenuArt();menu.gameObject.SetActive(false);
        }
        void Toast(string message){status.text=message;status.gameObject.SetActive(true);toastUntil=Time.unscaledTime+3;}
        void ApplyBodyWindow(){if(machine!=null&&body is NativeBodyText native)native.SetWindow((short)(int)machine.Get("F1105"),(short)(int)machine.Get("F1106"),(short)(int)machine.Get("F1107"));if(body is NativeBodyText sourceBody)sourceBody.SourceStyle=Setting(20)==0?0:2;if(bodyShadow!=null)bodyShadow.enabled=Setting(20)==0;}
        void UpdateNativeUi()
        {
            if(originalUi==null)return;TickUiFoundation();UpdateNativeGalleryMusic();if(machine==null)return;ApplyBodyWindow();TickNativeChoices();
            if(textHidden)status.gameObject.SetActive(false);
            if(toastUntil>0&&Time.unscaledTime>toastUntil){status.gameObject.SetActive(auto);toastUntil=0;}
            bool waiting=!busy&&!TextRevealing&&!menuOpen&&!backlog&&!textHidden&&machine.State.awaitingLine;if(waiting)ObserveGalleryMedia();ApplyNativePageMarkerDisplay(waiting);
            modeControlsRoot.gameObject.SetActive(!menuOpen&&!backlog&&!textHidden&&!machine.State.awaitingChoice&&!machine.NativeScriptInputLocked);UpdateNativeModePanel();
        }
        void BuildOriginalChoices()
        {
            if(machine.State.nativeChoiceMode==2||machine.State.nativeChoiceMode==3)CreateNativeSystemChoices();else CreateNativeChoices();
        }
        static void ClearChildren(Transform parent){foreach(Transform child in parent){child.gameObject.SetActive(false);Destroy(child.gameObject);}}
        CanvasGroup historyOpacity;
        const float MenuFadeFrames=15f;
        void TickHistoryPresentation(int frames)
        {
            if(!backlogRoot.gameObject.activeSelf)return;
            historyOpacity.alpha=Mathf.MoveTowards(historyOpacity.alpha,backlog?1:0,frames/MenuFadeFrames);
            if(backlog&&historyOpacity.alpha==1){body.gameObject.SetActive(false);pageShade.gameObject.SetActive(false);}
            if(!backlog&&historyOpacity.alpha==0)backlogRoot.gameObject.SetActive(false);
        }
        void ToggleOriginalHistory()
        {
            if(machine==null||menuOpen||busy||machine.State.awaitingChoice)return;
            if(backlog){CloseHistory();return;}
            auto=nativeSkip=false;SetTextHidden(false);backlog=true;
            if(!backlogRoot.gameObject.activeSelf)historyOpacity.alpha=0;
            historyOpacity.blocksRaycasts=true;backlogRoot.gameObject.SetActive(true);ClearChildren(backlogRoot);
            Art("Original backlog background",backlogRoot,"display/13",Vector2.zero,new Vector2(1920,1080));Art("Original backlog title",backlogRoot,"display/11",new Vector2(0,-25),new Vector2(1920,76));
            var viewport=Rect("History viewport",backlogRoot,new Vector2(0,1),new Vector2(160,-145),new Vector2(1600,780));var maskImage=viewport.gameObject.AddComponent<Image>();maskImage.color=Color.white;viewport.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.viewport=viewport;
            var content=Rect("History content",viewport,new Vector2(0,1),Vector2.zero,new Vector2(1560,780));
            // UGUI rejects a single mesh above 65k vertices. Keep all history,
            // but give each bounded text block its own measured mesh.
            string transcript=string.Join("\n\n",history.Select(TranscriptDisplay));float top=0;
            for(int start=0;start<transcript.Length;)
            {
                int end=Math.Min(start+2000,transcript.Length);
                if(end<transcript.Length){int newline=transcript.LastIndexOf('\n',end-1,end-start);if(newline>=start)end=newline+1;else if(char.IsHighSurrogate(transcript[end-1]))end--;}
                string block=transcript.Substring(start,end-start);
                var text=Label("NVL",content,new Vector2(0,-top),new Vector2(1560,780),32,block,Color.white);text.supportRichText=parallelEnabled&&block.Contains("<size=27>");text.verticalOverflow=VerticalWrapMode.Overflow;
                float height=text.preferredHeight;text.rectTransform.sizeDelta=new Vector2(1560,height);
                // A trailing newline's final empty line belongs to the next block.
                float trailing=0;if(end<transcript.Length&&block.EndsWith("\n")){var settings=text.GetGenerationSettings(new Vector2(1560,0));var measure=new TextGenerator();trailing=(measure.GetPreferredHeight("口\n口",settings)-measure.GetPreferredHeight("口",settings))/text.pixelsPerUnit;}
                top+=Mathf.Max(0,height-trailing);start=end;
            }
            content.sizeDelta=new Vector2(1560,Mathf.Max(780,top+24));scroll.content=content;scroll.scrollSensitivity=45;scroll.movementType=ScrollRect.MovementType.Clamped;
            var track=Rect("History scrollbar",backlogRoot,new Vector2(0,1),new Vector2(1803,-145),new Vector2(40,780));var trackHit=track.gameObject.AddComponent<Image>();trackHit.color=Color.clear;
            var handle=Art("Original scrollbar",track,"display/16",Vector2.zero,new Vector2(16,80));handle.raycastTarget=true;handle.rectTransform.pivot=new Vector2(.5f,.5f);handle.rectTransform.sizeDelta=new Vector2(-24,0);
            var bar=track.gameObject.AddComponent<BacklogScrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;bar.handleRect=handle.rectTransform;bar.targetGraphic=handle;bar.transition=Selectable.Transition.None;scroll.verticalScrollbar=bar;
            Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=0;
            VerticalButton("Back",backlogRoot,"display/26",new Rect(0,0,296,156),156,new Vector2(1555,-920),new Vector2(296,156),CloseHistory);
        }
        void StopTitleMovie(){nativeTitleMusicGeneration++;titleMusicLoading=false;CancelTitleMoviePreparation();if(titleMusic!=null)titleMusic.Stop();if(titleVideo!=null)titleVideo.Stop();if(titleMovieImage!=null)titleMovieImage.gameObject.SetActive(false);}
    }
}
