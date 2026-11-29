using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    // Raw display fields used by 0x3bba0. Present is live+0xc, Suppressed is
    // live+0x20; neither is inferred from alpha, resource names or filters.
    public sealed class NativeCompositionRecord
    {
        public int slot,priority,reference=-1;
        public bool present=true,suppressed;
    }
    public sealed class NativeCompositionStep
    {
        public readonly int slot,reference,count;
        public readonly bool draw;
        internal NativeCompositionStep(int slot,int reference,int count,bool draw)
        {this.slot=slot;this.reference=reference;this.count=count;this.draw=draw;}
    }
    public sealed class NativeCompositionPlan
    {
        public readonly IReadOnlyList<int> orderedSlots,effectiveReferences;
        public readonly IReadOnlyList<NativeCompositionStep> steps;
        NativeCompositionPlan(int[] order,int[] references,List<NativeCompositionStep> steps)
        {orderedSlots=Array.AsReadOnly(order);effectiveReferences=Array.AsReadOnly(references);this.steps=steps.AsReadOnly();}
        // Reference promotion is one source-slot-order pass, not ancestor/root
        // resolution. Missing or suppressed records still affect group boundaries.
        // Native 32290 clamps invalid resource ids; 3c970 sets live+0xc from
        // the committed id sign and clears live+0x20 when the transition ends.
        // During transitions the original per-record type table is not represented
        // by Layer, so callers must keep their previous renderer path.
        public static bool ResourceIsPresent(int nativeResourceId)=>nativeResourceId>=0&&nativeResourceId<23000;
        public static bool TryBuildStableLayers(IReadOnlyList<Layer> layers,Func<string,Media> info,bool transitionComplete,out NativeCompositionPlan plan)
        {
            plan=null;if(!transitionComplete||layers==null||info==null)return false;
            var records=new List<NativeCompositionRecord>();var seen=new HashSet<int>();
            foreach(var layer in layers)
            {
                if(layer==null||(uint)layer.slot>=40||!seen.Add(layer.slot)||layer.cropReference < -1||layer.cropReference>=40||layer.priority==int.MaxValue)return false;
                bool present=false;
                if(!string.IsNullOrEmpty(layer.asset))
                {
                    var media=info(layer.asset);
                    if(media==null||media.kind!="image"||!ResourceIsPresent(media.nativeIndex))return false;
                    present=true;
                }
                records.Add(new NativeCompositionRecord{slot=layer.slot,priority=layer.priority,reference=layer.cropReference,present=present,suppressed=false});
            }
            plan=Build(records);return true;
        }
        public static NativeCompositionPlan Build(IEnumerable<NativeCompositionRecord> records)
        {
            if(records==null)throw new ArgumentNullException(nameof(records));
            var bySlot=new NativeCompositionRecord[40];
            foreach(var input in records)
            {
                if(input==null||(uint)input.slot>=40)throw new ArgumentException("Composition slot must be 0..39");
                if(input.reference < -1||input.reference>=40)throw new ArgumentException("Composition reference must be -1 or 0..39");
                if(input.priority==int.MaxValue)throw new ArgumentException("Composition priority overlaps the native consumed-slot sentinel");
                if(bySlot[input.slot]!=null)throw new ArgumentException("Duplicate composition slot");
                bySlot[input.slot]=new NativeCompositionRecord{slot=input.slot,priority=input.priority,reference=input.reference,present=input.present,suppressed=input.suppressed};
            }
            var references=new int[40];var priorities=new int[40];
            for(int slot=0;slot<40;slot++)
            {
                var record=bySlot[slot]??new NativeCompositionRecord{slot=slot,present=false};bySlot[slot]=record;
                references[slot]=record.priority==0||!record.present?-1:record.reference;
                priorities[slot]=record.priority==0||!record.present?0:record.priority;
            }
            for(int slot=0;slot<40;slot++)if(references[slot]>=0&&references[references[slot]]==-1)references[references[slot]]=references[slot];
            var order=Enumerable.Range(0,40).OrderBy(slot=>priorities[slot]).ThenBy(slot=>slot).ToArray();
            var steps=new List<NativeCompositionStep>();
            for(int index=0;index<40;index++)
            {
                int slot=order[index];var record=bySlot[slot];if(record.priority<=0)continue;
                int reference=references[slot],next=index<39?references[order[index+1]]:-1;
                int count=reference==-1?0:next==reference&&next>=0?1:2;
                steps.Add(new NativeCompositionStep(slot,reference,count,record.present&&!record.suppressed));
            }
            return new NativeCompositionPlan(order,references,steps);
        }
    }
    public struct NativeCompositionDescriptor
    {
        public int shader,fixedBlend,control,textureTarget;
        public uint color;
    }
    public sealed class NativeCompositionSubmission
    {
        public readonly int shader,fixedBlend;
        public readonly uint color;
        internal NativeCompositionSubmission(int shader,int fixedBlend,uint color){this.shader=shader;this.fixedBlend=fixedBlend;this.color=color;}
    }
    public sealed class NativeCompositionDecision
    {
        public readonly NativeCompositionSubmission primary,capture;
        internal NativeCompositionDecision(NativeCompositionSubmission primary,NativeCompositionSubmission capture){this.primary=primary;this.capture=capture;}
    }
    // Pure state/descriptor decisions from a2ba0/a2bf0/a2c20 and a4bc0/a6570.
    // RT allocation, sampler routing, transforms and rasterization remain separate.
    [Serializable] public sealed class NativeCompositionPassState
    {
        public int count,deferredFixed,deferredShader,deferredAlpha;
        public bool first,armed;
        public NativeCompositionPassState Copy()=>(NativeCompositionPassState)MemberwiseClone();
        public void SetCount(int value){int previous=count;count=value;if(value==1&&previous==0)first=true;}
        public void Arm(){if(count>0)armed=true;}
        public void Disarm(){armed=false;}
        NativeCompositionSubmission ConsumeFirst(NativeCompositionDescriptor request,bool source)
        {
            if(count<=0||!armed)return null;
            bool capture=first;
            if(capture){deferredFixed=request.fixedBlend;deferredShader=request.shader;deferredAlpha=(int)(request.color>>24);}
            first=false;
            return capture?source?new NativeCompositionSubmission(-1,0,0xffffffff):new NativeCompositionSubmission(16,13,request.color|0xff000000):null;
        }
        // 0x37ea0 invokes a2c30 after the actual layer pipeline. A scheduled
        // count=2 alone is insufficient: suppressed/alpha-culled layers may
        // never reach that pipeline boundary, so callers finish explicitly.
        public NativeCompositionSubmission[] FinishGroup()
        {
            if(count!=2||first)return Array.Empty<NativeCompositionSubmission>();
            count=0;
            return new[]{new NativeCompositionSubmission(16,13,0xffffffff),
                new NativeCompositionSubmission(deferredShader,deferredFixed,(uint)deferredAlpha<<24|0xffffff)};
        }
        public NativeCompositionDecision SubmitSource(NativeCompositionDescriptor request)
        {
            int shader=request.shader,fixedBlend=request.fixedBlend;uint color=request.color;
            if(count>0&&armed&&first){shader=request.control>0?2:-1;fixedBlend=request.control>0?7:0;color|=0xff000000;}
            var capture=ConsumeFirst(request,true);
            return new NativeCompositionDecision(new NativeCompositionSubmission(shader,fixedBlend,color),capture);
        }
        public NativeCompositionDecision SubmitFinal(NativeCompositionDescriptor request)
        {
            int shader=16,fixedBlend=request.fixedBlend;uint color=request.color;
            if(count>0&&armed&&request.textureTarget==0)
            {
                shader=request.fixedBlend==0?45:request.shader;fixedBlend=request.fixedBlend==0?7:request.fixedBlend;
                uint alpha=first?255u:deferredAlpha==0?0u:Math.Min(255u,((request.color>>24)*255u)/(uint)deferredAlpha);
                color=alpha<<24|0xffffff;
            }
            var capture=ConsumeFirst(request,false);
            return new NativeCompositionDecision(new NativeCompositionSubmission(shader,fixedBlend,color),capture);
        }
    }
}
