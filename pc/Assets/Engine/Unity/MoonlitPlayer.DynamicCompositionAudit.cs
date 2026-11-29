using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
 public sealed partial class MoonlitPlayer
 {
  IEnumerator DynamicCompositionRegression(Action<string,bool,string> check)
  {
   StopExecution();StopAudio();StopTitleMovie();menuOpen=false;menu.gameObject.SetActive(false);
   var white=resources.Info("WHITE");
   Layer LayerAt(int slot,int priority)=>new Layer{slot=slot,asset="WHITE",priority=priority,centerX=white.centerX,centerY=white.centerY,cropX=240,cropY=120,cropWidth=1200,cropHeight=800};
   var background=LayerAt(1,50);background.red=.2;background.green=.3;background.blue=.5;
   var basis=LayerAt(11,110);basis.red=.5;basis.green=.3;basis.blue=.2;basis.alpha=.65;
   var follower=LayerAt(12,111);follower.cropReference=11;follower.x=180;follower.y=166;follower.blend=1;follower.alpha=.7;
   var points=new List<Vector2Int>();for(int y=50;y<1080;y+=65)for(int x=50;x<1920;x+=75)points.Add(new Vector2Int(x,y));
   foreach(string kind in new[]{"crop tween","rotated crop tween","parent geometry","image offset","global shake","scale mode","independent bounds","invisible collapsed member"})
   {
    var dynamicState=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{background.Copy(),basis.Copy(),follower.Copy()}};
    var b=dynamicState.visibleLayers[1];var f=dynamicState.visibleLayers[2];
    if(kind.Contains("crop tween"))b.cropTween=new NativeCropTween{remaining=.5f,step=-.01f,deltaX=120,deltaY=60,deltaWidth=-240,deltaHeight=-120};
    if(kind=="rotated crop tween"){b.deformRotation=2300;b.cropMargin=40;b.cropMode=2;}
    if(kind=="parent geometry"){f.parentSlot=11;f.x=150;f.y=170;}
    if(kind=="image offset"){f.nativeOffsetX=24;f.nativeOffsetY=12;}
    if(kind=="scale mode"){f.nativeScaleMode=1;f.scaleX=.8;f.scaleY=1.2;}
    if(kind=="independent bounds"){f.cropIndependent=true;f.cropWidth=1199;f.cropHeight=799;}
    if(kind=="global shake")dynamicState.globalShake=new NativeGlobalShakeState{active=true,x=4,y=3};
    if(kind=="invisible collapsed member"){var hidden=LayerAt(13,112);hidden.cropReference=11;hidden.alpha=hidden.scaleX=hidden.scaleY=0;dynamicState.visibleLayers.Add(hidden);}
    var expected=new RuntimeState{stageCommitted=true,visibleLayers=dynamicState.visibleLayers.Select(l=>l.Copy()).ToList()};
    if(kind.Contains("crop tween")){var c=expected.visibleLayers[1];NativeCropTween.Rect(c,out float x,out float y,out float w,out float h);c.cropX=(int)x;c.cropY=(int)y;c.cropWidth=(int)w;c.cropHeight=(int)h;c.cropTween=null;}
    if(kind=="parent geometry"){var resolved=NativeLayerHierarchy.Resolve(expected.visibleLayers[2],expected.visibleLayers,resources.Info);resolved.parentSlot=-1;expected.visibleLayers[2]=resolved;}
    if(kind=="scale mode")expected.visibleLayers[2].nativeScaleMode=0;
    if(kind=="invisible collapsed member")expected.visibleLayers[3].scaleX=expected.visibleLayers[3].scaleY=1;
    if(kind=="independent bounds"){expected.visibleLayers[2].cropWidth=b.cropWidth;expected.visibleLayers[2].cropHeight=b.cropHeight;}
    if(kind=="image offset"){var c=expected.visibleLayers[2];NativeLayerOffset.Physical(c,out float x,out float y);c.x+=x/4;c.y+=y*272/1080;c.nativeOffsetX=c.nativeOffsetY=0;}
    if(kind=="global shake")foreach(var c in expected.visibleLayers)
    {
     NativeGlobalShake.CropOffset(dynamicState.globalShake,white,true,out float cropX,out float cropY);
     if(c.cropReference<0){c.cropTween=new NativeCropTween{remaining=1,deltaX=cropX,deltaY=cropY};NativeGlobalShake.ImageOffset(dynamicState.globalShake,white,out float x,out float y);c.x+=x/4;c.y+=y*272/1080;}
    }
    stage.BeginTransition(expected,0);var pixels=stage.CompositePixels(points.ToArray());
    stage.BeginTransition(dynamicState,0);var actual=stage.CompositePixels(points.ToArray());
    float error=0;for(int i=0;i<pixels.Length;i++)error=Mathf.Max(error,Mathf.Abs(pixels[i].r-actual[i].r),Mathf.Abs(pixels[i].g-actual[i].g),Mathf.Abs(pixels[i].b-actual[i].b));
    check("dynamic group "+kind,stage.CompositionRt.ActiveGroupCount==1&&error<.02f,"groups="+stage.CompositionRt.ActiveGroupCount+" maxRgb="+error+" pixels="+pixels.Length);
    yield return null;
   }
   // The standalone STRA probe already has original Maxwell UV goldens.
   // Compare its baked opaque result against the real group ingress, including
   // UV state reset on subsequent scratch/border passes. Also measure no-wave
   // negative control so a missing effect cannot pass by a constant texture.
   var gradient=new Texture2D(256,256,TextureFormat.RGBA32,false,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
   var colors=new Color[256*256];for(int y=0;y<256;y++)for(int x=0;x<256;x++)colors[y*256+x]=new Color(x/255f,y/255f,.3f,1);gradient.SetPixels(colors);gradient.Apply();
   var wave=new NativeStraState{mode=366,clock=23};NativeStra.Parameters(wave,white.width,white.height,out var parameters);
   var target=RenderTexture.GetTemporary(256,256,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);var baked=new Texture2D(256,256,TextureFormat.RGBA32,false,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};var active=RenderTexture.active;
   try
   {
    using(var probe=new NativeStraRenderer())probe.Probe(gradient,target,parameters,Color.white);
    RenderTexture.active=target;baked.ReadPixels(new Rect(0,0,256,256),0,0);baked.Apply();RenderTexture.active=active;
    var state=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{background.Copy(),basis.Copy(),follower.Copy()}};state.visibleLayers[2].blend=0;state.visibleLayers[2].alpha=1;
    stage.BeginTransition(state,0);stage.View(12).texture=baked;stage.Render();var expected=stage.CompositePixels(points.ToArray());
    stage.BeginTransition(state,0);stage.View(12).texture=gradient;stage.Render();var neutral=stage.CompositePixels(points.ToArray());
    state.visibleLayers[2].nativeStra=wave;stage.BeginTransition(state,0);stage.View(12).texture=gradient;stage.Render();var actual=stage.CompositePixels(points.ToArray());
    float error=0,negative=0;for(int i=0;i<actual.Length;i++){error=Mathf.Max(error,Mathf.Abs(actual[i].r-expected[i].r),Mathf.Abs(actual[i].g-expected[i].g));negative=Mathf.Max(negative,Mathf.Abs(neutral[i].r-expected[i].r),Mathf.Abs(neutral[i].g-expected[i].g));}
    check("dynamic group STRA sampling",stage.CompositionRt.ActiveGroupCount==1&&error<.02f&&negative>.02f,"groups="+stage.CompositionRt.ActiveGroupCount+" maxRgb="+error+" missing-wave error="+negative);
   }
   finally{stage.BeginTransition(new RuntimeState(),0);RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);Destroy(gradient);Destroy(baked);}
  }
 }
}
