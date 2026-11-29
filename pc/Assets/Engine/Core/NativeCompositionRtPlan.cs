using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    public enum NativeCompositionRtTarget { Image, P1, P2, P3, Group, Alpha, Canvas, Border, Mask, SolidCrop, Noise, Solid }
    public sealed class NativeCompositionRtJob
    {
        public readonly NativeCompositionRtTarget source,secondary,target;
        public readonly int member,shader,fixedBlend;
        public readonly uint color;
        public readonly bool clear,basisAlphaStore;
        internal NativeCompositionRtJob(NativeCompositionRtTarget source,NativeCompositionRtTarget secondary,NativeCompositionRtTarget target,int member,int shader,int fixedBlend,uint color,bool clear,bool basisAlphaStore=false)
        {this.basisAlphaStore=basisAlphaStore;this.source=source;this.secondary=secondary;this.target=target;this.member=member;this.shader=shader;this.fixedBlend=fixedBlend;this.color=color;this.clear=clear;}
    }
    // Positive-crop neutral route, recorded through original36520 and full queues.
    // Count is a phase (1 while collecting,2 at the end), not a member index.
    public sealed partial class NativeCompositionRtPlan
    {
        public readonly int firstSlot,lastSlot;
        public readonly IReadOnlyList<Layer> members;
        public readonly IReadOnlyList<NativeCompositionRtJob> jobs;
        public readonly IReadOnlyList<float> cropOffsetX,cropOffsetY;
        public readonly byte finalAlpha;
        NativeCompositionRtPlan(Layer[] members,List<NativeCompositionRtJob> jobs,byte finalAlpha,float[] cropOffsetX,float[] cropOffsetY)
        {this.members=Array.AsReadOnly(members);this.jobs=jobs.AsReadOnly();firstSlot=members[0].slot;lastSlot=members[members.Length-1].slot;this.finalAlpha=finalAlpha;this.cropOffsetX=Array.AsReadOnly(cropOffsetX);this.cropOffsetY=Array.AsReadOnly(cropOffsetY);}
        static readonly int[] BlendShaders={-1,27,0,-1,38,20,37,29,2,30,26,27,36,38,39,40,34,35,41,32,37,29,31,30,33,28,42,-1};
        public static bool SupportsBlend(int blend)=>blend>=0&&blend<BlendShaders.Length;
        static bool Neutral(NativeFilter filter)
        {
            if(filter==null)return true;if(filter.id!=0||filter.values==null||filter.values.Length!=20)return false;
            for(int i=0;i<20;i++)if(filter.values[i]!=(i==9?0:-9))return false;return true;
        }
        static bool SupportedFilter(NativeFilter filter,int id)
        {
            if(filter==null||filter.id!=id||filter.values==null||filter.values.Length!=20)return false;
            return (id!=0||Neutral(filter))&&filter.values.All(v=>!float.IsNaN(v)&&!float.IsInfinity(v));
        }
        static bool Finite(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value);
        static bool ValidCrop(NativeCropTween tween)=>tween==null||(Finite(tween.remaining)&&Finite(tween.deltaX)&&Finite(tween.deltaY)&&Finite(tween.deltaWidth)&&Finite(tween.deltaHeight));
        static bool SupportedPositionShake(NativeShakeState shake)=>shake==null||shake.mode==0||(shake.mode==1&&Finite(shake.x)&&Finite(shake.y));
        public static bool HasStra(Layer layer)=>(layer.nativeNoise==null||layer.nativeNoise.mode==0)&&layer.nativeStra!=null&&layer.nativeStra.mode>=1&&layer.nativeStra.mode<=557;
        static bool Eligible(Layer l,Func<string,Media> info,Func<int,NativeFilter> filter,bool requirePositiveCrop=true)
        {
            var m=info(l.asset??"");NativeCropTween.Rect(l,out float cropX,out float cropY,out float cropWidth,out float cropHeight);
            return m!=null&&m.kind=="image"&&NativeCompositionPlan.ResourceIsPresent(m.nativeIndex)&&m.logicalWidth>0&&m.logicalHeight>0&&
                l.priority>0&&Finite(l.alpha)&&l.alpha>=0&&l.alpha<=1&&SupportsBlend(l.blend)&&SupportedFilter(filter(l.filter),l.filter)&&
                Finite(l.brightness)&&Finite(l.contrast)&&l.brightness>=0&&l.brightness<2.275&&Finite(l.red)&&Finite(l.green)&&Finite(l.blue)&&l.red>=0&&l.red<=1&&l.green>=0&&l.green<=1&&l.blue>=0&&l.blue<=1&&Finite(l.rotation)&&
                ValidCrop(l.cropTween)&&Finite(cropX)&&Finite(cropY)&&Finite(cropWidth)&&Finite(cropHeight)&&(!requirePositiveCrop||cropWidth>0&&cropHeight>0)&&l.cropMode>=0&&l.cropMode<=7&&l.cropMargin>=0&&
                SupportedPositionShake(l.shakePosition)&&
                Finite(l.scaleX)&&Finite(l.scaleY)&&Finite(l.uniformScale);
        }
        public static IReadOnlyList<NativeCompositionRtPlan> Build(RuntimeState state,NativeCompositionPlan schedule,Func<string,Media> info,Func<int,NativeFilter> filter)
        {
            var result=new List<NativeCompositionRtPlan>();if(state==null||schedule==null||info==null||filter==null)return result;
            if(TryBuildSharedFrame(state,schedule,info,filter,out var shared))return WithOrdinary(state,schedule,info,filter,shared);
            var layers=state.stageCommitted?state.visibleLayers:state.layers;var pending=new List<NativeCompositionStep>();
            foreach(var step in schedule.steps)
            {
                if(step.count==0){pending.Clear();continue;}pending.Add(step);if(step.count!=2)continue;
                var group=pending.ToArray();pending.Clear();if(group.Length<2||group[0].count!=1||group.Any(s=>!s.draw))continue;
                var sourceMembers=group.Select(s=>layers.FirstOrDefault(l=>l.slot==s.slot)).ToArray();if(sourceMembers.Any(l=>l==null))continue;
                var members=sourceMembers.Select(l=>l.parentSlot<0?l.Copy():NativeLayerHierarchy.Resolve(l,layers,info)).ToArray();
                var a=members[0];
                // This establishes the actual 37f50/36520 input relationship,
                // rather than merely forcing count1/2 on unrelated fixture records.
                if(a.cropReference!=-1||group.Any(s=>s.reference!=a.slot)||members.Skip(1).Any(b=>b.cropReference!=a.slot))continue;
                // Original37f50 copies the live basis crop target/edge/angle into
                // each non-independent follower before36520. Its stored values
                // can intentionally be stale; compare the effective draw records.
                foreach(var b in members.Skip(1))if(!b.cropIndependent){b.cropX=a.cropX;b.cropY=a.cropY;b.cropWidth=a.cropWidth;b.cropHeight=a.cropHeight;if(b.alpha>0){b.cropMode=a.cropMode;b.cropMargin=a.cropMargin;}b.deformRotation=a.deformRotation;b.cropTween=a.cropTween?.Copy();}
                // Native36520 mode2 selects the basis rectangle before crop
                // validity matters, including SACL-independent stale zero crops.
                foreach(var b in members.Skip(1)){b.cropX=a.cropX;b.cropY=a.cropY;b.cropWidth=a.cropWidth;b.cropHeight=a.cropHeight;b.cropTween=a.cropTween?.Copy();}
                if(members.Any(l=>!Eligible(l,info,filter)))continue;
                // Mode2 reads the direct basis rectangle even for SACL-independent members.
                // Preserve independent image origin, edge style and angle.
                if(members.Skip(1).Any(b=>b.alpha>0&&(a.cropMode!=b.cropMode||a.cropMargin!=b.cropMargin)))continue;
                // A zero-alpha basis suppresses every direct reference in 37f50.
                // Keep the ordinary transparent views; no group has been armed.
                if(a.alpha<=0)continue;
                // Native jobs quantize the requested alpha to an unsigned byte.
                var pass=new NativeCompositionPassState();var jobs=new List<NativeCompositionRtJob>();
                void Add(NativeCompositionRtTarget src,NativeCompositionRtTarget aux,NativeCompositionRtTarget dst,int member,int shader,int fixedBlend,uint color,bool clear,bool alphaStore=false)
                {
                    // Original362a0 selects shader15/fixed0 for each direct image
                    // ingress, including the post-final alpha store. Scratch RTs
                    // must never receive the UV wave a second time.
                    if(src==NativeCompositionRtTarget.Image&&HasStra(members[member])){shader=15;fixedBlend=0;}
                    jobs.Add(new NativeCompositionRtJob(src,aux,dst,member,shader,fixedBlend,color,clear,alphaStore));
                }
                for(int member=0;member<members.Length;member++)
                {
                    pass.SetCount(member==members.Length-1?2:1);
                    var layer=members[member];if(layer.alpha<=0)continue;
                    uint rgb=((uint)((float)layer.red*255)<<16)|((uint)((float)layer.green*255)<<8)|(uint)((float)layer.blue*255);
                    // Actual37f50 at381f0 selects mode2 for a live referenced
                    // member. Its source copy is default/fixed4, preserving RGBA.
                    if(member>0)
                    {
                        float opacity=(float)layer.alpha*(layer.filter==1?(float)a.alpha:1);
                        if(layer.filter==1)rgb=0xffffff;
                        uint color=(uint)(opacity*255)<<24|rgb;
                        // Original36520 mode2 +35fc0 replaces the source with
                        // NOISE_PARTS, masked by the group's existing P1.
                        if(layer.nativeNoise!=null&&layer.nativeNoise.mode!=0)
                        {
                            // 36520's STNS branch bypasses SubmitFinal's deferred
                            // alpha normalization: caller37f50 already multiplied
                            // the follower by its direct basis before35fc0.
                            uint noiseColor=(uint)((float)layer.alpha*(float)a.alpha*255)<<24|rgb;
                            Add(NativeCompositionRtTarget.Noise,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P2,member,0,4,0xffffffff,true);
                            Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P1,NativeCompositionRtTarget.P3,member,16,13,0xffffffff,true);
                            int noiseShader=BlendShaders[layer.blend];Add(NativeCompositionRtTarget.P3,noiseShader>=0?NativeCompositionRtTarget.Group:NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Group,member,noiseShader,noiseShader>=0?7:0,noiseColor,false);
                            continue;
                        }
                        Add(NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P2,member,0,4,0xffffffff,true);
                        if(layer.deformRotation!=0)Add(NativeCompositionRtTarget.SolidCrop,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P1,member,-1,4,0xffffffff,true);
                        pass.Arm();
                        if(layer.blend==0||layer.blend==2)
                        {
                            var normal=pass.SubmitFinal(new NativeCompositionDescriptor{shader=0,fixedBlend=0,color=color});
                            Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.Group,NativeCompositionRtTarget.Group,member,normal.primary.shader,normal.primary.fixedBlend,normal.primary.color,false);
                        }
                        else
                        {
                            // Mode2's special add/dodge/screen variants replace
                            // P1 with the crop rectangle before the exalpha draw.
                            if(layer.deformRotation==0&&(layer.blend==11||layer.blend==17||layer.blend==23))
                                Add(NativeCompositionRtTarget.SolidCrop,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P1,member,-1,4,0xffffffff,true);
                            Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P1,NativeCompositionRtTarget.P3,member,16,13,0xffffffff,true);
                            int shader=BlendShaders[layer.blend];bool custom=shader>=0;
                            var decision=pass.SubmitSource(new NativeCompositionDescriptor{shader=shader,fixedBlend=custom?7:0,color=color});
                            Add(NativeCompositionRtTarget.P3,custom?NativeCompositionRtTarget.Group:NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Group,member,decision.primary.shader,decision.primary.fixedBlend,decision.primary.color,false);
                        }
                        pass.Disarm();continue;
                    }
                    uint alpha=(uint)((float)layer.alpha*255);
                    if(layer.filter==1)rgb=0xffffff;else if(rgb!=0xffffff)alpha=255;
                    uint basisColor=alpha<<24|rgb;
                    Add(NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P2,member,2,7,0xffffffff,true);
                    Add(layer.nativeTopMask>=0?NativeCompositionRtTarget.P2:NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P1,member,layer.nativeTopMask>=0?4:2,layer.nativeTopMask>=0?0:7,0xffffffff,true);
                    pass.Arm();
                    if(layer.blend==2)
                    {
                        var normal=pass.SubmitFinal(new NativeCompositionDescriptor{shader=0,fixedBlend=0,color=basisColor});
                        Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.Group,NativeCompositionRtTarget.Group,member,normal.primary.shader,normal.primary.fixedBlend,normal.primary.color,true);
                        if(normal.capture!=null)Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P1,NativeCompositionRtTarget.Alpha,member,normal.capture.shader,normal.capture.fixedBlend,normal.capture.color,true);
                    }
                    else
                    {
                        Add(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P1,NativeCompositionRtTarget.P3,member,16,13,0xffffffff,true);
                        int shader=BlendShaders[layer.blend];bool custom=shader>=0;
                        var decision=pass.SubmitSource(new NativeCompositionDescriptor{shader=shader,fixedBlend=custom?7:0,color=basisColor,control=a.cropMargin>0?1:0});
                        Add(NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Group,member,decision.primary.shader,decision.primary.fixedBlend,decision.primary.color,true);
                        if(decision.capture!=null)Add(NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Alpha,member,decision.capture.shader,decision.capture.fixedBlend,decision.capture.color,true);
                    }
                    pass.Disarm();
                    // Post-final32e30 is observable: a74b0 copies P1 to A and
                    // restores deferred opacity. P1 also feeds later mode2 blends.
                    NativeCropTween.Rect(layer,out float cropX,out float cropY,out float cropWidth,out float cropHeight);
                    bool full=cropX==0&&cropY==0&&cropWidth>=1920&&cropHeight>=1080;
                    if(layer.cropMargin==0||!full)
                    {
                        bool top=layer.cropMargin==0&&layer.nativeTopMask>=0;
                        Add(top?NativeCompositionRtTarget.P2:layer.cropMargin==0?NativeCompositionRtTarget.Image:NativeCompositionRtTarget.Mask,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P1,member,top?4:0,top?0:4,top?0xffffffff:layer.cropMargin==0?basisColor:0xffffffff,true,!top&&layer.cropMargin==0);
                        Add(NativeCompositionRtTarget.P1,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Alpha,member,-1,4,0xffffffff,true);
                        pass.deferredAlpha=(int)((float)layer.alpha*255);
                    }
                }
                // Original37ea0 calls34a70 on the last member, while the group
                // is armed, before the G/A finish. Each atlas quad is a separate
                // fixed0 draw so UNORM rounding and additive alpha are retained.
                var last=members[members.Length-1];
                if(last.cropMode>=1&&last.cropMode<=6&&last.cropMargin>=2)
                    Add(NativeCompositionRtTarget.Border,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Group,members.Length-1,-1,0,0xffffffff,false);
                var finish=pass.FinishGroup();if(finish.Length!=2)throw new InvalidOperationException("Native group did not finish");
                Add(NativeCompositionRtTarget.Group,NativeCompositionRtTarget.Alpha,NativeCompositionRtTarget.P3,members.Length-1,finish[0].shader,finish[0].fixedBlend,finish[0].color,true);
                Add(NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Canvas,members.Length-1,finish[1].shader,finish[1].fixedBlend,finish[1].color,false);
                var offsetsX=new float[members.Length];var offsetsY=new float[members.Length];
                for(int i=0;i<members.Length;i++)
                {
                    NativeShake.CropOffset(layers,sourceMembers[i],out offsetsX[i],out offsetsY[i]);
                    var crop=members[i].cropIndependent?members[i]:a;NativeCropTween.Rect(crop,out _,out _,out float width,out float height);
                    NativeGlobalShake.CropOffset(state.globalShake,info(crop.asset),width>0&&height>0,out float globalX,out float globalY);
                    offsetsX[i]+=globalX;offsetsY[i]+=globalY;
                }
                result.Add(new NativeCompositionRtPlan(members,jobs,(byte)(finish[1].color>>24),offsetsX,offsetsY));
            }
            return WithOrdinary(state,schedule,info,filter,result);
        }
    }
}



