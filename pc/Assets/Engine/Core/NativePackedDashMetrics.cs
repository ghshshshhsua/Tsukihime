using System;
using System.Runtime.CompilerServices;
namespace Moonlit.Core
{
 // Original ordinary JP fixed-cell repeat-tag writer arithmetic; the source
 // preformatter resource and final SDK wrap are applied by NativePackedText.
 public readonly struct NativePackedDashMetrics
 {
  public const int MaxCount=21;
  public readonly float stretchedScaleX,shiftBefore,shiftAfter,cellSpan;
  NativePackedDashMetrics(float scale,float before,float after,float span){stretchedScaleX=scale;shiftBefore=before;shiftAfter=after;cellSpan=span;}
  [MethodImpl(MethodImplOptions.NoInlining)] static float F(float value)=>BitConverter.ToSingle(BitConverter.GetBytes(value),0);
  public static NativePackedDashMetrics Ordinary(int count,int outputWidth,float originalScaleX,float sourceFontBaseWidth,float cellWidth,float gap)
  {
   if(count<2||count>MaxCount||outputWidth<1||!(originalScaleX>0&&sourceFontBaseWidth>0&&cellWidth>0&&gap>=0))throw new ArgumentOutOfRangeException("Only original full-story ordinary counts2..21/positive metrics");
   float s=F(outputWidth/1920f),square=F(s*s),fontWidth=F(sourceFontBaseWidth*originalScaleX),runGap=F(gap*(count-1));
   float scale=F(F(F(F(F(fontWidth*count)+runGap)*originalScaleX)/fontWidth)*.965f);
   float afterWidth=F(sourceFontBaseWidth*scale),residual=F(F(afterWidth+F(runGap*originalScaleX))-fontWidth);
   float correction=F(F(F(gap+gap)*originalScaleX)/square);
   float before=F(F(F(F(correction+residual)*.5f)-F(F(s*runGap)*.5f))-1f);
   // Original ordinary writer charSpace=0, fixedCell=true, processor ruby=false.
   // dd334 case6: (before + (before-before/(0+1))) - gap*savedScale/s^2.
   float after=F(before-F(F(gap*originalScaleX)/square));
   return new NativePackedDashMetrics(scale,before,after,F(F(before+cellWidth)+after));
  }
 }
}
