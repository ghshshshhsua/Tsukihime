using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    [Serializable] public sealed class CropModeGoldenSet{public string source;public CropModeGoldenCase[] cases;}
    [Serializable] public sealed class CropModeGoldenCase{public int[] crop;public int angle;public CropModeGoldenProbe[] probes;}
    [Serializable] public sealed class CropModeGoldenProbe{public int x,y;public float[] rgb;public float mask;}
    public sealed partial class MoonlitPlayer
    {
        // Parent invokes from CropAudit after original 0/7 mask cases.
        IEnumerator AuditNativeCropModes(CropAuditReport report)
        {
            var path=Path.Combine(SmokeRoot,"native-crop-modes-golden.json");
            var golden=JsonUtility.FromJson<CropModeGoldenSet>(File.ReadAllText(path));
            var white=chapter.media.Single(m=>m.key=="WHITE");
            foreach(var c in golden.cases)
            {
                var l=new Layer{slot=11,asset="WHITE",priority=110,centerX=white.centerX,centerY=white.centerY,cropX=c.crop[0],cropY=c.crop[1],cropWidth=c.crop[2],cropHeight=c.crop[3],cropMargin=c.crop[4],cropMode=c.crop[5],deformRotation=c.angle};
                var state=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{l},layers=new List<Layer>{l.Copy()}};
                stage.BeginTransition(state,0);yield return new WaitForEndOfFrame();
                var pixels=stage.CompositePixels(c.probes.Select(p=>new Vector2Int(p.x,p.y)).ToArray());float worst=0;string detail="";
                for(int i=0;i<pixels.Length;i++)
                {
                    float error=Mathf.Max(Mathf.Abs(pixels[i].r-c.probes[i].rgb[0]),Mathf.Abs(pixels[i].g-c.probes[i].rgb[1]),Mathf.Abs(pixels[i].b-c.probes[i].rgb[2]));
                    if(error>worst){worst=error;detail=c.probes[i].x+","+c.probes[i].y+" expected "+string.Join(",",c.probes[i].rgb)+" actual "+pixels[i];}
                }
                report.probes+=pixels.Length;report.worstError=Mathf.Max(report.worstError,worst);
                bool passed=worst<=2.01f/255;string name="Original colored crop mode "+c.crop[5]+" angle "+c.angle;
                report.checks.Add(new MotionAuditCheck{name=name,passed=passed,detail=detail+" error "+worst});
                if(!passed)Debug.LogError("CROP MODE AUDIT "+name+": "+detail+" error "+worst);
            }
        }
    }
}
