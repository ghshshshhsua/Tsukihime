using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    public sealed partial class NativeCompositionRtPlan
    {
        // A shared span emits a separate Canvas snapshot at each native finish.
        // Ordinary layers inside the span emit their own snapshot too: their
        // source-copy and filter passes must share the native scratch targets.
        public readonly bool sharedFrame,independentOutput;
        public readonly int renderOrder;
        public readonly IReadOnlyList<int> cropBasisIndices;
        public IReadOnlyCollection<int> directSlots {get;private set;}=Array.Empty<int>();
        NativeCompositionRtPlan(Layer[] members,List<NativeCompositionRtJob> jobs,byte alpha,float[] ox,float[] oy,int outputSlot,int order,int[] basisIndices,bool independent=false)
            :this(members,jobs,alpha,ox,oy)
        {sharedFrame=true;independentOutput=independent;firstSlot=lastSlot=outputSlot;renderOrder=order;cropBasisIndices=Array.AsReadOnly(basisIndices);}
        // Independent records retain their own edge/angle. Their rectangle has
        // already been resolved from the direct basis in both plan builders.
        public Layer CropFor(int member)=>members[members[member].cropIndependent?member:cropBasisIndices==null?0:cropBasisIndices[member]];

        // Direct bases may be revisited after independent layers or other
        // reference groups. Referenced crops are positive;
        // unmasked ordinary gaps leave the reference caches intact.
        // Unsupported spans retain the previous path as a whole; they cannot
        // borrow a partially updated G/A/P cache from an accepted neighbour.
        static bool TryBuildSharedFrame(RuntimeState state,NativeCompositionPlan schedule,Func<string,Media> info,Func<int,NativeFilter> filter,out IReadOnlyList<NativeCompositionRtPlan> result)
            =>TryBuildSharedFrame(state,schedule,info,filter,null,out result,out _);

        // The zero-crop branch reads the preceding G and deferred descriptor.
        // Callers must supply a proven, rendered history; no startup texture is
        // inferred here. Ordinary Build remains a self-contained frame plan.
        public static bool TryBuildTemporalFrame(RuntimeState state,NativeCompositionPlan schedule,Func<string,Media> info,Func<int,NativeFilter> filter,NativeCompositionPassState previous,out IReadOnlyList<NativeCompositionRtPlan> result,out NativeCompositionPassState after)
        {
            result=null;after=null;if(state==null||schedule==null||previous==null)return false;
            var layers=state.stageCommitted?state.visibleLayers:state.layers;
            // JsonUtility can restore a null tween as an empty object. Route
            // by the displayed rectangle, including completed/active tweens.
            bool ZeroCrop(Layer layer)
            {NativeCropTween.Rect(layer,out _,out _,out float w,out float h);return w==0||h==0;}
            if(!schedule.steps.Any(s=>s.count>0&&layers.Any(l=>l.slot==s.reference&&ZeroCrop(l))))return false;
            if(!TryBuildSharedFrame(state,schedule,info,filter,previous,out var shared,out after))return false;
            result=WithOrdinary(state,schedule,info,filter,shared);return true;
        }
        static bool TryBuildSharedFrame(RuntimeState state,NativeCompositionPlan schedule,Func<string,Media> info,Func<int,NativeFilter> filter,NativeCompositionPassState previous,out IReadOnlyList<NativeCompositionRtPlan> result,out NativeCompositionPassState after)
        {
            result=null;after=null;bool temporal=previous!=null;
            var references=schedule.steps.Where(s=>s.reference>=0).ToArray();
            if(references.Length==0)return false;
            bool startsWithBasis=references[0].slot==references[0].reference;
            if(references.Count(s=>s.count==2)<2&&startsWithBasis&&!temporal)return false;
            var layers=state.stageCommitted?state.visibleLayers:state.layers;
            // A first follower can consume a mask made by an earlier ordinary
            // image. A first basis rewrites it, so unrelated prefix layers need
            // not enter this span. Never substitute the basis image for a draw
            // that the scheduler omitted (priority0 or a later source).
            var start=startsWithBasis?schedule.steps.SkipWhile(s=>s.slot!=references[0].slot):schedule.steps;
            var steps=start.TakeWhile(s=>s.slot!=references.Last().slot).Concat(new[]{references.Last()}).ToArray();
            if(steps.Any(s=>!s.draw))return false;
            var raw=new List<Layer>();var skippedReferences=new HashSet<int>();
            foreach(var step in steps)
            {
                var layer=layers.FirstOrDefault(l=>l.slot==step.slot);if(layer==null)return false;
                // Original37f50's own-zero branch calls37ea0; its positive-own
                // missing/zero-basis branch returns without drawing OR finishing.
                // Both still receive the scheduler's a2ba0 count update below.
                if((float)layer.alpha>0&&layer.cropReference>=0)
                {
                    var directBasis=layers.FirstOrDefault(l=>l.slot==layer.cropReference);
                    if(!NativeReferenceOpacity.Draws((float)layer.alpha,directBasis==null?0:(float)directBasis.alpha,directBasis!=null&&!string.IsNullOrEmpty(directBasis.asset)))
                    {skippedReferences.Add(layer.slot);continue;}
                }
                if(step.count==0&&layer.alpha<=0)continue;
                if(step.count==0)
                {
                    var resolved=layer.parentSlot<0?layer:NativeLayerHierarchy.Resolve(layer,layers,info);
                    NativeCropTween.Rect(resolved,out _,out _,out float w,out float h);
                    // Original36520 emits direct Canvas, or an image scratch
                    // copy for STRA/noalpha. Neither writes P1/G/A. Keep these
                    // layers outside shared members (and therefore visible),
                    // while SetCount(0) below still updates native pass state.
                    // PRE filter/RGB/brightness do not turn a zero crop into a
                    // P1/G/A write; original36520 count0 queues confirm this.
                    // WithOrdinary supplies STRA/noalpha at its global order.
                    if((w==0||h==0)&&w>=0&&h>=0&&resolved.cropMargin==0&&resolved.cropReference<0&&
                       Eligible(resolved,info,filter,false)&&resolved.cropMode==0&&resolved.deformRotation==0&&
                       resolved.nativeTopMask<0&&(resolved.nativeNoise==null||resolved.nativeNoise.mode==0))continue;
                    // The ordinary branch below constructs a positive crop
                    // mask. A zero-crop ordinary source that did not qualify
                    // for the passthrough above needs its own proven pipeline.
                    if(temporal&&(w<=0||h<=0))return false;
                }
                raw.Add(layer);
            }
            var drawnSlots=new HashSet<int>(steps.Select(s=>s.slot));
            foreach(int basisSlot in references.Where(s=>!skippedReferences.Contains(s.slot)).Select(s=>s.reference).Distinct())
                if(!raw.Any(l=>l.slot==basisSlot))
                {
                    var basis=layers.FirstOrDefault(l=>l.slot==basisSlot);if(basis==null)return false;
                    raw.Add(basis);
                }
            var members=raw.Select(l=>l.parentSlot<0?l.Copy():NativeLayerHierarchy.Resolve(l,layers,info)).ToArray();
            var indices=members.Select((l,i)=>new{l.slot,i}).ToDictionary(p=>p.slot,p=>p.i);
            var basisIndices=new int[members.Length];
            for(int i=0;i<members.Length;i++)
            {
                var l=members[i];basisIndices[i]=i;
                if(l.cropReference>=0)
                {
                    if(!indices.TryGetValue(l.cropReference,out int basisIndex))return false;
                    var basis=members[basisIndex];if(basis.cropReference!=-1||l.alpha>0&&basis.alpha<=0||drawnSlots.Contains(basis.slot)&&basis.blend!=0)return false;
                    // Own-zero37f50 enters37ea0 even if its basis is also zero.
                    // It may finish G/A written by an earlier group this frame.
                    // Positive-own hidden references were culled above; the
                    // scratch liveness check below still rejects absent inputs.
                    basisIndices[i]=basisIndex;
                    // 36520 mode2 clips against the direct basis even with SACL
                    // bit6 set. Keep that bit and the independent edge/angle:
                    // StageRenderer must retain the image's own origin.
                    l.cropX=basis.cropX;l.cropY=basis.cropY;l.cropWidth=basis.cropWidth;l.cropHeight=basis.cropHeight;l.cropTween=basis.cropTween?.Copy();
                    if(!l.cropIndependent){l.deformRotation=basis.deformRotation;if(l.alpha>0){l.cropMode=basis.cropMode;l.cropMargin=basis.cropMargin;}}
                }
                var validation=l;
                if(!drawnSlots.Contains(l.slot)){validation=l.Copy();validation.priority=1;}
                if(!Eligible(validation,info,filter,!temporal)||l.cropMode!=0)return false;
                NativeCropTween.Rect(l,out _,out _,out float cw,out float ch);
                if(temporal&&(cw<=0||ch<=0)&&(cw<0||ch<0||l.cropMargin!=0||l.deformRotation!=0||HasStra(l)))return false;
                // Brightness/contrast are already applied by source PRE; native
                // queues are unchanged. Filter1 RGB is also PRE fill, not tint.
                if(drawnSlots.Contains(l.slot)&&(l.filter!=1&&(l.red!=1||l.green!=1||l.blue!=1)||(l.nativeTopMask>=0&&(l.cropReference>=0||l.cropMargin!=0||cw<=0||ch<=0||!references.Any(s=>s.slot==l.slot&&s.reference==l.slot)))||(l.nativeNoise!=null&&l.nativeNoise.mode!=0)))return false;
            }
            var ox=new float[members.Length];var oy=new float[members.Length];var outside=new bool[members.Length];
            for(int i=0;i<members.Length;i++)
            {
                NativeShake.CropOffset(layers,raw[i],out ox[i],out oy[i]);
                var crop=members[basisIndices[i]];NativeCropTween.Rect(crop,out _,out _,out float w,out float h);
                NativeGlobalShake.CropOffset(state.globalShake,info(crop.asset),w>0&&h>0,out float gx,out float gy);ox[i]+=gx;oy[i]+=gy;
                NativeCropTween.Rect(crop,out float x,out float y,out _,out _);
                if(!Finite(ox[i])||!Finite(oy[i]))return false;
                // Original36520 returns before mask writes AND37ea0 for a
                // positive source whose effective crop is wholly offscreen.
                // Own-zero37f50 still reaches37ea0 and may finish earlier G/A.
                outside[i]=members[i].alpha>0&&w>0&&h>0&&(x+ox[i]>=1920||y+oy[i]>=1080||x+ox[i]+w<=0||y+oy[i]+h<=0);
            }
            var pass=previous?.Copy()??new NativeCompositionPassState();
            pass.count=0;pass.first=true;pass.armed=false; // original9f020 preserves deferred fields
            var direct=new HashSet<int>();
            var order=schedule.steps.Select((s,i)=>new{s.slot,i}).ToDictionary(p=>p.slot,p=>p.i);
            var plans=new List<NativeCompositionRtPlan>();var jobs=new List<NativeCompositionRtJob>();
            bool Scratch(NativeCompositionRtTarget t)=>t==NativeCompositionRtTarget.P1||t==NativeCompositionRtTarget.P2||t==NativeCompositionRtTarget.P3||t==NativeCompositionRtTarget.Group||t==NativeCompositionRtTarget.Alpha;
            void Add(NativeCompositionRtTarget src,NativeCompositionRtTarget aux,NativeCompositionRtTarget dst,int member,int shader,int blend,uint color,bool clear,bool alphaStore=false)
            {
                // Original362a0 selects haze for each image ingress (including
                // the alpha store); scratch textures already contain the wave.
                if(src==NativeCompositionRtTarget.Image&&HasStra(members[member])){shader=15;blend=0;}
                jobs.Add(new NativeCompositionRtJob(src,aux,dst,member,shader,blend,color,clear,alphaStore));
            }
            foreach(var step in steps)
            {
                pass.SetCount(step.count);
                if(!indices.TryGetValue(step.slot,out int i))continue; // alpha-culled or unmasked independent layer
                if(outside[i])continue; // SetCount above still runs; no draw or finish.
                var layer=members[i];
                if(step.count==0)
                {
                    // Ordinary36520 copies the source, builds32e30's P1 mask,
                    // then composites. STRA selects shader15/fixed0 for that
                    // first copy, so its RGB is already alpha weighted before
                    // the final draw. A fused ordinary view loses this store.
                    if(layer.alpha>0)
                    {
                        Add(NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P2,i,0,4,0xffffffff,true);
                        Add(NativeCompositionRtTarget.Mask,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P1,i,-1,0,0xffffffff,true);
                        Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P1,NativeCompositionRtTarget.P3,i,16,13,0xffffffff,true);
                        int shader=BlendShaders[layer.blend];uint color=(uint)((float)layer.alpha*255)<<24|0xffffff;
                        Add(NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Canvas,i,shader,shader>=0&&shader!=0?7:0,color,false);
                        plans.Add(new NativeCompositionRtPlan(members,jobs,(byte)(color>>24),ox,oy,step.slot,order[step.slot],basisIndices,true));jobs=new List<NativeCompositionRtJob>();
                    }
                    continue;
                }
                if(layer.alpha>0)
                {
                    NativeCropTween.Rect(layer,out _,out _,out float width,out float height);
                    if(temporal&&(width==0||height==0))
                    {
                        float alpha=(float)layer.alpha*(layer.cropReference>=0?(float)members[basisIndices[i]].alpha:1);
                        uint zeroColor=(uint)(alpha*255)<<24|0xffffff;
                        bool plain=layer.blend==0||layer.blend==2||layer.blend==3||layer.blend==27;
                        if(plain)
                        {
                            // Original unarmed ingress draws Canvas directly,
                            // captures A, consumes first, but leaves deferred
                            // blend/alpha and G untouched.
                            direct.Add(layer.slot);
                            Add(NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Alpha,i,-1,0,zeroColor,pass.first);
                            pass.first=false;
                        }
                        else
                        {
                            Add(NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P2,i,-1,0,zeroColor,true);
                            Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.Group,NativeCompositionRtTarget.Group,i,BlendShaders[layer.blend],7,zeroColor,false);
                        }
                    }
                    else
                    {
                    // Original36520 restores own alpha for ordinary mode2,
                    // but filter1 explicitly multiplies the direct basis again.
                    // The reference may be undrawn or later in this frame.
                    float opacity=(float)layer.alpha;
                    if(layer.filter==1&&layer.cropReference>=0)opacity*=(float)members[basisIndices[i]].alpha;
                    uint color=(uint)(opacity*255)<<24|0xffffff;
                    if(layer.cropReference<0)
                    {
                        Add(NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P2,i,2,7,0xffffffff,true);
                        // Same original32e30 STTR route as the contiguous builder:
                        // top-mask reads the noalpha P2 source into P1 (shader4).
                        Add(layer.nativeTopMask>=0?NativeCompositionRtTarget.P2:NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P1,i,layer.nativeTopMask>=0?4:2,layer.nativeTopMask>=0?0:7,0xffffffff,true);
                        pass.Arm();
                        Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P1,NativeCompositionRtTarget.P3,i,16,13,0xffffffff,true);
                        bool first=pass.first;
                        var decision=pass.SubmitSource(new NativeCompositionDescriptor{shader=-1,fixedBlend=0,color=color,control=layer.cropMargin>0?1:0});
                        Add(NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Group,i,decision.primary.shader,decision.primary.fixedBlend,decision.primary.color,first);
                        if(decision.capture!=null)Add(NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Alpha,i,decision.capture.shader,decision.capture.fixedBlend,decision.capture.color,true);
                        pass.Disarm();
                        NativeCropTween.Rect(layer,out float x,out float y,out float w,out float h);
                        bool full=x==0&&y==0&&w>=1920&&h>=1080;
                        if(layer.cropMargin==0||!full)
                        {
                            bool top=layer.cropMargin==0&&layer.nativeTopMask>=0;
                            Add(top?NativeCompositionRtTarget.P2:layer.cropMargin==0?NativeCompositionRtTarget.Image:NativeCompositionRtTarget.Mask,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P1,i,top?4:0,top?0:4,top?0xffffffff:layer.cropMargin==0?color:0xffffffff,true,!top&&layer.cropMargin==0);
                            Add(NativeCompositionRtTarget.P1,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Alpha,i,-1,4,0xffffffff,true);
                            pass.deferredAlpha=(int)((float)layer.alpha*255);
                        }
                    }
                    else
                    {
                        Add(NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P2,i,0,4,0xffffffff,true);
                        // Original36520 writes the rotated rectangle to P1
                        // before normal/custom blend ingress, even when the
                        // basis itself has no scheduled draw this frame.
                        if(layer.deformRotation!=0)Add(NativeCompositionRtTarget.SolidCrop,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P1,i,-1,0,0xffffffff,true);
                        pass.Arm();bool first=pass.first;
                        if(layer.blend==0||layer.blend==2)
                        {
                            // Original bbb28 clears G before the texture barrier
                            // and auxiliary binding. The renderer's clear-aware
                            // feedback snapshot therefore supplies transparent G.
                            var decision=pass.SubmitFinal(new NativeCompositionDescriptor{shader=0,fixedBlend=0,color=color});
                            Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.Group,NativeCompositionRtTarget.Group,i,decision.primary.shader,decision.primary.fixedBlend,decision.primary.color,first);
                            if(decision.capture!=null)Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P1,NativeCompositionRtTarget.Alpha,i,decision.capture.shader,decision.capture.fixedBlend,decision.capture.color,true);
                        }
                        else
                        {
                            if(layer.deformRotation==0&&(layer.blend==11||layer.blend==17||layer.blend==23))Add(NativeCompositionRtTarget.SolidCrop,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P1,i,-1,4,0xffffffff,true);
                            Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P1,NativeCompositionRtTarget.P3,i,16,13,0xffffffff,true);
                            int shader=BlendShaders[layer.blend];bool custom=shader>=0;
                            var decision=pass.SubmitSource(new NativeCompositionDescriptor{shader=shader,fixedBlend=custom?7:0,color=color});
                            Add(NativeCompositionRtTarget.P3,!first&&custom?NativeCompositionRtTarget.Group:NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Group,i,decision.primary.shader,decision.primary.fixedBlend,decision.primary.color,first);
                            if(decision.capture!=null)Add(NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Alpha,i,decision.capture.shader,decision.capture.fixedBlend,decision.capture.color,true);
                        }
                        pass.Disarm();
                    }
                    }
                }
                if(step.count!=2)continue;
                var finish=pass.FinishGroup();if(finish.Length==0)continue;
                Add(NativeCompositionRtTarget.Group,NativeCompositionRtTarget.Alpha,NativeCompositionRtTarget.P3,i,finish[0].shader,finish[0].fixedBlend,finish[0].color,true);
                Add(NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Canvas,i,finish[1].shader,finish[1].fixedBlend,finish[1].color,false);
                plans.Add(new NativeCompositionRtPlan(members,jobs,(byte)(finish[1].color>>24),ox,oy,step.slot,order[step.slot],basisIndices));jobs=new List<NativeCompositionRtJob>();
            }
            if(plans.Count==0||jobs.Count!=0)return false;
            // Keep every Canvas submission and each final scratch value, so
            // discarding a write never changes retained frame-end cache data.
            // A first follower can capture P1 into A before a later basis
            // replaces A. That discarded capture must not make the entire
            // frame depend on an undefined prior-frame P1 (original queues).
            var live=new HashSet<NativeCompositionRtTarget>{NativeCompositionRtTarget.Canvas,NativeCompositionRtTarget.P1,NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Group,NativeCompositionRtTarget.Alpha};
            var retained=new List<NativeCompositionRtJob>[plans.Count];
            for(int p=plans.Count-1;p>=0;p--)
            {
                var keep=new List<NativeCompositionRtJob>();
                for(int j=plans[p].jobs.Count-1;j>=0;j--)
                {
                    var job=plans[p].jobs[j];if(!live.Contains(job.target))continue;
                    keep.Add(job);if(job.clear)live.Remove(job.target);
                    // bbb28 clears before binding feedback: a same-target read
                    // after that clear never needs the previous target value.
                    if(Scratch(job.source)&&!(job.clear&&job.source==job.target))live.Add(job.source);
                    if(Scratch(job.secondary)&&!(job.clear&&job.secondary==job.target))live.Add(job.secondary);
                }
                keep.Reverse();retained[p]=keep;
            }
            var initialized=new HashSet<NativeCompositionRtTarget>();if(temporal)initialized.Add(NativeCompositionRtTarget.Group);
            var outputs=new List<NativeCompositionRtPlan>();
            for(int p=0;p<plans.Count;p++)
            {
                foreach(var job in retained[p])
                {
                    if(job.clear&&Scratch(job.target))initialized.Add(job.target);
                    if(Scratch(job.source)&&!initialized.Contains(job.source)||Scratch(job.secondary)&&!initialized.Contains(job.secondary))return false;
                    if(Scratch(job.target))initialized.Add(job.target);
                }
                var original=plans[p];var output=new NativeCompositionRtPlan(members,retained[p],original.finalAlpha,ox,oy,original.lastSlot,original.renderOrder,basisIndices,original.independentOutput);output.directSlots=direct.ToArray();outputs.Add(output);
            }
            result=outputs;after=pass.Copy();return true;
        }
    }
}
