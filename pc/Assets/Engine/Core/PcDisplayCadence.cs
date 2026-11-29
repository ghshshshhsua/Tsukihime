using System;
namespace Moonlit.Core
{
 public static class PcDisplayCadence
 {
  // Keep native callbacks near60Hz while locking presentation to an exact
  // display divisor. Software sleep at60 drifts against180Hz scanout.
  public static int SyncInterval(double refreshHz)
  {
   if(double.IsNaN(refreshHz)||double.IsInfinity(refreshHz)||refreshHz<=0)return 0;
   int interval=(int)Math.Round(refreshHz/60);
   if(interval<1||interval>4)return 0;
   return Math.Abs(refreshHz/interval-60)<=.12?interval:0;
  }
  public static int FastCallbackCount(int previous,double seconds)=>seconds>0&&seconds<1d/90?previous+1:0;
 }
}
