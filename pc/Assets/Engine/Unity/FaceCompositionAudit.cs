using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moonlit.Unity
{
    public sealed class FaceCompositionAudit : MonoBehaviour
    {
        [Serializable] sealed class Sample {public string key,basis;}
        [Serializable] sealed class Configuration {public string content,output;public Sample[] samples;}
        [Serializable] sealed class Result {public bool passed,tracking;public int pixelMatches,cpuMatches,cacheHits;public string error;}

        IEnumerator Start()
        {
            Application.runInBackground=true;
            string argument=Environment.GetCommandLineArgs().First(a=>a.StartsWith("--face-audit="));
            var config=JsonUtility.FromJson<Configuration>(File.ReadAllText(argument.Substring("--face-audit=".Length)));
            Directory.CreateDirectory(config.output);
            var report=new Result();
            yield return null;
            try
            {
                GameFiles.Initialize(Application.streamingAssetsPath,disableMods:true);
                var chapter=JsonUtility.FromJson<Chapter>(GameFiles.ReadAllText(Path.Combine(GameFiles.ContentRoot,"chapter.json")));
                using(var store=new ResourceStore(chapter,GameFiles.ContentRoot))
                {
                    for(int i=0;i<config.samples.Length;i++)
                    {
                        var sample=config.samples[i];
                        if(!store.UsesFaceComposition(sample.key))throw new InvalidDataException("Face did not use its patch: "+sample.key);
                        var expected=new Texture2D(2,2,TextureFormat.RGBA32,false,false);
                        Texture2D cpu=null;
                        try
                        {
                            if(!expected.LoadImage(File.ReadAllBytes(Path.Combine(config.content,store.Info(sample.key).path))))
                                throw new InvalidDataException("Cannot decode reference: "+sample.key);
                            var pixels=expected.GetPixels32();
                            var generated=store.Image(sample.key) as Texture2D;
                            RequireExactPixels(generated,expected,pixels,sample.key);
                            if(store.ImageHasTransparency(generated)!=pixels.Any(pixel=>pixel.a!=255))
                                throw new InvalidDataException("Incorrect transparency for "+sample.key);
                            report.pixelMatches++;
                            if(!ReferenceEquals(generated,store.Image(sample.key)))throw new InvalidDataException("Face cache failed: "+sample.key);
                            report.cacheHits++;
                            if(i<3)
                            {
                                cpu=store.ComposeFaceOnCpuForAudit(sample.key);
                                RequireExactPixels(cpu,expected,pixels,sample.key+" CPU fallback");
                                report.cpuMatches++;
                            }
                        }
                        finally{Destroy(expected);if(cpu!=null)Destroy(cpu);}
                        store.TrimImages(new HashSet<string>());
                    }
                    report.tracking=VerifyStageTracking(store,config.samples[0]);
                }
                report.passed=report.tracking&&report.pixelMatches==config.samples.Length&&report.cpuMatches==Math.Min(3,config.samples.Length);
            }
            catch(Exception error){report.error=error.ToString();Debug.LogError(error);}
            finally{GameFiles.Shutdown();}
            File.WriteAllText(Path.Combine(config.output,"face-composition-audit.json"),JsonUtility.ToJson(report,true));
            Application.Quit(report.passed?0:1);
        }

        static void RequireExactPixels(Texture2D actual,Texture2D expected,Color32[] reference,string label)
        {
            if(actual==null||actual.width!=expected.width||actual.height!=expected.height)
                throw new InvalidDataException("Unexpected canvas for "+label);
            var request=AsyncGPUReadback.Request(actual,0,TextureFormat.RGBA32);
            request.WaitForCompletion();
            if(request.hasError)throw new InvalidDataException("Cannot read generated texture: "+label);
            var pixels=request.GetData<Color32>();
            if(pixels.Length!=reference.Length)throw new InvalidDataException("Pixel count changed: "+label);
            for(int i=0;i<pixels.Length;i++)
            {
                var a=pixels[i];var b=reference[i];
                if(a.r!=b.r||a.g!=b.g||a.b!=b.b||a.a!=b.a)
                    throw new InvalidDataException("RGBA differs at pixel "+i+" for "+label);
            }
        }

        static bool VerifyStageTracking(ResourceStore store,Sample sample)
        {
            var holder=new GameObject("Face tracking fixture",typeof(RectTransform));
            try
            {
                var media=store.Info(sample.basis);
                var layer=new Layer{slot=11,asset=sample.basis,priority=110,centerX=media.centerX,centerY=media.centerY,x=240,y=136};
                var state=new RuntimeState();
                state.layers.Add(layer);
                using(var stage=new StageRenderer(holder.GetComponent<RectTransform>(),store))
                {
                    stage.Sync(state);
                    var rect=stage.View(layer.slot).rectTransform;
                    Vector2 origin=rect.anchoredPosition,size=rect.rect.size,pivot=rect.pivot;
                    layer.asset=sample.key;
                    stage.Sync(state);
                    if(stage.View(layer.slot).rectTransform!=rect||rect.anchoredPosition!=origin||
                        rect.rect.size!=size||rect.pivot!=pivot||stage.View(layer.slot).texture!=store.Image(sample.key))
                        return false;
                    layer.x+=20;layer.y-=15;layer.uniformScale=.7;layer.rotation=1200;
                    stage.Sync(state);
                    return rect.anchoredPosition!=origin&&rect.localScale.x<1&&rect.localRotation!=Quaternion.identity&&
                           stage.View(layer.slot).texture==store.Image(sample.key)&&rect.pivot==pivot;
                }
            }
            finally{Destroy(holder);}
        }
    }
}
