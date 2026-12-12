using System;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // Each eligible group owns its scratch surfaces. The final draw restores
    // the original first member blend against the preceding Canvas backdrop.
    public sealed partial class NativeCompositionRtRenderer : IDisposable
    {
        sealed class Group : IDisposable
        {
            public NativeCompositionRtPlan plan;public RawImage[] sources;public RawImage output;
            public Dictionary<NativeCompositionRtTarget,RenderTexture> targets=new Dictionary<NativeCompositionRtTarget,RenderTexture>();
            public bool ownsTargets=true;public RenderTexture outputSnapshot;
            public Material ui;public RenderTexture snapshot;public readonly Dictionary<int,RenderTexture> prepared=new Dictionary<int,RenderTexture>();
            public void Dispose(){foreach(var rt in prepared.Values){rt.Release();UnityEngine.Object.Destroy(rt);}if(snapshot!=null){snapshot.Release();UnityEngine.Object.Destroy(snapshot);}if(outputSnapshot!=null){outputSnapshot.Release();UnityEngine.Object.Destroy(outputSnapshot);}if(ownsTargets)foreach(var rt in targets.Values){rt.Release();UnityEngine.Object.Destroy(rt);}if(output!=null)UnityEngine.Object.Destroy(output.gameObject);if(ui!=null)UnityEngine.Object.Destroy(ui);}
        }
        readonly RectTransform planes;readonly ResourceStore resources;readonly Shader shader,canvasShader;readonly Material drawMaterial,prepareMaterial;readonly Mesh mesh;
        readonly Dictionary<int,Group> groups=new Dictionary<int,Group>();int topMaskResource=-1;
        Dictionary<NativeCompositionRtTarget,RenderTexture> sharedTargets;
        void ReleaseSharedTargets(){if(sharedTargets==null)return;foreach(var rt in sharedTargets.Values){rt.Release();UnityEngine.Object.Destroy(rt);}sharedTargets=null;}
        public bool Legacy {get;set;}
        public bool LegacyBlend1 {get;set;}
        public bool LegacyBlend9 {get;set;}
        public bool LegacyComplex {get;set;}
        public IReadOnlyList<NativeCompositionRtPlan> Plans {get;private set;}=Array.Empty<NativeCompositionRtPlan>();
        public int ActiveGroupCount=>groups.Values.Count(g=>g.output.gameObject.activeSelf);
        public int TransparentGroupFallbacks {get;private set;}
        public int Width {get;private set;}
        public int Height {get;private set;}
        public NativeCompositionRtRenderer(RectTransform planes,ResourceStore resources,int width=1920,int height=1080)
        {
            ValidateDimensions(width,height);Width=width;Height=height;
            this.planes=planes;this.resources=resources;shader=Shader.Find("Moonlit/NativeCompositionRt");if(shader==null)throw new InvalidOperationException("Native composition RT shader missing");
            canvasShader=Shader.Find("Moonlit/NativeCompositionCanvas");if(canvasShader==null)throw new InvalidOperationException("Native composition Canvas shader missing");
            var preparationShader=Shader.Find("Moonlit/NativeCompositionPrepare");if(preparationShader==null)throw new InvalidOperationException("Native composition preparation shader missing");prepareMaterial=new Material(preparationShader);drawMaterial=new Material(shader);mesh=new Mesh{name="Native composition axis aligned quad"};
            Legacy=Environment.GetCommandLineArgs().Contains("--moonlit-composition-legacy");LegacyBlend1=Environment.GetCommandLineArgs().Contains("--moonlit-blend1-legacy");
            LegacyBlend9=Environment.GetCommandLineArgs().Contains("--moonlit-blend9-legacy");
            LegacyComplex=Environment.GetCommandLineArgs().Contains("--moonlit-complex-composition-legacy");
        }
        static void ValidateDimensions(int width,int height)
        {
            if(width<=0)throw new ArgumentOutOfRangeException(nameof(width));
            if(height<=0)throw new ArgumentOutOfRangeException(nameof(height));
        }
        // Logical geometry remains 1920 x 1080; only raster surfaces change.
        // The next Sync rebuilds groups after ordinary views are synchronized.
        public void Resize(int width,int height)
        {
            ValidateDimensions(width,height);if(Width==width&&Height==height)return;
            foreach(var group in groups.Values){group.output.gameObject.SetActive(false);group.Dispose();}groups.Clear();ReleaseSharedTargets();
            Width=width;Height=height;ResizeHistory();
        }
        static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
        // Original37f50 still dispatches36520 for finite zero scale. Keep the
        // zero-area source quad and its clear/store jobs; never drop its group.
        bool ValidView(RawImage view)
        {
            if(view==null||!(view.texture is Texture2D)||view.rectTransform.parent!=planes||view.uvRect!=new Rect(0,0,1,1))return false;
            var r=view.rectTransform;if(!Finite(r.localScale.x)||!Finite(r.localScale.y))return false;
            return Finite(r.anchoredPosition.x)&&Finite(r.anchoredPosition.y)&&Finite(r.rect.width)&&Finite(r.rect.height)&&r.rect.width>0&&r.rect.height>0;
        }
        Group Create(NativeCompositionRtPlan plan)
        {
            var group=new Group();
            if(plan.sharedFrame&&sharedTargets!=null){group.targets=sharedTargets;group.ownsTargets=false;}
            if(group.ownsTargets)foreach(var target in new[]{NativeCompositionRtTarget.P1,NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Group,NativeCompositionRtTarget.Alpha})
            {var rt=new RenderTexture(Width,Height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){name="Native group "+plan.firstSlot+" "+target,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};rt.Create();group.targets.Add(target,rt);}
            if(plan.sharedFrame){sharedTargets=group.targets;group.ownsTargets=false;group.outputSnapshot=new RenderTexture(Width,Height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){name="Native frame output "+plan.lastSlot,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};group.outputSnapshot.Create();}
            var obj=new GameObject("Native crop group "+plan.firstSlot,typeof(RectTransform),typeof(RawImage));obj.layer=30;obj.transform.SetParent(planes,false);group.output=obj.GetComponent<RawImage>();group.output.raycastTarget=false;group.output.canvasRenderer.cullTransparentMesh=false;
            var rect=group.output.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(1920,1080);rect.anchoredPosition=Vector2.zero;
            group.ui=new Material(shader);Configure(group.ui,0,-1);group.ui.SetFloat("_DirectRt",0);group.ui.SetFloat("_ScissorEnabled",0);group.output.material=group.ui;group.output.texture=plan.sharedFrame?group.outputSnapshot:group.targets[plan.jobs[plan.jobs.Count-1].source];return group;
        }
        // Call after the ordinary views have been synchronized and ordered.
        public void Sync(RuntimeState state,NativeCompositionPlan schedule,IReadOnlyDictionary<int,RawImage> views)
        {
            topMaskResource=state.nativeTopMaskResource;
            BeginHistoryFrame(state);
            temporalFrame=historyStartValid&&NativeCompositionRtPlan.TryBuildTemporalFrame(state,schedule,resources.Info,resources.Filter,historyStartPass,out temporalPlans,out temporalAfter);
            Plans=temporalFrame?temporalPlans:NativeCompositionRtPlan.Build(state,schedule,resources.Info,resources.Filter);
            TransparentGroupFallbacks=0;
            var accepted=new HashSet<int>();foreach(var group in groups.Values)group.output.gameObject.SetActive(false);
            if(!Legacy&&QualitySettings.activeColorSpace==ColorSpace.Gamma)foreach(var plan in Plans)
            {
                if(LegacyBlend1&&plan.members.Count>1&&plan.members[1].blend==1)continue;
                if(LegacyBlend9&&plan.members.Count>1&&plan.members[1].blend==9)continue;
                if(LegacyComplex&&(plan.members.Count!=2||plan.members.Any(m=>m.filter!=0||m.brightness!=1||m.contrast!=1||m.red!=1||m.green!=1||m.blue!=1)||plan.members[0].cropMode!=0||plan.members[0].blend!=0||plan.members[1].blend!=0&&plan.members[1].blend!=1&&plan.members[1].blend!=9))continue;
                var sources=plan.members.Select(m=>views.TryGetValue(m.slot,out var view)?view:null).ToArray();if(sources.Where((v,i)=>!ValidView(v)).Any())continue;
                // Both opaque and transparent sources use the original caller-selected passes.
                var last=views[plan.lastSlot];
                if(groups.TryGetValue(plan.firstSlot,out var group)&&group.plan.sharedFrame!=plan.sharedFrame){group.Dispose();groups.Remove(plan.firstSlot);group=null;}
                if(group==null){group=Create(plan);groups.Add(plan.firstSlot,group);}
                accepted.Add(plan.firstSlot);group.plan=plan;group.sources=sources;group.output.transform.SetAsLastSibling();group.output.transform.SetSiblingIndex(last.transform.GetSiblingIndex()+(plan.directSlots.Contains(plan.lastSlot)?1:0));
                var finish=plan.jobs[plan.jobs.Count-1];var finalShader=finish.fixedBlend==7?canvasShader:shader;
                if(group.ui.shader!=finalShader)group.ui.shader=finalShader;Configure(group.ui,finish.fixedBlend,finish.shader);group.ui.SetFloat("_DirectRt",0);group.ui.SetFloat("_ScissorEnabled",0);
                group.output.color=new Color32(255,255,255,plan.finalAlpha);group.output.gameObject.SetActive(true);
                for(int i=0;i<sources.Length;i++)
                {
                    if(!plan.directSlots.Contains(plan.members[i].slot))sources[i].gameObject.SetActive(false);
                    else if(plan.members[i].cropReference<0){var color=sources[i].color;color.a=(int)((float)plan.members[i].alpha*255)/255f;sources[i].color=color;}
                    // Referenced direct views receive their single quantized
                    // own*basis opacity in StageRenderer after this Sync.
                }
            }
            foreach(var key in groups.Keys.Where(k=>!accepted.Contains(k)).ToArray()){groups[key].Dispose();groups.Remove(key);}
            var covered=new HashSet<int>(groups.Values.SelectMany(g=>g.plan.members).Select(l=>l.slot));
            historyFrameCovered=schedule!=null&&schedule.steps.Where(s=>s.count>0).All(s=>covered.Contains(s.slot)||NativeCompositionHistory.PreservesGroup(state,s,resources.Info,schedule));
        }
        static void Configure(Material material,int fixedBlend,int shader)
        {
            material.SetFloat("_Mode",shader<0?0:shader);
            bool replace=fixedBlend==4||fixedBlend==7||fixedBlend==13;
            material.SetFloat("_SrcBlend",(float)(replace?BlendMode.One:BlendMode.SrcAlpha));material.SetFloat("_DstBlend",(float)(replace?BlendMode.Zero:BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);material.SetFloat("_DstBlendAlpha",(float)(fixedBlend==4||fixedBlend==7?BlendMode.Zero:BlendMode.One));
            material.SetFloat("_AlphaOp",(float)(fixedBlend==13?BlendOp.Max:BlendOp.Add));
        }
        void Geometry(RawImage source)
        {
            var vertices=new Vector3[4];Vector2[] uv;
            if(source==null){vertices[0]=new Vector3(0,0);vertices[1]=new Vector3(0,1080);vertices[2]=new Vector3(1920,1080);vertices[3]=new Vector3(1920,0);}
            else
            {source.rectTransform.ForceUpdateRectTransforms();source.rectTransform.GetWorldCorners(vertices);for(int i=0;i<4;i++){var p=planes.InverseTransformPoint(vertices[i]);vertices[i]=new Vector3(p.x+960,p.y+540,0);}}
            uv=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)};
            mesh.Clear();mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=new[]{0,1,2,0,2,3};
        }
        static Vector4 Scissor(Layer crop,float offsetX,float offsetY)
        {
            NativeCropTween.Rect(crop,out float x,out float y,out float width,out float height);x+=offsetX;y+=offsetY;
            if(crop.cropMode>=1&&crop.cropMode<=6){if(width<1920){x+=crop.cropMargin;width-=2*crop.cropMargin;}if(height<1080){y+=crop.cropMargin;height-=2*crop.cropMargin;}}
            if(x<0){width+=x;x=0;}if(y<0){height+=y;y=0;}
            return new Vector4((int)x,(int)y,(int)Mathf.Max(0,width),(int)Mathf.Max(0,height));
        }
        void Border(Group group,NativeCompositionRtJob job)
        {
            drawMaterial.SetFloat("_NativeStraEnabled",0);
            var display=group.plan.members[job.member];var crop=(group.plan.sharedFrame?group.plan.CropFor(job.member):group.plan.members[0]).Copy();
            // Original37ea0 inherits rectangle and angle, but draws the final
            // record's edge style even when37f50 culled its image by alpha.
            crop.cropMode=display.cropMode;crop.cropMargin=display.cropMargin;
            var offset=new Vector2(group.plan.cropOffsetX[job.member],group.plan.cropOffsetY[job.member]);
            float radians=CropRadians(crop,display);bool rotated=radians!=0;
            var quads=NativeCropBorderGeometry.Build(crop,rotated,out int atlas,offset);float extent=new[]{20,64,80,128,256,512}[atlas];
            var target=group.targets[job.target];Graphics.SetRenderTarget(target);GL.Viewport(new Rect(0,0,target.width,target.height));Configure(drawMaterial,0,-1);drawMaterial.SetFloat("_ScissorEnabled",0);drawMaterial.SetColor("_JobColor",NativeCropBorderGeometry.ColorFor(crop.cropMode));
            foreach(var q in quads)
            {
                var r=q.rect;float top=1080-r.y,bottom=top-r.w;
                var vertices=new[]{new Vector3(r.x,bottom),new Vector3(r.x,top),new Vector3(r.x+r.z,top),new Vector3(r.x+r.z,bottom)};
                if(rotated){NativeCropTween.Rect(crop,out float cropX,out float cropY,out float cropWidth,out float cropHeight);float cx=cropX+cropWidth*.5f+offset.x,cy=1080-cropY-cropHeight*.5f-offset.y,cos=Mathf.Cos(radians),sin=Mathf.Sin(radians);for(int i=0;i<4;i++){float x=vertices[i].x-cx,y=vertices[i].y-cy;vertices[i]=new Vector3(cx+cos*x+sin*y,cy-sin*x+cos*y);}}
                var s=q.source;float left=s.x/extent,right=(s.x+s.z)/extent,uvTop=1-s.y/extent,uvBottom=1-(s.y+s.w)/extent;
                mesh.Clear();mesh.vertices=vertices;mesh.uv=new[]{new Vector2(left,uvBottom),new Vector2(left,uvTop),new Vector2(right,uvTop),new Vector2(right,uvBottom)};mesh.triangles=new[]{0,1,2,0,2,3};
                drawMaterial.SetTexture("_MainTex",q.kind==2?Texture2D.whiteTexture:resources.CropMask(atlas+(q.kind==1?6:0)));drawMaterial.SetPass(0);Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
            }
        }
        void Coverage(Group group,NativeCompositionRtJob job)
        {
            var display=group.plan.members[job.member];var crop=group.plan.CropFor(job.member);
            if(job.source==NativeCompositionRtTarget.SolidCrop){crop=crop.Copy();crop.cropMargin=0;crop.cropMode=0;}
            var plan=NativeCompositionMaskGeometry.Build(crop,display,group.plan.cropOffsetX[job.member],group.plan.cropOffsetY[job.member]);
            DrawCoverage(plan,group.targets[job.target]);
        }
        void DrawCoverage(NativeCompositionMaskPlan plan,RenderTexture target)
        {
            drawMaterial.SetFloat("_NativeStraEnabled",0);
            Graphics.SetRenderTarget(target);GL.Viewport(new Rect(0,0,target.width,target.height));GL.Clear(false,true,Color.clear);
            Configure(drawMaterial,0,-1);drawMaterial.SetFloat("_ScissorEnabled",0);drawMaterial.SetColor("_JobColor",Color.white);
            float radians=(short)plan.turn*6.2831855f/65535,cos=Mathf.Cos(radians),sin=Mathf.Sin(radians);
            foreach(var q in plan.quads)
            {
                float top=1080-q.y,bottom=top-q.height;
                var vertices=new[]{new Vector3(q.x,bottom),new Vector3(q.x,top),new Vector3(q.x+q.width,top),new Vector3(q.x+q.width,bottom)};
                if(plan.turn!=0)for(int i=0;i<4;i++){float x=vertices[i].x-plan.centerX,y=vertices[i].y-(1080-plan.centerY);vertices[i]=new Vector3(plan.centerX+cos*x+sin*y,1080-plan.centerY-sin*x+cos*y);}
                Texture texture=q.atlasIndex<0?Texture2D.whiteTexture:resources.CropMask(q.atlasIndex);
                float left=q.atlasIndex<0?0:q.u/texture.width,right=q.atlasIndex<0?1:(q.u+q.sourceWidth)/texture.width;
                float uvTop=q.atlasIndex<0?1:1-q.v/texture.height,uvBottom=q.atlasIndex<0?0:1-(q.v+q.sourceHeight)/texture.height;
                mesh.Clear();mesh.vertices=vertices;mesh.uv=new[]{new Vector2(left,uvBottom),new Vector2(left,uvTop),new Vector2(right,uvTop),new Vector2(right,uvBottom)};mesh.triangles=new[]{0,1,2,0,2,3};
                drawMaterial.SetTexture("_MainTex",texture);drawMaterial.SetPass(0);Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
            }
        }
        internal Color[] AuditMaskPixels(Layer crop,Vector2Int[] points)
        {
            var previous=RenderTexture.active;var target=RenderTexture.GetTemporary(1920,1080,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);Texture2D readback=null;
            try
            {
                drawMaterial.SetFloat("_DirectRt",1);drawMaterial.SetMatrix("_RtProjection",GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(0,1920,0,1080,-1,1),true));
                DrawCoverage(NativeCompositionMaskGeometry.Build(crop),target);
                readback=new Texture2D(1920,1080,TextureFormat.RGBA32,false,true);readback.ReadPixels(new Rect(0,0,1920,1080),0,0);
                return points.Select(p=>readback.GetPixel(p.x,p.y)).ToArray();
            }
            finally{if(readback!=null)UnityEngine.Object.Destroy(readback);RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);GL.Viewport(previous!=null?new Rect(0,0,previous.width,previous.height):new Rect(0,0,Screen.width,Screen.height));}
        }
        static bool NeedsPreparation(Layer layer)=>layer.filter!=0||layer.brightness!=1||layer.contrast!=1;
        static float CropRadians(Layer crop,Layer display)
        {
            int angle=crop.deformRotation==-32768?(int)(display.rotation*100):crop.deformRotation;angle%=36000;if(angle<0)angle+=36000;
            return (short)(int)((long)angle*65535/36000)*6.2831855f/65535;
        }
        void Prepare(Group group)
        {
            for(int i=0;i<group.plan.members.Count;i++)
            {
                var layer=group.plan.members[i];if(layer.alpha<=0||!NeedsPreparation(layer))continue;
                var source=group.sources[i].texture;
                if(group.prepared.TryGetValue(i,out var target)&&(target.width!=source.width||target.height!=source.height)){target.Release();UnityEngine.Object.Destroy(target);group.prepared.Remove(i);target=null;}
                if(target==null){target=new RenderTexture(source.width,source.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){name="Original pre_alter member "+layer.slot,filterMode=source.filterMode,wrapMode=TextureWrapMode.Clamp};target.Create();group.prepared.Add(i,target);}
                NativeLayerMaterial.Apply(prepareMaterial,layer,resources.Filter(layer.filter));
                // Original a3180 builds source-sized shader44/fixed4 pass0 before
                // 36520 samples the prepared image. Quantize before later sampling.
                Graphics.SetRenderTarget(target);GL.Clear(false,true,Color.clear);Graphics.Blit(source,target,prepareMaterial);
            }
        }
        // Call before camera.Render(). Re-read production views so diagnostic
        // texture overrides use this same renderer rather than a parallel path.
        public void Render()
        {
            if(Legacy)return;Canvas.ForceUpdateCanvases();var previous=RenderTexture.active;
            try
            {
                drawMaterial.SetFloat("_DirectRt",1);drawMaterial.SetMatrix("_RtProjection",GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(0,1920,0,1080,-1,1),true));
                // Rebuild from the frame's original G for every redraw. A
                // screenshot or a second Sync must not accumulate another tick.
                if(temporalFrame&&sharedTargets!=null)Graphics.Blit(historyStart,sharedTargets[NativeCompositionRtTarget.Group]);
                foreach(var group in OrderedGroups())
                {Prepare(group);foreach(var job in group.plan.jobs)
                {
                    if(job.target==NativeCompositionRtTarget.Canvas)continue;
                    drawMaterial.SetFloat(StageRenderer.ArtworkMagnification,0);
                    drawMaterial.SetFloat(StageRenderer.ArtworkUseCoverage,0);
                    if(job.source==NativeCompositionRtTarget.Border){Border(group,job);continue;}
                    if(job.source==NativeCompositionRtTarget.Mask||job.source==NativeCompositionRtTarget.SolidCrop){Coverage(group,job);continue;}
                    if(job.source==NativeCompositionRtTarget.Noise)
                    {
                        drawMaterial.SetFloat("_NativeStraEnabled",0);
                        var noiseTarget=group.targets[job.target];Graphics.SetRenderTarget(noiseTarget);GL.Viewport(new Rect(0,0,noiseTarget.width,noiseTarget.height));GL.Clear(false,true,Color.clear);
                        Configure(drawMaterial,4,60);drawMaterial.SetFloat("_ScissorEnabled",0);drawMaterial.SetColor("_JobColor",Color.white);NativeStoryEffectMaterial.Apply(drawMaterial,group.plan.members[job.member],resources,topMaskResource);Geometry(null);drawMaterial.SetPass(0);Graphics.DrawMeshNow(mesh,Matrix4x4.identity);continue;
                    }
                    bool feedback=job.secondary==job.target;
                    if(feedback)
                    {
                        if(group.snapshot==null){group.snapshot=new RenderTexture(Width,Height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){name="Native group previousG snapshot",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};group.snapshot.Create();}
                        // Original shaders27/30 sample the preceding group, while writing
                        // the new group. Copy before target binding to prevent feedback.
                        if(job.clear){Graphics.SetRenderTarget(group.snapshot);GL.Clear(false,true,Color.clear);}
                        else Graphics.Blit(group.targets[job.secondary],group.snapshot);
                    }
                    var target=group.targets[job.target];Graphics.SetRenderTarget(target);GL.Viewport(new Rect(0,0,target.width,target.height));if(job.clear)GL.Clear(false,true,Color.clear);
                    var member=group.plan.members[job.member];
                    bool image=job.source==NativeCompositionRtTarget.Image;
                    bool preparedImage=image&&NeedsPreparation(member);
                    Texture source=job.source==NativeCompositionRtTarget.Solid?Texture2D.whiteTexture:image?(preparedImage?(Texture)group.prepared[job.member]:group.sources[job.member].texture):group.targets[job.source];
                    drawMaterial.SetTexture("_MainTex",source);drawMaterial.SetTexture("_AuxTex",feedback?group.snapshot:job.secondary==NativeCompositionRtTarget.Image?Texture2D.whiteTexture:group.targets[job.secondary]);
                    Configure(drawMaterial,job.fixedBlend,job.shader);drawMaterial.SetColor("_JobColor",new Color32((byte)(job.color>>16),(byte)(job.color>>8),(byte)job.color,(byte)(job.color>>24)));
                    var crop=group.plan.CropFor(job.member);
                    if(image&&!preparedImage)
                    {
                        var sourceMaterial = group.sources[job.member].material;
                        if(job.shader<=0)
                            drawMaterial.SetFloat(StageRenderer.ArtworkMagnification,sourceMaterial.GetFloat(StageRenderer.ArtworkMagnification));
                        float useCoverage = sourceMaterial.GetFloat(StageRenderer.ArtworkUseCoverage);
                        drawMaterial.SetFloat(StageRenderer.ArtworkUseCoverage,useCoverage);
                        if(useCoverage!=0)
                            drawMaterial.SetTexture(StageRenderer.ArtworkSource,sourceMaterial.GetTexture(StageRenderer.ArtworkSource));
                    }
                    var media=resources.Info(member.asset);NativeStraRenderer.ApplyToLayer(drawMaterial,image&&job.shader==15?member.nativeStra:null,media.width,media.height);
                    if(job.shader==4)NativeStoryEffectMaterial.Apply(drawMaterial,member,resources,topMaskResource);
                    // The initial rotated image pass retains the full viewport.
                    // The margin-zero basis alpha store has the opposite rule:
                    // 36520/b2e60 restores the rectangle only for a rotated crop.
                    // Axis-aligned stores retain b2900's restored full viewport.
                    bool basisAlphaStore=job.basisAlphaStore;
                    NativeCropTween.Rect(crop,out _,out _,out float cropWidth,out float cropHeight);
                    bool scissor=image&&cropWidth>0&&cropHeight>0&&(basisAlphaStore?crop.deformRotation!=0:crop.deformRotation==0);
                    drawMaterial.SetFloat("_ScissorEnabled",scissor?1:0);drawMaterial.SetVector("_NativeScissor",Scissor(crop,group.plan.cropOffsetX[job.member],group.plan.cropOffsetY[job.member]));Geometry(image?group.sources[job.member]:null);
                    drawMaterial.SetPass(0);Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
                }
                // Later shared writes must not change an earlier Canvas draw.
                if(group.outputSnapshot!=null)Graphics.Blit(group.targets[group.plan.jobs[group.plan.jobs.Count-1].source],group.outputSnapshot);
                }
                CaptureHistory();
            }
            finally{RenderTexture.active=previous;GL.Viewport(previous!=null?new Rect(0,0,previous.width,previous.height):new Rect(0,0,Screen.width,Screen.height));}
        }
        public Color Pixel(int firstSlot,NativeCompositionRtTarget target,int x,int y)
        {
            if(!groups.TryGetValue(firstSlot,out var group))throw new InvalidOperationException("Requested group RT is not active");
            var previous=RenderTexture.active;Texture2D texture=null;
            try
            {
                var surface=group.targets[target];RenderTexture.active=surface;
                int pixelX=Mathf.Clamp(Mathf.FloorToInt((x+.5f)*surface.width/1920f),0,surface.width-1);
                int pixelY=Mathf.Clamp(Mathf.FloorToInt((y+.5f)*surface.height/1080f),0,surface.height-1);
                texture=new Texture2D(1,1,TextureFormat.RGBA32,false,true);texture.ReadPixels(new Rect(pixelX,pixelY,1,1),0,0);return texture.GetPixel(0,0);
            }
            finally{RenderTexture.active=previous;if(texture!=null)UnityEngine.Object.Destroy(texture);}
        }
        public void Dispose(){foreach(var group in groups.Values)group.Dispose();groups.Clear();ReleaseSharedTargets();DisposeHistory();UnityEngine.Object.Destroy(drawMaterial);UnityEngine.Object.Destroy(prepareMaterial);UnityEngine.Object.Destroy(mesh);}
    }
}



