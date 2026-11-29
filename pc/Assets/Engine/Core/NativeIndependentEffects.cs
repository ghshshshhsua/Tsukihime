using System;
namespace Moonlit.Core
{
    // STRC 0x630e0 -> 0x32770; interpolation reads 0x31dc0 and uses a float countdown.
    [Serializable] public sealed class NativeCropTween
    {
        public float remaining,step,deltaX,deltaY,deltaWidth,deltaHeight;
        public int curve;
        public NativeCropTween Copy()=>(NativeCropTween)MemberwiseClone();
        public static float Weight(float x,int curve)
        {
            if(x<=0)return 0;
            float y=1-x;
            switch(curve)
            {
                case 1:return .5f-(float)Math.Cos((uint)(int)(x*32768f)*9.5873e-05f)*.5f;
                case 2:case 5:case 16:return x*x;
                case 3:return (2-x)*x;
                case 4:return 1-y*y;
                case 6:return 1-y*y*y;
                case 7:return x*x*x;
                case 8:return 1-y*y*y*y;
                case 9:return x*x*x*x;
                case 11:return 1-y*y*y*(y*y);
                case 13:return 1-y*y*y*y*y*y;
                case 15:return 1-y*y*y*(y*y*y*y);
                default:return x;
            }
        }
        // Pending fields keep the original short target; displayed coordinates remain fractional.
        public static void Rect(Layer layer,out float x,out float y,out float width,out float height)
        {
            var tween=layer.cropTween;float weight=tween==null?0:Weight(tween.remaining,tween.curve);
            x=layer.cropX+(tween?.deltaX??0)*weight;y=layer.cropY+(tween?.deltaY??0)*weight;
            width=layer.cropWidth+(tween?.deltaWidth??0)*weight;height=layer.cropHeight+(tween?.deltaHeight??0)*weight;
        }
    }
    public sealed partial class StoryMachine
    {
        RuntimeEvent CropNativeLayer(Command c)
        {
            int slot=(int)N(c,0);if((uint)slot>=40)return RuntimeEvent.Of(EventKind.Continue,c);
            var layer=GetLayer(slot);
            int x=(int)N(c,1,layer.cropX),y=(int)N(c,2,layer.cropY),w=(int)N(c,3,layer.cropWidth),h=(int)N(c,4,layer.cropHeight);
            int toX=(int)N(c,5,layer.cropX),toY=(int)N(c,6,layer.cropY),toW=(int)N(c,7,layer.cropWidth),toH=(int)N(c,8,layer.cropHeight);
            short frames=(short)((int)N(c,9)*60/1000);int curve=(int)N(c,10);
            layer.cropX=(short)toX;layer.cropY=(short)toY;layer.cropWidth=(short)toW;layer.cropHeight=(short)toH;
            layer.cropTween=frames==0?null:new NativeCropTween{remaining=1,step=-1f/frames,curve=curve,deltaX=x-toX,deltaY=y-toY,deltaWidth=w-toW,deltaHeight=h-toH};
            var live=NativeLiveLayer(slot);
            if(live!=null){live.cropX=layer.cropX;live.cropY=layer.cropY;live.cropWidth=layer.cropWidth;live.cropHeight=layer.cropHeight;live.cropTween=layer.cropTween?.Copy();}
            return RuntimeEvent.Of(EventKind.Stage,c);
        }
        static bool TickIndependentCrop(Layer layer)
        {
            var tween=layer.cropTween;if(tween==null||tween.step==0)return false;
            tween.remaining+=tween.step;
            if(tween.remaining<=0)layer.cropTween=null;
            return true;
        }
    }
}

