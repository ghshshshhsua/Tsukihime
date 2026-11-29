using System;
using System.Collections.Generic;
using System.IO;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class ResourceStore
 {
  readonly Dictionary<string,Texture2D> storyEffectTextures=new Dictionary<string,Texture2D>();
  public Texture2D StoryEffect(string name)
  {
   if(storyEffectTextures.TryGetValue(name,out var t))return t;
   t=new Texture2D(2,2,TextureFormat.RGBA32,false,true){name="Original "+name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
   if(!t.LoadImage(GameFiles.ReadAllBytes(Path.Combine(supportRoot,"NativeEffects",name+".png")),true)){UnityEngine.Object.Destroy(t);throw new InvalidDataException(name);}
   storyEffectTextures.Add(name,t);return t;
  }
  public void DisposeStoryEffects(){foreach(var t in storyEffectTextures.Values)UnityEngine.Object.Destroy(t);storyEffectTextures.Clear();}
 }
 internal static class NativeStoryEffectMaterial
 {
  public static void Apply(Material m,Layer layer,ResourceStore resources,int topMaskResource=-1,bool ordinary=false,bool cropped=false)
  {
   // 36520 count0 never calls a7190, including its cropped path. RULE is
   // a global texture binding written by 4b4c0, not the packed layer index.
   bool top=!ordinary&&layer.nativeTopMask>=0&&topMaskResource>=0;
   m.SetFloat("_TopMaskEnabled",top?1:0);
   m.SetTexture("_TopRule",top?resources.TransitionMask(topMaskResource+1):Texture2D.whiteTexture);
   m.SetFloat("_TopMaskMode",(layer.nativeTopMask>>12)&7);m.SetFloat("_TopMaskAlpha",(float)layer.alpha);
   // Cropped count0 keeps the normal image/mask/exalpha queue.
   var n=layer.nativeNoise;bool noise=n!=null&&n.mode!=0&&(!ordinary||!cropped);
   m.SetFloat("_NoiseEnabled",noise?1:0);
   if(noise){m.SetTexture("_NoiseTex",resources.StoryEffect(n.mode%10==2?"noise-2":"noise-1"));m.SetVector("_NoiseParameters",new Vector4(n.offsetX,n.offsetY,n.frame,0));}
  }
 }
}
