using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed class RuntimeBlurAudit:MonoBehaviour
 {
  [Serializable] public sealed class Configuration{public string content,output,packageRoot;public string[] keys;public int previews=12;}
  [Serializable] public sealed class Result{public string key,error;public bool passed,cacheHit,generatedFromPackage;public double meanError,alphaError,milliseconds;public int p99,width,height;}
  static string Argument(string name)=>Environment.GetCommandLineArgs().First(a=>a.StartsWith(name+"=")).Substring(name.Length+1);
  IEnumerator Start()
  {
   Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
   var cfg=JsonUtility.FromJson<Configuration>(File.ReadAllText(Argument("--blur-audit")));
   Directory.CreateDirectory(cfg.output);
   var chapter=JsonUtility.FromJson<Chapter>(File.ReadAllText(Path.Combine(cfg.content,"chapter.json")));
   bool packed=!string.IsNullOrEmpty(cfg.packageRoot);
   if(packed)GameFiles.Initialize(cfg.packageRoot,disableMods:true);
   using(var store=new ResourceStore(chapter,packed?GameFiles.ContentRoot:cfg.content))using(var blur=new NativeVariantBlur())using(var log=new StreamWriter(Path.Combine(cfg.output,"results.jsonl"),false))
   {
    int count=0;
    foreach(string key in cfg.keys)
    {
     var row=new Result{key=key};RenderTexture generated=null;Texture2D original=null,g=null,o=null;
     try
     {
      var v=store.Info(key);var basis=store.Info(v.variantBase);var source=store.Image(basis.key);var watch=Stopwatch.StartNew();
      generated=packed?store.Image(key) as RenderTexture:blur.Generate(source,basis,v);
      if(generated==null)throw new InvalidDataException("Expected a generated GPU image");
      row.milliseconds=watch.Elapsed.TotalMilliseconds;row.width=generated.width;row.height=generated.height;
      row.generatedFromPackage=packed&&!GameFiles.Exists(store.VirtualPathFor(key));row.cacheHit=!packed||ReferenceEquals(generated,store.Image(key));
      original=new Texture2D(2,2,TextureFormat.RGBA32,false,false);if(!original.LoadImage(File.ReadAllBytes(Path.Combine(cfg.content,v.path))))throw new InvalidDataException("Original cannot decode");
      g=Thumbnail(generated);o=Thumbnail(original);Compare(g.GetPixels32(),o.GetPixels32(),row);
      row.passed=row.width==original.width&&row.height==original.height&&row.meanError<=2.0&&row.alphaError<=1.5&&row.p99<=12&&row.cacheHit&&(!packed||row.generatedFromPackage);
      if(count<cfg.previews){File.WriteAllBytes(Path.Combine(cfg.output,key+"-generated.png"),g.EncodeToPNG());File.WriteAllBytes(Path.Combine(cfg.output,key+"-original.png"),o.EncodeToPNG());}
     }
     catch(Exception e){row.error=e.ToString();row.passed=false;}
     finally{if(generated!=null&&!packed){generated.Release();Destroy(generated);}if(original!=null)Destroy(original);if(g!=null)Destroy(g);if(o!=null)Destroy(o);}
     log.WriteLine(JsonUtility.ToJson(row));log.Flush();count++;
     store.TrimImages(new HashSet<string>());
     if(count%20==0)UnityEngine.Debug.Log("BLUR_PROGRESS "+count+"/"+cfg.keys.Length);
     yield return null;
    }
   }
   if(packed)GameFiles.Shutdown();
   File.WriteAllText(Path.Combine(cfg.output,"completed.txt"),cfg.keys.Length.ToString());Application.Quit(0);
  }
  static Texture2D Thumbnail(Texture source)
  {
   int w=Mathf.Max(1,Mathf.RoundToInt(source.width*Mathf.Min(1,1024f/Mathf.Max(source.width,source.height))));
   int h=Mathf.Max(1,Mathf.RoundToInt((float)source.height/source.width*w));
   var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
   try{Graphics.Blit(source,rt);RenderTexture.active=rt;var t=new Texture2D(w,h,TextureFormat.RGBA32,false,true);t.ReadPixels(new Rect(0,0,w,h),0,0);t.Apply();return t;}
   finally{RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);}
  }
  static void Compare(Color32[] generated,Color32[] expected,Result r)
  {
   if(generated.Length!=expected.Length)throw new InvalidDataException("Thumbnail dimensions differ");
   long[] hist=new long[256];double error=0,alpha=0;long samples=0;
   for(int i=0;i<generated.Length;i++)
   {
    var a=generated[i];var b=expected[i];if(Math.Max(a.a,b.a)<2)continue;
    alpha+=Math.Abs(a.a-b.a);samples++;
    for(int channel=0;channel<3;channel++)
    {
     int ac=channel==0?a.r:channel==1?a.g:a.b,bc=channel==0?b.r:channel==1?b.g:b.b;
     double black=Math.Abs(ac*a.a/255.0-bc*b.a/255.0);
     double white=Math.Abs(ac*a.a/255.0+255-a.a-(bc*b.a/255.0+255-b.a));
     double e=Math.Max(black,white);error+=e;hist[Math.Min(255,(int)Math.Ceiling(e))]++;
    }
   }
   if(samples==0){r.meanError=r.alphaError=0;r.p99=0;return;}
   r.meanError=error/(samples*3);r.alphaError=alpha/samples;long accumulated=0;
   for(int i=0;i<256;i++){accumulated+=hist[i];if(accumulated>=samples*3*.99){r.p99=i;break;}}
  }
 }
}
