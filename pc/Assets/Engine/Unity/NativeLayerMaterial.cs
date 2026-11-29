using System;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    internal static class NativeLayerMaterial
    {
        // Original 0xa2790 / VA 0x3c9698: script blend number -> shader catalog index.
        static readonly int[] BlendShaders={27,0,-1,38,20,37,29,2,30,26,27,36,38,39,40,34,35,41,32,37,29,31,30,33,28,42,-1,18,43,0,9,7,6,4,12,13,14,15,16,0,50,49,54,55};
        public static void ApplyCrop(Material material,Layer crop,ResourceStore resources,Layer display=null,Vector2 offset=default)
        {
            NativeCropTween.Rect(crop,out float x,out float y,out float width,out float height);x+=offset.x;y+=offset.y;
            bool enabled=width>0&&height>0;material.SetFloat("_CropEnabled",enabled?1:0);material.SetVector("_Crop",new Vector4(x,y,width,height));
            // Original 0x38440 copies the reference angle too; -32768 still follows this displayed layer's rotation.
            int angle=crop.deformRotation==-32768?(int)((display??crop).rotation*100):crop.deformRotation;angle%=36000;if(angle<0)angle+=36000;
            int turn=(int)((long)angle*65535/36000);float radians=(short)turn*6.2831855f/65535;
            material.SetVector("_CropRotation",new Vector4(Mathf.Cos(radians),Mathf.Sin(radians),turn==0?0:1,crop.cropMode));
            var border=NativeCropBorderGeometry.Build(crop,turn!=0,out int borderIndex,offset);
            material.SetFloat("_CropBorderCount",border.Count);
            if(enabled&&border.Count>0)
            {
                var rects=new Vector4[16];var sources=new Vector4[16];var kinds=new float[16];
                for(int i=0;i<border.Count;i++){rects[i]=border[i].rect;sources[i]=border[i].source;kinds[i]=border[i].kind;}
                material.SetVectorArray("_CropBorderRects",rects);material.SetVectorArray("_CropBorderSources",sources);material.SetFloatArray("_CropBorderKinds",kinds);
                material.SetColor("_CropBorderColor",NativeCropBorderGeometry.ColorFor(crop.cropMode));
                material.SetFloat("_CropBorderExtent",new[]{20,64,80,128,256,512}[borderIndex]);
                material.SetTexture("_CropBorderMask",resources.CropMask(borderIndex));material.SetTexture("_CropBorderInverse",resources.CropMask(borderIndex+6));
            }
            if(enabled&&turn!=0)material.SetTexture("_CropSolidMask",resources.CropMask(5));
            float feather=Math.Max(0,(crop.cropMargin+(crop.cropMargin&1))/2f);if(crop.cropMode==7)feather*=2;
            feather=Math.Min(feather,Math.Min(width,height)/4f);
            int index=feather<10?0:feather<32?1:feather<40?2:feather<64?3:feather<128?4:5;
            float extent=new[]{10,32,40,64,128,256}[index];
            if(crop.cropMode==7)index+=12;
            material.SetVector("_CropFeather",new Vector4(feather*2,extent,extent*2,0));
            float edge=feather*2;
            var edges=turn!=0?new Vector4(edge,edge,edge,edge):new Vector4(x+edge<=0?0:edge,y+edge<=0?0:edge,x+width-edge>=1920?0:edge,y+height-edge>=1080?0:edge);
            if(turn==0){if(x==0&&width==1920)edges.x=edges.z=0;if(y==0&&height==1080)edges.y=edges.w=0;}
            material.SetVector("_CropEdges",edges);
            if(enabled&&feather>0)material.SetTexture("_CropMask",resources.CropMask(index));
        }
        // 0x3bba0 chooses count=0 for an unreferenced display record. Keep this
        // first RGBA correction inside the ordinary, unfiltered final-blend path.
        // Referenced groups need their own ordered offscreen pass state.
        static bool IsNeutralNativeFilter(NativeFilter filter)
        {
            if(filter==null)return true;
            if(filter.id!=0||filter.values==null||filter.values.Length!=20)return false;
            for(int i=0;i<20;i++)if(filter.values[i]!=(i==9?0:-9))return false;
            return true;
        }
        internal static bool CanUseNativeCropAlpha(Layer layer,NativeFilter filter)=>
            (layer.nativeStra==null||layer.nativeStra.mode==0)&&
            layer.cropReference<0&&layer.parentSlot<0&&layer.blend==0&&layer.filter==0&&IsNeutralNativeFilter(filter)&&
            layer.brightness==1&&layer.contrast==1&&layer.red==1&&layer.green==1&&layer.blue==1&&
            layer.rotation==0&&layer.deformRotation==0&&layer.cropMode>=1&&layer.cropMode<=6&&layer.cropMargin>=2;
        static float Default(float value,float fallback)=>value==-9?fallback:value;
        public static void Apply(Material material,Layer layer,NativeFilter filter)
        {
            int blend=layer.blend>0&&layer.blend<=BlendShaders.Length?BlendShaders[layer.blend-1]:-1;
            material.SetFloat("_NativeCropAlphaEnabled",CanUseNativeCropAlpha(layer,filter)?1:0);
            var gamma=new Vector4(1,1,1,0);var low=Vector4.zero;var high=new Vector4(1,1,1,0);var first=Vector4.zero;var second=Vector4.zero;var modes=Vector4.zero;float gray=0;
            if(filter!=null)
            {
                var v=filter.values;bool levels=false;
                for(int c=0;c<3;c++){gamma[c]=Default(v[c*3],1);low[c]=Default(v[c*3+1],0)/255;high[c]=Default(v[c*3+2],255)/255;levels|=v[c*3]!=-9||v[c*3+1]!=-9||v[c*3+2]!=-9;}
                gray=v[9]==1||v[9]==2?1:0;gamma.w=levels||gray!=0?(float)layer.brightness:0;
                if(v[14]>0){first=new Vector4(Math.Max(0,(int)v[10])/255f,Math.Max(0,(int)v[11])/255f,Math.Max(0,(int)v[12])/255f,Math.Max(0,(int)v[13])/255f);modes.x=(int)v[14];}
                if(v[19]>0){second=new Vector4(Math.Max(0,(int)v[15])/255f,Math.Max(0,(int)v[16])/255f,Math.Max(0,(int)v[17])/255f,Math.Max(0,(int)v[18])/255f);modes.y=(int)v[19];}
            }
            material.SetVector("_Gamma",gamma);material.SetVector("_Low",low);material.SetVector("_High",high);material.SetVector("_Pass1",first);material.SetVector("_Pass2",second);material.SetVector("_PassModes",modes);
            material.SetVector("_NativeParameters",new Vector4((float)layer.brightness,(float)layer.contrast,layer.filter==1?1:0,gray));material.SetColor("_FillColor",new Color((float)layer.red,(float)layer.green,(float)layer.blue,1));material.SetFloat("_BlendShader",blend);
            bool crop=layer.cropWidth>0&&layer.cropHeight>0;material.SetFloat("_CropEnabled",crop?1:0);material.SetVector("_Crop",new Vector4(layer.cropX,layer.cropY,layer.cropWidth,layer.cropHeight));
        }
    }
}
