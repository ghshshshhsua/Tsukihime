using System;
namespace Moonlit.Core
{
 public static class NativeReferenceOpacity
 {
  // Original37f50 tests floating-point own/reference alpha before36520.
  // This is not the final color byte: a positive value below1/255 can
  // still draw through noalpha, while an exactly hidden layer cannot.
  public static bool Draws(float own,float basis,bool present=true,bool suppressed=false,bool referenced=true,int drawMode=0)=>
   own>0&&(!referenced||drawMode!=0||present&&!suppressed&&basis>0);
  // Original37f50's ordinary draw pass uses the direct reference's presence
  // and suppression, not its priority or a recursively multiplied ancestor.
  public static byte AlphaByte(float own,float basis,bool present=true,bool suppressed=false,bool referenced=true,int drawMode=0)
  {
   own=Math.Max(0,Math.Min(1,own));float value=own;
   if(referenced&&drawMode==0)value*=present&&!suppressed?Math.Max(0,basis):0;
   return unchecked((byte)(int)(value*255f));
  }
 }
}
