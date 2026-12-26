using System;
using System.Linq;
namespace Moonlit.Core
{
    public sealed partial class StoryMachine
    {
        RuntimeEvent TranslateNativeLayer(Command c)
        {
            int slot=(int)N(c,1);if((uint)slot>=40)throw new ArgumentOutOfRangeException("slot");
            var layer=GetLayer(slot);layer.animation=layer.animationFrame=0;layer.animationPaused=false;
            var live=NativeLiveLayer(slot);if(live!=null){live.animation=live.animationFrame=0;live.animationPaused=false;}
            float x=Target(layer,3),y=Target(layer,4),toX,toY;int duration,curve;
            if((int)N(c,0)==0)
            {
                x=(float)N(c,2,x);y=(float)N(c,3,y);toX=(float)N(c,4,x);toY=(float)N(c,5,y);duration=(int)N(c,6);curve=(short)(int)N(c,7);
            }
            else {toX=x+(float)N(c,2);toY=y+(float)N(c,3);duration=(int)N(c,4);curve=(short)(int)N(c,5);}
            Tween(layer,3,x,toX,duration,curve);Tween(layer,4,y,toY,duration,curve);return RuntimeEvent.Of(EventKind.Stage,c);
        }
        void PauseNativeAnimations(Command c)
        {
            bool pause=(int)N(c,0)==1;
            foreach(var l in State.layers.Concat(NativeLiveLayers()))l.animationPaused=pause;
        }
        RuntimeEvent ConfigureNativeEffectWait(Command c)
        {
            if(State.nativeEffectWaitFlags==null||State.nativeEffectWaitFlags.Length!=40)State.nativeEffectWaitFlags=new int[40];
            int slot=(int)N(c,0),flags=(byte)(int)N(c,1,63);State.nativeEffectWaitMask=0;
            int first=(uint)slot<40?slot:0,last=(uint)slot<40?slot+1:40;
            for(int i=first;i<last;i++){State.nativeEffectWaitFlags[i]=flags;State.nativeEffectWaitMask|=1L<<i;}
            return RuntimeEvent.Of(EventKind.Wait,c);
        }
        internal bool NativeLayerEffectActive(Layer l,int flags)
        {
            if(l==null)return false;
            if((flags&16)!=0&&l.cropTween!=null&&l.cropTween.remaining>0)return true;
            foreach(var tween in l.tweens)
            {
                int bit=tween.property==3||tween.property==4?1:tween.property==8?4:tween.property==5?8:tween.property>=11&&tween.property<=16?16:0;
                if((flags&bit)!=0)return true;
            }
            var a=ResolveAnimation(l.animation);
            return (flags&32)!=0&&a!=null&&!l.animationPaused&&a.loopStart==0&&!AnimationFinished(a,l.animationFrame);
        }
        // Original 0x802c0 clears completed slots; 0x329f0 polls display state.
        public bool NativeEffectWaitActive
        {
            get
            {
                for(int i=0;i<40;i++)if((State.nativeEffectWaitMask&(1L<<i))!=0&&!NativeLayerEffectActive(State.visibleLayers.Find(l=>l.slot==i),State.nativeEffectWaitFlags[i]))State.nativeEffectWaitMask&=~(1L<<i);
                return State.nativeEffectWaitMask!=0;
            }
        }
        public void SkipNativeEffectWait()=>State.nativeEffectWaitMask=0;
    }
}
