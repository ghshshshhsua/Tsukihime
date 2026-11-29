using System;
using System.Linq;
namespace Moonlit.Core
{
    public static class NativeCompositionHistory
    {
        // Proves only that this scheduled draw leaves G and the deferred
        // descriptor untouched. It does not claim that all Canvas/P/A work
        // can be omitted. Own-zero count2 may still finish an earlier group;
        // a styled border can write G even though its image is transparent.
        // a2ba0 sets first on an explicit 0 -> 1 boundary. Own-zero
        // 37f50 calls only 37ea0; positive-own/zero-basis returns without
        // drawing or finishing. Both leave first set, even across adjacent
        // count2 groups. While first remains set, 37ea0 cannot write a
        // styled border or finish G. Prove that whole prefix here; opacity
        // of the tail alone is insufficient, and prior history is unknown.
        static bool FreshEmptySpan(System.Collections.Generic.IReadOnlyList<Layer> layers,NativeCompositionStep tail,NativeCompositionPlan schedule)
        {
            if(schedule==null||tail.count!=2)return false;
            int end=-1;for(int i=0;i<schedule.steps.Count;i++)if(ReferenceEquals(schedule.steps[i],tail)){end=i;break;}
            int boundary=end-1;while(boundary>=0&&schedule.steps[boundary].count!=0)boundary--;
            if(boundary<0||boundary+1>=end||schedule.steps[boundary+1].count!=1)return false;
            for(int i=boundary+1;i<=end;i++)
            {
                var step=schedule.steps[i];if(!step.draw||step.count<1||step.count>2)return false;
                var layer=layers.FirstOrDefault(l=>l.slot==step.slot);
                if(layer==null||layer.parentSlot>=0)return false;
                float alpha=(float)layer.alpha;
                if(float.IsNaN(alpha)||float.IsInfinity(alpha))return false;
                if(alpha<=0)continue;
                if(layer.cropReference<0)return false;
                var basis=layers.FirstOrDefault(l=>l.slot==layer.cropReference);
                if(basis==null||string.IsNullOrEmpty(basis.asset)||basis.parentSlot>=0)return false;
                float basisAlpha=(float)basis.alpha;
                if(float.IsNaN(basisAlpha)||float.IsInfinity(basisAlpha)||basisAlpha>0)return false;
            }
            return true;
        }
        public static bool PreservesGroup(RuntimeState state,NativeCompositionStep step,Func<string,Media> info,NativeCompositionPlan schedule=null)
        {
            if(state==null||step==null||info==null)return false;
            if(!step.draw)return true;
            var layers=state.stageCommitted?state.visibleLayers:state.layers;
            var layer=layers.FirstOrDefault(l=>l.slot==step.slot);if(layer==null)return false;
            float own=(float)layer.alpha;if(float.IsNaN(own)||float.IsInfinity(own))return false;
            if(own<=0)return step.count!=2||layer.cropMode==0||layer.cropMode==7||layer.cropMargin>=0&&layer.cropMargin<2||FreshEmptySpan(layers,step,schedule);
            if(layer.cropReference<0)return false;
            var basis=layers.FirstOrDefault(l=>l.slot==layer.cropReference);
            if(basis==null||string.IsNullOrEmpty(basis.asset))return true;
            float alpha=(float)basis.alpha;if(!float.IsNaN(alpha)&&!float.IsInfinity(alpha)&&alpha<=0)return true;
            var media=info(basis.asset);
            return media!=null&&!NativeCompositionPlan.ResourceIsPresent(media.nativeIndex);
        }
    }
}
