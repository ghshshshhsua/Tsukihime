using System;
using System.Collections.Generic;
using System.IO;
using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Moonlit.Unity
{
 // Independent outer text draw. The body retains the original blank cells,
 // while this graphic samples the original bf_no_edge/bf_with_edge atlas.
 public sealed class NativeInlineOverlay : MonoBehaviour
 {
  public sealed class View
  {
   public NativeInlineText.Span source;public RawImage image,shadow;public int shown,phase;
  }
  Texture2D plainTexture,edgeTexture;
  readonly List<View> views=new List<View>();
  NativeBodyText body;float visible=float.PositiveInfinity;int prefix,revision=-1;bool dirty;
  Func<int,float> alpha;
  public IReadOnlyList<View> Views=>views;
  public void Initialize(NativeBodyText source){body=source;}
  RawImage Create(string name,Texture texture)
  {
   var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(body.transform,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
   var image=rect.gameObject.AddComponent<RawImage>();image.texture=texture;image.raycastTarget=false;image.gameObject.SetActive(false);return image;
  }
  public void SetSource(string raw)
  {
   foreach(var view in views){view.image.gameObject.SetActive(false);view.shadow.gameObject.SetActive(false);Destroy(view.image.gameObject);Destroy(view.shadow.gameObject);}views.Clear();
   NativeInlineText.Normalize(raw,out var spans);if(spans.Length==0)return;
   if(plainTexture==null||edgeTexture==null)
   {
    var source=body.GetComponent<OriginalFontFallback>()?.SourceAssets;if(source==null)throw new InvalidOperationException("Original inline text requires the original UI resource owner");
    plainTexture=source.Texture("display/27");edgeTexture=source.Texture("display/28");
    if(plainTexture.width!=1428||plainTexture.height!=1972||edgeTexture.width!=1428||edgeTexture.height!=1972)throw new InvalidDataException("Original bf atlas dimensions mismatch");
   }
   foreach(var span in spans)
   {
    var view=new View{source=span,phase=span.phase};view.shadow=Create("Original inline bf shadow",edgeTexture);view.image=Create("Original inline bf",plainTexture);views.Add(view);
   }
   dirty=true;revision=-1;
  }
  public void RefreshReveal(float value,Func<int,float> sourceAlpha,int preservedPrefix=0)
  {visible=value;alpha=sourceAlpha;prefix=preservedPrefix;if(views.Count>0)dirty=true;}
  void LateUpdate()
  {
   if(body==null||views.Count==0)return;
   bool layoutChanged=revision!=body.LayoutRevision;if(layoutChanged)dirty=true;
   if(!dirty)return;if(layoutChanged)Canvas.ForceUpdateCanvases();revision=body.LayoutRevision;
   foreach(var view in views)
   {
    var span=view.source;
    int count=NativeInlineText.ShownCount(body.text,span,visible,prefix);
    if(span.start>=body.Pens.Count)count=0;view.shown=count;
    bool active=count>0;view.image.gameObject.SetActive(active);view.shadow.gameObject.SetActive(active&&body.SourceStyle==0);if(!active)continue;
    var pen=body.LayoutPen(span.start);float size=body.RequestedSize,gap=pen.x==0?0:body.GapBefore(span.start);
    view.image.rectTransform.anchoredPosition=new Vector2(pen.x-gap+size*.25f,pen.y-NativeInlineText.TopOffset(size));
    view.image.rectTransform.sizeDelta=new Vector2(count*(size+body.GlyphSpacing),size);
    NativeInlineText.Uv(count,view.phase,out float x,out float y,out float w,out float h);
    view.image.uvRect=new Rect(x,1-y-h,w,h);
    // Original c1060 receives setting20!=0. Its11b flag selects the
    // with-edge atlas; c3a80 receives setting20==0 and enables the separate
    // +4.5,+4.5px shadow using the same no-edge atlas as that main pass.
    view.image.texture=body.SourceStyle==0?plainTexture:edgeTexture;
    Color color=body.color*body.SourceTint(span.start);float opacity=1;for(int i=0;i<count;i++)opacity=Mathf.Min(opacity,alpha!=null?alpha(span.start+i):1);color.a*=opacity;view.image.color=color;
    if(body.SourceStyle==0)
    {
     view.shadow.texture=plainTexture;view.shadow.rectTransform.anchoredPosition=view.image.rectTransform.anchoredPosition+new Vector2(4.5f,-4.5f);
     view.shadow.rectTransform.sizeDelta=view.image.rectTransform.sizeDelta;view.shadow.uvRect=view.image.uvRect;view.shadow.color=new Color(0,0,0,body.color.a*opacity*(192f/255));
    }
   }
   dirty=false;
  }
 }
}
