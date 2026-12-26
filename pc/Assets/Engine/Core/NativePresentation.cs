using System;
using System.Linq;
using System.Globalization;
namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        static uint ParseColor(string value)=>value.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?uint.Parse(value.Substring(2),NumberStyles.HexNumber,CultureInfo.InvariantCulture):uint.Parse(value,CultureInfo.InvariantCulture);
        static float Property(Layer l,int p)
        {
            switch(p){case 3:return (float)l.x;case 4:return (float)l.y;case 5:return (float)l.alpha;case 6:return l.centerX;case 7:return l.centerY;case 8:return (float)l.rotation;case 9:return (float)l.scaleX;case 10:return (float)l.scaleY;case 11:return l.cropX;case 12:return l.cropY;case 13:return l.cropWidth;case 14:return l.cropHeight;case 15:return l.cropMode;case 16:return l.cropMargin;case 17:return l.blend;case 18:return l.filter;case 19:return (float)l.red;case 20:return (float)l.green;case 21:return (float)l.blue;case 22:return l.gridX;case 23:return l.gridY;case 24:return (float)l.brightness;case 25:return (float)l.contrast;case 27:return l.priority;default:return 0;}
        }
        static void Property(Layer l,int p,float value)
        {
            switch(p){case 3:l.x=value;break;case 4:l.y=value;break;case 5:l.alpha=Math.Max(0,Math.Min(1,value));break;case 6:l.centerX=value;break;case 7:l.centerY=value;break;case 8:l.rotation=value;break;case 9:l.scaleX=value;break;case 10:l.scaleY=value;break;case 11:l.cropX=(short)(int)value;break;case 12:l.cropY=(short)(int)value;break;case 13:l.cropWidth=(short)((int)value&~1);break;case 14:l.cropHeight=(short)((int)value&~1);break;case 15:l.cropMode=Math.Max(0,(int)value);break;case 16:l.cropMargin=Math.Max(0,(int)value);break;case 17:l.blend=(int)value;break;case 18:l.filter=(int)value;break;case 19:l.red=value;break;case 20:l.green=value;break;case 21:l.blue=value;break;case 22:l.gridX=(int)value;break;case 23:l.gridY=(int)value;break;case 24:l.brightness=value;break;case 25:l.contrast=value;break;case 27:if(value!=0&&l.priority!=0)l.priority=(int)value;break;}
        }
        static float Target(Layer l,int property)=>l.tweens.Find(t=>t.property==property)?.target??Property(l,property);
        void Tween(Layer layer,int property,float start,float target,int milliseconds,int curve)
        {
            int frames=(int)((long)milliseconds*60/1000);layer.tweens.RemoveAll(t=>t.property==property);
            CaptureTweenTarget(layer,property,start,target,frames);
            // Saved stage stores destinations; interpolation belongs only to
            // the permanent live record (637a0/62b20/62d20).
            Property(layer,property,target);
            var live=NativeLiveLayer(layer.slot);if(live!=null){live.tweens.RemoveAll(t=>t.property==property);if(frames>0)live.tweens.Add(new NativeTween{property=property,frames=frames,start=start,target=target,curve=curve});Property(live,property,frames>0?start:target);}
            if(live!=null)CaptureTweenTarget(live,property,start,target,frames);
        }
        public bool Tick(int frames=1,bool tickAudio=true)
        {
            bool changed=false;
            if(tickAudio)TickNativeAudioDisplay(frames,0);
            for(int f=0;f<frames;f++)
            {
                  changed|=TickNativeMessageShake(1);
                changed|=TickNativeShake();
                changed|=NativeGlobalShake.Tick(State.globalShake);
                //3c970 advances live records only.97b80 mirrors sampled targets
                //and clock into saved stage; it never independently ticks it.
                foreach(var l in NativeLiveLayers())
                {
                    changed|=TickIndependentCrop(l);
                    changed|=l.tweens.Count>0;
                    TickTweens(l);
                    if(l.animation<=0||l.animationPaused)continue;
                    var animation=ResolveAnimation(l.animation);
                    // Keep the final sample and its clock for saves and FADS.
                    // Crossing the endpoint still dirties the stage once.
                    if(animation==null||AnimationFinished(animation,l.animationFrame))continue;
                    changed=true;
                    var previous=l.Copy();
                    l.animationFrame++;
                    SampleAnimation(l,true);
                    var pending=State.layers.Find(x=>x.slot==l.slot);
                    if(pending!=null)MirrorNativeOrdinaryAnimation(pending,l,previous,false);
                }
            }
            return changed;
        }
        static bool AnimationFinished(NativeAnimationData animation,int frame)=>
            animation.loopStart==0&&frame*50f/3f>=animation.duration;
        static void TickTweens(Layer l)
        {
            foreach(var t in l.tweens)
            {
                t.frame++;float ratio;
                ratio=1-Math.Max(0,(4096+(-4096/t.frames)*t.frame)/4096f);
                Property(l,t.property,NativeAnimation.Ease(ratio,t.start,t.target-t.start,1,t.curve));
            }
            l.tweens.RemoveAll(t=>4096+(-4096/t.frames)*t.frame<=0);
        }
        // Original 0x97b80 gates properties with the 64-bit mask from 0x99960.
        static long AnimationMask(int p)
        {
            switch(p){case 3:return 0x40880;case 4:return 0x5100000;case 5:return 0x4000;case 6:return 0x10002;case 7:return 0x20004;case 8:return 0x88000;case 9:return 0x80200000;case 10:return 0x100400000;case 11:case 13:return 0x10000080;case 12:case 14:return 0x4000400;case 15:return 0x10;case 16:return 0x20;case 17:return 0x2000000;case 18:return 0x200;case 19:case 20:case 21:return 0x200000000;case 22:return 0x20000000;case 23:return 0x40000000;case 24:return 0x40;case 25:return 0x100;case 27:return 1;default:return 0;}
        }
        // 0x97b80 changes named resources, then updates centers before the center tracks.
        void SetGrid(Layer layer,int x,int y,bool resetCenter=false)
        {
            if(string.IsNullOrEmpty(layer.asset)||!imageInfo.TryGetValue(layer.asset,out var oldImage))return;
            string basis=string.IsNullOrEmpty(oldImage.variantBase)?oldImage.key:oldImage.variantBase;
            x=x<0?layer.gridX:x%100;y=y<0?layer.gridY:y%100;
            string key=x==0&&y==0?basis:basis+"_"+x.ToString("D2",CultureInfo.InvariantCulture)+"_"+y.ToString("D2",CultureInfo.InvariantCulture);
            if(!imageInfo.TryGetValue(key,out var image))return;
            if(layer.asset!=key)
            {
                layer.centerX=resetCenter?image.centerX:layer.centerX+image.centerX-oldImage.centerX;
                layer.centerY=resetCenter?image.centerY:layer.centerY+image.centerY-oldImage.centerY;
                layer.asset=key;
            }
            layer.gridX=x;layer.gridY=y;
        }
        static bool ActiveTrack(NativeAnimationData animation,int p)=>
            (animation.propertyMask&AnimationMask(p))!=0&&animation.keys.Any(k=>k.values[p]!=-32766&&k.values[p]!=-32767&&k.values[p]!=-100000&&k.values[p]!=-100001);
        float SampleProperty(Layer layer,NativeAnimationData animation,float time,int p)
        {
            float value=Property(layer,p);if(p==5||p>=19&&p<=21)value*=255;else if(p==8)value*=100;else if(p==9||p==10)value*=1000;else if(p==6)value*=2;else if(p==7)value*=1.5f;else if(p==24||p==25)value=0;
            value=NativeAnimation.Sample(animation,time,CaptureAnimationBasis(layer,p,value),p);
            CaptureAnimationSample(layer,p,value);
            if(!NativeScriptScanning&&(p==9||p==10))return NativeRawAnimationSample.FromScale(value).Effective;
            if(p==5||p>=19&&p<=21)value/=255;else if(p==8)value=(int)value/100f;else if(p==9||p==10)value/=1000;else if(p==6)value=((value*1.875f)/.46875f)*.33333334f;else if(p==7)value=(((value*1.875f*576)/272)*362)/1080;else if(p==24)value=value/255+1;else if(p==25)value=value*.01f+1;
            return value;
        }
        NativeAnimationData ResolveAnimation(int id)
        {
            var captured=State.animationOverrides.Find(a=>a.id==id);
            return captured??(animations.TryGetValue(id,out var source)?source:null);
        }
        // Original SGMA 0x9a270 captures the displayed record, not pending edits.
        // Core x/y already use script/key coordinates; native live x/y are x/2 and y*2/3.
        bool CaptureAnimationKey(int slot,int id,int row)
        {
            var source=ResolveAnimation(id);if(source==null||row<0||row>=source.keys.Length)return false;
            var live=NativeLiveLayer(slot);if(live==null)return false;
            var captured=State.animationOverrides.Find(a=>a.id==id);
            if(captured==null)
            {
                captured=new NativeAnimationData{id=source.id,duration=source.duration,loopStart=source.loopStart,propertyMask=source.propertyMask,keys=source.keys.Select(k=>new NativeKeyframe{values=(int[])k.values.Clone()}).ToArray()};
                State.animationOverrides.Add(captured);
            }
            var values=captured.keys[row].values;
            values[3]=(short)(int)((((float)live.x*640f)/1280f*1280f)/640f);
            values[4]=(short)(int)((((float)live.y*480f)/720f*720f)/480f);
            values[5]=(short)(int)((float)live.alpha*255f);values[8]=(int)((float)live.rotation*100f);
            values[9]=(short)(int)((float)live.scaleX*1000f);values[10]=(short)(int)((float)live.scaleY*1000f);
            if((short)live.cropX!=0){values[11]=(short)live.cropX;values[12]=(short)live.cropY;values[13]=(short)live.cropWidth;values[14]=(short)live.cropHeight;}
            ApplyCapturedRaw(live,values);
            return true;
        }
        void SampleAnimation(Layer layer,bool live=false)
        {
            var animation=ResolveAnimation(layer.animation);if(animation==null)return;
            float time=NativeAnimation.Time(animation,layer.animationFrame);
            PrepareCaptureAnimationSample(layer,animation,time);
            foreach(int p in new[]{3,4,5})if(ActiveTrack(animation,p))Property(layer,p,SampleProperty(layer,animation,time,p));
            int gridX=ActiveTrack(animation,22)?(int)SampleProperty(layer,animation,time,22):layer.gridX;
            int gridY=ActiveTrack(animation,23)?(int)SampleProperty(layer,animation,time,23):layer.gridY;
            SetGrid(layer,gridX,gridY,live&&time>0);
            foreach(int p in new[]{6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,24,25,27})
                if((NativeScriptScanning||p<11||p>14)&&ActiveTrack(animation,p))Property(layer,p,SampleProperty(layer,animation,time,p));
            SampleNativeNoiseAnimation(layer,animation,time,live);
            if(live&&!NativeScriptScanning)SampleOrdinaryNativeCrop(layer,animation,time);
        }
    }
}
