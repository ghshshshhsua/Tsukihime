using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 // Original87150 uses effect_parts texture24, mesh shader43 and fixed0.
 public sealed class NativeFocusLineGraphic:MaskableGraphic
 {
  Texture source;NativeFocusLineState state;Material owned;
  public override Texture mainTexture=>source;
  public static NativeFocusLineGraphic Create(RectTransform parent,Texture source)
  {
   var go=new GameObject("Original FCLN line particles",typeof(RectTransform));go.layer=30;var r=(RectTransform)go.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.sizeDelta=new Vector2(1920,1080);
   var g=go.AddComponent<NativeFocusLineGraphic>();g.source=source;g.raycastTarget=false;g.owned=new Material(Shader.Find("Moonlit/NativeTitleParticle"));g.material=g.owned;return g;
  }
  public void SetState(NativeFocusLineState value){state=value;gameObject.SetActive(state!=null&&state.phase!=0);SetVerticesDirty();}
  internal Mesh MeshForAudit(){using(var vertices=new VertexHelper()){OnPopulateMesh(vertices);var mesh=new Mesh{name="Production FCLN geometry probe"};vertices.FillMesh(mesh);return mesh;}}
  protected override void OnDestroy(){if(owned!=null)Destroy(owned);base.OnDestroy();}
  protected override void OnPopulateMesh(VertexHelper vh)
  {
   vh.Clear();if(state==null||state.phase==0)return;var atlas=NativeFocusLineTable.Atlas[state.mode-4];float u=atlas[0]/1920f,v=1-atlas[2]/128f,ur=(atlas[0]+960)/1920f,vb=1-(atlas[2]+2)/128f;
   float scaleX=640f/1920,scaleY=448f/1080*(state.mode==7?.5f:1);
   foreach(var p in state.particles)
   {
    // Original scale is sticky between particles when the switch has no arm.
    float next=NativeFocusLines.ScaleX(state.mode,p.angle);if(next!=640f/1920)scaleX=next;
    float angle=(short)p.angle*3.1415927f*3.0517578e-5f,c=Mathf.Cos(angle),s=Mathf.Sin(angle);float w=960*scaleX,h=2*scaleY;int start=vh.currentVertCount;var color=new Color(1,1,1,p.alpha*state.opacity);
    Vector3 Position(float x,float y)=>new Vector3((p.x+c*x-s*y)*3,-(p.y+s*x+c*y)*1080/448);
    vh.AddVert(Position(0,0),color,new Vector2(u,v));vh.AddVert(Position(w,0),color,new Vector2(ur,v));vh.AddVert(Position(0,h),color,new Vector2(u,vb));vh.AddVert(Position(w,h),color,new Vector2(ur,vb));vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start+1,start+2,start+3);
   }
  }
 }
}

