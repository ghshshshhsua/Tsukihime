using System;
using System.Collections.Generic;

namespace Moonlit.Core
{
    // Original 32e30(record,0), for an unreferenced composition-group basis.
    // Rectangles are in unrotated 1920x1080 top-left coordinates. Rotate them
    // around center by signed(turn)*2pi/65535; atlas rectangles use pixel units.
    public struct NativeCompositionMaskQuad
    {
        public float x,y,width,height,u,v,sourceWidth,sourceHeight;
        public int atlasIndex; // -1: solid; otherwise NativeMasks/edge-N.png
    }
    public sealed class NativeCompositionMaskPlan
    {
        public float centerX,centerY;
        public int turn;
        public readonly List<NativeCompositionMaskQuad> quads=new List<NativeCompositionMaskQuad>(9);
    }
    public static class NativeCompositionMaskGeometry
    {
        public static NativeCompositionMaskPlan Build(Layer crop,Layer display=null,float offsetX=0,float offsetY=0)
        {
            NativeCropTween.Rect(crop,out float x,out float y,out float width,out float height);
            int angle=crop.deformRotation==-32768?(int)((display??crop).rotation*100):crop.deformRotation;
            return Build(x+offsetX,y+offsetY,width,height,crop.cropMargin,crop.cropMode,angle);
        }
        public static NativeCompositionMaskPlan Build(float x,float y,float width,float height,int margin,int mode,int angleCenti)
        {
            angleCenti%=36000;if(angleCenti<0)angleCenti+=36000;
            var plan=new NativeCompositionMaskPlan{centerX=x+width*.5f,centerY=y+height*.5f,turn=(int)((long)angleCenti*65535/36000)};
            if(!(width>0&&height>0))return plan;
            bool rotated=plan.turn!=0;
            float feather=(margin+(margin&1))*.5f;if(mode==7)feather*=2;
            feather=Math.Min(feather,Math.Min(width,height)*.25f);
            float edge=feather*2,left=edge,right=edge,top=edge,bottom=edge;
            if(!rotated)
            {
                if(x+edge<=0)left=0;if(x+width-edge>=1920)right=0;
                if(y+edge<=0)top=0;if(y+height-edge>=1080)bottom=0;
                if(x==0&&width==1920)left=right=0;if(y==0&&height==1080)top=bottom=0;
            }
            void Add(float l,float t,float w,float h,int atlas,float u=0,float v=0,float uw=0,float vh=0)
            {
                if(w>0&&h>0)plan.quads.Add(new NativeCompositionMaskQuad{x=l,y=t,width=w,height=h,atlasIndex=atlas,u=u,v=v,sourceWidth=uw,sourceHeight=vh});
            }
            float innerW=width-left-right,innerH=height-top-bottom;
            if(rotated)Add(x+left,y+top,innerW,innerH,5,250,250,10,10);
            else Add(x+left,y+top,innerW,innerH,-1);
            if(feather<=0)return plan;
            int index=feather<10?0:feather<32?1:feather<40?2:feather<64?3:feather<128?4:5;
            float extent=new[]{10,32,40,64,128,256}[index];if(mode==7)index+=12;
            if(rotated)
            {
                // 32e30 adds 0.5 at half-resolution only in modes outside 1..6.
                float outer=edge+(mode<1||mode>6?1:0);
                float loX=x+left*.5f,loY=y+top*.5f,hiX=x+width-right*.5f,hiY=y+height-bottom*.5f;
                if(top>0&&left>0)Add(loX-outer*.5f,loY-outer*.5f,outer,outer,index,0,0,extent,extent);
                if(bottom>0&&left>0)Add(loX-outer*.5f,hiY-outer*.5f,outer,outer,index,0,extent,extent,extent);
                if(right>0&&top>0)Add(hiX-outer*.5f,loY-outer*.5f,outer,outer,index,extent,0,extent,extent);
                if(bottom>0&&right>0)Add(hiX-outer*.5f,hiY-outer*.5f,outer,outer,index,extent,extent,extent,extent);
                if(top>0)Add(plan.centerX-innerW*.5f,loY-outer*.5f,innerW,outer,index,extent-1,0,1,extent);
                if(bottom>0)Add(plan.centerX-innerW*.5f,hiY-outer*.5f,innerW,outer,index,extent-1,extent,1,extent);
                if(left>0)Add(loX-outer*.5f,plan.centerY-innerH*.5f,outer,innerH,index,0,extent-1,extent,1);
                if(right>0)Add(hiX-outer*.5f,plan.centerY-innerH*.5f,outer,innerH,index,extent,extent-1,extent,1);
            }
            else
            {
                if(top>0&&left>0)Add(x,y,edge,edge,index,0,0,extent,extent);
                if(bottom>0&&left>0)Add(x,y+height-bottom,edge,edge,index,0,extent,extent,extent);
                if(right>0&&top>0)Add(x+width-edge,y,edge,edge,index,extent,0,extent,extent);
                if(bottom>0&&right>0)Add(x+width-edge,y+height-bottom,edge,edge,index,extent,extent,extent,extent);
                if(top>0)Add(x+left,y,innerW,edge,index,extent-1,0,1,extent);
                if(bottom>0)Add(x+left,y+height-bottom,innerW,edge,index,extent-1,extent,1,extent);
                if(left>0)Add(x,y+top,edge,innerH,index,0,extent-1,extent,1);
                if(right>0)Add(x+width-right,y+top,edge,innerH,index,extent,extent-1,extent,1);
            }
            return plan;
        }
    }
}
