using System;
using System.Collections.Generic;
namespace Moonlit.Core
{
 // Original dd55c..dd6b8 / dd998..dd9e8, non-fixed ruby writer, count1.
 public readonly struct NativeRubyPacked
 {
  public readonly float before,after;
  public NativeRubyPacked(float requested,float spacing,int outputWidth)
  {
   float s=outputWidth/1920f,scale=requested*s/40,gap=spacing*s;
   float residual=40*(scale*.965f)-40*scale;
   float ordinary=((gap+gap)*scale/(s*s)+residual)*.5f-1;
   float b=ordinary*.25f-residual*.5f;
   before=b/s;after=((b+residual)*.25f-gap*scale/(s*s))/s;
  }
  // Œ is the formatter's internal measurement token, not a visible ligature.
  public static char Character(char source)=>NativePackedText.IsDash(source)?'―':source;
  public static float Scale(char source)=>NativePackedText.IsDash(source)?.965f:source>=' '&&source<='~'?.725f:1;
  public static float Gap(char source)=>source>=' '&&source<='~'?.5f:1;
  public static float Measure(string text,IReadOnlyList<float> advances,float gap)
  {
   float width=0;int previous=-1;
   for(int i=0;i<text.Length;i++)if(!NativePackedText.IsDash(text[i])){if(previous>=0)width+=gap*Gap(text[i]);width+=advances[i];previous=i;}
   return width;
  }
 }
}
