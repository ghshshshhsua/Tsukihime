using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    [Serializable] sealed class StraGpuPoint {public int x,y;public float[] uv,expected;}
    [Serializable] sealed class StraGpuCase {public int[] state;public int width,height;public float[] values;public StraGpuPoint[] points;}
    [Serializable] sealed class StraGpuGolden {public int shader,mode;public string filename,shaderSha256;public StraGpuCase[] gpuCases;}
    public sealed partial class MoonlitPlayer
    {
        static Color[] StraGpuRead(RenderTexture target)
        {
            var active=RenderTexture.active;var image=new Texture2D(target.width,target.height,TextureFormat.RGBAFloat,false,true);
            try{RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();return image.GetPixels();}
            finally{RenderTexture.active=active;Destroy(image);}
        }
        // Adds exactly18 MotionCheck records. The GPU receives actual original
        // uniform dimensions, including IMG2179 1750x1750, and compares against
        // executable BNSH results, never against a C# duplicate of the shader.
        void AuditNativeStraGpu()
        {
            string path=Path.Combine(SmokeRoot,"native-stra-shader-golden.json");
            if(!File.Exists(path))throw new FileNotFoundException("Required original STRA bytecode golden",path);
            var golden=JsonUtility.FromJson<StraGpuGolden>(File.ReadAllText(path));
            if(golden.shader!=15||golden.mode!=38||golden.filename!="nexl_nxshader_haze.bnsh"||golden.gpuCases.Length!=10)throw new InvalidDataException("Original STRA golden mapping/case count mismatch");
            var patterns=new Dictionary<string,Texture2D>();var originals=new Dictionary<string,Color[]>();
            var target=new RenderTexture(256,256,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};target.Create();
            var active=RenderTexture.active;bool parameters=true,preserved=true;float oldDelta=0;
            using(var renderer=new NativeStraRenderer())
            try
            {
                foreach(var sample in golden.gpuCases)
                {
                    string key=sample.width+"x"+sample.height;
                    if(!patterns.TryGetValue(key,out var texture))
                    {
                        texture=new Texture2D(sample.width,sample.height,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                        var pixels=new Color[sample.width*sample.height];
                        for(int y=0;y<sample.height;y++)for(int x=0;x<sample.width;x++)pixels[y*sample.width+x]=new Color((x+.5f)/sample.width,1-(y+.5f)/sample.height,.25f,.75f);
                        texture.SetPixels(pixels);texture.Apply();patterns.Add(key,texture);originals.Add(key,pixels);
                    }
                    var state=new NativeStraState{mode=sample.state[0],clock=sample.state[1],startFrames=sample.state[2],stopFrames=sample.state[3],remaining=sample.state[4]};
                    NativeStra.Parameters(state,sample.width,sample.height,out var values);parameters&=values.Zip(sample.values,(a,b)=>Math.Abs(a-b)).Max()<.000002f;
                    renderer.Probe(texture,target,sample.values,new Color(.8f,.6f,.4f,.5f));var actual=StraGpuRead(target);float error=0;
                    foreach(var point in sample.points){var color=actual[point.y*256+point.x];for(int channel=0;channel<4;channel++)error=Math.Max(error,Math.Abs(color[channel]-point.expected[channel]));}
                    MotionCheck("STRA original BNSH GPU "+key+" clock"+sample.state[1],error<.00004f,"max RGBA error "+error+", original "+golden.shaderSha256);
                    renderer.Probe(texture,target,sample.values,new Color(.8f,.6f,.4f,.5f),false);var control=StraGpuRead(target);
                    foreach(var point in sample.points)oldDelta=Math.Max(oldDelta,Math.Max(Math.Abs(control[point.y*256+point.x].r-actual[point.y*256+point.x].r),Math.Abs(control[point.y*256+point.x].g-actual[point.y*256+point.x].g)));
                }
                MotionCheck("STRA production20float parameters equal original362a0",parameters);
                MotionCheck("STRA absent UV program negative control differs",oldDelta>.001f,"max RGB delta "+oldDelta);
                var first=golden.gpuCases[0];var input=patterns[first.width+"x"+first.height];
                renderer.Probe(input,target,first.values,new Color(1,1,1,0));MotionCheck("STRA original zero-alpha discard preserves clear target",StraGpuRead(target).All(c=>c==Color.clear));
                foreach(var pair in patterns)preserved&=pair.Value.GetPixels().SequenceEqual(originals[pair.Key]);
                MotionCheck("STRA GPU fixture leaves both source textures untouched",preserved);
                MotionCheck("STRA probe restores caller active render texture",RenderTexture.active==active);
                var probeMaterial=new Material(Shader.Find("Moonlit/NativeStraProbe"));
                try
                {
                    NativeStraRenderer.ApplyToLayer(probeMaterial,null,1750,1750);bool off=probeMaterial.GetFloat("_NativeStraEnabled")==0;
                    NativeStraRenderer.ApplyToLayer(probeMaterial,new NativeStraState{mode=1},1750,1750,true);off&=probeMaterial.GetFloat("_NativeStraEnabled")==0;
                    NativeStraRenderer.ApplyToLayer(probeMaterial,new NativeStraState{mode=1},1750,1750);MotionCheck("STRA mode0 and original1a4 gate disable effect",off&&probeMaterial.GetFloat("_NativeStraEnabled")==1);
                }
                finally{Destroy(probeMaterial);}
                foreach(int channel in new[]{12,16})
                {
                    var values=(float[])first.values.Clone();values[channel]=0;renderer.Probe(input,target,values,Color.white);var actual=StraGpuRead(target);float error=0;
                    foreach(var point in first.points){var color=actual[point.y*256+point.x];float expected=channel==12?point.uv[0]:point.uv[1];error=Math.Max(error,Math.Abs((channel==12?color.r:color.g)-expected));}
                    MotionCheck("STRA original zero denominator disables axis "+channel,error<.00004f,"max coordinate error "+error);
                }
            }
            finally
            {
                RenderTexture.active=active;foreach(var texture in patterns.Values)Destroy(texture);target.Release();Destroy(target);
            }
        }
        // Adds seven Motion checks (including two MotionWaitLine checks). This
        // intentionally reaches Stage through actual Run, then toggles only the
        // saved source state while holding the same scene/clock/geometry.
        IEnumerator AuditNativeStraProduction(Chapter source)
        {
            bool priorManual=nativeGlobalFadeManual;nativeGlobalFadeManual=true;
            try
            {
            Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
            chapter=new Chapter{format=1,entryScene=1,firstDayScene=1,title="STRA original image fixture",media=source.media,animations=source.animations,filters=source.filters,lines=new[]{new Line{id=1,ja="原画像"},new Line{id=2,ja="原STRA"}},scenes=new[]{new Scene{id=1,name="STRA actual Run",sha256="isolated STRA",commands=new[]{C("ZZ","START"),C("STCH","11","BLACK","240","136","1000","255","1"),C("STCH","12","IMG2179","240","136","1000","255","518"),C("STZ4","12","1042","1042","1042","1042","0","0","0"),C("STCH","13","WHITE","240","136","50","255","600"),C("FADS","1","0"),C("ZM","$1"),C("STRA","12","1"),C("ZM","$2")}}}};
            NewGame(1);yield return MotionWaitLine(1);
            var view=stage.View(12);var size=view.rectTransform.sizeDelta;var pivot=view.rectTransform.pivot;var position=view.rectTransform.anchoredPosition;var scale=view.rectTransform.localScale;
            Advance();yield return MotionWaitLine(2);var material=view.material;
            MotionCheck("STRA actual Run enables only original source layer",material.GetFloat("_NativeStraEnabled")==1&&stage.View(13).material.GetFloat("_NativeStraEnabled")==0&&!machine.State.diagnostics.Any(d=>d.Contains("STRA")));
            MotionCheck("STRA keeps IMG2179 rectangle pivot position and scale",view.rectTransform.sizeDelta==size&&view.rectTransform.pivot==pivot&&view.rectTransform.anchoredPosition==position&&view.rectTransform.localScale==scale);
            Color32[] Pixels()
            {
                var image=new Texture2D(2,2,TextureFormat.RGBA32,false);
                try{image.LoadImage(stage.CapturePreviewPng(640,360));return image.GetPixels32();}finally{Destroy(image);}
            }
            // No coroutine yield occurs anywhere between these three renders:
            // Update/native clock cannot interleave. Capture the actual stage
            // synchronously too, instead of a screenshot helper that yields.
            var actual=machine.State.visibleLayers.Find(l=>l.slot==12);int waveMode=actual.nativeStra.mode;
            stage.Render();var enabled=Pixels();stage.SaveComposite(Path.Combine(SmokeRoot,"stra-production-enabled.png"));
            actual.nativeStra.mode=0;stage.Sync(machine.State);var control=Pixels();stage.SaveComposite(Path.Combine(SmokeRoot,"stra-production-disabled-control.png"));
            int changed=enabled.Zip(control,(a,b)=>a.r!=b.r||a.g!=b.g||a.b!=b.b?1:0).Sum();
            MotionCheck("STRA production state absent-program negative control changes GPU",changed>20,"changed640x360 pixels "+changed);
            actual.nativeStra.mode=waveMode;stage.Sync(machine.State);var restored=Pixels();
            MotionCheck("STRA same-frame GPU returns exactly after control",restored.SequenceEqual(enabled));
            MotionCheck("STRA production test uses actual1750x1750 IMG2179",machine.State.visibleLayers.Find(l=>l.slot==12).asset=="IMG2179"&&view.texture.width==1750&&view.texture.height==1750);
            }
            finally{nativeGlobalFadeManual=priorManual;}
        }
    }
}
