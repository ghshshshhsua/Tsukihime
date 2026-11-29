using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    public sealed partial class NativeCompositionRtPlan
    {
        // Ordinary positive axis crops use the same original scratch pipeline
        // as ordinary members inside an interrupted reference span. P1/P2/P3
        // may be reused, but every Canvas submission retains its own snapshot.
        static IReadOnlyList<NativeCompositionRtPlan> WithOrdinary(RuntimeState state,NativeCompositionPlan schedule,Func<string,Media> info,Func<int,NativeFilter> filter,IEnumerable<NativeCompositionRtPlan> accepted)
        {
            var result=accepted.ToList();var covered=new HashSet<int>(result.SelectMany(p=>p.members).Select(l=>l.slot));
            var layers=state.stageCommitted?state.visibleLayers:state.layers;
            var order=schedule.steps.Select((s,i)=>new{s.slot,i}).ToDictionary(p=>p.slot,p=>p.i);
            foreach(var step in schedule.steps)
            {
                if(step.count!=0||!step.draw||covered.Contains(step.slot))continue;
                var raw=layers.FirstOrDefault(l=>l.slot==step.slot);if(raw==null||raw.alpha<=0||raw.cropReference>=0)continue;
                var layer=raw.parentSlot<0?raw.Copy():NativeLayerHierarchy.Resolve(raw,layers,info);
                NativeCropTween.Rect(layer,out float x,out float y,out float w,out float h);bool cropped=w>0&&h>0;
                bool wave=HasStra(layer);bool buffered=wave||SupportsBlend(layer.blend)&&BlendShaders[layer.blend]>0;
                // Original36520's unmasked STRA branch still writes shader15 /
                // fixed0 into a temporary image, then applies the script blend.
                // Custom blends copy into full-screen P2 first (4/6 also
                // initialize white/black at the requested opacity). Noalpha
                // ignores alpha, so outside a rotated/scaled
                // source quad it must overwrite Canvas with that cleared black.
                // Other plain unmasked images retain the direct-view route.
                if(!cropped&&(!buffered||w<0||h<0||layer.cropMargin!=0))continue;
                if(!Eligible(layer,info,filter,false)||layer.cropMode!=0||cropped&&layer.rotation!=0||layer.deformRotation!=0||layer.filter==1||layer.brightness!=1||layer.contrast!=1||layer.red!=1||layer.green!=1||layer.blue!=1||layer.nativeTopMask>=0||(layer.nativeNoise!=null&&layer.nativeNoise.mode!=0))continue;
                NativeShake.CropOffset(layers,raw,out float ox,out float oy);
                NativeGlobalShake.CropOffset(state.globalShake,info(layer.asset),cropped,out float gx,out float gy);ox+=gx;oy+=gy;
                if(!Finite(ox)||!Finite(oy)||cropped&&(x+ox>=1920||y+oy>=1080||x+ox+w<=0||y+oy+h<=0))continue;
                uint color=(uint)((float)layer.alpha*255)<<24|0xffffff;int shader=BlendShaders[layer.blend];
                var jobs=cropped?new List<NativeCompositionRtJob>{
                    new NativeCompositionRtJob(NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P2,0,wave?15:0,wave?0:4,0xffffffff,true),
                    new NativeCompositionRtJob(NativeCompositionRtTarget.Mask,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P1,0,-1,0,0xffffffff,true),
                    new NativeCompositionRtJob(NativeCompositionRtTarget.P2,NativeCompositionRtTarget.P1,NativeCompositionRtTarget.P3,0,16,13,0xffffffff,true),
                    new NativeCompositionRtJob(NativeCompositionRtTarget.P3,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Canvas,0,shader,shader>=0&&shader!=0?7:0,color,false)}:
                    new List<NativeCompositionRtJob>{
                    new NativeCompositionRtJob(NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,wave?NativeCompositionRtTarget.P3:NativeCompositionRtTarget.P2,0,wave?15:0,wave?0:4,0xffffffff,true),
                    new NativeCompositionRtJob(wave?NativeCompositionRtTarget.P3:NativeCompositionRtTarget.P2,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Canvas,0,shader,shader>=0&&shader!=0?7:0,color,false)};
                if(!cropped&&!wave&&(layer.blend==4||layer.blend==6))
                {
                    uint fill=layer.blend==4?color:color&0xff000000;
                    jobs[0]=new NativeCompositionRtJob(NativeCompositionRtTarget.Image,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P2,0,0,4,0xffffffff,false);
                    jobs.Insert(0,new NativeCompositionRtJob(NativeCompositionRtTarget.Solid,NativeCompositionRtTarget.Image,NativeCompositionRtTarget.P2,0,-1,0,fill,true));
                }
                result.Add(new NativeCompositionRtPlan(new[]{layer},jobs,(byte)(color>>24),new[]{ox},new[]{oy},layer.slot,order[layer.slot],new[]{0},true));
            }
            return result.OrderBy(p=>order[p.lastSlot]).ToArray();
        }
    }
}
