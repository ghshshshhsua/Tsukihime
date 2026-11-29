using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        RuntimeEvent ConfigureNativeStra(Command c)
        {
            int slot=(int)N(c,0);if((uint)(slot+1)>40)return RuntimeEvent.Of(EventKind.Continue,c);
            int mode=(short)(int)N(c,1),milliseconds=(short)(int)N(c,2);
            int first=slot<0?0:slot,last=slot<0?40:slot+1;
            for(int i=first;i<last;i++)
            {
                GetLayer(i).nativeStraMode=mode;
                var live=State.visibleLayers.Find(l=>l.slot==i);
                if(live==null)continue;
                bool loaded=!string.IsNullOrEmpty(live.asset)&&imageInfo.TryGetValue(live.asset,out var image)&&image.nativeIndex>0;
                if(live.nativeStra==null)live.nativeStra=new NativeStraState();
                NativeStra.ConfigureLive(live.nativeStra,mode,milliseconds,loaded);
            }
            return RuntimeEvent.Of(EventKind.Stage,c);
        }
        void InitializeNativeStra(Command c,Layer target)
        {
            int? inherited=null;
            if(A(c,18)!=""){int slot=(int)N(c,18);if((uint)slot<40)inherited=State.layers.Find(l=>l.slot==slot)?.nativeStraMode??0;}
            target.nativeStraMode=NativeStra.ImagePendingMode(target.nativeStraMode,inherited);
            target.nativeStra=null; // SCH2 must not clone a source display phase.
            target.nativeTopMask=-1;target.nativeNoise=null;
            var noiseLive=NativeLiveLayer(target.slot);if(noiseLive?.nativeNoise!=null){noiseLive.nativeNoise.mode=noiseLive.nativeNoise.clock=0;noiseLive.nativeNoiseMode=0;}
            NativeStra.ResetLive(State.visibleLayers.Find(l=>l.slot==target.slot)?.nativeStra);
        }
        List<Layer> CommitNativeStraLayers()
        {
            var result=State.layers.Select(pending=>
            {
                var previous=NativeLiveLayer(pending.slot);var live=pending.Copy();
                //5d3a0/3c970 rebuild targets but retain existing live position,
                //alpha and rotation interpolators.31f30(duration0) resets scale.
                live.tweens=previous==null?new List<NativeTween>():previous.tweens.Where(t=>t.property==3||t.property==4||t.property==5||t.property==8).Select(t=>new NativeTween{property=t.property,frames=t.frames,frame=t.frame,curve=t.curve,start=t.start,target=t.target}).ToList();
                if(live.nativeCapture!=null)
                {
                    var raw=live.nativeCapture;raw.scaleResidualX=raw.scaleResidualY=0;raw.scaleFromAnimation=false;
                    raw.alphaResidual=previous?.nativeCapture?.alphaResidual??0;raw.rotationResidualCenti=previous?.nativeCapture?.rotationResidualCenti??0;
                }
                live.nativeStra=NativeStra.Commit(pending.nativeStraMode,previous?.nativeStra);
                live.nativeNoise=previous?.nativeNoise?.Copy()??new NativeNoiseState();live.nativeNoise.mode=pending.nativeNoiseMode;live.nativeNoise.clock=pending.nativeNoiseClock;
                if(!NativeScriptScanning&&live.animation>0)
                {
                    //3c970 finishes the accepted record merge with97b80(0).
                    //Zero delta resamples the saved clock, including the alpha
                    //capture residual; it does not reset animation time to0.
                    var animation=ResolveAnimation(live.animation);var raw=live.nativeCapture;
                    if(animation!=null&&ActiveTrack(animation,5)&&raw!=null&&raw.Has(5)){raw.alpha+=raw.alphaResidual;raw.alphaResidual=0;}
                    var before=live.Copy();SampleAnimation(live,true);MirrorNativeOrdinaryAnimation(pending,live,before,false);
                }
                return live;
            }).ToList();
            RetainNativeUnloadedLayers(result);return result;
        }
        // Call after candidate.Restore. Manual5d950 resets clock before5baf0;
        // direct native history5baf0 does not. Never restore serialized phase.
        public void RestoreNativeStraBookmark(IReadOnlyList<Layer> previousLive,bool resetClock)
        {
            foreach(var live in State.visibleLayers)
            {
                int pendingMode=State.layers.Find(l=>l.slot==live.slot)?.nativeStraMode??0;
                live.nativeStra=NativeStra.RestoreBookmark(pendingMode,previousLive?.FirstOrDefault(l=>l.slot==live.slot)?.nativeStra,resetClock);
                var pending=State.layers.Find(l=>l.slot==live.slot);var previous=previousLive?.FirstOrDefault(l=>l.slot==live.slot)?.nativeNoise;
                live.nativeNoise=previous?.Copy()??new NativeNoiseState();live.nativeNoise.mode=pending?.nativeNoiseMode??0;live.nativeNoise.clock=pending?.nativeNoiseClock??0;live.nativeNoiseMode=live.nativeNoise.mode;
            }
        }
        // Original display clock3c970 is independent of the script/menu gate.
        // Unity invokes this once with elapsed frames0/1/2, not once per frame.
        public bool TickNativeStraDisplay(int frames=1)
        {
            bool changed=TickNativeStoryEffectsDisplay(frames);foreach(var live in State.visibleLayers)changed|=NativeStra.Tick(live.nativeStra,frames);return changed;
        }
    }
}
