using System;
namespace Moonlit.Core
{
 // Original3b4b0/3b5f0 sprite consumers. This class is pure presentation:
 // request, main-loop notice clock and mode alpha clock belong to their owner.
 public static class NativeScanNoticePresentation
 {
  public readonly struct Frame
  {
   public readonly bool visible;public readonly string texture;
   public readonly int left,top,cropWidth,cropHeight,atlasWidth,atlasHeight,pass;
   public readonly float x,y,width,height;public readonly byte alpha;
   public Frame(bool visible,string texture,int left,int top,int cropWidth,int cropHeight,int atlasWidth,int atlasHeight,int pass,float x,float y,float width,float height,byte alpha)
   {this.visible=visible;this.texture=texture;this.left=left;this.top=top;this.cropWidth=cropWidth;this.cropHeight=cropHeight;this.atlasWidth=atlasWidth;this.atlasHeight=atlasHeight;this.pass=pass;this.x=x;this.y=y;this.width=width;this.height=height;this.alpha=alpha;}
  }
  static readonly float[] Curve={0,1.4f,.2f,1.23f,.6f,1,1.2f,.8f,1.15f,.9f,1.1f,.98f,1.03f,1.06f,1.02f,1.04f,1,1,1,1};
  static readonly int[] NoticeTop={200,72,8,136};
  static readonly int[] ModeLeft={176,0,88,264,352,264};
  static readonly float[] ModeX={589.333374f,546.666687f,546.666687f,626.666687f,626.666687f,626.666687f};
  public static Frame Notice(bool active,int kind,float progress)
  {
   if(!active||kind<1||kind>3)return default;
   float position=Math.Max(0,progress*9);int index=(int)position;float fraction=position-index;int first=Math.Min(index,9),next=index<9?first+1:9;
   float sx=(1-fraction)*Curve[first*2]+fraction*Curve[next*2],sy=(1-fraction)*Curve[first*2+1]+fraction*Curve[next*2+1];
   return new Frame(true,"display/07",8,NoticeTop[kind],416,56,432,264,13,0,32*1080f/448,416*sx,56*sy,255);
  }
  public static Frame Mode(int kind,float alpha)
  {
   if(kind<1||kind>5)return default;
   float opacity=kind==5?alpha*.6f:alpha;int quantized=Math.Max(0,Math.Min(255,(int)(opacity*255)));
   return new Frame(true,"display/05",ModeLeft[kind],0,88,88,448,88,12,ModeX[kind]*3-44,48,88,88,(byte)quantized);
  }
 }
}
