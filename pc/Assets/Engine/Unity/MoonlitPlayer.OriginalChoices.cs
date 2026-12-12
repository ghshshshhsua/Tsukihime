using System;
using System.Collections.Generic;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        NativeChoicePresentation nativeChoice;
        StoryMachine nativeChoiceOwner;
        CanvasGroup choiceOpacity;
        RawImage choiceVignette,choiceRing,choiceFlash,choiceBeam;
        readonly List<ParallelLine> choiceJapanese=new List<ParallelLine>();
        readonly List<NativeBodyText> choiceLabels=new List<NativeBodyText>();
        readonly List<RubyText> choiceRubies=new List<RubyText>();
        readonly List<RawImage> choiceUnderlines=new List<RawImage>(),choiceLights=new List<RawImage>();
        readonly List<RawImage> choiceGlows=new List<RawImage>();NativeChoiceGlow choiceGlowCache;
        readonly List<NativeChoicePointer> choicePointers=new List<NativeChoicePointer>();
        bool choiceAuditManual;float choiceTop,choiceLine;int choiceLastFrame=-1;
        const float ChoiceY=1080f/448;
        RawImage ChoiceArt(string name,string key,float x,float y,bool additive)
        {
            var texture=originalUi.Texture(key);var image=Art(name,choiceRoot,key,new Vector2(x*3,-y*ChoiceY),new Vector2(texture.width,texture.height));
            if(additive)image.gameObject.AddComponent<NativeTitleCursorBlend>().Initialize(image);
            return image;
        }
        void CreateNativeChoices()
        {
            nativeSystemChoiceActive=false;
            ClearChildren(choiceRoot);choiceLabels.Clear();choiceRubies.Clear();choiceUnderlines.Clear();choiceLights.Clear();choicePointers.Clear();choiceGlows.Clear();
            nativeChoiceOwner=machine;nativeChoice=new NativeChoicePresentation();choiceLastFrame=-1;
            choiceRoot.gameObject.SetActive(true);modeControlsRoot.gameObject.SetActive(false);pageIndicator.gameObject.SetActive(false);ClearPcSelection();
            choiceOpacity=choiceRoot.GetComponent<CanvasGroup>()??choiceRoot.gameObject.AddComponent<CanvasGroup>();choiceOpacity.alpha=1;
            var bodyNative=(NativeBodyText)body;bodyNative.ApplySourceMetrics();
            // 84e50 reads 38d20's body END cursor (3a140..3a1a4), not the
            // window origin. It then reserves a blank row when F823 > 0.
            // The retained body can contain several paragraphs and wrapped rows.
            choiceTop=-body.rectTransform.anchoredPosition.y/ChoiceY;if(choiceTop<=0)choiceTop=63.88148f;
            bodyNative.MeasureSourceLayout();
            if(body.text.Length>0)choiceTop+=(bodyNative.UsedHeight+bodyNative.ExtraLineSpacing)/ChoiceY;
            choiceLine=bodyNative.LineAdvance/ChoiceY;if(machine.Get("F823")>0)choiceTop+=choiceLine;
            choiceJapanese.Clear();
            var choices=machine.State.choices;
            bool paired=parallelEnabled&&choices.Count<=5&&choices.TrueForAll(c=>originalLines.ContainsKey(c.lineId));
            if(paired)choiceLine=118/ChoiceY;
            float reserve=paired?54:0;
            if(parallelEnabled)
            {
                float limit=978-(choices.Count-1)*choiceLine*ChoiceY;
                LayoutParallelPage(limit-reserve-16);
                float contentBottom=ParallelVisible?parallelBottom:100;
                choiceTop=Mathf.Min(limit,Mathf.Max(contentBottom+reserve+12,choiceTop*ChoiceY+reserve))/ChoiceY;
            }
            choiceVignette=ChoiceArt("Original choice vignette","select/05",0,0,false);
            for(int i=0;i<machine.State.choices.Count;i++)
            {
                int row=i;float y=choiceTop+choiceLine*i;
                var offset=Rect("Choice row "+i,choiceRoot,new Vector2(0,1),new Vector2(0,-y*ChoiceY-NativeBodyText.OrdinaryOrigin.y),new Vector2(1920,1080));
                var r=Rect("Choice text",offset,new Vector2(0,1),NativeBodyText.OrdinaryOrigin,NativeBodyText.OrdinarySize);
                var text=r.gameObject.AddComponent<NativeBodyText>();text.font=originalUi.Font("story");text.color=Color.white;text.raycastTarget=false;text.supportRichText=false;text.alignment=TextAnchor.UpperLeft;text.SourceStyle=Setting(20)==0?0:2;text.ApplySourceMetrics();
                text.gameObject.AddComponent<OriginalFontFallback>().Initialize(text,originalUi);
                var reading=text.gameObject.AddComponent<RubyText>();reading.Initialize(text);reading.SetText(machine.State.choices[i].text);reading.Reveal(0,1);
                choiceLabels.Add(text);choiceRubies.Add(reading);
                choiceUnderlines.Add(ChoiceArt("Original choice underline "+i,"select/02",71.666664f,y+11.614815f,true));
                choiceLights.Add(ChoiceArt("Original choice light "+i,"select/04",-65.333336f,y-30.696297f,true));
                // Hit geometry follows actual text width and the native font's line height.
                text.MeasureSourceLayout();float width=0;for(int c=0;c<text.Pens.Count;c++)width=Mathf.Max(width,text.Pens[c].x+text.Advances[c]);
                if(paired)
                {
                    var jp=NewParallelLine("Japanese choice "+i,choiceRoot,true);
                    SetParallelLine(jp,originalLines[choices[i].lineId],JapaneseScale,false);
                    jp.Place(264,y*ChoiceY-reserve,1);
                    for(int n=0;n<jp.label.Pens.Count;n++)width=Mathf.Max(width,(jp.label.Pens[n].x+jp.label.Advances[n])*jp.scale);
                    choiceJapanese.Add(jp);
                }
                var hit=Rect("Choice hit "+i,choiceRoot,new Vector2(0,1),new Vector2(264,-y*ChoiceY+reserve),new Vector2(Mathf.Max(text.RequestedSize,width),bodyNative.SourceFontHeight+reserve));
                var transparent=hit.gameObject.AddComponent<Image>();transparent.color=Color.clear;transparent.canvasRenderer.cullTransparentMesh=false;
                var pointer=hit.gameObject.AddComponent<NativeChoicePointer>();pointer.Hover=()=>SelectNativeChoice(row);pointer.Confirm=()=>{if(nativeChoice.Ready){SelectNativeChoice(row);ConfirmNativeChoice();}else CompleteNativeChoiceReveal();};choicePointers.Add(pointer);
            }
            var cache=Rect("Original RT5 text cache",choiceRoot,new Vector2(0,1),Vector2.zero,Vector2.zero);choiceGlowCache=cache.gameObject.AddComponent<NativeChoiceGlow>();choiceGlowCache.Initialize(choiceLabels);
            for(int i=0;i<choiceLabels.Count;i++)
            {
                var r=Rect("Original choice text glow "+i,choiceRoot,new Vector2(0,1),new Vector2(248,-(choiceTop+choiceLine*i-3.3185184f)*ChoiceY),new Vector2(1920,64));
                var glow=r.gameObject.AddComponent<RawImage>();glow.texture=choiceGlowCache.Texture;glow.uvRect=new Rect(0,1-(i+1)*64/1080f,1,64/1080f);glow.raycastTarget=false;glow.gameObject.AddComponent<NativeTitleCursorBlend>().Initialize(glow);choiceGlows.Add(glow);
            }
            choiceRing=ChoiceArt("Original choice confirmation ring","select/03",86,choiceTop+24.474073f,true);choiceRing.rectTransform.pivot=new Vector2(.5f,.5f);
            choiceFlash=ChoiceArt("Original choice confirmation flash","select/00",0,0,true);
            choiceBeam=ChoiceArt("Original choice confirmation beam","select/01",5,choiceTop-377.8963f,true);
            ApplyNativeChoices();
        }
        void TickNativeChoices()
        {
            if(choiceAuditManual||uiAuditManual||choiceLastFrame==Time.frameCount)return;choiceLastFrame=Time.frameCount;
            TickNativeChoices(NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0)));
        }
        void TickNativeChoices(int frames)
        {
            if(NativeSystemChoiceOpen){TickNativeSystemChoice(frames);return;}
            if(nativeChoice==null||machine!=nativeChoiceOwner||!machine.State.awaitingChoice||menuOpen||backlog||!choiceRoot.gameObject.activeSelf)return;
            bool complete=true;foreach(var text in choiceLabels)complete&=nativeChoice.visible>=NativePackedText.RevealLength(text.text)+1;
            nativeChoice.Tick(frames,complete);
            // 84e50 calls3b2d0(1); SELD history chooses read16 or unread14.
            int speedSetting=Setting(machine.State.nativeChoiceWasRead?16:14);float speed=speedSetting>0?16.666668f/speedSetting:768;
            nativeChoice.visible=Mathf.Min(768,nativeChoice.visible+speed);
            ApplyNativeChoices();
            if(nativeChoice.Finished){int selected=nativeChoice.selection;choiceRoot.gameObject.SetActive(false);nativeChoice=null;machine.Choose(selected);execution=StartCoroutine(Run());}
        }
        void CompleteNativeChoiceReveal(){if(nativeChoice!=null&&nativeChoice.phase==2)nativeChoice.visible=768;}
        bool NativeChoiceEnabled(int row)=>machine!=null&&row>=0&&row<machine.State.choices.Count&&!machine.State.choices[row].disabled;
        void SelectNativeChoice(int row)
        {
            if(nativeChoice==null||menuOpen||backlog)return;if(nativeChoice.Select(row,choiceLabels.Count,NativeChoiceEnabled)){PlaySystemSound(0);ApplyNativeChoices();}
        }
        void ConfirmNativeChoice()
        {
            if(nativeChoice==null||menuOpen||backlog||!nativeChoice.Confirm(NativeChoiceEnabled))return;PlaySystemSound(4);ClearPcSelection();ApplyNativeChoices();
        }
        bool HandleNativeChoiceInput(PcInput input)
        {
            if(!machine.State.awaitingChoice)return false;
            if(nativeChoice==null)return true;
            if(nativeChoice.phase==2&&(input.enter||input.left)){CompleteNativeChoiceReveal();return true;}
            if(!nativeChoice.Ready)return true;
            if(input.up||input.down||input.wheel!=0){int direction=input.up||input.wheel>0?-1:1;int next=NativeChoicePresentation.NextSelectable(nativeChoice.selection,direction,choiceLabels.Count,NativeChoiceEnabled,input.wheel!=0);SelectNativeChoice(next);return true;}
            if(input.enter)ConfirmNativeChoice();return true;
        }
        void ApplyNativeChoices()
        {
            if(nativeChoice==null)return;var p=nativeChoice;choiceVignette.color=new Color(1,1,1,p.alpha);
            bool exiting=p.phase>=4;
            for(int i=0;i<choiceLabels.Count;i++)
            {
                choiceLabels[i].gameObject.SetActive(!exiting||p.selection==i);choiceLabels[i].color=new Color(1,1,1,p.alpha);choiceRubies[i].Reveal(p.visible,1);
                if(i<choiceJapanese.Count)
                {
                    var ja=choiceJapanese[i];
                    ja.host.gameObject.SetActive(!exiting||p.selection==i);
                    ja.opacity.alpha=p.alpha;
                    ja.ruby.Reveal(p.visible*ja.length/Mathf.Max(1,NativePackedText.RevealLength(choiceLabels[i].text)),1);
                }
                float a=p.HighlightAlpha(i);choiceUnderlines[i].color=new Color(1,1,1,i==p.selection?a:0);
                choiceGlows[i].color=new Color(exiting?192/255f:112/255f,1,1,a);
                choiceUnderlines[i].rectTransform.localScale=new Vector3(p.highlight*.9f+.1f,1,1);
                choiceLights[i].color=new Color(1,1,1,i==p.selection?p.alpha*p.pulse:0);
            }
            choiceOpacity.blocksRaycasts=p.phase==2||p.Ready;
            choiceRing.gameObject.SetActive(exiting);choiceFlash.gameObject.SetActive(exiting);choiceBeam.gameObject.SetActive(exiting);
            if(exiting)
            {
                choiceRing.rectTransform.anchoredPosition=new Vector2(258,-(choiceTop+24.474073f+choiceLine*p.selection)*ChoiceY);
                choiceRing.rectTransform.localScale=Vector3.one*p.RingScale;choiceRing.rectTransform.localRotation=Quaternion.Euler(0,0,-p.RingDegrees);choiceRing.color=new Color(1,1,1,p.alpha);
                choiceFlash.color=new Color(1,1,1,p.alpha);choiceBeam.color=new Color(1,.75f,1,p.alpha);choiceBeam.rectTransform.anchoredPosition=new Vector2(15,-(choiceTop-377.8963f+choiceLine*p.selection)*ChoiceY);
            }
        }
    }
}
