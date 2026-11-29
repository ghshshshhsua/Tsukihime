using System.Linq;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        RectTransform nativeCgOverlay;RawImage nativeCgImage;NativeCgDrag nativeCgDrag;
        string[] nativeCgVariants;NativeCgEntry[] nativeCgEntries;int nativeCgVariant;float nativeCgZoom=1;
        NativeCgGeometry nativeCgGeometry;int nativeCgOpenedGroup;
        bool CgViewerOpen=>nativeCgOverlay!=null&&nativeCgOverlay.gameObject.activeSelf;
        void OpenGroupedCg(string key)=>OpenNativeCgEntry(nativeUi.Data.cgEntries.FirstOrDefault(e=>CgAsset(e.file)==key));
        void OpenNativeCgEntry(NativeCgEntry entry)
        {
            CloseNativeCg();if(entry==null)return;
            // Original 5108/51b4 traverses the global unlocked member sequence.
            // Equal filenames can carry different source crop rectangles.
            nativeCgEntries=nativeUi.Data.cgEntries.Where(e=>NativeCgIsUnlocked(e)&&resources.Has(CgAsset(e.file))).ToArray();
            nativeCgVariant=System.Array.IndexOf(nativeCgEntries,entry);if(nativeCgVariant<0)return;
            nativeCgOpenedGroup=entry.group;
            nativeCgVariants=nativeCgEntries.Select(e=>CgAsset(e.file)).ToArray();nativeCgGeometry=new NativeCgGeometry();
            BeginNativeCgEnter(()=>
            {
            nativeCgOverlay=Rect("Original CG viewer",auxiliaryRoot,new Vector2(0,1),Vector2.zero,new Vector2(1920,1080));var shade=nativeCgOverlay.gameObject.AddComponent<Image>();shade.color=Color.black;nativeCgOverlay.gameObject.AddComponent<RectMask2D>();
            // c56c handles explicit previous/next and touch pan. A tap is not next.
            var hit=Hit("Original CG pan surface",nativeCgOverlay,Vector2.zero,new Vector2(1920,1080),()=>{});
            nativeCgImage=Rect("Original CG image",nativeCgOverlay,new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080)).gameObject.AddComponent<RawImage>();nativeCgImage.raycastTarget=false;
            nativeCgDrag=hit.gameObject.AddComponent<NativeCgDrag>();nativeCgDrag.Image=nativeCgImage.rectTransform;nativeCgDrag.Space=nativeCgOverlay;
            nativeCgDrag.Pan=delta=>{if(CgTransitionActive)return;nativeCgGeometry.Pan(delta.x*2,-delta.y*2);ApplyNativeCgGeometry();};ShowNativeCgVariant();
            });
        }
        void ShowNativeCgVariant()
        {
            var entry=nativeCgEntries[nativeCgVariant];string key=CgAsset(entry.file);var texture=resources.Image(key);nativeCgImage.texture=texture;nativeCgImage.name=key;
            var sourceSpace=new NativeCgTextureSpace(resources.Info(key));
            nativeCgImage.uvRect=new Rect(entry.left/sourceSpace.Width,1-(entry.top+entry.height)/sourceSpace.Height,entry.width/sourceSpace.Width,entry.height/sourceSpace.Height);
            nativeCgGeometry.Image(entry.group,entry.width,entry.height);nativeCgImage.rectTransform.sizeDelta=new Vector2(entry.width,entry.height);ApplyNativeCgGeometry();
        }
        void ApplyNativeCgGeometry(){nativeCgZoom=nativeCgGeometry.Scale;nativeCgImage.rectTransform.localScale=new Vector3(nativeCgEntries[nativeCgVariant].flags!=0?-nativeCgZoom:nativeCgZoom,nativeCgZoom,1);nativeCgImage.rectTransform.anchoredPosition=new Vector2(nativeCgGeometry.X-960,540-nativeCgGeometry.Y);}
        void CycleNativeCg(int direction){if(!CgViewerOpen||CgTransitionActive)return;BeginNativeCgChange(direction,()=>{nativeCgVariant=(nativeCgVariant+direction+nativeCgVariants.Length)%nativeCgVariants.Length;ShowNativeCgVariant();});}
        // Wheel is a PC control adapter; original scale limits and geometry apply.
        void ZoomNativeCg(float wheel){if(!CgViewerOpen||CgTransitionActive)return;nativeCgGeometry.Zoom(nativeCgGeometry.Scale+wheel*.25f);ApplyNativeCgGeometry();}
        void ResetNativeCg(){if(!CgViewerOpen||CgTransitionActive)return;nativeCgGeometry.Reset();ApplyNativeCgGeometry();}
        void ToggleNativeCgFit(){if(!CgViewerOpen||CgTransitionActive)return;nativeCgGeometry.ToggleFit();ApplyNativeCgGeometry();}
        void ClampNativeCg(){nativeCgGeometry.Pan(0,0);ApplyNativeCgGeometry();}
        void RequestNativeCgExit(){if(!CgViewerOpen||CgTransitionActive)return;var entry=nativeCgEntries[nativeCgVariant];int openedGroup=nativeCgOpenedGroup;BeginNativeCgExit(()=>{CloseNativeCg();RestoreNativeCgGrid(entry,openedGroup);});}
        void CloseNativeCg(){CancelNativeCgTransition();if(nativeCgOverlay!=null){nativeCgOverlay.gameObject.SetActive(false);Destroy(nativeCgOverlay.gameObject);}nativeCgOverlay=null;nativeCgImage=null;nativeCgDrag=null;nativeCgGeometry=null;}
    }
}

