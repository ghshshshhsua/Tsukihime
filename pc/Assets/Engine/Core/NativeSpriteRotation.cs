using System;
using System.Runtime.CompilerServices;
namespace Moonlit.Core
{
 public static class NativeSpriteRotation
 {
  [MethodImpl(MethodImplOptions.NoInlining)] static float F32(float x)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(x));
  // Original37f50 adds integer centidegrees and the displayed short residual,
  // converts once to a signed16-bit binary turn through b0480. The renderer
  // must not rotate using the unquantized script degrees.
  public static short Turn(double effectiveDegrees)
  {
   float centi=F32((float)(effectiveDegrees*100));
   return unchecked((short)(int)F32(F32(centi*32768f)/18000f));
  }
  public static float Degrees(double effectiveDegrees)=>Turn(effectiveDegrees)*(180f/32768f);
 }
}
