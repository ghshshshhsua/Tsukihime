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
        // Controlled production-GPU checks of the proven ordinary/count0 subset.
        // --moonlit-crop-alpha-legacy forces positive cases through the old equation
        // and should fail those checks in the same build; no source assets are edited.
        IEnumerator AuditNativeTransparentCrop(CropAuditReport report)
        {
            bool legacy=Environment.GetCommandLineArgs().Contains("--moonlit-crop-alpha-legacy");
            void Check(string name,bool passed,string detail="")
            {
                report.checks.Add(new MotionAuditCheck{name="Crop alpha: "+name,passed=passed,detail=detail});
                if(!passed)Debug.LogError("CROP ALPHA AUDIT "+name+": "+detail);
            }
            var info=resources.Info("WHITE");
            var layer=new Layer{slot=11,asset="WHITE",priority=110,centerX=info.centerX,centerY=info.centerY,cropX=400,cropY=200,cropWidth=800,cropHeight=600,cropMode=2,cropMargin=30};
            var state=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{layer},layers=new List<Layer>{layer.Copy()}};
            var texture=new Texture2D(1,1,TextureFormat.RGBA32,false){name="Isolated positive-alpha crop fixture",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var borderTexture=new Texture2D(1,1,TextureFormat.RGBA32,false){name="Controlled crop border coverage",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var edge=new Vector2Int(800,869);var center=new Vector2Int(800,579);
            void Setup()
            {
                stage.BeginTransition(state,0);var view=stage.View(11);view.texture=texture;
                // Isolate the colored-border pass from the mask. Existing crop audits
                // retain their original atlas masks and continuous scene probes.
                view.material.SetVector("_CropFeather",Vector4.zero);view.material.SetVector("_CropEdges",Vector4.zero);
            }
            Color Pixel(){stage.Render();return stage.CompositePixel(edge.x,edge.y);}
            try
            {
                texture.SetPixels32(new[]{new Color32(255,255,255,64)});texture.Apply();
                foreach(float opacity in new[]{1f,.5f})
                {
                    layer.alpha=opacity;Setup();yield return new WaitForEndOfFrame();
                    var material=stage.View(11).material;
                    Check("ordinary unreferenced layer selects correction at opacity "+opacity,material.GetFloat("_NativeCropAlphaEnabled")==1);
                    if(legacy)material.SetFloat("_NativeCropAlphaEnabled",0);
                    float vertexAlpha=((Color32)stage.View(11).color).a/255f;
                    var corrected=Pixel();var body=stage.CompositePixel(center.x,center.y);
                    float error=Mathf.Abs(corrected.r-vertexAlpha);report.probes+=2;report.worstError=Mathf.Max(report.worstError,error);
                    Check("solid white border restores alpha before layer opacity "+opacity,error<=2.1f/255,"expected "+vertexAlpha+" got "+corrected+" legacy="+legacy);
                    Check("uncovered center keeps source alpha at opacity "+opacity,Mathf.Abs(body.r-64f/255*vertexAlpha)<=2.1f/255,"center "+body);
                    material.SetFloat("_NativeCropAlphaEnabled",0);var old=Pixel();report.probes++;
                    Check("old equation is an independent negative control at opacity "+opacity,Mathf.Abs(old.r-64f/255*vertexAlpha)<=2.1f/255&&vertexAlpha-old.r>.3f,"old "+old+" corrected "+corrected);
                }
                // The source default shader discards alpha0 into an RGBA0-cleared RT.
                // Hidden RGB deliberately differs by channel; half-covered borders
                // detect its leakage as well as the missing accumulated alpha.
                texture.SetPixels32(new[]{new Color32(255,128,64,0)});texture.Apply();
                foreach(float opacity in new[]{1f,.5f})
                foreach(byte coverage in new byte[]{0,128,255})
                {
                    layer.alpha=opacity;Setup();
                    var material=stage.View(11).material;
                    borderTexture.SetPixels32(new[]{new Color32(255,255,255,coverage)});borderTexture.Apply();
                    material.SetTexture("_CropBorderMask",borderTexture);material.SetFloat("_CropBorderExtent",1);
                    material.SetFloat("_CropBorderCount",1);
                    material.SetVectorArray("_CropBorderRects",new[]{new Vector4(400,200,800,30)});
                    material.SetVectorArray("_CropBorderSources",new[]{new Vector4(0,0,1,1)});
                    material.SetFloatArray("_CropBorderKinds",new[]{0f});
                    material.SetColor("_CropBorderColor",Color.white);
                    if(legacy)material.SetFloat("_NativeCropAlphaEnabled",0);
                    yield return new WaitForEndOfFrame();
                    float vertexAlpha=((Color32)stage.View(11).color).a/255f,b=coverage/255f;
                    var actual=Pixel();var body=stage.CompositePixel(center.x,center.y);report.probes+=2;
                    float expected=b*b*vertexAlpha,error=Mathf.Max(Mathf.Abs(actual.r-expected),Mathf.Abs(actual.g-expected),Mathf.Abs(actual.b-expected));
                    report.worstError=Mathf.Max(report.worstError,error);
                    Check("zero-alpha source uses clear before border coverage "+coverage+" opacity "+opacity,error<=3.1f/255,"expected "+expected+" got "+actual+" legacy="+legacy);
                    Check("zero-alpha uncovered center stays clear coverage "+coverage+" opacity "+opacity,Mathf.Max(body.r,Mathf.Max(body.g,body.b))<=1.1f/255,"center "+body);
                }
                layer.alpha=1;
                texture.SetPixels32(new[]{new Color32(255,255,255,64)});texture.Apply();
                // Production geometry: the original source is now a small central quad.
                // Border draws stay in screen coordinates and must reach beyond that quad.
                // Keep this coverage check on the production flag even in legacy mode;
                // legacy is the independent six-case alpha-equation negative control.
                foreach(var scale in new[]{new Vector2(.1f,.15f),new Vector2(.2f,.1f)})
                {
                    layer.scaleX=scale.x;layer.scaleY=scale.y;Setup();yield return new WaitForEndOfFrame();
                    var view=stage.View(11);var uv=view.uvRect;
                    Check("small source expands coverage at scale "+scale,uv.width>1&&uv.height>1&&uv.x<0&&uv.y<0,"UV "+uv);
                    var border=Pixel();var pixels=stage.CompositePixels(new[]{new Vector2Int(960,539),new Vector2Int(700,679)});report.probes+=3;
                    Check("small source retains border outside image at scale "+scale,Mathf.Abs(border.r-1)<=2.1f/255,"border "+border);
                    Check("small source preserves original image quad at scale "+scale,Mathf.Abs(pixels[0].r-64f/255)<=2.1f/255,"source center "+pixels[0]);
                    Check("small source outside-image gap reads cleared RT at scale "+scale,Mathf.Max(pixels[1].r,Mathf.Max(pixels[1].g,pixels[1].b))<=1.1f/255,"gap "+pixels[1]);
                }
                layer.scaleX=layer.scaleY=1;Setup();
                Check("ordinary full source resets expanded UV",stage.View(11).uvRect==new Rect(0,0,1,1),"UV "+stage.View(11).uvRect);
                var baseline=layer.Copy();
                var guards=new List<(string,Action)>{
                    ("crop reference",()=>layer.cropReference=12),
                    ("hierarchy",()=>layer.parentSlot=12),
                    ("nondefault final blend",()=>layer.blend=2),
                    ("filter",()=>layer.filter=1),
                    ("brightness",()=>layer.brightness=.75),
                    ("contrast",()=>layer.contrast=.75),
                    ("RGB tint",()=>layer.red=.75),
                    ("layer rotation",()=>layer.rotation=1),
                    ("crop rotation",()=>layer.deformRotation=1),
                    ("uncolored mask",()=>layer.cropMode=0)
                };
                foreach(var guard in guards)
                {
                    layer=baseline.Copy();state.visibleLayers[0]=layer;guard.Item2();Setup();
                    Check(guard.Item1+" leaves prior path selected",stage.View(11).material.GetFloat("_NativeCropAlphaEnabled")==0);
                }
                var table=new NativeFilter{id=0,values=Enumerable.Repeat(-9f,20).ToArray()};table.values[9]=0;
                Check("exact original neutral table remains eligible",NativeLayerMaterial.CanUseNativeCropAlpha(baseline,table));
                table.values[0]=1;
                Check("table with an explicit level track stays outside correction",!NativeLayerMaterial.CanUseNativeCropAlpha(baseline,table));
            }
            finally{stage.BeginTransition(new RuntimeState(),0);Destroy(texture);Destroy(borderTexture);}
            yield return null;
        }
    }
}
