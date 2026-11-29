using System;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    // Fuse only the proven ordinary source-copy + screen-space border path.
    // Preserve the original image transform; UV outside its quad represents RGBA0.
    internal static class NativeCropCoverageGeometry
    {
        public static void Expand(RawImage view)
        {
            var material=view.material;
            if(material==null||material.GetFloat("_NativeCropAlphaEnabled")==0||material.GetFloat("_CropEnabled")==0)return;
            int count=(int)material.GetFloat("_CropBorderCount");if(count<=0)return;
            var rect=view.rectTransform;float sx=rect.localScale.x,sy=rect.localScale.y;
            if(!(sx>0&&sy>0)||float.IsInfinity(sx)||float.IsInfinity(sy))return;
            Rect original=rect.rect;if(!(original.width>0&&original.height>0))return;
            float left=original.xMin,right=original.xMax,bottom=original.yMin,top=original.yMax;
            float anchorX=rect.anchoredPosition.x+960,anchorY=540-rect.anchoredPosition.y;
            var quads=material.GetVectorArray("_CropBorderRects");
            for(int i=0;i<Math.Min(count,quads.Length);i++)
            {
                var q=quads[i];if(!(q.z>0&&q.w>0))continue;
                left=Mathf.Min(left,(q.x-anchorX)/sx);right=Mathf.Max(right,(q.x+q.z-anchorX)/sx);
                bottom=Mathf.Min(bottom,(anchorY-q.y-q.w)/sy);top=Mathf.Max(top,(anchorY-q.y)/sy);
            }
            float width=right-left,height=top-bottom;
            if(float.IsNaN(width)||float.IsNaN(height)||float.IsInfinity(width)||float.IsInfinity(height))return;
            rect.sizeDelta=new Vector2(width,height);rect.pivot=new Vector2(-left/width,-bottom/height);
            view.uvRect=new Rect((left-original.xMin)/original.width,(bottom-original.yMin)/original.height,width/original.width,height/original.height);
        }
    }
}
