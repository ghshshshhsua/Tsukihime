using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
    internal static class NativePageMarkerPresentation
    {
        internal static NativePageMarkerLayout Measure(Text body,bool pageEnds,int windowType,float visibility=1f)
        {
            if(body is NativeBodyText native)native.MeasureSourceLayout();
            var chars=body.cachedTextGenerator.characters;int last=Mathf.Min(body.text.Length-1,chars.Count-1);
            Vector2 pen=last<0?Vector2.zero:NativeBodyText.Pen(body,last);float advance=last<0?0:NativeBodyText.Advance(body,last);
            float x=(body.rectTransform.anchoredPosition.x+pen.x+advance)*Screen.width/1920f;
            float y=-(body.rectTransform.anchoredPosition.y+pen.y)*Screen.height/1080f;
            return NativePageMarker.FromPhysicalEndPen(x,y,Screen.width,Screen.height,windowType,pageEnds,visibility);
        }
        internal static NativePageMarkerLayout Apply(RawImage marker,Text body,OriginalUiAssets resources,bool pageEnds,int windowType,int frame,float visibility=1f)
        {
            var layout=Measure(body,pageEnds,windowType,visibility);
            var texture=resources.Texture(layout.type==1?"display/03":"display/02");marker.texture=texture;
            int frames=texture!=null&&texture.height>0?Mathf.Max(1,texture.width/texture.height):1;frame=(frame%frames+frames)%frames;
            if(texture!=null)marker.uvRect=new Rect((float)(frame*texture.height)/texture.width,0,(float)texture.height/texture.width,1);
            marker.rectTransform.anchoredPosition=new Vector2(layout.x*1920f/Screen.width,-layout.y*1080f/Screen.height);
            marker.rectTransform.sizeDelta=new Vector2(layout.width*1920f/Screen.width,layout.height*1080f/Screen.height);
            marker.color=new Color32(255,255,255,(byte)layout.alphaByte);return layout;
        }
    }
}
