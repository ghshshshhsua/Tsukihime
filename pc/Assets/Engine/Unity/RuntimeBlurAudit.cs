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
  [Serializable] public sealed class Configuration
  {public string content,output,packageRoot;public string[] keys;public int previews=12;public bool compareStored,alignResolutions;public ResolutionPair[] resolutionPairs;}
  [Serializable] public sealed class ResolutionPair{public string key,basis;public float shiftU,shiftV;}
  [Serializable] public sealed class Result{public string key,error;public bool passed,cacheHit,generatedFromPackage;public double meanError,alphaError,milliseconds;public int p99,width,height;public float shiftU,shiftV;}
  static string Argument(string name)=>Environment.GetCommandLineArgs().First(a=>a.StartsWith(name+"=")).Substring(name.Length+1);
  IEnumerator Start()
  {
   Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
   var cfg=JsonUtility.FromJson<Configuration>(File.ReadAllText(Argument("--blur-audit")));
   Directory.CreateDirectory(cfg.output);
   var chapter=JsonUtility.FromJson<Chapter>(File.ReadAllText(Path.Combine(cfg.content,"chapter.json")));
   bool packed=!string.IsNullOrEmpty(cfg.packageRoot),strictComparison=cfg.compareStored;
   var resolutions=(cfg.resolutionPairs??Array.Empty<ResolutionPair>()).ToDictionary(pair=>pair.key,StringComparer.OrdinalIgnoreCase);
   if(strictComparison&&!packed)throw new InvalidDataException("Stored variant comparison requires a mounted pack");
   if(packed)GameFiles.Initialize(cfg.packageRoot,disableMods:true);
   using(var store=new ResourceStore(chapter,packed?GameFiles.ContentRoot:cfg.content))using(var blur=new NativeVariantBlur())using(var log=new StreamWriter(Path.Combine(cfg.output,"results.jsonl"),false))
   {
    int count=0;
    foreach(string key in cfg.keys)
    {
     var row=new Result{key=key};RenderTexture generated=null;Texture2D original=null,g=null,o=null;
     try
     {
      var v=store.Info(key);
      bool resize=resolutions.TryGetValue(key,out var resolution);
      var basis=store.Info(resize?resolution.basis:v.variantBase);var source=store.Image(basis.key);var watch=Stopwatch.StartNew();
      bool checkPackRecipe=packed&&!strictComparison;
      if(checkPackRecipe)generated=store.Image(key) as RenderTexture;
      else generated=resize?blur.ResizeSprite(source,basis,v):blur.Generate(source,basis,v);
      if(generated==null)throw new InvalidDataException("Expected a generated GPU image");
      row.milliseconds=watch.Elapsed.TotalMilliseconds;row.width=generated.width;row.height=generated.height;
      row.generatedFromPackage=checkPackRecipe&&!GameFiles.Exists(store.VirtualPathFor(key));row.cacheHit=!checkPackRecipe||ReferenceEquals(generated,store.Image(key));
      byte[] originalBytes=strictComparison?GameFiles.ReadAllBytes(store.VirtualPathFor(key)):File.ReadAllBytes(Path.Combine(cfg.content,v.path));
      original=new Texture2D(2,2,TextureFormat.RGBA32,false,false);if(!original.LoadImage(originalBytes))throw new InvalidDataException("Original cannot decode");
      int limit=strictComparison?1600:1024;
      g=Thumbnail(generated,limit);o=Thumbnail(original,limit);Compare(g.GetPixels32(),o.GetPixels32(),row,g.width,strictComparison);
      double maxMean=strictComparison?1.25:2.0,maxAlpha=strictComparison?.75:1.5;
      int maxP99=strictComparison?8:12;
      if(strictComparison&&resize&&cfg.alignResolutions&&(row.meanError>maxMean||row.alphaError>maxAlpha||row.p99>maxP99))
      {
       var shift=FindSpriteShift(g.GetPixels32(),o.GetPixels32(),g.width,g.height,v.width,v.height);
       row.shiftU=shift.x;row.shiftV=shift.y;
       if(shift.sqrMagnitude>0)
       {
        generated.Release();Destroy(generated);generated=null;
        Destroy(g);g=null;
        generated=blur.ResizeSprite(source,basis,v,shift.x,shift.y);
        g=Thumbnail(generated,limit);
        Compare(g.GetPixels32(),o.GetPixels32(),row,g.width,true);
       }
      }
      row.passed=row.width==original.width&&row.height==original.height&&row.meanError<=maxMean&&row.alphaError<=maxAlpha&&row.p99<=maxP99&&row.cacheHit&&(!checkPackRecipe||row.generatedFromPackage);
      if(count<cfg.previews){File.WriteAllBytes(Path.Combine(cfg.output,key+"-generated.png"),g.EncodeToPNG());File.WriteAllBytes(Path.Combine(cfg.output,key+"-original.png"),o.EncodeToPNG());}
     }
     catch(Exception e){row.error=e.ToString();row.passed=false;}
     finally{if(generated!=null&&(!packed||strictComparison)){generated.Release();Destroy(generated);}if(original!=null)Destroy(original);if(g!=null)Destroy(g);if(o!=null)Destroy(o);}
     log.WriteLine(JsonUtility.ToJson(row));log.Flush();count++;
     store.TrimImages(new HashSet<string>());
     if(count%20==0)UnityEngine.Debug.Log("BLUR_PROGRESS "+count+"/"+cfg.keys.Length);
     yield return null;
    }
   }
   if(packed)GameFiles.Shutdown();
   File.WriteAllText(Path.Combine(cfg.output,"completed.txt"),cfg.keys.Length.ToString());Application.Quit(0);
  }
  static Texture2D Thumbnail(Texture source,int limit)
  {
   int w=Mathf.Max(1,Mathf.RoundToInt(source.width*Mathf.Min(1,(float)limit/Mathf.Max(source.width,source.height))));
   int h=Mathf.Max(1,Mathf.RoundToInt((float)source.height/source.width*w));
   var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
   try{Graphics.Blit(source,rt);RenderTexture.active=rt;var t=new Texture2D(w,h,TextureFormat.RGBA32,false,true);t.ReadPixels(new Rect(0,0,w,h),0,0);t.Apply();return t;}
   finally{RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);}
  }
  static void Compare(Color32[] generated,Color32[] expected,Result r,int width,bool checkerboard)
  {
   if(generated.Length!=expected.Length)throw new InvalidDataException("Thumbnail dimensions differ");
   long[] hist=new long[256];long error=0,alpha=0,samples=0;
   int stride=checkerboard?2:1;
   for(int y=0;y<generated.Length/width;y++)
   for(int x=checkerboard?y%2:0;x<width;x+=stride)
   {
    int i=y*width+x;
    var a=generated[i];var b=expected[i];if(Math.Max(a.a,b.a)<2)continue;
    int alphaDelta=b.a-a.a;
    alpha+=Math.Abs(alphaDelta);samples++;
    int whiteOffset=255*alphaDelta;
    Accumulate(a.r*a.a-b.r*b.a,whiteOffset,hist,ref error);
    Accumulate(a.g*a.a-b.g*b.a,whiteOffset,hist,ref error);
    Accumulate(a.b*a.a-b.b*b.a,whiteOffset,hist,ref error);
   }
   if(samples==0){r.meanError=r.alphaError=0;r.p99=0;return;}
   r.meanError=error/(samples*765.0);r.alphaError=alpha/(double)samples;long accumulated=0;
   for(int i=0;i<256;i++){accumulated+=hist[i];if(accumulated>=samples*3*.99){r.p99=i;break;}}
  }
  static void Accumulate(int black,int whiteOffset,long[] histogram,ref long sum)
  {
   int difference=Math.Max(Math.Abs(black),Math.Abs(black+whiteOffset));
   sum+=difference;histogram[(difference+254)/255]++;
  }
  static Vector2 FindSpriteShift(Color32[] generated,Color32[] expected,int width,int height,int targetWidth,int targetHeight)
  {
   // Score only translation, and retain the target's authored pivot and canvas.
   // The resulting transform is re-rendered and compared at audit resolution.
   int stride=Math.Max(1,Math.Min(width,height)/36);
   float maxX=3f*width/targetWidth,maxY=3f*height/targetHeight;
   double Score(float dx,float dy)
   {
    double error=0;
    int ix=(int)Math.Floor(dx),iy=(int)Math.Floor(dy);
    float fx=dx-ix,fy=dy-iy;
    for(int y=4;y<height-4;y+=stride)
    for(int x=4;x<width-4;x+=stride)
    {
     var b=expected[y*width+x];
     int at=(y+iy)*width+x+ix;
     var a0=generated[at];var a1=generated[at+1];var a2=generated[at+width];var a3=generated[at+width+1];
     float alpha=Mathf.Lerp(Mathf.Lerp(a0.a,a1.a,fx),Mathf.Lerp(a2.a,a3.a,fx),fy);
     float luma=Mathf.Lerp(Mathf.Lerp(PremultipliedLuma(a0),PremultipliedLuma(a1),fx),
                          Mathf.Lerp(PremultipliedLuma(a2),PremultipliedLuma(a3),fx),fy);
     error+=Math.Abs(alpha-b.a)+Math.Abs(luma-PremultipliedLuma(b));
    }
    return error;
   }
   Vector2 best=Vector2.zero;
   double bestError=Score(0,0);
   for(int step=0;step<2;step++)
   {
    Vector2 center=best;
    int radius=step==0?3:2;
    float interval=step==0?1:.25f;
    for(int y=-radius;y<=radius;y++)
    for(int x=-radius;x<=radius;x++)
    {
     float dx=Mathf.Clamp(center.x+x*interval,-maxX,maxX),dy=Mathf.Clamp(center.y+y*interval,-maxY,maxY);
     double error=Score(dx,dy);
     if(error<bestError){best=new Vector2(dx,dy);bestError=error;}
    }
   }
   return new Vector2(best.x/width,best.y/height);
  }
  static float PremultipliedLuma(Color32 c)=>(c.r*.2126f+c.g*.7152f+c.b*.0722f)*c.a/255;
 }
}
