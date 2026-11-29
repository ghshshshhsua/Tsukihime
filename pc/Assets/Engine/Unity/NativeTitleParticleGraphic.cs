using Moonlit.Core;
using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 public sealed class NativeTitleParticleGraphic:MaskableGraphic
 {
  Texture source;Material ownedMaterial;NativeTitleRect[] floats,points;public NativeTitleParticles Model{get;private set;}
  public override Texture mainTexture=>source;
  public void Initialize(Texture texture,NativeUiRectangle[] a,NativeUiRectangle[] b)
  {
   source=texture;floats=Convert(a);points=Convert(b);Model=new NativeTitleParticles(floats,points);raycastTarget=false;
   if(ownedMaterial==null){var shader=Resources.Load<Shader>("NativeTitleParticle");if(shader==null)throw new System.InvalidOperationException("Original title particle shader missing");ownedMaterial=new Material(shader){name="Original title particle / native mode 43"};}material=ownedMaterial;SetAllDirty();
  }
  protected override void OnDestroy(){if(ownedMaterial!=null)Destroy(ownedMaterial);base.OnDestroy();}
  static NativeTitleRect[] Convert(NativeUiRectangle[] input){var result=new NativeTitleRect[input.Length];for(int i=0;i<result.Length;i++)result[i]=new NativeTitleRect{x=input[i].x,y=input[i].y,width=input[i].width,height=input[i].height};return result;}
  public void Tick(int frames,float alpha){Model.Tick(frames,alpha);SetVerticesDirty();}
  protected override void OnPopulateMesh(VertexHelper vh)
  {
   vh.Clear();if(Model==null||source==null)return;
   foreach(var q in Model.Quads)
   {
    var r=(q.sparkle?points:floats)[q.type];int first=vh.currentVertCount;var c=new Color(1,1,1,Mathf.Clamp01(q.alpha));float u=r.x/source.width,v=1-r.y/source.height,ur=(r.x+r.width)/source.width,vb=1-(r.y+r.height)/source.height;
    vh.AddVert(new Vector3(q.x,-q.y),c,new Vector2(u,v));vh.AddVert(new Vector3(q.x+q.width,-q.y),c,new Vector2(ur,v));vh.AddVert(new Vector3(q.x,-q.y-q.height),c,new Vector2(u,vb));vh.AddVert(new Vector3(q.x+q.width,-q.y-q.height),c,new Vector2(ur,vb));vh.AddTriangle(first,first+1,first+2);vh.AddTriangle(first+1,first+3,first+2);
   }
  }
 }
}
