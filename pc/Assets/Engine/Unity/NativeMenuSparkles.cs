using UnityEngine;
using UnityEngine.UI;
namespace Moonlit.Unity
{
 // One persistent set across menus; normal alpha blending and original 8-24 pixel quads.
 public sealed class NativeMenuSparkles:MaskableGraphic
 {
  struct Particle{public bool active;public float x,y,age,life,size,alpha,speed,vx;}
  readonly Particle[] particles=new Particle[100];readonly System.Random random=new System.Random(1731);Texture image;float opacity;int cursor;
  public override Texture mainTexture=>image;
  float Rand()=>(float)random.NextDouble();
  public void Initialize(Texture texture){image=texture;raycastTarget=false;}
  public void Tick(int frames,float level)
  {
   opacity=level;
   for(int i=0;i<100;i++){var p=particles[i];if(!p.active)continue;p.age+=frames;p.x+=p.vx*frames;p.y-=p.speed*frames;if(p.age>p.life)p.active=false;particles[i]=p;}
   for(int f=0;f<Mathf.Min(frames,2);f++)for(int n=0;n<100;n++){
    int at=(cursor+n)%100;if(particles[at].active)continue;
    var p=new Particle{active=true,size=Rand()*.2f+.1f,life=Mathf.Floor(Rand()*150+120),alpha=.25f+Rand()*.25f,x=Rand()*960,y=Rand()*540,speed=Rand()*.36666667f+.13333334f};p.vx=p.speed*(480-p.x)/(p.y+75);particles[at]=p;cursor=(at+1)%100;break;
   }
   SetVerticesDirty();
  }
  protected override void OnPopulateMesh(VertexHelper vh)
  {
   vh.Clear();foreach(var p in particles){if(!p.active)continue;float f=Mathf.Clamp01(Mathf.Min(p.age,p.life-p.age)/60),w=f*p.size*80,a=p.alpha;if(p.life-p.age<60&&((int)p.age&2)==0)a*=.7f;var c=new Color(1,1,1,a*opacity);int v=vh.currentVertCount;float x=p.x*2,y=-p.y*2,u=40f/41;vh.AddVert(new Vector3(x,y),c,new Vector2(0,1));vh.AddVert(new Vector3(x+w,y),c,new Vector2(u,1));vh.AddVert(new Vector3(x+w,y-w),c,new Vector2(u,1-u));vh.AddVert(new Vector3(x,y-w),c,new Vector2(0,1-u));vh.AddTriangle(v,v+1,v+2);vh.AddTriangle(v,v+2,v+3);}
  }
 }
}
