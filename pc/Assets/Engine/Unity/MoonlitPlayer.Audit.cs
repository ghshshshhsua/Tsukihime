using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class FilterCase { public int filter;public int[] color;public float brightness,contrast;public float[] fill,result; }
        [Serializable] sealed class FilterGolden { public FilterCase[] samples; }
        [Serializable] sealed class BlendCase {public int blend,textureAlpha,opacity;public int[] color,background;public float[] result;}
        [Serializable] sealed class BlendGolden {public BlendCase[] samples;}
        [Serializable] sealed class VariantCase {public string key;public int x,y;public float[] result;public string[] pivotArgs;}
        [Serializable] sealed class VariantGolden {public VariantCase[] samples;}
        [Serializable] sealed class PageSample {public int[] lines;}
        [Serializable] sealed class ObservedPages {public PageSample[] pages;}
        [Serializable] sealed class AuditCheck {public string name;public bool passed;public string detail;}
        [Serializable] sealed class AuditReport {public bool passed,isolatedSaveDataChecked;public string overlayCaptureMode="Offscreen rendering of the production canvas (ScreenSpaceCamera); not a desktop screenshot";public int width,height;public List<AuditCheck> checks=new List<AuditCheck>();}
        AuditReport audit;
        void AuditCheckResult(string name,bool passed,string detail){audit.checks.Add(new AuditCheck{name=name,passed=passed,detail=detail});}
        void AuditCheckResultIfTargetChanged(RenderTexture original){if(RenderTexture.active!=original)AuditCheckResult("native stage restores caller render target",false,"render target changed");}
        Color AuditCanvasPixel(float x,float top)
        {
            var priorTarget=RenderTexture.active;var priorMode=canvas.renderMode;var priorCamera=canvas.worldCamera;float priorPlane=canvas.planeDistance;
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);var cameraObject=new GameObject("Audit offscreen UI camera");var captureCamera=cameraObject.AddComponent<Camera>();
            var pixel=new Texture2D(1,1,TextureFormat.RGBA32,false);
            try
            {
                captureCamera.enabled=false;captureCamera.orthographic=true;captureCamera.orthographicSize=540;captureCamera.nearClipPlane=.1f;captureCamera.farClipPlane=100;captureCamera.clearFlags=CameraClearFlags.SolidColor;captureCamera.backgroundColor=Color.black;captureCamera.targetTexture=target;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=captureCamera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();captureCamera.Render();
                RenderTexture.active=target;pixel.ReadPixels(new Rect((int)(x*Screen.width/1920f),Screen.height-1-(int)(top*Screen.height/1080f),1,1),0,0);pixel.Apply();return pixel.GetPixel(0,0);
            }
            finally
            {
                RenderTexture.active=priorTarget;canvas.renderMode=priorMode;canvas.worldCamera=priorCamera;canvas.planeDistance=priorPlane;Canvas.ForceUpdateCanvases();captureCamera.targetTexture=null;RenderTexture.ReleaseTemporary(target);Destroy(pixel);Destroy(cameraObject);
            }
        }
        IEnumerator LayoutPerformanceAudit()
        {
            uiAuditManual=pcInputAuditRunning=true;
            audit=new AuditReport{width=Screen.width,height=Screen.height,isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath};
            yield return null;Canvas.ForceUpdateCanvases();var corners=new Vector3[4];screen.GetWorldCorners(corners);
            AuditCheckResult("entire 16:9 stage fits window",corners[0].x>=-1&&corners[0].y>=-1&&corners[2].x<=Screen.width+1&&corners[2].y<=Screen.height+1,string.Join(";",corners.Select(c=>c.ToString())));
            StopTitleMovie();titleRoot.gameObject.SetActive(false);menuOpen=false;menu.gameObject.SetActive(false);CloseAuxiliary();
            machine=new StoryMachine(chapter,300);for(int n=0;n<20000&&!machine.State.awaitingLine;n++)machine.Step();RenderText();stage.Sync(machine.State);
            // Inspect the actual generated terminal characters, rather than the source string length.
            // This custom multiline text is an isolated waiting-line fixture,
            // rather than the terminal state of the script scan above.
            machine.State.awaitingLine=true;CompleteTextReveal();ruby.SetText("第一行。\n第二行の終わり。");yield return new WaitForEndOfFrame();for(int frame=0;frame<10;frame++)TickNativePageMarkerDisplay(1);UpdateNativeUi();
            var chars=body.cachedTextGenerator.characters;var terminal=chars.Skip(Math.Max(0,chars.Count-4)).Select(c=>c.cursorPos.ToString()+"/"+c.charWidth);
            var delta=pageIndicator.rectTransform.anchoredPosition-body.rectTransform.anchoredPosition;
            AuditCheckResult("advance marker follows final line",pageIndicator.gameObject.activeSelf&&delta.y < -body.fontSize,string.Join(";",terminal)+" marker="+delta+" busy="+busy+" reveal="+TextRevealing+" menu="+menuOpen+" backlog="+backlog+" hidden="+textHidden+" awaiting="+machine.State.awaitingLine+" fade="+nativePageMarkerClock.entryFade+" drawn="+nativePageMarkerFrame.drawn);
            ShowPause();TickSystemPresentation(18);ToggleOriginalHistory();AuditCheckResult("history cannot overlay system menu",!backlog,"menu="+menuOpen+" backlog="+backlog);if(backlog)ToggleOriginalHistory();ResumeGame();TickSystemPresentation(31);while(busy)yield return null;
            UpdateNativeUi();nativeModePanel.gameObject.SetActive(true);yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
            AuditCheckResult("all eight original mode controls have real hit rectangles",Enumerable.Range(207,8).All(id=>nativeButtons.ContainsKey(id)&&nativeButtons[id].transform.Find("Original hit rectangle")!=null),"source controls 207..214");
            foreach(int id in Enumerable.Range(207,8))AuditCheckResult("original mode control hit "+id,RaycastNativeButton(id,false)==id,"source hit rectangle");
            ShowHistory();yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
            foreach(int id in Enumerable.Range(207,8))
            {
                var hit=(RectTransform)nativeButtons[id].transform.Find("Original hit rectangle");var point=RectTransformUtility.WorldToScreenPoint(null,hit.TransformPoint(hit.rect.center));
                var pointer=new PointerEventData(EventSystem.current){position=point};var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
                AuditCheckResult("backlog blocks original mode control "+id,backlog&&!modeControlsRoot.gameObject.activeSelf&&hits.Count>0&&hits[0].gameObject.transform.IsChildOf(backlogRoot),string.Join(",",hits.Select(h=>h.gameObject.name)));
            }
            ShowHistory();
            machine.State.awaitingChoice=true;machine.State.choices.Add(new Choice{slot=0,text="Choice regression"});BuildOriginalChoices();
            AuditCheckResult("choices immediately hide mode controls",!modeControlsRoot.gameObject.activeSelf,"active="+modeControlsRoot.gameObject.activeSelf);
            AuditCheckResult("choices immediately hide advance marker",!pageIndicator.gameObject.activeSelf,"active="+pageIndicator.gameObject.activeSelf);
            choiceRoot.gameObject.SetActive(false);machine.State.awaitingChoice=false;machine.State.choices.Clear();
            // Measure every observed page with the embedded source fonts and the supported text sizes.
            var observed=JsonUtility.FromJson<ObservedPages>(File.ReadAllText(Path.Combine(SmokeRoot,"observed-story-pages.json")));var table=chapter.lines.ToDictionary(l=>l.id);
            foreach(string locale in new[]{"ja"})
            foreach(int size in new[]{Mathf.CeilToInt(((NativeBodyText)body).RequestedSize)})
            {
                body.font=originalUi.Font("story",locale);((NativeBodyText)body).ApplySourceMetrics();float maximum=0;int overflow=0;string worst="";
                foreach(var sample in observed.pages)
                {
                    ruby.SetText(string.Join("\n",sample.lines.Select(id=>table[id].ja)));float height=((NativeBodyText)body).MeasureSourceLayout();
                    if(height>maximum){maximum=height;worst=string.Join(",",sample.lines);}if(height>body.rectTransform.rect.height)overflow++;
                }
                AuditCheckResult("chapter NVL fits "+locale+" at "+size,overflow==0,"pages="+observed.pages.Length+" maxHeight="+maximum+" overflow="+overflow+" longest="+worst);
                yield return null;
            }
            ((NativeBodyText)body).ApplySourceMetrics();body.font=originalUi.Font("story");RenderText();yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"audit-layout-"+Screen.width+"x"+Screen.height+".png"));
            foreach(string locale in new[]{"ja"})
            {
                var options=chapter.scenes.SelectMany(scene=>scene.commands).Where(c=>c.op=="SELR").Select(c=>int.Parse(Regex.Match(c.args[1],@"\$(\d+)").Groups[1].Value)).Distinct().ToArray();
                var probe=Label("Choice text",screen,Vector2.zero,new Vector2(1335,85),36,"",Color.clear);probe.font=originalUi.Font("story",locale);int overflow=0;float maximum=0;
                foreach(int id in options){probe.text=Plain(table[id].ja);maximum=Mathf.Max(maximum,probe.preferredHeight);if(probe.preferredHeight>85)overflow++;}
                AuditCheckResult("all source choices fit "+locale,overflow==0,"choices="+options.Length+" maxHeight="+maximum+" overflow="+overflow);probe.gameObject.SetActive(false);Destroy(probe.gameObject);
            }
            // Visual check of native ruby and supplemental glyphs on the chapter background.
            ruby.SetText("<遠野志貴|とおのしき>　<直死|ちょくし>　―・ー辻");yield return new WaitForEndOfFrame();
            AuditCheckResult("ruby labels present",body.GetComponentsInChildren<Text>().Count(t=>t.gameObject.name=="Ruby")==2,"ruby count="+body.GetComponentsInChildren<Text>().Count(t=>t.gameObject.name=="Ruby"));
            yield return CaptureFrame(Path.Combine(SmokeRoot,"audit-ruby-"+Screen.width+"x"+Screen.height+".png"));
            // 0x637a0 launches STGS independently of the script/dialogue wait.
            Command C(string op,params string[] args)=>new Command{op=op,source=op,args=args};
            Chapter Fixture(params Command[] commands)=>new Chapter{format=1,entryScene=1,media=chapter.media,lines=new[]{new Line{id=1,ja="演出の検証"}},scenes=new[]{new Scene{id=1,name="native presentation regression",sha256="native presentation",commands=new[]{C("ZZ","START")}.Concat(commands).ToArray()}}};
            machine=new StoryMachine(Fixture(C("STGS","11","","0","500","0"),C("ZM","$1")));
            machine.State.layers.Add(new Layer{slot=11,asset="BLACK",alpha=1,priority=110,centerX=320,centerY=181});machine.State.visibleLayers=machine.State.layers.Select(l=>l.Copy()).ToList();machine.State.stageCommitted=true;stage.BeginTransition(machine.State,0);execution=StartCoroutine(Run());yield return new WaitForSecondsRealtime(.08f);
            var fading=stage.View(11);AuditCheckResult("STGS interpolates while dialogue is waiting",fading!=null&&fading.color.a>0&&fading.color.a<1&&machine.State.awaitingLine&&!busy,"alpha="+(fading==null?-1:fading.color.a)+" dialogue="+machine.State.awaitingLine);
            ShowPause();float pausedAlpha=fading==null?-1:fading.color.a;yield return new WaitForSecondsRealtime(.15f);
            AuditCheckResult("menu pauses native animation clock",fading!=null&&Mathf.Abs(fading.color.a-pausedAlpha)<.0001f,"before="+pausedAlpha+" after="+(fading==null?-1:fading.color.a));ResumeGame();TickSystemPresentation(31);
            yield return new WaitForSecondsRealtime(.55f);AuditCheckResult("STGS reaches target without advancing dialogue",fading!=null&&fading.color.a==0&&machine.State.awaitingLine&&!busy,"alpha="+(fading==null?-1:fading.color.a));StopExecution();
            // STCP 0 hides a resource at commit; FADS composites the entire old/new buffers.
            machine=new StoryMachine(Fixture(C("STCP","11","0"),C("STCH","12","WHITE","240","136","1000","255","120"),C("FADS","0","500","0"),C("ZM","$1")));
            machine.State.layers.Add(new Layer{slot=11,asset="BLACK",alpha=1,priority=110,centerX=320,centerY=181});machine.State.visibleLayers=machine.State.layers.Select(l=>l.Copy()).ToList();machine.State.stageCommitted=true;stage.BeginTransition(machine.State,0);
            body.gameObject.SetActive(false);pageShade.gameObject.SetActive(false);modeControlsRoot.gameObject.SetActive(false);execution=StartCoroutine(Run());
            // The first FADS callback queues the request; LateUpdate accepts it.
            // Inspect the old buffer before that callback, then the armed transition.
            var queuedPixel=stage.CompositePixel(960,540);
            AuditCheckResult("FADS queue preserves old buffer before native display boundary",pendingNativeStageOwner==machine&&queuedPixel.r<.03f,"queued="+(pendingNativeStageOwner!=null)+" pixel="+queuedPixel);
            yield return new WaitForEndOfFrame();
            float clockAuditStart=Time.realtimeSinceStartup;int clockAuditFrame=Time.frameCount;
            var firstClock=new NativeTransitionClockState();NativeTransitionClock.StartTimed(firstClock,0,500);NativeTransitionClock.Tick(firstClock,NativeStraDisplayClock.FromNanoseconds((long)(Time.unscaledDeltaTime*1000000000.0)),1);
            var startPixel=stage.CompositePixel(960,540);AuditCheckResult("FADS first displayed frame matches original commit then clock order",stage.IsTransitioning&&Mathf.Abs(stage.TransitionProgress-NativeTransitionClock.Progress(firstClock))<.000001f&&Mathf.Abs(startPixel.r-stage.TransitionProgress)<=2f/255,"phase="+stage.TransitionProgress+" original="+NativeTransitionClock.Progress(firstClock)+" pixel="+startPixel);
            yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"audit-dissolve-start.png"));yield return new WaitForSecondsRealtime(.15f);
            var middlePixel=stage.CompositePixel(960,540);AuditCheckResult("FADS has a complete intermediate GPU frame",stage.IsTransitioning&&middlePixel.r>.05f&&middlePixel.r<.95f&&Mathf.Abs(middlePixel.r-stage.TransitionProgress)<.04f,"phase="+stage.TransitionProgress+" pixel="+middlePixel+" elapsed="+(Time.realtimeSinceStartup-clockAuditStart)+" frames="+(Time.frameCount-clockAuditFrame)+" Fast="+Fast+" skip="+nativeSkip+" vsync="+QualitySettings.vSyncCount+" target="+Application.targetFrameRate+" delta="+Time.unscaledDeltaTime);
            AuditCheckResult("native display callback cadence respects host60Hz cap",QualitySettings.vSyncCount==0&&Application.targetFrameRate==60&&Time.frameCount-clockAuditFrame>0&&Time.frameCount-clockAuditFrame<=(Time.realtimeSinceStartup-clockAuditStart)*75+3,"elapsed="+(Time.realtimeSinceStartup-clockAuditStart)+" callbacks="+(Time.frameCount-clockAuditFrame));
            AuditCheckResult("priority zero retains hidden native resource",machine.State.layers.Any(l=>l.slot==11&&l.asset=="BLACK"&&l.priority==0)&&stage.View(11)!=null&&!stage.View(11).gameObject.activeSelf,"hidden="+(stage.View(11)!=null));
            yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"audit-dissolve-middle.png"));yield return new WaitForSecondsRealtime(.45f);
            var endPixel=stage.CompositePixel(960,540);AuditCheckResult("FADS reaches new buffer with dialogue available",!stage.IsTransitioning&&endPixel.r>.97f&&machine.State.awaitingLine&&!busy,"pixel="+endPixel+" dialogue="+machine.State.awaitingLine);
            yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"audit-dissolve-end.png"));
            // Detect the real output-target/orientation fault that object-layout tests missed.
            var marker=Rect("GPU output marker",screen,new Vector2(0,1),new Vector2(20,-80),new Vector2(40,40)).gameObject.AddComponent<Image>();marker.color=Color.magenta;
            yield return null;yield return new WaitForEndOfFrame();var screenPixel=AuditCanvasPixel(40,100);
            AuditCheckResult("offscreen production canvas preserves overlay and orientation",screenPixel.r>.95f&&screenPixel.b>.95f&&screenPixel.g<.03f,"overlay="+screenPixel+" "+audit.overlayCaptureMode);marker.gameObject.SetActive(false);Destroy(marker.gameObject);
            var golden=JsonUtility.FromJson<FilterGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-filter-golden.json")));
            var probeTexture=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var probeLayer=new Layer{slot=11,asset="BLACK",priority=110,centerX=320,centerY=181};var probeState=new RuntimeState();probeState.layers.Add(probeLayer);stage.BeginTransition(probeState,0);
            int sampleCount=0,mismatches=0;float maxError=0;string filterWorst="";
            foreach(var test in golden.samples)
            {
                probeLayer.filter=test.filter;probeLayer.brightness=test.brightness;probeLayer.contrast=test.contrast;probeLayer.red=test.filter==1?test.fill[0]:1;probeLayer.green=test.filter==1?test.fill[1]:1;probeLayer.blue=test.filter==1?test.fill[2]:1;
                var targetBefore=RenderTexture.active;stage.Sync(probeState);AuditCheckResultIfTargetChanged(targetBefore);
                var color=new Color(test.color[0]/255f,test.color[1]/255f,test.color[2]/255f,1);probeTexture.SetPixels(new[]{color,color,color,color});probeTexture.Apply();stage.View(11).texture=probeTexture;stage.Render();var actual=stage.CompositePixel(960,540);
                float difference=Mathf.Max(Mathf.Abs(actual.r-test.result[0]),Mathf.Abs(actual.g-test.result[1]),Mathf.Abs(actual.b-test.result[2]));
                if(difference>2.5f/255)mismatches++;if(difference>maxError){maxError=difference;filterWorst="filter="+test.filter+" input="+color+" brightness="+test.brightness+" contrast="+test.contrast+" GPU="+actual+" native="+string.Join(",",test.result);}
                if(++sampleCount%16==0)yield return null;
            }
            AuditCheckResult("GPU filters match original bytecode scalar samples",mismatches==0,"samples="+sampleCount+" mismatches="+mismatches+" maxError="+maxError+" filterWorst="+filterWorst);stage.View(11).texture=Texture2D.whiteTexture;Destroy(probeTexture);
            var blendGolden=JsonUtility.FromJson<BlendGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-blend-golden.json")));
            var backgroundTexture=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};var foregroundTexture=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            probeLayer.filter=0;probeLayer.brightness=probeLayer.contrast=probeLayer.red=probeLayer.green=probeLayer.blue=1;var foregroundLayer=new Layer{slot=12,asset="BLACK",priority=120,centerX=320,centerY=181};probeState.layers.Add(foregroundLayer);
            int blendCount=0,blendMismatches=0;float blendMax=0;string blendWorst="";var failedBlendSamples=new List<string>();
            foreach(var test in blendGolden.samples)
            {
                foregroundLayer.blend=test.blend;foregroundLayer.alpha=test.opacity/255f;stage.Sync(probeState);
                var bg=new Color(test.background[0]/255f,test.background[1]/255f,test.background[2]/255f,1);var fg=new Color(test.color[0]/255f,test.color[1]/255f,test.color[2]/255f,test.textureAlpha/255f);
                backgroundTexture.SetPixels(new[]{bg,bg,bg,bg});foregroundTexture.SetPixels(new[]{fg,fg,fg,fg});backgroundTexture.Apply();foregroundTexture.Apply();stage.View(11).texture=backgroundTexture;stage.View(12).texture=foregroundTexture;stage.Render();var actual=stage.CompositePixel(960,540);
                float difference=Mathf.Max(Mathf.Abs(actual.r-test.result[0]),Mathf.Abs(actual.g-test.result[1]),Mathf.Abs(actual.b-test.result[2]));string detail="blend="+test.blend+" background="+bg+" source="+fg+" opacity="+test.opacity+" GPU="+actual+" native="+string.Join(",",test.result);
                if(difference>2.5f/255){blendMismatches++;failedBlendSamples.Add(detail);}if(difference>blendMax){blendMax=difference;blendWorst=detail;}if(++blendCount%16==0)yield return null;
            }
            AuditCheckResult("GPU blends match original bytecode scalar samples",blendMismatches==0,"samples="+blendCount+" mismatches="+blendMismatches+" maxError="+blendMax+" worst="+blendWorst);File.WriteAllLines(Path.Combine(SmokeRoot,"native-blend-differences-"+Screen.width+"x"+Screen.height+".txt"),failedBlendSamples);stage.View(11).texture=stage.View(12).texture=Texture2D.whiteTexture;Destroy(backgroundTexture);Destroy(foregroundTexture);
            // Named variants have their own dimensions and fractional centers. Read the real GPU image.
            var variantGolden=JsonUtility.FromJson<VariantGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-variant-golden.json")));
            var variantState=new RuntimeState();var variantLayer=new Layer{slot=12,asset="IMG0813",priority=120,uniformScale=.5};variantState.layers.Add(variantLayer);
            int variantCount=0,variantMismatches=0;float variantMax=0;string variantWorst="";
            foreach(var test in variantGolden.samples)
            {
                var info=resources.Info(test.key);variantLayer.asset=test.key;variantLayer.centerX=info.centerX;variantLayer.centerY=info.centerY;var sampleState=variantState;
                if(test.pivotArgs!=null&&test.pivotArgs.Length>0)
                {
                    var pivotVm=new StoryMachine(Fixture(C("STPV",test.pivotArgs),C("ZM","$1")));var pivotCopy=variantLayer.Copy();pivotCopy.slot=int.Parse(test.pivotArgs[0]);pivotVm.State.layers.Add(pivotCopy);pivotVm.State.visibleLayers.Add(pivotCopy.Copy());pivotVm.State.stageCommitted=true;
                    for(int n=0;n<20&&!pivotVm.State.awaitingLine;n++)pivotVm.Step();sampleState=pivotVm.State;
                }
                stage.BeginTransition(sampleState,0);
                var actual=stage.CompositePixel(test.x,test.y);float difference=Mathf.Max(Mathf.Abs(actual.r-test.result[0]),Mathf.Abs(actual.g-test.result[1]),Mathf.Abs(actual.b-test.result[2]));
                if(difference>3f/255)variantMismatches++;if(difference>variantMax){variantMax=difference;variantWorst=test.key+" pixel="+test.x+","+test.y+" GPU="+actual+" source="+string.Join(",",test.result);}if(++variantCount%25==0)yield return null;
            }
            AuditCheckResult("GPU named variants and STPV preserve source pixels and centers",variantMismatches==0,"samples="+variantCount+" mismatches="+variantMismatches+" maxError="+variantMax+" worst="+variantWorst);
            yield return new WaitForEndOfFrame();yield return CaptureFrame(Path.Combine(SmokeRoot,"audit-native-variant-"+Screen.width+"x"+Screen.height+".png"));
            audit.passed=audit.checks.All(c=>c.passed);Directory.CreateDirectory(SmokeRoot);File.WriteAllText(Path.Combine(SmokeRoot,"layout-performance-audit-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(audit,true));Debug.Log("MOONLIT_AUDIT "+JsonUtility.ToJson(audit));Application.Quit(audit.passed?0:1);
        }
    }
}
