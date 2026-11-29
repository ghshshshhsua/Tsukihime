using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        // Reuse established independent bytecode goldens; UI checks are outside this render regression.
        IEnumerator CropShaderRegression(CropAuditReport report)
        {
            audit=new AuditReport{width=Screen.width,height=Screen.height};
            Command C(string op,params string[] args)=>new Command{op=op,args=args,source=op};
            Chapter Fixture(params Command[] commands)=>new Chapter{format=1,entryScene=1,media=chapter.media,lines=new[]{new Line{id=1,ja="演出の検証"}},scenes=new[]{new Scene{id=1,name="crop render regression",sha256="crop render regression",commands=new[]{C("ZZ","START")}.Concat(commands).ToArray()}}};
            var golden=JsonUtility.FromJson<FilterGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-filter-golden.json")));
            var probeTexture=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var probeLayer=new Layer{slot=11,asset="BLACK",priority=110,centerX=320,centerY=181};var probeState=new RuntimeState();probeState.layers.Add(probeLayer);stage.BeginTransition(probeState,0);
            int sampleCount=0,mismatches=0;float maxError=0;string filterWorst="";
            foreach(var test in golden.samples)
            {
                probeLayer.filter=test.filter;probeLayer.brightness=test.brightness;probeLayer.contrast=test.contrast;probeLayer.red=test.filter==1?test.fill[0]:1;probeLayer.green=test.filter==1?test.fill[1]:1;probeLayer.blue=test.filter==1?test.fill[2]:1;
                var targetBefore=RenderTexture.active;stage.Sync(probeState);AuditCheckResultIfTargetChanged(targetBefore);
                var color=new Color(test.color[0]/255f,test.color[1]/255f,test.color[2]/255f,1);probeTexture.SetPixels(new[]{color,color,color,color});probeTexture.Apply();stage.View(11).texture=probeTexture;stage.Render();var actual=stage.CompositePixel(960,540);
                float difference=Mathf.Max(Mathf.Abs(actual.r-test.result[0]),Mathf.Abs(actual.g-test.result[1]),Mathf.Abs(actual.b-test.result[2]));
                if(difference>2.5f/255)mismatches++;if(difference>maxError){maxError=difference;filterWorst="filter="+test.filter+" input="+color+" brightness="+test.brightness+" contrast="+test.contrast+" GPU="+actual+" native="+string.Join(",",test.result);}
                if(++sampleCount%16==0)yield return null;
            }
            AuditCheckResult("GPU filters match original bytecode scalar samples",mismatches==0,"samples="+sampleCount+" mismatches="+mismatches+" maxError="+maxError+" filterWorst="+filterWorst);stage.View(11).texture=Texture2D.whiteTexture;Destroy(probeTexture);
            var blendGolden=JsonUtility.FromJson<BlendGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-blend-golden.json")));
            var backgroundTexture=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};var foregroundTexture=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            probeLayer.filter=0;probeLayer.brightness=probeLayer.contrast=probeLayer.red=probeLayer.green=probeLayer.blue=1;var foregroundLayer=new Layer{slot=12,asset="BLACK",priority=120,centerX=320,centerY=181};probeState.layers.Add(foregroundLayer);
            int blendCount=0,blendMismatches=0;float blendMax=0;string blendWorst="";var failedBlendSamples=new List<string>();
            foreach(var test in blendGolden.samples)
            {
                foregroundLayer.blend=test.blend;foregroundLayer.alpha=test.opacity/255f;stage.Sync(probeState);
                var bg=new Color(test.background[0]/255f,test.background[1]/255f,test.background[2]/255f,1);var fg=new Color(test.color[0]/255f,test.color[1]/255f,test.color[2]/255f,test.textureAlpha/255f);
                backgroundTexture.SetPixels(new[]{bg,bg,bg,bg});foregroundTexture.SetPixels(new[]{fg,fg,fg,fg});backgroundTexture.Apply();foregroundTexture.Apply();stage.View(11).texture=backgroundTexture;stage.View(12).texture=foregroundTexture;stage.Render();var actual=stage.CompositePixel(960,540);
                float difference=Mathf.Max(Mathf.Abs(actual.r-test.result[0]),Mathf.Abs(actual.g-test.result[1]),Mathf.Abs(actual.b-test.result[2]));string detail="blend="+test.blend+" background="+bg+" source="+fg+" opacity="+test.opacity+" GPU="+actual+" native="+string.Join(",",test.result);
                if(difference>2.5f/255){blendMismatches++;failedBlendSamples.Add(detail);}if(difference>blendMax){blendMax=difference;blendWorst=detail;}if(++blendCount%16==0)yield return null;
            }
            AuditCheckResult("GPU blends match original bytecode scalar samples",blendMismatches==0,"samples="+blendCount+" mismatches="+blendMismatches+" maxError="+blendMax+" worst="+blendWorst);File.WriteAllLines(Path.Combine(SmokeRoot,"native-blend-differences-"+Screen.width+"x"+Screen.height+".txt"),failedBlendSamples);stage.View(11).texture=stage.View(12).texture=Texture2D.whiteTexture;Destroy(backgroundTexture);Destroy(foregroundTexture);
            // Named variants have their own dimensions and fractional centers. Read the real GPU image.
            var variantGolden=JsonUtility.FromJson<VariantGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-variant-golden.json")));
            var variantState=new RuntimeState();var variantLayer=new Layer{slot=12,asset="IMG0813",priority=120,uniformScale=.5};variantState.layers.Add(variantLayer);
            int variantCount=0,variantMismatches=0;float variantMax=0;string variantWorst="";
            foreach(var test in variantGolden.samples)
            {
                var info=resources.Info(test.key);variantLayer.asset=test.key;variantLayer.centerX=info.centerX;variantLayer.centerY=info.centerY;var sampleState=variantState;
                if(test.pivotArgs!=null&&test.pivotArgs.Length>0)
                {
                    var pivotVm=new StoryMachine(Fixture(C("STPV",test.pivotArgs),C("ZM","$1")));var pivotCopy=variantLayer.Copy();pivotCopy.slot=int.Parse(test.pivotArgs[0]);pivotVm.State.layers.Add(pivotCopy);pivotVm.State.visibleLayers.Add(pivotCopy.Copy());pivotVm.State.stageCommitted=true;
                    for(int n=0;n<20&&!pivotVm.State.awaitingLine;n++)pivotVm.Step();sampleState=pivotVm.State;
                }
                stage.BeginTransition(sampleState,0);
                var actual=stage.CompositePixel(test.x,test.y);float difference=Mathf.Max(Mathf.Abs(actual.r-test.result[0]),Mathf.Abs(actual.g-test.result[1]),Mathf.Abs(actual.b-test.result[2]));
                if(difference>3f/255)variantMismatches++;if(difference>variantMax){variantMax=difference;variantWorst=test.key+" pixel="+test.x+","+test.y+" GPU="+actual+" source="+string.Join(",",test.result);}if(++variantCount%25==0)yield return null;
            }
            AuditCheckResult("GPU named variants and STPV preserve source pixels and centers",variantMismatches==0,"samples="+variantCount+" mismatches="+variantMismatches+" maxError="+variantMax+" worst="+variantWorst);
            foreach(var check in audit.checks)report.checks.Add(new MotionAuditCheck{name=check.name,passed=check.passed,detail=check.detail});
        }
    }
}
