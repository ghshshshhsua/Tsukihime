using System;
using System.Collections;
using System.IO;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    [Serializable] public sealed class CgTransitionGolden {public CgTransitionFragment[] fragments;}
    [Serializable] public sealed class CgTransitionFragment {public float progress,softness,mask,alpha;}
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditNativeCgTransitionShader()
        {
            var source=JsonUtility.FromJson<CgTransitionGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"cg-transition-golden.json")));
            UiCheck("CG transition original shader fixture 162 samples",source.fragments!=null&&source.fragments.Length==162);
            var material=new Material(Shader.Find("Moonlit/NativeCgTransition"));
            var constant=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point};
            var output=RenderTexture.GetTemporary(64,36,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var pixels=new Texture2D(64,36,TextureFormat.RGBA32,false,true);
            var prior=RenderTexture.active;bool priorSrgb=GL.sRGBWrite;
            Color[] Render(float progress,float softness,Texture rule)
            {
                material.SetFloat("_Masked",rule!=null?1:0);material.SetFloat("_Progress",progress);material.SetFloat("_Softness",softness);material.SetTexture("_Rule",rule??Texture2D.whiteTexture);
                RenderTexture.active=output;GL.sRGBWrite=false;GL.Clear(false,true,Color.black);Graphics.Blit(Texture2D.whiteTexture,output,material);
                RenderTexture.active=output;pixels.ReadPixels(new Rect(0,0,64,36),0,0);pixels.Apply();return pixels.GetPixels();
            }
            try
            {
                float worst=0;
                foreach(var sample in source.fragments)
                {
                    constant.SetPixel(0,0,new Color(sample.mask,sample.mask,sample.mask,1));constant.Apply();
                    var result=Render(sample.progress,sample.softness,constant);worst=Mathf.Max(worst,Mathf.Abs(result[18*64+32].r-sample.alpha));
                }
                UiCheck("CG transition GPU matches original 162 shader fragments",worst<=2.1f/255,"worst="+worst);
                foreach(float progress in new[]{0,.25f,.5f,.75f,1})
                {
                    var result=Render(progress,128,null);UiCheck("CG unmasked snapshot alpha "+progress,Mathf.Abs(result[18*64+32].r-(1-progress))<=1.1f/255);
                }
                foreach(int width in new[]{1280,1600})
                {
                    Color[] previous=null;float difference=0;
                    foreach(int rule in new[]{26,27})
                    {
                        var cpu=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                        try
                        {
                            cpu.LoadImage(GameFiles.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"NativeTransitions","rule-"+rule+".png")),false);cpu.wrapMode=TextureWrapMode.Clamp;
                            // GPU normalized coordinates address texel centers at (i+.5)/size.
                            // Unity GetPixelBilinear uses u*size, shifting this reference half a texel.
                            var texels=cpu.GetPixels32();
                            float SampleRule(float u,float v)
                            {
                                float px=u*cpu.width-.5f,py=v*cpu.height-.5f;int x0=Mathf.FloorToInt(px),y0=Mathf.FloorToInt(py);float fx=px-x0,fy=py-y0;
                                float Texel(int x,int y)=>texels[Mathf.Clamp(y,0,cpu.height-1)*cpu.width+Mathf.Clamp(x,0,cpu.width-1)].r/255f;
                                return Mathf.Lerp(Mathf.Lerp(Texel(x0,y0),Texel(x0+1,y0),fx),Mathf.Lerp(Texel(x0,y0+1),Texel(x0+1,y0+1),fx),fy);
                            }
                            float softness=NativeCgTransition.Softness(width),progress=128/255f;
                            var actual=Render(progress,softness,resources.TransitionMask(rule));float error=0,low=1,high=0;
                            for(int y=1;y<36;y+=4)for(int x=1;x<64;x+=4)
                            {
                                int i=y*64+x;float mask=SampleRule((x+.5f)/64,(y+.5f)/36);
                                float expected=NativeCgTransition.MaskOpacity(mask,progress,softness);error=Mathf.Max(error,Mathf.Abs(actual[i].r-expected));low=Mathf.Min(low,actual[i].r);high=Mathf.Max(high,actual[i].r);
                                if(previous!=null)difference=Mathf.Max(difference,Mathf.Abs(actual[i].r-previous[i].r));
                            }
                            UiCheck("CG actual RULE "+rule+" width "+width+" spatial mask",error<=4.1f/255&&high-low>.25f,"worst="+error+" range="+(high-low));previous=actual;
                        }
                        finally{Destroy(cpu);}
                    }
                    UiCheck("CG previous26 and next27 differ width "+width,difference>.1f,"max difference="+difference);
                }
            }
            finally{RenderTexture.active=prior;GL.sRGBWrite=priorSrgb;RenderTexture.ReleaseTemporary(output);Destroy(pixels);Destroy(constant);Destroy(material);}
            yield return null;
        }
    }
}

