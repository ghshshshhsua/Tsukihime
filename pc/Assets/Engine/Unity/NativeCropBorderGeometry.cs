using System;
using System.Collections.Generic;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    // Original 0x34a70(record, 2), before 0x32e30(record, 0).
    // Quads are in unrotated native screen coordinates. Inverse-rotate p about
    // the crop center in the shader, then sample quads in this exact order.
    internal struct NativeCropBorderQuad
    {
        public Vector4 rect,source;
        public int kind; // 0 BORDER_PARTS regular atlas, 1 inverse atlas, 2 solid
    }
    internal static class NativeCropBorderGeometry
    {
        public static Color ColorFor(int mode)
        {
            switch(mode){case 2:return Color.white;case 3:return Color.red;
            case 4:return new Color(45f/255,19f/255,0,1);
            case 5:return new Color(246f/255,244f/255,232f/255,1);
            case 6:return new Color(1,232f/255,210f/255,1);default:return Color.black;}
        }
        public static List<NativeCropBorderQuad> Build(Layer crop,bool rotated,out int atlasIndex,Vector2 offset=default)
        {
            var q=new List<NativeCropBorderQuad>(16);atlasIndex=0;
            NativeCropTween.Rect(crop,out float x,out float y,out float w,out float h);x+=offset.x;y+=offset.y;
            if(crop.cropMode<1||crop.cropMode>6||crop.cropMargin<2||w<=0||h<=0)return q;
            float edge=Math.Min(crop.cropMargin,Math.Min(w,h)/2f),half=edge/2;
            atlasIndex=half<10?0:half<32?1:half<40?2:half<64?3:half<128?4:5;
            float e=new[]{10,32,40,64,128,256}[atlasIndex];
            float le=edge,re=edge,te=edge,be=edge;
            if(!rotated){if(x+le<=0)le=0;if(x+w-re>=1920)re=0;if(y+te<=0)te=0;if(y+h-be>=1080)be=0;if(x==0&&w==1920)le=re=0;if(y==0&&h==1080)te=be=0;}
            float cx=x+w/2,cy=y+h/2;
            void Add(float l,float t,float ww,float hh,int kind,float u=0,float v=0,float uw=0,float vh=0)
            {if(ww>0&&hh>0)q.Add(new NativeCropBorderQuad{rect=new Vector4(l,t,ww,hh),source=new Vector4(u,v,uw,vh),kind=kind});}
            void Corner(float px,float py,float u,float v,int normalAnchor,int innerAnchor)
            {
                float ax=(normalAnchor%3)*.5f,ay=(normalAnchor/3)*.5f;
                Add(px-edge*ax,py-edge*ay,edge,edge,0,u,v,e,e);
                ax=(innerAnchor%3)*.5f;ay=(innerAnchor/3)*.5f;
                Add(px-edge*ax,py-edge*ay,edge,edge,1,u,v,e,e);
            }
            if(rotated)
            {
                if(te>0&&le>0)Corner(x+le/2,y+te/2,0,0,8,0);
                if(be>0&&le>0)Corner(x+le/2,y+h-be/2,0,e,2,6);
                if(re>0&&te>0)Corner(x+w-re/2,y+te/2,e,0,6,2);
                if(be>0&&re>0)Corner(x+w-re/2,y+h-be/2,e,e,0,8);
                if(te>0){Add(cx-(w-le-re)/2,y+te/2-2*edge,w-le-re,2*edge,0,e-1,0,1,e);Add(cx-(w-2*le-2*re)/2,y+te/2,w-2*le-2*re,edge,0,e-1,e,1,e);}
                // The original uses these same top/bottom slices and anchors on
                // the bottom edge; do not replace this with a symmetric guess.
                if(be>0){Add(cx-(w-le-re)/2,y+h-be/2-2*edge,w-le-re,2*edge,0,e-1,0,1,e);Add(cx-(w-2*le-2*re)/2,y+h-be/2,w-2*le-2*re,edge,0,e-1,e,1,e);}
                if(le>0){Add(x+le/2-2*edge,cy-(h-te-be)/2,2*edge,h-te-be,0,0,e-1,e,1);Add(x+le/2,cy-(h-2*te-2*be)/2,edge,h-2*te-2*be,0,e,e-1,e,1);}
                if(re>0){Add(x+w-re/2-2*edge,cy-(h-te-be)/2,2*edge,h-te-be,0,0,e-1,e,1);Add(x+w-re/2,cy-(h-2*te-2*be)/2,edge,h-2*te-2*be,0,e,e-1,e,1);}
            }
            else
            {
                if(te>0&&le>0){Add(x,y,le,te,2);Add(x+le,y+te,edge,edge,1,0,0,e,e);}
                if(be>0&&le>0){Add(x,y+h-be,le,be,2);Add(x+le,y+h-2*be,edge,edge,1,0,e,e,e);}
                if(re>0&&te>0){Add(x+w-re,y,re,te,2);Add(x+w-2*re,y+te,edge,edge,1,e,0,e,e);}
                if(be>0&&re>0){Add(x+w-re,y+h-be,re,be,2);Add(x+w-2*re,y+h-2*be,edge,edge,1,e,e,e,e);}
                if(te>0){Add(x+le,y,w-le-re,te,2);Add(x+2*le,y+te,w-2*le-2*re,edge,0,e-1,e,1,e);}
                if(be>0){Add(x+le,y+h-be,w-le-re,be,2);Add(x+2*le,y+h-2*be,w-2*le-2*re,edge,0,e-1,0,1,e);}
                if(le>0){Add(x,y+te,le,h-te-be,2);Add(x+le,y+2*te,edge,h-2*te-2*be,0,e,e-1,e,1);}
                if(re>0){Add(x+w-re,y+te,re,h-te-be,2);Add(x+w-2*re,y+2*te,edge,h-2*te-2*be,0,0,e-1,e,1);}
            }
            return q;
        }
    }
}
