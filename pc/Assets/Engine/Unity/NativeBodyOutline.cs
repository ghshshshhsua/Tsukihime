using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 // Practical counterpart of bdc2c's style1 secondary colour. Keep the live
 // body/reveal mesh untouched; draw a thin four-direction contour behind it.
 // This graphic is created for the current NVL page only, never BACK LOG.
 public sealed class NativeBodyOutline : MaskableGraphic
 {
  NativeBodyText body;
  public override Texture mainTexture=>body!=null?body.mainTexture:base.mainTexture;
  public override Material defaultMaterial=>body!=null?body.defaultMaterial:base.defaultMaterial;
  public static NativeBodyOutline Create(NativeBodyText body)
  {
   var go=new GameObject("Source text contour",typeof(RectTransform));var result=go.AddComponent<NativeBodyOutline>();result.body=body;result.raycastTarget=false;
   result.rectTransform.SetParent(body.transform.parent,false);result.transform.SetSiblingIndex(body.transform.GetSiblingIndex());result.SyncRect();return result;
  }
  void SyncRect()
  {
   var from=body.rectTransform;var to=rectTransform;to.anchorMin=from.anchorMin;to.anchorMax=from.anchorMax;to.pivot=from.pivot;to.anchoredPosition=from.anchoredPosition;to.sizeDelta=from.sizeDelta;to.localScale=from.localScale;to.localRotation=from.localRotation;
  }
  void LateUpdate(){if(body==null){Destroy(gameObject);return;}SyncRect();SetVerticesDirty();SetMaterialDirty();}
  protected override void OnPopulateMesh(VertexHelper mesh)
  {
   mesh.Clear();if(body==null||!body.isActiveAndEnabled)return;var atlas=body.SourceAtlas;if(atlas==null)return;
   var reveal=body.GetComponent<RubyText>();var quad=new UIVertex[4];float thickness=Mathf.Max(.5f,body.RequestedSize/40f);
   for(int i=0;i<body.text.Length&&i<body.Pens.Count;i++)
   {
    uint edge=body.SourceEdge(i);if(edge==0||char.IsWhiteSpace(body.text[i])||body.IsSuppressed(i)||!atlas.TryGlyph(body.GlyphCharacter(i),body.SourceFamily(i),out var glyph))continue;
    edge--;var color=new Color((edge>>16&255)/255f,(edge>>8&255)/255f,(edge&255)/255f,body.color.a*(reveal!=null?reveal.CharacterAlpha(i):1));
    if(color.a<=0)continue;
    for(int direction=0;direction<4;direction++)
    {
     // Four corners suffice for a readable outline without expanding the
     // parent's mesh or any long-history label. Normal pages stay far below
     // UGUI's vertex cap; stop contour copies before that cap defensively.
     if(mesh.currentVertCount>64000-4)return;
     for(int n=0;n<4;n++){quad[n]=UIVertex.simpleVert;quad[n].color=color;}
     int first=mesh.currentVertCount;mesh.AddUIVertexQuad(quad);
     var offset=new Vector2((direction&1)==0?-thickness:thickness,(direction&2)==0?-thickness:thickness);
     atlas.ReplaceQuad(mesh,first,glyph,body.Pens[i]+offset,body.Advances[i],body.RequestedSize,body.HorizontalScale(i),true);
    }
   }
  }
  public static void AddFallbackOutline(Text text,uint encoded)
  {
   if(encoded==0)return;uint edge=encoded-1;var outline=text.gameObject.AddComponent<Outline>();outline.effectColor=new Color((edge>>16&255)/255f,(edge>>8&255)/255f,(edge&255)/255f,1);outline.effectDistance=new Vector2(1,-1);outline.useGraphicAlpha=true;
  }
 }
}
