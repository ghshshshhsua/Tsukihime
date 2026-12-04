using System;
using System.Collections.Generic;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        NativeUiCatalog nativeUi;readonly Dictionary<int,NativeUiButton> nativeButtons=new Dictionary<int,NativeUiButton>();
        NativeUiButton NativeButton(int id,Transform parent,float x,float y,Action click)
        {
            var d=nativeUi.Control(id);var root=Rect("Native UI "+id,parent,new Vector2(0,1),new Vector2(x,-y),Vector2.zero);
            var b=root.gameObject.AddComponent<NativeUiButton>();b.NativeId=id;b.Click=click;b.Sound=PlaySystemSound;b.Opacity=root.gameObject.AddComponent<CanvasGroup>();b.States=new GameObject[d.states.Length];
            for(int i=0;i<d.states.Length;i++)
            {
                var state=Rect("Original state "+i,root,new Vector2(0,1),Vector2.zero,Vector2.zero);b.States[i]=state.gameObject;
                if(DrawChineseControl(d,state,i))continue;
                foreach(var draw in d.states[i].draws)
                {
                    var picture=Art("Original atlas "+draw.key,state,draw.key,new Vector2(draw.x,-draw.y),new Vector2(draw.width,draw.height));var texture=picture.texture;
                    picture.uvRect=new Rect(draw.left/texture.width,1-(draw.top+draw.height)/texture.height,draw.width/texture.width,draw.height/texture.height);
                    uint c=draw.color;picture.color=new Color((c&255)/255f,((c>>8)&255)/255f,((c>>16)&255)/255f,(c>>24)/255f);
                }
            }
            var hit=Rect("Original hit rectangle",root,new Vector2(0,1),new Vector2(d.hitX,-d.hitY),new Vector2(d.hitWidth,d.hitHeight));var im=hit.gameObject.AddComponent<Image>();im.color=Color.clear;im.canvasRenderer.cullTransparentMesh=false;
            b.Refresh();nativeButtons[id]=b;return b;
        }
        void PositionNativeButton(int id,float x,float y,float alpha,bool ready=true)
        {
            if(!nativeButtons.TryGetValue(id,out var b)||b==null)return;((RectTransform)b.transform).anchoredPosition=new Vector2(x,-y);b.Opacity.alpha=Mathf.Clamp01(alpha);b.Opacity.blocksRaycasts=ready&&alpha>=.999f;b.Refresh();
        }
        int uiFrames;float uiFrameRemainder;bool uiAuditManual;
        void TickUiFoundation()
        {
            if(uiAuditManual)return;uiFrameRemainder+=Mathf.Min(30,Time.unscaledDeltaTime*60);uiFrames=Mathf.FloorToInt(uiFrameRemainder);uiFrameRemainder-=uiFrames;
            TickHistoryPresentation(uiFrames);
            TickMenuBackdrop(uiFrames);foreach(var b in nativeButtons.Values)if(b!=null&&b.gameObject.activeInHierarchy)b.Tick(uiFrames);TickNativeConfirmation(uiFrames);if(titleRoot.gameObject.activeSelf)TickTitlePresentation(uiFrames);
            if(auxiliaryPage=="config"&&auxiliaryRoot.gameObject.activeSelf)TickConfigPresentation(uiFrames);
            if((auxiliaryPage=="save"||auxiliaryPage=="load")&&auxiliaryRoot.gameObject.activeSelf)TickNativeSaveBrowser(uiFrames);
            if(pauseRoot.gameObject.activeSelf)TickSystemPresentation(uiFrames);
            if(auxiliaryPage=="native-gallery")TickGalleryPresentation(uiFrames);
        }
    }
}
