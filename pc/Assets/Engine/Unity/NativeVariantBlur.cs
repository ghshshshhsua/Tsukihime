using System;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    // Reconstruct a missing, explicitly qualified baked variant. Keep its original
    // canvas and pivot; the story machine and saved layer names remain unchanged.
    public sealed class NativeVariantBlur : IDisposable
    {
        Material material;
        void EnsureMaterial()
        {
            if(material!=null)return;
            var shader=Resources.Load<Shader>("NativeVariantBlur");
            if(shader==null||!shader.isSupported)throw new InvalidOperationException("Runtime variant shader unavailable");
            material=new Material(shader);
        }
        static float Sigma(Media basis,int amount)
        {
            if(amount<=0)return 0;
            float size=basis.nativeQuality==1?.5f:basis.nativeQuality==2?.25f:basis.nativeQuality==3?.125f:1;
            float value=.65f*amount*size;
            return Mathf.Sqrt(value*value+.3f);
        }
        public RenderTexture Generate(Texture source,Media basis,Media variant)
        {
            if(source==null||basis==null||variant==null||variant.width<=0||variant.height<=0||basis.logicalWidth<=0||basis.logicalHeight<=0)
                throw new ArgumentException("Invalid blur source geometry");
            string suffix=variant.key.Substring(variant.key.Length-5);
            if(suffix[2]!='_'||!int.TryParse(suffix.Substring(0,2),out int x)||!int.TryParse(suffix.Substring(3,2),out int y)||x+y==0)
                throw new ArgumentException("Invalid blur variant name: "+variant.key);
            EnsureMaterial();
            float sx=Sigma(basis,x)*variant.width/(basis.width*variant.logicalWidth/basis.logicalWidth);
            float sy=Sigma(basis,y)*variant.height/(basis.height*variant.logicalHeight/basis.logicalHeight);
            // Downsample only along axes where the blur will remove that detail.
            int scaleX=Mathf.Max(1,Mathf.FloorToInt(sx/6));
            int scaleY=Mathf.Max(1,Mathf.FloorToInt(sy/6));
            int width=Mathf.Max(2,Mathf.CeilToInt((float)variant.width/scaleX));
            int height=Mathf.Max(2,Mathf.CeilToInt((float)variant.height/scaleY));
            var prior=RenderTexture.active;bool srgb=GL.sRGBWrite;
            RenderTexture a=null,b=null,full=null;bool returned=false;
            try
            {
                GL.sRGBWrite=false;
                a=Target(width,height);b=Target(width,height);full=new RenderTexture(variant.width,variant.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){name=variant.key,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};full.Create();
                float ax=variant.logicalWidth/basis.logicalWidth,ay=variant.logicalHeight/basis.logicalHeight;
                float bx=(basis.centerX-variant.centerX)/basis.logicalWidth;
                float by=1-ay-(basis.centerY-variant.centerY)/basis.logicalHeight;
                material.SetVector("_Mapping",new Vector4(ax,ay,bx,by));
                Graphics.Blit(source,a,material,0);
                material.SetVector("_Axis",new Vector4(1f/width,0,0,0));material.SetFloat("_Sigma",sx*width/variant.width);
                Graphics.Blit(a,b,material,1);
                material.SetVector("_Axis",new Vector4(0,1f/height,0,0));material.SetFloat("_Sigma",sy*height/variant.height);
                Graphics.Blit(b,a,material,1);
                Graphics.Blit(a,full,material,2);
                returned=true;return full;
            }
            finally{RenderTexture.active=prior;GL.sRGBWrite=srgb;if(a!=null)RenderTexture.ReleaseTemporary(a);if(b!=null)RenderTexture.ReleaseTemporary(b);if(full!=null&&!returned){full.Release();UnityEngine.Object.Destroy(full);}}
        }
        public RenderTexture ResizeSprite(Texture source,Media basis,Media variant,float shiftU=0,float shiftV=0)
        {
            int qualityStep=variant.nativeQuality-basis.nativeQuality;
            if(source==null||qualityStep<1||qualityStep>3||variant.width<=0||variant.height<=0||
                basis.logicalWidth<=0||basis.logicalHeight<=0||variant.logicalWidth<=0||variant.logicalHeight<=0)
                throw new ArgumentException("Invalid sprite resolution variant");
            EnsureMaterial();

            // Downsample premultiplied colour and alpha together. The transparent
            // border prevents clamped edge texels leaking beyond the source crop.
            const int border=8;
            int sourceWidth=source.width,sourceHeight=source.height;
            int width=sourceWidth+border*2,height=sourceHeight+border*2;
            int scale=1<<qualityStep;
            float sx=scale*variant.logicalWidth/basis.logicalWidth;
            float sy=scale*variant.logicalHeight/basis.logicalHeight;
            float bx=(basis.centerX-scale*variant.centerX)/basis.logicalWidth+shiftU*sx;
            float by=1-sy-(basis.centerY-scale*variant.centerY)/basis.logicalHeight+shiftV*sy;
            var samplingScale=new Vector2(sx*sourceWidth/width,sy*sourceHeight/height);
            var samplingOffset=new Vector2((border+bx*sourceWidth)/width,(border+by*sourceHeight)/height);
            var descriptor=new RenderTextureDescriptor(width,height,RenderTextureFormat.ARGBHalf,0)
            {useMipMap=true,autoGenerateMips=false,sRGB=false};
            var prior=RenderTexture.active;bool srgb=GL.sRGBWrite;
            RenderTexture mip=null,resized=null,result=null;bool returned=false;
            try
            {
                GL.sRGBWrite=false;
                mip=RenderTexture.GetTemporary(descriptor);
                mip.filterMode=FilterMode.Trilinear;mip.wrapMode=TextureWrapMode.Clamp;
                material.SetVector("_Mapping",new Vector4((float)width/sourceWidth,(float)height/sourceHeight,
                    -(float)border/sourceWidth,-(float)border/sourceHeight));
                Graphics.Blit(source,mip,material,0);
                mip.GenerateMips();
                resized=Target(variant.width,variant.height);
                Graphics.Blit(mip,resized,samplingScale,samplingOffset);
                result=new RenderTexture(variant.width,variant.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
                {name=variant.key,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                result.Create();
                Graphics.Blit(resized,result,material,2);
                returned=true;
                return result;
            }
            finally
            {
                GL.sRGBWrite=srgb;RenderTexture.active=prior;
                if(mip!=null)RenderTexture.ReleaseTemporary(mip);
                if(resized!=null)RenderTexture.ReleaseTemporary(resized);
                if(result!=null&&!returned){result.Release();UnityEngine.Object.Destroy(result);}
            }
        }
        static RenderTexture Target(int w,int h)
        {var t=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;return t;}
        public void Dispose(){if(material!=null)UnityEngine.Object.Destroy(material);material=null;}
    }
}
