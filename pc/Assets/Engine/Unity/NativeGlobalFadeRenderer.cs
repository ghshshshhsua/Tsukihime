using System;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    // Independent post-display color separation. Caller mixes FADS first and
    // supplies distinct source/destination RTs; message/menu UI is drawn later.
    internal sealed class NativeGlobalFadeRenderer:IDisposable
    {
        readonly Material material;RenderTexture separated;
        public NativeGlobalFadeRenderer()
        {
            var shader=Resources.Load<Shader>("NativeGlobalFade");if(shader==null)throw new InvalidOperationException("Original FADE40/41 shader missing");
            material=new Material(shader){name="Original FADE40/41 color separation"};
        }
        static Vector4 Rgb(uint color)=>new Vector4((color>>16&255)/255f,(color>>8&255)/255f,(color&255)/255f,1);
        public void Apply(Texture source,RenderTexture destination,NativeGlobalFadeState state,float transitionRemaining=0)
        {
            if(source==destination)throw new ArgumentException("FADE postprocess requires separate source and destination");
            if(!NativeGlobalFade.Active(state)){Graphics.Blit(source,destination);return;}
            if(separated==null||separated.width!=destination.width||separated.height!=destination.height)
            {
                Release();separated=new RenderTexture(destination.width,destination.height,0,RenderTextureFormat.ARGB32){name="Original FADE RGB intermediate",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};separated.Create();
            }
            var p=NativeGlobalFade.Draw(state,transitionRemaining,destination.width);
            material.SetVector("_RedShift",new Vector4(p.redX/destination.width,-p.redY/destination.height,0,0));material.SetVector("_GreenShift",new Vector4(p.greenX/destination.width,-p.greenY/destination.height,0,0));material.SetVector("_BlueShift",new Vector4(p.blueX/destination.width,-p.blueY/destination.height,0,0));
            material.SetVector("_RedColor",Rgb(p.redColor));material.SetVector("_GreenColor",Rgb(p.greenColor));material.SetVector("_BlueColor",Rgb(p.blueColor));material.SetFloat("_OriginalAlpha",p.alpha);
            // Source2fc50: the three color-masked noalpha copies are stored in
            // an RGBA8 intermediate, then shader31/overlay composites it back.
            Graphics.Blit(source,separated,material,0);material.SetTexture("_BaseTex",source);Graphics.Blit(separated,destination,material,1);
        }
        void Release(){if(separated!=null){separated.Release();UnityEngine.Object.Destroy(separated);separated=null;}}
        public void Dispose(){Release();if(material!=null)UnityEngine.Object.Destroy(material);}
    }
}
