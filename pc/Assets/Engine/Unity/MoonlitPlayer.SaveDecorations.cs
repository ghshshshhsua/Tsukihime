using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    [Serializable] sealed class NativeSaveDecorationData {public string source,sourceSha256;public NativeSaveFooterSprite[] footer;public float barY,barHeight;public float[] barColor;}
    [Serializable] sealed class NativeSaveFooterSprite {public string key;public float left,top,width,height,x,y;}
    public sealed partial class MoonlitPlayer
    {
        NativeSaveDecorationData saveDecorationData;RectTransform saveFooter;RawImage saveFlashImage;float saveFlash;
        void BuildNativeSaveDecorations()
        {
            if(saveDecorationData==null)saveDecorationData=JsonUtility.FromJson<NativeSaveDecorationData>(GameFiles.ReadAllText(Path.Combine(Application.streamingAssetsPath,"OriginalUI/native-save-decoration-ui.json")));
            saveFooter=Rect("Original save operation footer",auxiliaryRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));saveFooter.gameObject.AddComponent<RectMask2D>();
            var bar=Rect("Original save footer shade",saveFooter,new Vector2(0,1),new Vector2(0,-saveDecorationData.barY),new Vector2(1920,saveDecorationData.barHeight)).gameObject.AddComponent<Image>();var c=saveDecorationData.barColor;bar.color=new Color(c[0],c[1],c[2],c[3]);bar.raycastTarget=false;
            if(ChinesePresentation)
            {
                var back=Hit("Original save footer back hit",saveFooter,new Vector2(48,-saveDecorationData.barY),new Vector2(138,57),CloseNativeSaveBrowser);
                ChineseLabel("Chinese save back",back.transform,Vector2.zero,new Vector2(138,57),26,"返回",TextAnchor.MiddleCenter);
                ChineseLabel("Chinese save instructions",saveFooter,new Vector2(236,-saveDecorationData.barY),new Vector2(700,56),26,"↑ ↓ 选择档位   ·   回车确认",TextAnchor.MiddleLeft);
                return;
            }
            for(int i=0;i<saveDecorationData.footer.Length;i++)
            {
                var d=saveDecorationData.footer[i];var image=Art("Original save footer sprite "+i,saveFooter,d.key,new Vector2(d.x,-d.y),new Vector2(d.width,d.height));image.uvRect=new Rect(d.left/image.texture.width,1-(d.top+d.height)/image.texture.height,d.width/image.texture.width,d.height/image.texture.height);
            }
            // PC pointer adaptation uses the original visible B / back guide.
            Hit("Original save footer back hit",saveFooter,new Vector2(48,-saveDecorationData.barY),new Vector2(110,57),CloseNativeSaveBrowser);
        }
        void CreateNativeSaveFlash(Vector2 position,NativeUiRectangle crop)
        {
            saveFlashImage=Art("Original selected save flash",saveRows,"save/00",position,new Vector2(crop.width,crop.height));var texture=saveFlashImage.texture;
            saveFlashImage.uvRect=new Rect(crop.x/texture.width,1-(crop.y+crop.height)/texture.height,crop.width/texture.width,crop.height/texture.height);
            saveFlashImage.gameObject.AddComponent<NativeTitleCursorBlend>().Initialize(saveFlashImage);ApplyNativeSaveFlash();
        }
        void ApplyNativeSaveFlash(){if(saveFlashImage!=null){saveFlashImage.enabled=saveFlash>0;saveFlashImage.color=new Color(1,1,1,Mathf.Max(0,saveFlash));}}
        void TickNativeSaveDecorations()
        {
            ApplyNativeSaveFlash();
            // 0x4f240 subtracts .2 after each selected-row draw, not elapsedFrames * .2.
            if(saveFlashImage!=null&&saveFlash>0)saveFlash-=.2f;
        }
        void ReturnFromNativeSaveBrowser()
        {
            if(ReturnFromNativeSystemChoiceSave())return;
            bool system=!pageReturnsToTitle&&!pageReturnsToExtra&&machine!=null;ReturnFromPage();
            // 0x50fc0 -> 0x4d340 -> system state 9 leaves parent opacity at 1.
            if(system&&pauseRoot.gameObject.activeSelf){systemAlpha=1;TickSystemPresentation(0);}
        }
    }
}
