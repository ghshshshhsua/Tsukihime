using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // Composite a committed native display buffer. Script edits stay pending until FADS.
    public sealed class StageRenderer : IDisposable
    {
        internal static readonly int ArtworkMagnification = Shader.PropertyToID("_ArtworkMagnification");
        internal static readonly int ArtworkUseCoverage = Shader.PropertyToID("_ArtworkUseCoverage");
        internal static readonly int ArtworkSource = Shader.PropertyToID("_ArtworkSource");
        readonly ResourceStore resources;readonly RawImage output;readonly Camera camera;readonly Canvas renderCanvas;readonly RectTransform planes,focusParent;
        readonly ArtCnnStage artCnn = new ArtCnnStage();
        bool artCnnRefresh;
        public bool ArtCnnAvailable => artCnn.Available;
        public int ArtCnnCompleted => artCnn.Completed;
        readonly Dictionary<int,Material> materials=new Dictionary<int,Material>();readonly Shader layerShader;
        RenderTexture current,previous,mixed,presented;readonly Material dissolve;readonly Dictionary<int,RawImage> views=new Dictionary<int,RawImage>();
        public int RenderWidth=>current.width;
        public int RenderHeight=>current.height;
        internal static Vector2Int OutputRenderSize()
        {
            // Script geometry remains 1920x1080. Only raster targets follow output.
            int units=Mathf.Max(120,Mathf.CeilToInt(Mathf.Min(Screen.width/16f,Screen.height/9f)));
            units=Mathf.Min(units,SystemInfo.maxTextureSize/16);
            return new Vector2Int(units*16,units*9);
        }
        static RenderTexture Target(int width,int height,string name)
        {
            var target=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32){name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};target.Create();return target;
        }
        static void ResizeTarget(ref RenderTexture target,int width,int height)
        {
            var replacement=Target(width,height,target.name);Graphics.Blit(target,replacement);target.Release();UnityEngine.Object.Destroy(target);target=replacement;
        }
        bool EnsureRenderSize()
        {
            var size=OutputRenderSize();if(current.width==size.x&&current.height==size.y)return false;
            var active=RenderTexture.active;
            try
            {
                // Preserve both sides of an in-flight transition on window resize.
                camera.targetTexture=null;
                ResizeTarget(ref current,size.x,size.y);ResizeTarget(ref previous,size.x,size.y);ResizeTarget(ref mixed,size.x,size.y);ResizeTarget(ref presented,size.x,size.y);
                camera.targetTexture=current;renderCanvas.scaleFactor=size.x/1920f;output.texture=presented;dissolve.SetTexture("_Previous",previous);
                compositionRt.Resize(size.x,size.y);return true;
            }
            finally{RenderTexture.active=active;}
        }
        public void UpdateOutputSize()
        {
            bool resized = EnsureRenderSize();
            if (artCnn.Poll()) artCnnRefresh = true;
            if (presentedState == null ||
                !(resized || artCnnRefresh && !IsTransitioning && !compositionTransitionPending && !compositionRt.HasTemporalFrame))
                return;
            artCnnRefresh = false;
            Sync(presentedState);
        }
        readonly NativeGlobalFadeRenderer globalFadeRenderer;RuntimeState presentedState;
        readonly NativeCompositionRtRenderer compositionRt;NativeFocusLineGraphic focusLines;
        public NativeCompositionRtRenderer CompositionRt=>compositionRt;
        internal NativeFocusLineGraphic FocusLines=>focusLines;
        bool compositionTransitionPending,plainTransitionComposition;
        public NativeCompositionPlan CompositionPlan {get;private set;}
        public bool CompositionPlanRequired {get;private set;}
        readonly NativeTransitionClockState transitionClock=new NativeTransitionClockState();
        bool auditTransition;float auditProgress=1;
        public bool IsTransitioning=>auditTransition||NativeTransitionClock.Active(transitionClock);
        public float TransitionProgress=>auditTransition?auditProgress:NativeTransitionClock.Progress(transitionClock);
        public float NativeClockRemaining=>transitionClock.remaining;
        public float NativeClockStep=>transitionClock.step;
        public int NativeClockMaskIndex=>transitionClock.maskIndex;
        public RawImage View(int slot)=>views.TryGetValue(slot,out var v)?v:null;
        int lastSyncFrame=-1;
        int frameSyncCount;
        internal int FrameSyncCount=>lastSyncFrame==Time.frameCount?frameSyncCount:0;
        public void AdvanceCompositionFrame()
        {
            if(lastSyncFrame!=Time.frameCount&&compositionRt.HasTemporalFrame&&presentedState!=null)Sync(presentedState);
        }
        public StageRenderer(RectTransform parent,ResourceStore resources)
        {
            this.resources=resources;focusParent=parent;layerShader=Shader.Find("Moonlit/NativeLayer");if(layerShader==null)throw new InvalidOperationException("Native layer shader missing");
            var size=OutputRenderSize();
            current=Target(size.x,size.y,"Native display buffer");previous=Target(size.x,size.y,"Native previous display buffer");
            mixed=Target(size.x,size.y,"Native mixed display buffer");presented=Target(size.x,size.y,"Native final background display");
            globalFadeRenderer=new NativeGlobalFadeRenderer();
            var cameraObject=new GameObject("Native stage camera",typeof(Camera));camera=cameraObject.GetComponent<Camera>();cameraObject.transform.position=new Vector3(-100000,-100000,-10);camera.enabled=false;camera.orthographic=true;camera.orthographicSize=540;camera.nearClipPlane=.01f;camera.farClipPlane=100;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.cullingMask=1<<30;camera.targetTexture=current;
            var canvasObject=new GameObject("Native stage canvas",typeof(RectTransform),typeof(Canvas));canvasObject.layer=30;renderCanvas=canvasObject.GetComponent<Canvas>();renderCanvas.renderMode=RenderMode.ScreenSpaceCamera;renderCanvas.worldCamera=camera;renderCanvas.planeDistance=1;renderCanvas.pixelPerfect=false;
            planes=canvasObject.GetComponent<RectTransform>();
            renderCanvas.scaleFactor=size.x/1920f;
            compositionRt=new NativeCompositionRtRenderer(planes,resources,size.x,size.y);
            var outputObject=new GameObject("Native stage composite",typeof(RectTransform),typeof(RawImage));outputObject.transform.SetParent(parent,false);output=outputObject.GetComponent<RawImage>();output.raycastTarget=false;output.texture=presented;var rect=output.rectTransform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var shader=Shader.Find("Moonlit/NativeDissolve");if(shader==null)throw new InvalidOperationException("Native composite shader missing");dissolve=new Material(shader);dissolve.SetTexture("_Previous",previous);dissolve.SetFloat("_Mix",1);
            var active=RenderTexture.active;try{Canvas.ForceUpdateCanvases();camera.Render();Graphics.Blit(current,previous);RefreshPresentation();}finally{RenderTexture.active=active;}
        }
        public void Sync(RuntimeState state,bool keepOutgoing=false)
        {
            if(lastSyncFrame!=Time.frameCount){lastSyncFrame=Time.frameCount;frameSyncCount=0;}
            frameSyncCount++;
            EnsureRenderSize();
            NativeStagePresentation.Apply(state);
            presentedState=state;
            var layers=state.stageCommitted?state.visibleLayers:state.layers;
            foreach(var slot in views.Keys.ToArray())if(!layers.Any(l=>l.slot==slot)){views[slot].gameObject.SetActive(false);UnityEngine.Object.Destroy(views[slot].gameObject);views.Remove(slot);UnityEngine.Object.Destroy(materials[slot]);materials.Remove(slot);}
            // Stable frames and proven mode0/mask0 all-zero type transitions use
            // the original scheduler; unknown suppression provenance stays excluded.
            CompositionPlanRequired=(!IsTransitioning&&!compositionTransitionPending)||plainTransitionComposition;
            NativeCompositionPlan.TryBuildStableLayers(layers,resources.Info,CompositionPlanRequired,out var plan);CompositionPlan=plan;
            var ordered=plan==null?layers.OrderBy(l=>l.priority).ThenBy(l=>l.slot):plan.orderedSlots.Select(slot=>layers.Find(l=>l.slot==slot)).Where(l=>l!=null);
            foreach(var savedLayer in ordered)
            {
                var layer=savedLayer.parentSlot<0?savedLayer:NativeLayerHierarchy.Resolve(savedLayer,layers,resources.Info);
                if(string.IsNullOrEmpty(layer.asset))
                {
                    if(views.TryGetValue(layer.slot,out var emptyView)){emptyView.gameObject.SetActive(false);emptyView.texture=null;}
                    continue;
                }
                if(!views.TryGetValue(layer.slot,out var view)){var obj=new GameObject("Layer "+layer.slot,typeof(RectTransform),typeof(RawImage));obj.layer=30;view=obj.GetComponent<RawImage>();view.transform.SetParent(planes,false);view.raycastTarget=false;view.canvasRenderer.cullTransparentMesh=false;views.Add(layer.slot,view);var material=new Material(layerShader);materials.Add(layer.slot,material);view.material=material;}
                view.transform.SetAsLastSibling();var rect=view.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
                var info=resources.Info(layer.asset);bool native=info!=null&&info.logicalWidth>0;
                float width=native?info.logicalWidth*3:1920,height=native?info.logicalHeight*1080/362:1080;
                rect.sizeDelta=new Vector2(width,height);view.uvRect=new Rect(0,0,1,1);
                rect.pivot=native?new Vector2(layer.centerX*3/width,1-layer.centerY*1080/362/height):new Vector2(.5f,.5f);
                float y=(float)layer.y*1080/272;if(layer.x==240&&layer.y==135&&info!=null&&info.width==1920&&info.height==1080)y=540;
                // Native crop-reference chains use the referenced display record at render time.
                var crop=savedLayer;var seen=new HashSet<int>();while(!crop.cropIndependent&&crop.cropReference>=0&&seen.Add(crop.slot)){var reference=layers.Find(l=>l.slot==crop.cropReference);if(reference==null)break;crop=reference;}
                NativeShake.ImageOffset(layers,savedLayer,out float shakeX,out float shakeY);
                NativeShake.ReferenceImageOffset(layers,savedLayer,state.globalShake,resources.Info,out float referenceX,out float referenceY);
                shakeX+=referenceX;shakeY+=referenceY;
                NativeGlobalShake.ImageOffset(state.globalShake,info,out float globalX,out float globalY);
                // 0x34440 tests this record's short targets, not the interpolated/reference rect;
                // SACL bit 6 retains the image's own offset instead.
                if(savedLayer.cropReference>=0&&!savedLayer.cropIndependent&&(savedLayer.cropX!=0||savedLayer.cropY!=0||savedLayer.cropWidth!=0||savedLayer.cropHeight!=0))globalX=globalY=0;
                shakeX+=globalX;shakeY+=globalY;
                NativeLayerOffset.Physical(savedLayer,out float offsetX,out float offsetY);
                rect.anchoredPosition=new Vector2((float)layer.x*4-960+shakeX+offsetX,540-y-shakeY-offsetY);rect.localScale=new Vector3((float)(layer.uniformScale*layer.scaleX),(float)(layer.uniformScale*layer.scaleY),1);rect.localRotation=Quaternion.Euler(0,0,-NativeSpriteRotation.Degrees(layer.rotation));
                if(resources.Has(layer.asset)){view.texture=resources.StageImage(layer.asset);view.color=new Color((float)layer.red,(float)layer.green,(float)layer.blue,(float)layer.alpha);}
                else if(layer.asset=="WHITE"||layer.asset=="BLACK"){view.texture=Texture2D.whiteTexture;var color=layer.asset=="WHITE"?Color.white:Color.black;color.a=(float)layer.alpha;view.color=color;}
                else {view.gameObject.SetActive(false);continue;}
                bool plainArtwork = Application.platform == RuntimePlatform.WindowsPlayer && info?.kind == "image" &&
                    string.IsNullOrEmpty(info.variantBase) && view.texture is Texture2D &&
                    layer.blend == 0 && layer.filter == 0 && layer.nativeNoiseMode == 0;
                var originalArtwork = view.texture;
                if (artCnn.Enabled && artCnn.Available && plainArtwork &&
                    (savedLayer.nativeStra == null || savedLayer.nativeStra.mode == 0) && layer.priority > 0 && layer.alpha > 0 &&
                    layer.brightness == 1 && layer.contrast == 1 &&
                    view.texture.width == info.width && view.texture.height == info.height)
                {
                    float magnification = Mathf.Min(
                        Mathf.Abs(rect.localScale.x) * width * current.width / (1920f * info.width),
                        Mathf.Abs(rect.localScale.y) * height * current.height / (1080f * info.height));
                    view.texture = artCnn.Select(view.texture, info.key, magnification,
                        () => resources.ReadArtCnnArtwork(info.key));
                }
                bool enhanced = view.texture != originalArtwork;
                materials[layer.slot].SetFloat(ArtworkUseCoverage, enhanced ? 1 : 0);
                materials[layer.slot].SetTexture(ArtworkSource, enhanced ? originalArtwork : null);
                materials[layer.slot].SetFloat(ArtworkMagnification,plainArtwork?1:0);
                NativeLayerMaterial.Apply(materials[layer.slot],layer,resources.Filter(layer.filter));
                // Current chapter has no STNS or property26 keys (original gate1a4).
                NativeStraRenderer.ApplyToLayer(materials[layer.slot],savedLayer.nativeStra,info?.width??1920,info?.height??1080,savedLayer.nativeNoiseMode!=0);
                NativeCropTween.Rect(crop,out _,out _,out float effectCropWidth,out float effectCropHeight);
                NativeStoryEffectMaterial.Apply(materials[layer.slot],savedLayer,resources,state.nativeTopMaskResource,true,effectCropWidth>0&&effectCropHeight>0);
                // A basis with cropReference=-1 can still be promoted into a group by
                // another record. Single-layer fields alone do not establish count0.
                if((plan!=null&&plan.steps.Any(s=>s.slot==savedLayer.slot&&s.count>0))||layers.Any(other=>other.slot!=savedLayer.slot&&other.cropReference==savedLayer.slot))materials[layer.slot].SetFloat("_NativeCropAlphaEnabled",0);
                NativeShake.CropOffset(layers,savedLayer,out float cropShakeX,out float cropShakeY);
                NativeCropTween.Rect(crop,out _,out _,out float cropWidth,out float cropHeight);
                var cropInfo=string.IsNullOrEmpty(crop.asset)?null:resources.Info(crop.asset);
                NativeGlobalShake.CropOffset(state.globalShake,cropInfo,cropWidth>0&&cropHeight>0,out float globalCropX,out float globalCropY);cropShakeX+=globalCropX;cropShakeY+=globalCropY;
                NativeLayerMaterial.ApplyCrop(materials[layer.slot],crop,resources,layer,new Vector2(cropShakeX,cropShakeY));NativeCropCoverageGeometry.Expand(view);view.gameObject.SetActive(layer.priority>0&&NativeReferenceOpacity.Draws((float)layer.alpha,1,referenced:false));
            }
            compositionRt.Sync(state,plan,views);
            // Original37f50/32c70 also multiply the direct crop basis alpha
            // on the ordinary draw path. RT groups already apply this factor.
            foreach(var layer in layers)
                if(layer.cropReference>=0&&views.TryGetValue(layer.slot,out var view)&&view.gameObject.activeSelf)
                {
                    var basis=layers.Find(l=>l.slot==layer.cropReference);
                    var basisInfo=basis==null||string.IsNullOrEmpty(basis.asset)?null:resources.Info(basis.asset);
                    bool present=basisInfo!=null&&NativeCompositionPlan.ResourceIsPresent(basisInfo.nativeIndex);
                    var color=view.color;
                    if(!NativeReferenceOpacity.Draws(color.a,basis==null?0:(float)basis.alpha,present)){view.gameObject.SetActive(false);continue;}
                    color.a=NativeReferenceOpacity.AlphaByte(color.a,basis==null?0:(float)basis.alpha,present)/255f;view.color=color;
                }
            // 391b0 invokes87a90(2) in the text/UI pass after3c490's stage
            // presentation. The lines stay above global fade/FADS, below NVL.
            if(focusLines==null&&state.nativeFocusLines!=null&&state.nativeFocusLines.phase!=0)focusLines=NativeFocusLineGraphic.Create(focusParent,resources.StoryEffect("focus-lines"));
            if(focusLines!=null){focusLines.SetState(state.nativeFocusLines);focusLines.transform.SetAsLastSibling();}
            Render();resources.TrimImages(new HashSet<string>(views.Values.Where(v=>v.texture!=null).Select(v=>v.texture.name),StringComparer.OrdinalIgnoreCase));
            if (artCnn.Completed > 0) artCnn.Trim(new HashSet<Texture>(views.Values.Select(view => view.texture)));
        }
        public void Render()
        {
            if(EnsureRenderSize()&&presentedState!=null){Sync(presentedState);return;}
            var active=RenderTexture.active;try{compositionRt.Render();Canvas.ForceUpdateCanvases();camera.Render();if(!compositionTransitionPending)RefreshPresentation();}finally{RenderTexture.active=active;}
        }
        // Original 3c490 -> 2fc50 processes the displayed background after FADS,
        // before text/UI. Keep current/previous raw so it never feeds back into itself.
        public void RefreshPresentation()
        {
            var active=RenderTexture.active;
            try{Graphics.Blit(current,mixed,dissolve);globalFadeRenderer.Apply(mixed,presented,presentedState?.globalFade,1-TransitionProgress);}
            finally{RenderTexture.active=active;}
        }
        // Read the actual GPU composite for deterministic presentation probes.
        public Color CompositePixel(int x,int y)=>CompositePixels(new[]{new Vector2Int(x,y)})[0];
        // Batch probes share one GPU blit/readback, avoiding one full-frame blit per pixel.
        public Color[] CompositePixels(Vector2Int[] points)
        {
            if(points.Length==0)return Array.Empty<Color>();
            int left=points.Min(p=>p.x),bottom=points.Min(p=>p.y),width=points.Max(p=>p.x)-left+1,height=points.Max(p=>p.y)-bottom+1;
            var target=RenderTexture.GetTemporary(1920,1080,0,RenderTextureFormat.ARGB32);var active=RenderTexture.active;Texture2D sample=null;
            try
            {
                Graphics.Blit(presented,target);RenderTexture.active=target;sample=new Texture2D(width,height,TextureFormat.RGBA32,false);
                sample.ReadPixels(new Rect(left,bottom,width,height),0,0);return points.Select(p=>sample.GetPixel(p.x-left,p.y-bottom)).ToArray();
            }
            finally{if(sample!=null)UnityEngine.Object.Destroy(sample);RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);}
        }
        public void SaveComposite(string path)
        {
            var target=RenderTexture.GetTemporary(1920,1080,0,RenderTextureFormat.ARGB32);var active=RenderTexture.active;Texture2D capture=null;
            try{Graphics.Blit(presented,target);RenderTexture.active=target;capture=new Texture2D(1920,1080,TextureFormat.RGBA32,false);capture.ReadPixels(new Rect(0,0,1920,1080),0,0);System.IO.File.WriteAllBytes(path,capture.EncodeToPNG());}
            finally{if(capture!=null)UnityEngine.Object.Destroy(capture);RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);}
        }
        public byte[] CapturePreviewPng(int width,int height)
        {
            var target=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);var active=RenderTexture.active;Texture2D capture=null;
            try{Graphics.Blit(presented,target);RenderTexture.active=target;capture=new Texture2D(width,height,TextureFormat.RGBA32,false);capture.ReadPixels(new Rect(0,0,width,height),0,0);capture.Apply();return capture.EncodeToPNG();}
            finally{if(capture!=null)UnityEngine.Object.Destroy(capture);RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);}
        }
        public void BeginTransition(RuntimeState state,float duration)
        {
            if(duration!=0)throw new ArgumentOutOfRangeException(nameof(duration),"Use native integer milliseconds, or an explicit spatial audit.");
            // Immediate rebuilds include loads, gallery jumps and new stories.
            // They do not prove that the preceding displayed G belongs to this
            // story state. Natural FADS uses BeginNativeTransition instead.
            compositionRt.ResetHistory();
            BeginTransitionCore(state,false,()=>{transitionClock.remaining=transitionClock.step=0;transitionClock.maskIndex=-1;});
        }
        public bool BeginNativeTransition(RuntimeState state,bool preservePositiveMask=false,Action acceptedCommit=null)
        {
            var request=NativeTransitionClock.PrepareRequest(transitionClock,state.nativeTransitionMode,state.nativeTransitionDurationMs,state.nativeTransitionMask,preservePositiveMask);
            if(!request.arm)return false;
            acceptedCommit?.Invoke();
            bool timed=!request.immediate;
            BeginTransitionCore(state,timed,()=>{
                if(timed)NativeTransitionClock.StartTimed(transitionClock,state.nativeTransitionMode,state.nativeTransitionDurationMs);
                else transitionClock.remaining=transitionClock.step=0;
            });
            return true;
        }
        // Shader/RT probes choose a spatial progress explicitly. They do not
        // simulate elapsed seconds and are kept outside the display clock.
        internal void BeginTransitionForAudit(RuntimeState state)
        {
            BeginTransitionCore(state,true,()=>{transitionClock.remaining=transitionClock.step=0;auditTransition=true;auditProgress=0;});
        }
        void BeginTransitionCore(RuntimeState state,bool timed,Action initialize)
        {
            var active=RenderTexture.active;
            try
            {
                EnsureRenderSize();
                if(IsTransitioning){var temporary=RenderTexture.GetTemporary(current.width,current.height,0,RenderTextureFormat.ARGB32);try{Graphics.Blit(current,temporary,dissolve);Graphics.Blit(temporary,previous);}finally{RenderTexture.active=active;RenderTexture.ReleaseTemporary(temporary);}}
                else Graphics.Blit(current,previous);
                auditTransition=false;initialize();
                plainTransitionComposition=timed&&NativeTransitionComposition.AllowsPlainTarget(state.nativeTransitionMode,state.nativeTransitionMask,state.nativeTransitionTypes);
                compositionTransitionPending=timed;try{Sync(state);}finally{compositionTransitionPending=false;}
                int mask=auditTransition?state.nativeTransitionMask:transitionClock.maskIndex+1;
                bool masked=timed&&state.nativeTransitionMode==2&&mask>0;
                dissolve.SetFloat("_Masked",masked?1:0);if(masked)dissolve.SetTexture("_Rule",resources.TransitionMask(mask));
                dissolve.SetFloat("_Mix",timed?0:1);RefreshPresentation();
            }
            finally{RenderTexture.active=active;}
        }
        public void TickDisplayFrames(int frames,int controllerMultiplier)
        {
            if(auditTransition)return;
            var change=NativeTransitionClock.Tick(transitionClock,frames,controllerMultiplier);
            if(!change.changed)return;
            ApplyTransitionProgress(change.completed);
        }
        internal void SetTransitionProgressForAudit(float progress)
        {
            if(!auditTransition)throw new InvalidOperationException("No spatial transition probe is active");
            auditProgress=Mathf.Clamp01(progress);bool completed=auditProgress>=1;
            if(completed)auditTransition=false;
            ApplyTransitionProgress(completed);
        }
        void ApplyTransitionProgress(bool completed)
        {
            dissolve.SetFloat("_Mix",TransitionProgress);
            if(completed&&presentedState!=null){Sync(presentedState);return;}
            RefreshPresentation();
        }
        public void Dispose(){artCnn.Dispose();if(focusLines!=null)UnityEngine.Object.Destroy(focusLines.gameObject);compositionRt.Dispose();foreach(var material in materials.Values)if(material!=null)UnityEngine.Object.Destroy(material);if(camera!=null){camera.targetTexture=null;UnityEngine.Object.Destroy(camera.gameObject);}if(renderCanvas!=null)UnityEngine.Object.Destroy(renderCanvas.gameObject);globalFadeRenderer.Dispose();if(dissolve!=null)UnityEngine.Object.Destroy(dissolve);if(RenderTexture.active==current||RenderTexture.active==previous||RenderTexture.active==mixed||RenderTexture.active==presented)RenderTexture.active=null;current.Release();previous.Release();mixed.Release();presented.Release();UnityEngine.Object.Destroy(current);UnityEngine.Object.Destroy(previous);UnityEngine.Object.Destroy(mixed);UnityEngine.Object.Destroy(presented);}
    }
}

