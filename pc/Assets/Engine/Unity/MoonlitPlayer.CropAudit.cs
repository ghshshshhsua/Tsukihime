using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    [Serializable] public sealed class CropGoldenSet {public string source;public CropGoldenCase[] cases;}
    [Serializable] public sealed class CropGoldenCase {public int[] crop;public int angle;public CropGoldenProbe[] probes;}
    [Serializable] public sealed class CropGoldenProbe {public int x,y;public float value;}
    [Serializable] public sealed class CropSourceSet {public CropSourceScene[] scenes;}
    [Serializable] public sealed class CropSourceScene {public int scene,line;public string text;public RuntimeState state;}
    [Serializable] public sealed class CropAuditReport {public bool passed,isolatedSaveDataChecked;public int probes,stableFrames;public float worstError;public string source;public List<MotionAuditCheck> checks=new List<MotionAuditCheck>();}
    public sealed partial class MoonlitPlayer
    {
        IEnumerator CropAudit()
        {
            uiAuditManual=true;Directory.CreateDirectory(SmokeRoot);var report=new CropAuditReport{isolatedSaveDataChecked=SaveRoot!=Application.persistentDataPath,source="Original AArch64 0x32e30 recorded mask draws and BORDER_PARTS alpha; static axis-aligned plus rotated mode 0/7 masks; actual scenes 240 line 416 and 326 line 738, 120 ticks each. Independent geometry/texture reconstruction, not original-console full-scene frame identity."};
            void Check(string name,bool passed,string detail=""){report.checks.Add(new MotionAuditCheck{name=name,passed=passed,detail=detail});if(!passed)Debug.LogError("CROP AUDIT "+name+": "+detail);}
            NewGame(300);StopExecution();menuOpen=true;var white=chapter.media.Single(m=>m.key=="WHITE");
            var golden=JsonUtility.FromJson<CropGoldenSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-crop-golden.json")));
            var rotated=JsonUtility.FromJson<CropGoldenSet>(File.ReadAllText(Path.Combine(SmokeRoot,"native-rotated-crop-golden.json")));golden.cases=golden.cases.Concat(rotated.cases).ToArray();
            foreach(var c in golden.cases)
            {
                var l=new Layer{slot=11,asset="WHITE",priority=110,centerX=white.centerX,centerY=white.centerY,cropX=c.crop[0],cropY=c.crop[1],cropWidth=c.crop[2],cropHeight=c.crop[3],cropMargin=c.crop[4],cropMode=c.crop[5],deformRotation=c.angle};
                var state=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{l},layers=new List<Layer>{l.Copy()}};stage.BeginTransition(state,0);yield return new WaitForEndOfFrame();
                var pixels=stage.CompositePixels(c.probes.Select(p=>new Vector2Int(p.x,p.y)).ToArray());float worst=0;string detail="";
                for(int i=0;i<pixels.Length;i++){float error=Mathf.Max(Mathf.Abs(pixels[i].r-c.probes[i].value),Mathf.Abs(pixels[i].g-c.probes[i].value),Mathf.Abs(pixels[i].b-c.probes[i].value));if(error>worst){worst=error;detail=c.probes[i].x+","+c.probes[i].y+" expected "+c.probes[i].value+" actual "+pixels[i];}}
                report.probes+=pixels.Length;report.worstError=Mathf.Max(report.worstError,worst);Check("Original crop mask "+string.Join(",",c.crop)+" angle "+c.angle,worst<=2.01f/255,detail+" error "+worst);
            }
            yield return AuditNativeCropModes(report);
            var scenes=JsonUtility.FromJson<CropSourceSet>(File.ReadAllText(Path.Combine(SmokeRoot,"crop-source-scenes.json")));
            foreach(var reference in scenes.scenes)
            {
                machine=new StoryMachine(chapter,reference.scene);machine.Restore(reference.state);ruby.SetText(machine.PageText());stage.BeginTransition(machine.State,0);yield return new WaitForEndOfFrame();
                Check("Source scene dialogue "+reference.scene,machine.State.lineId==reference.line&&machine.PageText()==reference.text);
                Check("Source inherited crop "+reference.scene,machine.State.visibleLayers.Where(l=>l.priority>0&&l.cropReference>=0).All(l=>{var basis=machine.State.visibleLayers.FirstOrDefault(p=>p.slot==l.cropReference);return basis!=null&&l.cropX==basis.cropX&&l.cropWidth==basis.cropWidth;}));
                stage.SaveComposite(Path.Combine(SmokeRoot,"crop-scene-"+reference.scene+"-line-"+reference.line+".png"));
                var points=new[]{new Vector2Int(200,500),new Vector2Int(632,500),new Vector2Int(640,500),new Vector2Int(790,500),new Vector2Int(1120,500),new Vector2Int(1284,500),new Vector2Int(1292,500),new Vector2Int(1778,500)};var before=stage.CompositePixels(points);float max=0;
                for(int frame=1;frame<=120;frame++){machine.Tick(1);stage.Sync(machine.State);var current=stage.CompositePixels(points);max=Mathf.Max(max,MotionDifference(before,current));report.stableFrames++;if(frame%30==0)yield return null;}
                Check("Scene static seam pixels over 120 native ticks "+reference.scene,max<=1.01f/255,"max delta "+max);
            }
            yield return CropShaderRegression(report);
            yield return AuditNativeTransparentCrop(report);
            yield return AuditNativeCompositionRt(report);
            yield return AuditNativeTransitionComposition(report);
            yield return AuditNativeMaskedTransitions(report);
            yield return AuditNativeCompositionBlend1(report);
            yield return AuditNativeCompositionBlend9(report);
            yield return AuditNativeCompositionComplex(report);
            yield return AuditNativeReferenceOpacity(report);
            Check("Audit isolated from user saves",report.isolatedSaveDataChecked);report.passed=report.checks.All(c=>c.passed);File.WriteAllText(Path.Combine(SmokeRoot,"crop-audit-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(report,true));Debug.Log("MOONLIT_CROP_AUDIT "+JsonUtility.ToJson(report));Application.Quit(report.passed?0:1);
        }
    }
}
