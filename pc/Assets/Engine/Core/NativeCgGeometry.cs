using System;
namespace Moonlit.Core
{
    // Original cGallery picture be84 + d270, physical 1920x1080 canvas.
    public sealed class NativeCgGeometry
    {
        public int Group=-1,Width,Height;
        public float Minimum,Maximum,Scale=1,X=960,Y=540;
        public void Image(int group,int width,int height)
        {
            if(width<=0||height<=0)throw new ArgumentOutOfRangeException("CG crop size");
            bool retain=Group==group&&Width==width&&Height==height;
            Group=group;Width=width;Height=height;
            Minimum=Math.Min(1920f/width,1080f/height);Maximum=Math.Max(1,Minimum);
            if(!retain){Scale=Minimum;X=960;Y=540;}
            Pan(0,0);
        }
        public void Zoom(float scale){Scale=Math.Max(Minimum,Math.Min(Maximum,scale));Pan(0,0);}
        public void Reset(){Scale=Minimum;X=960;Y=540;}
        public void Pan(float dx,float dy)
        {
            float halfX=Width*Scale*.5f,halfY=Height*Scale*.5f;
            X=Math.Max(Math.Min(halfX,1920-halfX),Math.Min(Math.Max(halfX,1920-halfX),X+dx));
            Y=Math.Max(Math.Min(halfY,1080-halfY),Math.Min(Math.Max(halfY,1080-halfY),Y+dy));
        }
        public void ToggleFit()
        {
            // c56c input bit0 compares the alternate axis-fit with the minimum.
            float other=Height<=Width?1080f/Height:1920f/Width;
            if(Math.Abs(Minimum-other)<1.1920929e-7f)other=Height<=Width?1920f/Width:1080f/Height;
            Zoom(other);
        }
    }
}
