using System;
using System.IO;
using System.Linq;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class ParticleGpuGolden{public bool passed;public ParticleGpuSample[] samples;}
        [Serializable] sealed class ParticleGpuSample{public int[] texture,vertex,background;public float[] result;}
        static Color32 ParticleGpuColor(int[] c)=>new Color32((byte)c[0],(byte)c[1],(byte)c[2],(byte)c[3]);
        static float ParticleGpuError(Color actual,float[] expected)=>Mathf.Max(Mathf.Abs(actual.r-expected[0]),Mathf.Abs(actual.g-expected[1]),Mathf.Abs(actual.b-expected[2]),Mathf.Abs(actual.a-expected[3]));
        Color DrawParticleGpuSample(Material material,ParticleGpuSample sample,RenderTexture target,Texture2D source,Texture2D capture,Mesh mesh)
        {
            source.SetPixel(0,0,ParticleGpuColor(sample.texture));source.Apply();material.SetTexture("_MainTex",source);
            var vertex=ParticleGpuColor(sample.vertex);mesh.colors32=new[]{vertex,vertex,vertex,vertex};RenderTexture.active=target;GL.Clear(true,true,ParticleGpuColor(sample.background));
            GL.PushMatrix();
            try{GL.LoadOrtho();GL.modelview=Matrix4x4.identity;if(!material.SetPass(0))throw new InvalidOperationException("Title particle shader pass unavailable");Graphics.DrawMeshNow(mesh,Matrix4x4.identity);}
            finally{GL.PopMatrix();}
            capture.ReadPixels(new Rect(0,0,4,4),0,0);capture.Apply();return capture.GetPixel(2,2);
        }
        void AuditTitleParticleGpu(TitleLifecycleReport report,Action<string,bool> check)
        {
            var production=titleParticles.material;
            check("Production title particles use original mode43 mesh shader",production!=null&&production.shader.name=="Moonlit/NativeTitleParticle");
            var golden=JsonUtility.FromJson<ParticleGpuGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-title-particle-golden.json")));
            check("Original mesh fragment and fixed blend oracle is complete",golden.passed&&golden.samples!=null&&golden.samples.Length==32);
            var priorTarget=RenderTexture.active;bool priorSrgb=GL.sRGBWrite;var priorTexture=production.GetTexture("_MainTex");
            var target=RenderTexture.GetTemporary(4,4,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var source=new Texture2D(1,1,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point};var capture=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
            var mesh=new Mesh{vertices=new[]{new Vector3(0,0),new Vector3(1,0),new Vector3(0,1),new Vector3(1,1)},uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one},triangles=new[]{0,1,2,1,3,2}};
            var wrong=new Material(Resources.Load<Shader>("NativeTitleCursor"));
            try
            {
                GL.sRGBWrite=false;
                foreach(var sample in golden.samples){var actual=DrawParticleGpuSample(production,sample,target,source,capture,mesh);report.particleGpuMaxError=Mathf.Max(report.particleGpuMaxError,ParticleGpuError(actual,sample.result));report.particleGpuSamples++;}
                check("Production particle GPU matches original vertex opacity and RGBA blend",report.particleGpuSamples==32&&report.particleGpuMaxError<=3f/255);
                var negative=golden.samples.First(s=>s.texture[3]==255&&s.vertex[3]==128&&s.background[0]>100);
                report.particleWrongBlendError=ParticleGpuError(DrawParticleGpuSample(wrong,negative,target,source,capture,mesh),negative.result);
                check("Particle GPU audit rejects incorrect additive fixed blend",report.particleWrongBlendError>.03f);
            }
            finally
            {
                production.SetTexture("_MainTex",priorTexture);RenderTexture.active=priorTarget;GL.sRGBWrite=priorSrgb;
                RenderTexture.ReleaseTemporary(target);Destroy(source);Destroy(capture);Destroy(mesh);Destroy(wrong);
            }
        }
    }
}
