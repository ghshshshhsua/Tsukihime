using System;
using System.Collections.Generic;
using System.Linq;
namespace Moonlit.Core
{
 [Serializable] public sealed class NativeTitleRect{public float x,y,width,height;}
 public struct NativeTitleQuad{public float x,y,width,height,alpha;public int type;public bool sparkle;}
 // Source: 0x905b0/0x907e0 (120 floaters), 0x90d00/0x90e80 (200 point sparkles).
 public sealed class NativeTitleParticles
 {
  sealed class Particle{public int type=-1,age,life;public float x,y,scale,opacity,vx,vy,angle,spin;}
  readonly Particle[] sparkles=Enumerable.Range(0,200).Select(_=>new Particle()).ToArray(),floaters=Enumerable.Range(0,120).Select(_=>new Particle()).ToArray();
  readonly NativeTitleRect[] floatRects,sparkleRects;readonly List<NativeTitleQuad> quads=new List<NativeTitleQuad>(320);NativeTinyMtState random;int sparkCursor,floatCursor,budget;
  public IReadOnlyList<NativeTitleQuad> Quads=>quads;public int ActiveCount=>sparkles.Count(p=>p.type>=0)+floaters.Count(p=>p.type>=0);
  public NativeTitleParticles(NativeTitleRect[] floats,NativeTitleRect[] points){if(floats?.Length!=3||points?.Length!=3)throw new ArgumentException("Original three particle rectangles required");floatRects=floats;sparkleRects=points;Reset();}
  public void Reset(){random=NativeTinyMtRandom.Create(0x6d2b79f5);sparkCursor=floatCursor=budget=0;foreach(var p in sparkles.Concat(floaters))p.type=-1;quads.Clear();}
  float Unit()=>NativeTinyMtRandom.NextFloat(random);
  int Type()=>(int)((NativeTinyMtRandom.NextUInt(random)&0x7fffffff)%3);
  public void Tick(int frames,float opacity)
  {
   if(opacity<=0){quads.Clear();return;}if(frames<=0)return;quads.Clear();
   int count=0;
   for(int scan=0;scan<200&&count<4;scan++)
   {
    int i=(sparkCursor+scan)%200;var p=sparkles[i];if(p.type>=0)continue;
    p.type=Type();p.opacity=.2509804f+Unit()*(1-.2509804f);p.life=(int)(Unit()*42+18);p.age=0;p.x=Unit()*150+405;p.y=Unit()*-215.25f+399.375f;count++;
    if(count==4)sparkCursor=(i+1)%200;
   }
   foreach(var p in sparkles)if(p.type>=0)
   {
    float wave=2f*p.age/p.life;wave=wave<=1?wave:2-wave;var rect=sparkleRects[p.type];
    quads.Add(new NativeTitleQuad{type=p.type,sparkle=true,x=2*p.x-rect.width,y=2*p.y-rect.height,width=1,height=1,alpha=opacity*p.opacity*wave});
    p.age+=frames;if(p.age>p.life)p.type=-1;
   }
   budget+=frames;
   if(budget>=2)
   {
    budget-=2;
    for(int scan=0;scan<120;scan++)
    {
     int i=(floatCursor+scan)%120;var p=floaters[i];if(p.type>=0)continue;
     p.type=Type();p.scale=.3f+Unit()*.45f;p.life=(int)(Unit()*150+120);p.age=0;p.vy=Unit()*.45f+.13333334f;
     // Original pointer starts at record zero's Y velocity while the search cursor can differ.
     p.vx=floaters[scan].vy*(float)Math.Cos((Unit()*20+80)*3.1415927/180);
     p.opacity=Unit()*.5f+.5f;p.angle=(Unit()*640)*3.1415927f/180;p.spin=(Unit()*2.5f+.5f)*3.1415927f/180;p.x=Unit()*135+412.5f;p.y=Unit()*75+303;floatCursor=(i+1)%120;break;
    }
   }
   foreach(var p in floaters)if(p.type>=0)
   {
    float fade=1,alpha=p.opacity;int left=p.life-p.age;
    if(p.age<60)fade=p.age/60f;else if(left<60){fade=left/60f;if((p.age&2)==0)alpha*=.7f;}
    var rect=floatRects[p.type];float width=rect.width*fade*(float)Math.Cos(p.angle)*p.scale,height=rect.height*fade*p.scale;
    quads.Add(new NativeTitleQuad{type=p.type,sparkle=false,x=2*p.x-width/2,y=2*p.y-height/2,width=width,height=height,alpha=opacity*alpha});
    p.x+=p.vx;p.y-=p.vy;p.angle+=p.spin;p.age+=frames;if(p.age>p.life)p.type=-1;
   }
  }
 }
}
