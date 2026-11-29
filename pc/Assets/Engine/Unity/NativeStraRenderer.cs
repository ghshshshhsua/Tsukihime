using System;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    // Production only sets the original source-UV program on the existing layer
    // material. The isolated Blit is reserved for the independent GPU fixture.
    internal sealed class NativeStraRenderer:IDisposable
    {
        Material probe;
        internal static void ApplyToLayer(Material material,NativeStraState state,int imageWidth,int imageHeight,bool originalFlag1a4=false)
        {
            material.SetFloat("_NativeStraEnabled",0);
            if(originalFlag1a4||!NativeStra.Parameters(state,imageWidth,imageHeight,out var values))return;
            material.SetVector("_NativeStraX",new Vector4(values[12],values[13],values[14],values[15]));
            material.SetVector("_NativeStraY",new Vector4(values[16],values[17],values[18],values[19]));
            material.SetFloat("_NativeStraEnabled",1);
        }
        internal void Probe(Texture source,RenderTexture destination,float[] values,Color color,bool enabled=true)
        {
            if(probe==null){var shader=Shader.Find("Moonlit/NativeStraProbe");if(shader==null)throw new InvalidOperationException("Original STRA probe shader missing");probe=new Material(shader);}
            probe.SetFloat("_NativeStraEnabled",enabled?1:0);
            probe.SetVector("_NativeStraX",new Vector4(values[12],values[13],values[14],values[15]));
            probe.SetVector("_NativeStraY",new Vector4(values[16],values[17],values[18],values[19]));
            probe.SetColor("_NativeStraColor",color);
            var active=RenderTexture.active;
            try{RenderTexture.active=destination;GL.Clear(false,true,Color.clear);Graphics.Blit(source,destination,probe);}
            finally{RenderTexture.active=active;}
        }
        public void Dispose(){if(probe!=null)UnityEngine.Object.Destroy(probe);probe=null;}
    }
}
