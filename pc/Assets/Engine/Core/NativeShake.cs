using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
    [Serializable] public sealed class NativeShakeState
    {
        public int mode,delay,duration,ampX,ampY,interval,fadeIn,fadeOut,follow,elapsed,phase;
        public int decay,burst,periodMin,periodMax,multiplier,periodX,periodY,phaseY,chosenAmpX,chosenAmpY,signX,signY;
        public float x,y;
        public NativeShakeState Copy()=>(NativeShakeState)MemberwiseClone();
    }
    // Mode 1 mirrors original 0x63520 / 0x3c970. Random inputs are a separate boundary.
    public static partial class NativeShake
    {
        static int Short(int value)=>(short)value;
        public static NativeShakeState Configure(int ampX,int ampY,int milliseconds,int duration,int delay,int follow,int fadeIn)
        {
            int interval=2;
            if(milliseconds<0)interval=1;
            else if(unchecked((uint)(milliseconds*3+49))>98)interval=unchecked(milliseconds*3)/50+1;
            int fade=unchecked(fadeIn*3),end=duration>=0&&fade<50?unchecked(duration*3)/50:0;
            return new NativeShakeState{mode=1,ampX=Short(ampX),ampY=Short(ampY),interval=Short(interval),duration=duration<0?-1:Short(unchecked(duration*3)/50),delay=Short(unchecked(delay*3)/50),fadeIn=Short(fade/50),fadeOut=Short(end),follow=Short(follow)};
        }
        static bool TickPosition(IList<Layer> layers,Layer layer,Func<float> random)
        {
            var s=layer.shakePosition;if(s==null||s.mode==0)return false;
            if(s.delay>0){s.delay=Math.Max(0,s.delay-1);return true;}
            if(s.duration==0)return false;
            s.elapsed=Math.Min(30000,s.elapsed+1);
            if(s.duration>0&&s.elapsed>s.duration){layer.shakePosition=new NativeShakeState();return true;}
            int nextPhase=s.phase+1;s.phase=Short(nextPhase);
            if(nextPhase>s.interval)
            {
                s.phase=0;
                if(layer.slot<2||s.follow==0)
                {
                    float x=s.ampX,y=s.ampY,elapsed=s.elapsed;
                    if(s.fadeIn>elapsed){float ratio=elapsed/s.fadeIn;x*=ratio;y*=ratio;}
                    else if(s.duration>0&&s.duration-s.fadeOut<elapsed){float ratio=1-(elapsed-(s.duration-s.fadeOut))/s.fadeOut;x*=ratio;y*=ratio;}
                    s.x=x*random();s.y=y*random();
                }
                else
                {
                    s.x=s.y=0;
                    // Native live slot 1 overrides slot 0 when both backgrounds are visible.
                    foreach(int slot in new[]{0,1}){var root=layers.FirstOrDefault(l=>l.slot==slot&&l.priority>0);if(root!=null){s.x=root.shakePosition?.x??0;s.y=root.shakePosition?.y??0;}}
                }
            }
            return true;
        }
        static Layer Slot(IList<Layer> layers,int slot)=>(uint)slot<40?layers.FirstOrDefault(l=>l.slot==slot):null;
        static NativeShakeState Channel(Layer layer,int index)=>index==0?layer.shakePosition:layer.shakeOther;
        public static void ImageOffset(IList<Layer> layers,Layer layer,out float x,out float y)
        {
            x=y=0;
            for(int channel=0;channel<2;channel++)
            {
                var own=Channel(layer,channel);if(own==null||own.mode==0)continue;
                float dx=own.x,dy=own.y;
                if(own.mode==1)
                {
                    if(layer.parentSlot<0)
                    {
                        var reference=Slot(layers,layer.cropReference);var shake=reference==null?null:Channel(reference,channel);
                        if(shake!=null&&shake.mode!=0)
                        {
                            dx=dy=0;
                            if(reference.cropX==0&&reference.cropY==0&&reference.cropWidth==0&&reference.cropHeight==0){dx=shake.x;dy=shake.y;}
                        }
                    }
                    else
                    {
                        var seen=new HashSet<int>();var parent=Slot(layers,layer.parentSlot);
                        while(parent!=null&&seen.Add(parent.slot))
                        {
                            var shake=Channel(parent,channel);if(shake!=null&&shake.mode!=0){dx=shake.x;dy=shake.y;}
                            parent=Slot(layers,parent.parentSlot);
                        }
                    }
                }
                // Original 0x34440 adds /3 in the 960 x 544 image viewport.
                x+=(dx/3)*2;y+=(dy/3)*(1080f/544);
            }
        }
        // Original37f50 adds the direct reference's full32050 coordinate before
        // calling34440. ImageOffset below/above covers34440's own shake only.
        public static void ReferenceImageOffset(IList<Layer> layers,Layer layer,NativeGlobalShakeState global,Func<string,Media> info,out float x,out float y)
        {
            x=y=0;if(layer.cropIndependent||layer.cropReference<0)return;
            var basis=Slot(layers,layer.cropReference);if(basis==null)return;
            NativeCropTween.Rect(basis,out x,out y,out _,out _);
            CropOffset(layers,basis,out float shakeX,out float shakeY);
            bool nonzero=basis.cropX!=0||basis.cropY!=0||basis.cropWidth!=0||basis.cropHeight!=0;
            NativeGlobalShake.CropOffset(global,info?.Invoke(basis.asset??""),nonzero,out float globalX,out float globalY);
            x+=shakeX+globalX;y+=shakeY+globalY;
        }
        public static void CropOffset(IList<Layer> layers,Layer layer,out float x,out float y)
        {
            // 0x32050 chooses the highest parent even if it has no shake. A direct
            // crop-reference branch chooses that record without walking its parent.
            var root=layer;
            if(layer.parentSlot<0){var reference=Slot(layers,layer.cropReference);if(reference!=null)root=reference;}
            else
            {
                var seen=new HashSet<int>();var parent=Slot(layers,layer.parentSlot);
                while(parent!=null&&seen.Add(parent.slot)){root=parent;parent=Slot(layers,parent.parentSlot);}
            }
            float dx=0,dy=0;
            for(int channel=0;channel<2;channel++){var shake=Channel(root,channel);if(shake!=null&&shake.mode!=0){dx+=shake.x;dy+=shake.y;}}
            x=(dx*3)/3;y=(dy*2.4107144f)/3;
        }
    }
    public sealed partial class StoryMachine
    {
        // Test injection controls only the random-input boundary, never the native arithmetic.
        public Func<float> NativeShakeRandomSource {get;set;}
        public bool NativeShakeSkipping {get;set;}
        float NextNativeShakeRandom()
        {
            if(NativeShakeRandomSource!=null)return NativeShakeRandomSource();
            // JsonUtility may restore a missing/null reference as an empty object.
            // Only initialized TinyMT state supersedes the legacy save stream.
            if(State.nativeShakeTinyMt==null||!State.nativeShakeTinyMt.initialized)
            {
                if(State.nativeShakeRandomState!=0)
                {
                    uint n=State.nativeShakeRandomState;n^=n<<13;n^=n>>17;n^=n<<5;State.nativeShakeRandomState=n;
                    return (n&0x7fffffff)*(2f/2147483647f)-1;
                }
                State.nativeShakeTinyMt=NativeTinyMtRandom.Create(0x6d2b79f5);
            }
            return NativeTinyMtRandom.NextSigned(State.nativeShakeTinyMt);
        }
        void ConfigureNativeShake(Command c)
        {
            int slot=(int)N(c,0);if(slot>=40)return;
            int duration=(int)N(c,4,-1);if(duration>=0&&NativeShakeSkipping)return;
            var value=NativeShake.Configure((int)N(c,1,15),(int)N(c,2,15),(int)N(c,3,0),duration,(int)N(c,5),(int)N(c,6),(int)N(c,7));
            foreach(var layers in new[]{State.layers,State.visibleLayers})foreach(var l in layers.Where(l=>slot<0?!string.IsNullOrEmpty(l.asset):l.slot==slot))l.shakePosition=value.Copy();
        }
        void StopNativeShake(Command c,int mode)
        {
            int slot=(int)N(c,0);if(slot>=40)return;
            foreach(var l in State.layers.Concat(State.visibleLayers).Where(l=>slot<0||l.slot==slot))
            {if(mode==1)l.shakePosition=new NativeShakeState();else l.shakeOther=new NativeShakeState();}
        }
        bool TickNativeShake()
        {
            bool changed=false;
            // Actual native clock is live-only. Keep pending state synchronized for future commits.
            foreach(var l in State.visibleLayers.OrderBy(l=>l.slot))changed|=NativeShake.Tick(State.visibleLayers,l,NextNativeShakeRandom,NextNativeShakeInteger,NextNativeStdRand);
            foreach(var l in State.layers){var live=State.visibleLayers.FirstOrDefault(v=>v.slot==l.slot);if(live!=null){if(l.shakePosition!=null&&l.shakePosition.mode!=0)l.shakePosition=live.shakePosition?.Copy();if(l.shakeOther!=null&&l.shakeOther.mode!=0)l.shakeOther=live.shakeOther?.Copy();}}
            return changed;
        }
    }
}



