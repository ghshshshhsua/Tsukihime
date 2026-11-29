using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    [Serializable] public sealed class NativeCompositionRtGpuSet {public string source;public NativeCompositionRtGpuCase[] cases,coloredCenters;public NativeCompositionRtGpuCase fullCrop;}
    [Serializable] public sealed class NativeCompositionRtGpuCase {public int cropMode;public float firstAlpha,secondAlpha;public int[] background;public float[] result,edgeResult,p2,group,alphaTarget,p3;}
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditNativeCompositionRt(CropAuditReport report)
        {
            bool legacy=Environment.GetCommandLineArgs().Contains("--moonlit-composition-legacy");
            var reference=JsonUtility.FromJson<NativeCompositionRtGpuSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-composition-rt-gpu.json")));
            void Check(string name,bool pass,string detail=""){report.checks.Add(new MotionAuditCheck{name="Group RT: "+name,passed=pass,detail=detail});if(!pass)Debug.LogError("GROUP RT AUDIT "+name+": "+detail);}
            float Error(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
            Color Rgba(float[] value)=>new Color(value[0],value[1],value[2],value[3]);
            float RgbaError(Color a,float[] b)=>Mathf.Max(Error(a,Rgba(b)),Mathf.Abs(a.a-b[3]));
            var white=resources.Info("WHITE");
            Layer Layer(int slot,int priority)=>new Layer{slot=slot,asset="WHITE",priority=priority,centerX=white.centerX,centerY=white.centerY};
            var background=Layer(1,50);var first=Layer(11,110);var second=Layer(12,120);second.cropReference=first.slot;
            foreach(var layer in new[]{first,second}){layer.cropX=400;layer.cropY=200;layer.cropWidth=800;layer.cropHeight=600;layer.cropMode=0;layer.cropMargin=30;}
            // Golden starts at36520 with a centered source. Invert the preceding
            // original37f50 reference-crop translation, keeping that draw input.
            second.x=240-400.0/4;second.y=(540-200.0)*272/1080;
            var state=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{background,first,second}};
            Texture2D Texture(string name,Color32 color){var t=new Texture2D(1,1,TextureFormat.RGBA32,false,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};t.SetPixels32(new[]{color});t.Apply();return t;}
            var red=Texture("Original noalpha positive source red",new Color32(255,0,0,64));var green=Texture("Original noalpha positive source green",new Color32(0,255,0,64));var back=Texture("Independent group backdrop",new Color32(0,0,0,255));
            var quadrants=new Texture2D(2,2,TextureFormat.RGBA32,false,false){name="Original unit-quad UV plumbing",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};quadrants.SetPixels32(new[]{new Color32(255,0,0,64),new Color32(255,255,0,64),new Color32(0,0,255,64),new Color32(0,255,0,64)});quadrants.Apply();
            var center=new Vector2Int(800,579);var innerEdge=new Vector2Int(405,579);var outside=new Vector2Int(300,579);
            void Setup(){stage.BeginTransition(state,0);stage.View(1).texture=back;stage.View(11).texture=red;stage.View(12).texture=green;stage.Render();}
            try
            {
                first.alpha=1;second.alpha=.001;Setup();stage.View(11).texture=quadrants;stage.Render();yield return new WaitForEndOfFrame();
                // Original unit quad/vertex bytecode preserves normalized UVs on
                // this full-screen source. The follower's quantized alpha is0.
                var quadPixels=stage.CompositePixels(new[]{new Vector2Int(500,350),new Vector2Int(1100,350),new Vector2Int(500,750),new Vector2Int(1100,750)});var quadExpected=new[]{Color.red,new Color(1,1,0,1),Color.blue,Color.green};float quadError=0;for(int i=0;i<4;i++)quadError=Mathf.Max(quadError,Error(quadPixels[i],quadExpected[i]));report.probes+=4;
                Check("production strict route selects eleven native jobs",stage.CompositionRt.Plans.Count==1&&stage.CompositionRt.Plans[0].jobs.Count==11&&(legacy||quadError<=2.1f/255),"Four asymmetric UV samples error "+quadError+"; old-path control skips the new noalpha UV brightness equation.");
                foreach(var sample in reference.cases)
                {
                    var backdrop=new Color32((byte)sample.background[0],(byte)sample.background[1],(byte)sample.background[2],(byte)sample.background[3]);float firstAlpha=sample.firstAlpha,secondAlpha=sample.secondAlpha;
                    back.SetPixels32(new[]{backdrop});back.Apply();first.alpha=firstAlpha;second.alpha=secondAlpha;Setup();yield return new WaitForEndOfFrame();
                    Color bg=backdrop;var expected=Rgba(sample.result);
                    var pixels=stage.CompositePixels(new[]{center,innerEdge,outside});float error=Mathf.Max(Error(pixels[0],expected),Error(pixels[1],Rgba(sample.edgeResult)));report.probes+=3;report.worstError=Mathf.Max(report.worstError,error);
                    string label="background "+backdrop.b+" alpha "+firstAlpha+","+secondAlpha;
                    Check("original source-copy and deferred-alpha pixels "+label,error<=3.1f/255,"expected "+expected+" center "+pixels[0]+" edge "+pixels[1]+" legacy="+legacy);
                    Check("outside crop preserves backdrop "+label,Error(pixels[2],bg)<=2.1f/255,"expected "+bg+" got "+pixels[2]);
                    if(legacy)Check("private scratch RGBA "+label,true,"Old-path negative control does not allocate private RTs; only final screen pixel checks are expected to fail.");
                    else
                    {
                        var p2=stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.P2,center.x,center.y);var group=stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Group,center.x,center.y);var alpha=stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.Alpha,center.x,center.y);var final=stage.CompositionRt.Pixel(11,NativeCompositionRtTarget.P3,center.x,center.y);report.probes+=4;
                        bool correct=RgbaError(p2,sample.p2)<=1.1f/255&&RgbaError(group,sample.group)<=2.1f/255&&RgbaError(alpha,sample.alphaTarget)<=1.1f/255&&RgbaError(final,sample.p3)<=2.1f/255;
                        Check("private scratch RGBA "+label,correct,"P2 "+p2+" G "+group+" A "+alpha+" P3 "+final);
                    }
                }
                // Colored borders now use the proven full group route. Center
                // pixels must retain noalpha copy and quantized follower alpha.
                first.alpha=1;second.alpha=.5;first.cropMode=second.cropMode=1;Setup();yield return new WaitForEndOfFrame();
                float oldA=64f/255,oldB=oldA*.5f;Color oldBg=new Color32(32,64,128,255);Color oldExpected=new Color((oldA+oldBg.r*(1-oldA))*(1-oldB),oldB+oldBg.g*(1-oldA)*(1-oldB),oldBg.b*(1-oldA)*(1-oldB),1);
                var fallback=stage.CompositePixel(center.x,center.y);report.probes++;
                var supportedExpected=legacy?oldExpected:Rgba(reference.coloredCenters.Single(c=>c.cropMode==1).result);var borderExpected=legacy?oldExpected:supportedExpected;
                Check("colored-border mode uses original group center pixels",stage.CompositionRt.Plans.Count==1&&Error(fallback,borderExpected)<=3.1f/255,"expected "+borderExpected+" actual "+fallback+" legacy="+legacy);
            }
            finally{stage.BeginTransition(new RuntimeState(),0);UnityEngine.Object.Destroy(red);UnityEngine.Object.Destroy(green);UnityEngine.Object.Destroy(back);UnityEngine.Object.Destroy(quadrants);}
        }
    }
}


