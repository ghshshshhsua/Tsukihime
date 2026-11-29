using System;
using System.Collections;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class ChoiceGolden {public bool passed;public ChoiceSample[] timeline;public ChoiceExit[] exits;}
        [Serializable] sealed class ChoiceSample {public int frame;public ChoiceState state;}
        [Serializable] sealed class ChoiceState {public int phase,selection,previous;public float alpha,pulse,pulseStep,highlight,exit;}
        [Serializable] sealed class ChoiceExit {public int frames;public ChoiceSample[] timeline;}
        [Serializable] sealed class ChoiceCursorGolden {public bool passed;public ChoiceCursorSample[] samples;}
        [Serializable] sealed class ChoiceCursorSample {public int rows,retainedMessages;public ChoiceCursorDraw firstChoice;}
        [Serializable] sealed class ChoiceCursorDraw {public float x,y;}
        static bool ChoiceStateMatches(NativeChoicePresentation a,ChoiceState b)=>a.phase==b.phase&&a.selection==b.selection&&a.previous==b.previous&&Mathf.Abs(a.alpha-b.alpha)<.00001f&&Mathf.Abs(a.pulse-b.pulse)<.00001f&&Mathf.Abs(a.pulseStep-b.pulseStep)<.00001f&&Mathf.Abs(a.highlight-b.highlight)<.00001f&&Mathf.Abs(a.exit-b.exit)<.00001f;
        IEnumerator AuditNativeChoices()
        {
            choiceAuditManual=true;
            var golden=JsonUtility.FromJson<ChoiceGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-choices-reference.json")));
            var clock=new NativeChoicePresentation();bool timeline=golden.passed;
            foreach(var sample in golden.timeline){clock.Tick(1,true);timeline&=ChoiceStateMatches(clock,sample.state);}
            PcCheck("Choice entry and pulse match original executed callbacks",timeline);
            bool exits=golden.exits!=null;
            if(golden.exits!=null)foreach(var run in golden.exits){var c=new NativeChoicePresentation{phase=4,selection=1,alpha=1,exit=1};foreach(var sample in run.timeline){c.Tick(run.frames,true);if(c.Finished)c.phase=4;exits&=ChoiceStateMatches(c,sample.state);}}
            PcCheck("Choice confirmation fade matches original device frame quantization",exits);
            CreateNativeChoices();
            var cursorGolden=JsonUtility.FromJson<ChoiceCursorGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-choice-cursor-reference.json")));
            var trainCursor=cursorGolden.samples.Single(s=>s.rows==4&&s.retainedMessages==3);
            PcCheck("Actual train choice retains all three original body paragraphs",machine.State.scene==300&&machine.State.lineId==1265&&machine.State.pageLines.Count==3&&machine.State.choices[0].lineId==42569&&body.text.Contains("俺は、")&&body.gameObject.activeInHierarchy);
            PcCheck("Train choices follow four rendered body rows and native blank row",cursorGolden.passed&&Mathf.Abs(choiceTop-trainCursor.firstChoice.y)<.001f&&Mathf.Abs(trainCursor.firstChoice.x-88)<.001f);
            PcCheck("Choice starts without selection or confirmation ring",nativeChoice.selection==-1&&!choiceRing.gameObject.activeSelf&&!choiceFlash.gameObject.activeSelf&&!choiceBeam.gameObject.activeSelf);
            HandlePcInput(new PcInput{enter=true,down=true});PcCheck("Choice entry blocks confirmation and navigation",nativeChoice.selection==-1&&nativeChoice.phase==0);
            for(int i=0;i<120&&!nativeChoice.Ready;i++)TickNativeChoices(1);
            PcCheck("Choice waits for entry and text before accepting selection",nativeChoice.Ready&&nativeChoice.alpha==1);
            yield return null;Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
            bool geometry=true,fonts=true;
            for(int i=0;i<choiceLabels.Count;i++)
            {
                var text=choiceLabels[i];var origin=choiceRoot.InverseTransformPoint(text.rectTransform.TransformPoint(Vector3.zero));
                geometry&=Mathf.Abs(origin.x-264)<.01f&&Mathf.Abs(origin.y+(choiceTop+i*choiceLine)*ChoiceY)<.01f;
                fonts&=text.alignment==TextAnchor.UpperLeft&&Mathf.Abs(text.RequestedSize-((NativeBodyText)body).RequestedSize)<.001f&&text.SourceAtlas!=null;
            }
            PcCheck("Choices use original body origin and consecutive line spacing",geometry);
            PcCheck("Choices use original story glyph atlas and physical font size",fonts);
            PcCheck("Choice art preserves original asset extents",choiceVignette.rectTransform.sizeDelta==new Vector2(1929,1083)&&choiceUnderlines.All(x=>x.rectTransform.sizeDelta==new Vector2(1455,48))&&choiceLights.All(x=>x.rectTransform.sizeDelta==new Vector2(930,243)));
            yield return AuditNativeChoiceLocks();
            HandlePcInput(new PcInput{enter=true});PcCheck("Enter with no selection does not choose first row",nativeChoice.Ready&&nativeChoice.selection==-1);
            HandlePcInput(new PcInput{down=true});PcCheck("Down selects the first original choice",nativeChoice.selection==0);
            if(choiceLabels.Count>1){HandlePcInput(new PcInput{down=true});PcCheck("Down moves to the next choice",nativeChoice.selection==1&&nativeChoice.previous==0);HandlePcInput(new PcInput{up=true});PcCheck("Up returns to the previous choice",nativeChoice.selection==0&&nativeChoice.previous==1);}
            for(int i=0;i<10;i++)TickNativeChoices(1);
            PcCheck("Only the selected row draws the original line and pulse",choiceUnderlines[0].color.a>.49f&&choiceLights[0].color.a>0&&choiceUnderlines.Skip(1).All(x=>x.color.a==0)&&!choiceRing.gameObject.activeSelf);
            PcCheck("Choice highlight uses actual RT5 row slices",choiceGlowCache.Texture.width==1920&&choiceGlowCache.Texture.height==1080&&choiceGlowCache.GlyphCount>0&&choiceGlows.Select((x,i)=>Mathf.Abs(x.uvRect.y-(1-(i+1)*64/1080f))<.000001f&&Mathf.Abs(x.uvRect.height-64/1080f)<.000001f).All(x=>x));
            var rtBefore=RenderTexture.active;var cachePixels=new Texture2D(1920,1080,TextureFormat.RGBA32,false);
            RenderTexture.active=choiceGlowCache.Texture;cachePixels.ReadPixels(new Rect(0,0,1920,1080),0,0);cachePixels.Apply();RenderTexture.active=rtBefore;
            PcCheck("Original glyph meshes and Gaussian pass produce visible RT5 pixels",cachePixels.GetPixels32().Count(c=>c.r>4&&c.a>4)>100);Destroy(cachePixels);
            var outlined=NativeFontAtlas.For(choiceLabels[0].font,3);var plain=NativeFontAtlas.For(choiceLabels[0].font,0);var bodyOutline=NativeFontAtlas.For(choiceLabels[0].font,2);
            bool sourceMasks=outlined.TryGlyph('日',out var g3)&&plain.TryGlyph('日',out var g0)&&bodyOutline.TryGlyph('日',out var g2)&&g3.bitmapSha256!=g0.bitmapSha256&&g3.bitmapSha256!=g2.bitmapSha256;
            PcCheck("Choice RT5 uses original group2 SDK style3 distinct from body0/2",choiceGlowCache.FontStyle==3&&sourceMasks);
            var wrongObject=new GameObject("Choice wrong-style negative control");var wrongCache=wrongObject.AddComponent<NativeChoiceGlow>();wrongCache.Initialize(choiceLabels,0);
            var rightPixels=new Texture2D(1920,1080,TextureFormat.RGBA32,false);var wrongPixels=new Texture2D(1920,1080,TextureFormat.RGBA32,false);rtBefore=RenderTexture.active;
            RenderTexture.active=choiceGlowCache.Texture;rightPixels.ReadPixels(new Rect(0,0,1920,1080),0,0);rightPixels.Apply();RenderTexture.active=wrongCache.Texture;wrongPixels.ReadPixels(new Rect(0,0,1920,1080),0,0);wrongPixels.Apply();RenderTexture.active=rtBefore;
            var rightColors=rightPixels.GetPixels32();var wrongColors=wrongPixels.GetPixels32();int styleChanged=0;long rightEnergy=0,wrongEnergy=0;
            for(int i=0;i<rightColors.Length;i++){rightEnergy+=rightColors[i].r;wrongEnergy+=wrongColors[i].r;if(Mathf.Abs(rightColors[i].r-wrongColors[i].r)>2)styleChanged++;}
            PcCheck("Choice actual style3 RT5 pixels reject wrong style0 negative control",styleChanged>100&&rightEnergy!=wrongEnergy);
            var shadowObject=new GameObject("Choice shadow-setting control");var shadowCache=shadowObject.AddComponent<NativeChoiceGlow>();shadowCache.Initialize(choiceLabels,3,0);
            var outlineObject=new GameObject("Choice outline-setting control");var outlineCache=outlineObject.AddComponent<NativeChoiceGlow>();outlineCache.Initialize(choiceLabels,3,1);
            PcCheck("Choice setting20 zero enables original black shadow offset and one disables it",shadowCache.ShadowEnabled&&shadowCache.ShadowOffset==new Vector2(4.5f,-4.5f)&&!outlineCache.ShadowEnabled);
            rtBefore=RenderTexture.active;RenderTexture.active=shadowCache.Texture;rightPixels.ReadPixels(new Rect(0,0,1920,1080),0,0);rightPixels.Apply();RenderTexture.active=outlineCache.Texture;wrongPixels.ReadPixels(new Rect(0,0,1920,1080),0,0);wrongPixels.Apply();RenderTexture.active=rtBefore;
            rightColors=rightPixels.GetPixels32();wrongColors=wrongPixels.GetPixels32();int settingChanged=0,alphaChanged=0;
            for(int i=0;i<rightColors.Length;i++){if(Mathf.Abs(rightColors[i].r-wrongColors[i].r)>2)settingChanged++;if(Mathf.Abs(rightColors[i].a-wrongColors[i].a)>2)alphaChanged++;}
            PcCheck("Both original choice outline settings affect actual RT5 color and shadow alpha",settingChanged>100&&alphaChanged>100);
            Destroy(shadowObject);Destroy(outlineObject);
            Destroy(rightPixels);Destroy(wrongPixels);Destroy(wrongObject);
            foreach(var glow in choiceGlows)glow.enabled=false;var without=CaptureProductionCanvas();foreach(var glow in choiceGlows)glow.enabled=true;var correct=CaptureProductionCanvas();
            var background=without.GetPixels32();var actual=correct.GetPixels32();int changed=0,darkened=0;
            for(int i=0;i<actual.Length;i++){if(actual[i].r+1<background[i].r||actual[i].g+1<background[i].g||actual[i].b+1<background[i].b)darkened++;if(Mathf.Abs(actual[i].r-background[i].r)>1||Mathf.Abs(actual[i].g-background[i].g)>1||Mathf.Abs(actual[i].b-background[i].b)>1)changed++;}
            PcCheck("Choice RT5 uses original additive draw without darkening the scene",changed>10&&darkened==0);Destroy(without);Destroy(correct);
            yield return CaptureFrame(Path.Combine(SmokeRoot,"original-choice-selected-"+Screen.width+"x"+Screen.height+".png"));
            int row=choiceLabels.Count-1;choicePointers[row].OnPointerEnter(new PointerEventData(EventSystem.current));
            PcCheck("Mouse hover uses the same native selection and crossfade",nativeChoice.selection==row);
            int pc=machine.State.pc;choicePointers[row].OnPointerClick(new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left});
            PcCheck("Mouse confirmation starts original exit without immediate script jump",nativeChoice.phase==4&&machine.State.awaitingChoice&&machine.State.pc==pc&&choiceRing.gameObject.activeSelf);
            PcCheck("Confirmation hides unselected text rows",choiceLabels.Where((x,i)=>i!=row).All(x=>!x.gameObject.activeSelf)&&choiceLabels[row].gameObject.activeSelf);
            TickNativeChoices(1);yield return CaptureFrame(Path.Combine(SmokeRoot,"original-choice-confirmation-"+Screen.width+"x"+Screen.height+".png"));
            HandlePcInput(new PcInput{enter=true,down=true});PcCheck("Confirmation blocks repeat input and selection changes",nativeChoice.phase==4&&nativeChoice.selection==row);
            smoke=true;for(int i=0;i<60&&machine.State.awaitingChoice;i++)TickNativeChoices(1);yield return PcIdle();smoke=false;
            PcCheck("Choice exit completes and resumes the actual selected script branch",!machine.State.awaitingChoice&&!choiceRoot.gameObject.activeSelf&&machine.State.pc!=pc);
            choiceAuditManual=false;
        }
    }
}
