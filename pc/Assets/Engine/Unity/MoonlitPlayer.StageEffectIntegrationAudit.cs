using System.Collections;
using System.Collections.Generic;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        IEnumerator AuditNativeStageEffectIntegration()
        {
            var info=resources.Info("WHITE");
            var layer=new Layer{slot=11,asset="WHITE",priority=110,centerX=info.centerX,centerY=info.centerY,cropX=400,cropY=200,cropWidth=800,cropHeight=600,cropTween=new NativeCropTween{remaining=.63f,step=-1f/60,deltaX=-101,deltaY=-77,deltaWidth=111,deltaHeight=-53}};
            var state=new RuntimeState{stageCommitted=true,visibleLayers=new List<Layer>{layer},layers=new List<Layer>{layer.Copy()}};
            stage.BeginTransition(state,0);yield return new WaitForEndOfFrame();
            NativeCropTween.Rect(layer,out float x,out float y,out float w,out float h);
            var expected=new Vector4(x,y,w,h);var actual=stage.View(11).material.GetVector("_Crop");
            MotionCheck("Stage effects: fractional STRC rectangle reaches material",Vector4.Distance(actual,expected)<.0002f&&Mathf.Abs(x-Mathf.Round(x))>.01f,"actual "+actual+" expected "+expected);
            int outside=Mathf.FloorToInt(x-.5f);var pixels=stage.CompositePixels(new[]{new Vector2Int(outside,540),new Vector2Int(outside+1,540)});
            MotionCheck("Stage effects: GPU uses intermediate crop instead of short target",pixels[0].r<.01f&&pixels[1].r>.99f,"pixels "+pixels[0]+","+pixels[1]);
            layer.cropMode=2;layer.cropMargin=30;stage.Sync(state);var border=stage.View(11).material.GetVectorArray("_CropBorderRects");
            MotionCheck("Stage effects: colored crop border keeps fractional rectangle",border.Length>0&&Mathf.Abs(border[0].x-x)<.0002f&&Mathf.Abs(border[0].y-y)<.0002f,"first border "+(border.Length>0?border[0].ToString():"missing"));
            var restored=JsonUtility.FromJson<RuntimeState>(JsonUtility.ToJson(state));stage.BeginTransition(restored,0);
            MotionCheck("Stage effects: restored crop tween keeps material rectangle",Vector4.Distance(stage.View(11).material.GetVector("_Crop"),expected)<.0002f);
            layer.cropTween=null;layer.cropMode=0;layer.cropMargin=0;state.globalShake=new NativeGlobalShakeState{active=true,mode=1,x=2,y=3};
            int flags=info.nativeFlags;
            try
            {
                info.nativeFlags=flags&~2;stage.Sync(state);var position=stage.View(11).rectTransform.anchoredPosition;
                MotionCheck("Stage effects: global shake offsets eligible image individually",Vector2.Distance(position,new Vector2(4,-6))<.0002f,"position "+position);
                var globalCrop=stage.View(11).material.GetVector("_Crop");
                MotionCheck("Stage effects: global crop uses original independent pixel units",Vector4.Distance(globalCrop,new Vector4(412,200+6*2.4107144f,800,600))<.0002f,"crop "+globalCrop);
                info.nativeFlags=flags|2;stage.Sync(state);position=stage.View(11).rectTransform.anchoredPosition;
                MotionCheck("Stage effects: native descriptor bit excludes fixed image",position.sqrMagnitude<.000001f,"position "+position);
                MotionCheck("Stage effects: fixed crop descriptor excludes global crop offset",Vector4.Distance(stage.View(11).material.GetVector("_Crop"),new Vector4(400,200,800,600))<.0002f);
                var cropInfo=resources.Info("BLACK");int cropFlags=cropInfo.nativeFlags;
                try
                {
                    var basis=new Layer{slot=12,asset="BLACK",priority=0,cropX=500,cropY=100,cropWidth=600,cropHeight=650};state.visibleLayers.Add(basis);layer.cropReference=12;
                    info.nativeFlags=flags&~2;cropInfo.nativeFlags=cropFlags|2;stage.Sync(state);
                    // Complete37f50 adds the basis crop coordinates before34440;
                    // the latter's image-global guard must not erase that offset.
                    MotionCheck("Stage effects: nonindependent crop reference suppresses global image motion",Vector4.Distance(stage.View(11).material.GetVector("_Crop"),new Vector4(500,100,600,650))<.0002f&&Vector2.Distance(stage.View(11).rectTransform.anchoredPosition,new Vector2(500,-100))<.0002f);
                    layer.cropX=layer.cropY=layer.cropWidth=layer.cropHeight=0;stage.Sync(state);
                    MotionCheck("Stage effects: image guard reads own short crop targets",Vector2.Distance(stage.View(11).rectTransform.anchoredPosition,new Vector2(504,-106))<.0002f&&Vector4.Distance(stage.View(11).material.GetVector("_Crop"),new Vector4(500,100,600,650))<.0002f);
                    layer.cropX=400;layer.cropY=200;layer.cropWidth=800;layer.cropHeight=600;
                    layer.cropIndependent=true;stage.Sync(state);
                    MotionCheck("Stage effects: SACL independent crop retains global image motion",Vector2.Distance(stage.View(11).rectTransform.anchoredPosition,new Vector2(4,-6))<.0002f&&Vector4.Distance(stage.View(11).material.GetVector("_Crop"),new Vector4(412,200+6*2.4107144f,800,600))<.0002f);
                    layer.cropIndependent=false;
                    info.nativeFlags=flags|2;cropInfo.nativeFlags=cropFlags&~2;stage.Sync(state);
                    MotionCheck("Stage effects: crop reference motion survives fixed image descriptor",Vector4.Distance(stage.View(11).material.GetVector("_Crop"),new Vector4(512,100+6*2.4107144f,600,650))<.0002f&&Vector2.Distance(stage.View(11).rectTransform.anchoredPosition,new Vector2(512,-100-6*2.4107144f))<.0002f);
                }
                finally{cropInfo.nativeFlags=cropFlags;}

            }
            finally{info.nativeFlags=flags;}
            stage.BeginTransition(new RuntimeState(),0);yield return null;
        }
    }
}
